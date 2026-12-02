using System.Net;
using System.Net.Http.Json;
using AppointmentSystem.Api.Domain;
using AppointmentSystem.Api.Features.Staff;
using AppointmentSystem.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;
using static AppointmentSystem.IntegrationTests.Infrastructure.BookingSetup;

namespace AppointmentSystem.IntegrationTests;

/// <summary>
/// Real parallel HTTP requests against real SQL Server. All requests wait on one "gate" and are
/// released together, so they reach the database at (nearly) the same moment.
/// </summary>
[Collection(ApiCollection.Name)]
public class ConcurrencyTests(ApiFactory factory, ITestOutputHelper output)
{
    private const int ParallelRequests = 25;

    [Fact]
    public async Task Many_parallel_bookings_for_the_same_slot_only_one_succeeds()
    {
        var setup = await CreateAsync(factory);
        var customers = await CreateCustomersAsync(ParallelRequests);

        var statuses = await RunTogetherAsync(customers.Select(c => (Func<Task<HttpResponseMessage>>)(
            () => setup.BookAsync(c, At(10, 0)))));

        Report(statuses);
        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.Created));
        Assert.Equal(ParallelRequests - 1, statuses.Count(s => s == HttpStatusCode.Conflict));

        await using var db = factory.CreateDbContext();
        Assert.Equal(1, await db.Appointments.CountAsync(a =>
            a.StaffMemberId == setup.Staff.Id && a.Status == AppointmentStatus.Scheduled));
    }

    [Fact]
    public async Task Many_parallel_overlapping_bookings_with_different_start_times_only_one_succeeds()
    {
        // 60-minute service; starts 10:00, 10:15, 10:30, 10:45 all overlap each other.
        var setup = await CreateAsync(factory, durationMinutes: 60);
        var customers = await CreateCustomersAsync(ParallelRequests);
        var starts = new[] { At(10, 0), At(10, 15), At(10, 30), At(10, 45) };

        var statuses = await RunTogetherAsync(customers.Select((c, i) => (Func<Task<HttpResponseMessage>>)(
            () => setup.BookAsync(c, starts[i % starts.Length]))));

        Report(statuses);
        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.Created));
        Assert.Equal(ParallelRequests - 1, statuses.Count(s => s == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Same_customer_booking_many_staff_in_parallel_gets_only_one_appointment()
    {
        var setup = await CreateAsync(factory);
        var staffIds = new List<int> { setup.Staff.Id };
        for (var i = 1; i < 8; i++)
        {
            staffIds.Add((await setup.Admin.AddStaffWithServiceAsync(setup.Service.Id)).Id);
        }

        var customer = await factory.CreateCustomerClientAsync();

        var statuses = await RunTogetherAsync(staffIds.Select(staffId => (Func<Task<HttpResponseMessage>>)(
            () => setup.BookAsync(customer, At(10, 0), staffId))));

        Report(statuses);
        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.Created));
        Assert.Equal(staffIds.Count - 1, statuses.Count(s => s == HttpStatusCode.Conflict));
    }

    /// <summary>
    /// D-30 race: "check there are no upcoming appointments, then deactivate" runs while bookings arrive.
    /// Invariant: an inactive staff member never ends up with an upcoming scheduled appointment.
    /// </summary>
    [Fact]
    public async Task Deactivation_racing_with_bookings_never_leaves_appointments_on_inactive_staff()
    {
        for (var round = 0; round < Rounds; round++)
        {
            var setup = await CreateAsync(factory);
            var customers = await CreateCustomersAsync(6);
            var delay = AdminDelay(round);

            var operations = customers
                .Select((c, i) => (Func<Task<HttpResponseMessage>>)(() => setup.BookAsync(c, At(9 + i, 0))))
                .Append(async () =>
                {
                    await WaitPreciselyAsync(delay);
                    return await setup.Admin.DeleteAsync($"/api/staff/{setup.Staff.Id}");
                });
            var statuses = await RunTogetherAsync(operations);

            Assert.DoesNotContain(statuses, s => (int)s >= 500);

            await using var db = factory.CreateDbContext();
            var staff = await db.StaffMembers.SingleAsync(s => s.Id == setup.Staff.Id);
            var scheduled = await db.Appointments.CountAsync(a =>
                a.StaffMemberId == setup.Staff.Id && a.Status == AppointmentStatus.Scheduled);
            output.WriteLine($"round {round}: staff active={staff.IsActive}, scheduled={scheduled}, " +
                             $"statuses={string.Join(",", statuses.Select(s => (int)s))}");

            Assert.False(!staff.IsActive && scheduled > 0,
                $"Round {round}: staff was deactivated but has {scheduled} scheduled appointment(s).");
        }
    }

    /// <summary>
    /// D-31 race: "check that upcoming appointments fit the new hours, then save the hours" runs while
    /// bookings for the afternoon arrive. Invariant: no scheduled appointment lies outside the saved hours.
    /// </summary>
    [Fact]
    public async Task Working_hours_change_racing_with_bookings_never_leaves_appointments_outside_hours()
    {
        var mornings = new SetWorkingHoursRequest(Enum.GetValues<DayOfWeek>()
            .Select(d => new WorkingDayRequest(d, new TimeOnly(9, 0), new TimeOnly(12, 0))).ToList());

        for (var round = 0; round < Rounds; round++)
        {
            var setup = await CreateAsync(factory);
            var customers = await CreateCustomersAsync(6);
            var delay = AdminDelay(round);

            var operations = customers
                .Select((c, i) => (Func<Task<HttpResponseMessage>>)(() => setup.BookAsync(c, At(12 + i, 0))))
                .Append(async () =>
                {
                    await WaitPreciselyAsync(delay);
                    return await setup.Admin.PutAsJsonAsync(
                        $"/api/staff/{setup.Staff.Id}/working-hours", mornings, TestData.Json);
                });
            var statuses = await RunTogetherAsync(operations);

            Assert.DoesNotContain(statuses, s => (int)s >= 500);

            await using var db = factory.CreateDbContext();
            var latestEnd = await db.WorkingHours.Where(w => w.StaffMemberId == setup.Staff.Id).MaxAsync(w => w.EndTime);
            var afternoon = await db.Appointments.CountAsync(a =>
                a.StaffMemberId == setup.Staff.Id && a.Status == AppointmentStatus.Scheduled);
            output.WriteLine($"round {round}: hours end={latestEnd}, afternoon appointments={afternoon}, " +
                             $"statuses={string.Join(",", statuses.Select(s => (int)s))}");

            Assert.False(latestEnd == new TimeOnly(12, 0) && afternoon > 0,
                $"Round {round}: hours were cut to 12:00 but {afternoon} afternoon appointment(s) exist.");
        }
    }

    // ---------- Helpers ----------

    private const int Rounds = 16;

    /// <summary>
    /// Booking does more work before it reaches the lock than the admin operation does, so started together
    /// the admin would always win and the race would never really happen. Starting the admin operation a bit
    /// later in each round (0, 0.5, 1, ... 7.5 ms) makes some rounds go one way, some the other, and some mixed.
    /// </summary>
    private static TimeSpan AdminDelay(int round) => TimeSpan.FromMilliseconds(round * 0.5);

    /// <summary>Task.Delay has ~15 ms resolution on Windows, so short delays are a busy wait.</summary>
    private static Task WaitPreciselyAsync(TimeSpan delay) => Task.Run(() =>
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        while (stopwatch.Elapsed < delay)
        {
            Thread.SpinWait(20);
        }
    });

    private async Task<List<HttpClient>> CreateCustomersAsync(int count) =>
        (await Task.WhenAll(Enumerable.Range(0, count).Select(_ => factory.CreateCustomerClientAsync()))).ToList();

    /// <summary>Starts all operations, lets them wait on a gate, then releases them at once.</summary>
    private static async Task<List<HttpStatusCode>> RunTogetherAsync(IEnumerable<Func<Task<HttpResponseMessage>>> operations)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = operations.Select(async operation =>
        {
            await gate.Task;
            using var response = await operation();
            return response.StatusCode;
        }).ToList();

        gate.SetResult();
        return (await Task.WhenAll(tasks)).ToList();
    }

    private void Report(List<HttpStatusCode> statuses) =>
        output.WriteLine(string.Join(", ", statuses.GroupBy(s => s).Select(g => $"{(int)g.Key} x {g.Count()}")));
}

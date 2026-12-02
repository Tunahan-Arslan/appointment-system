using System.Net;
using AppointmentSystem.Api.Domain;
using AppointmentSystem.Api.Features.Appointments;
using AppointmentSystem.Api.Notifications;
using AppointmentSystem.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;

namespace AppointmentSystem.IntegrationTests;

/// <summary>
/// Customer notifications on book / reschedule / cancel (D-52). The real dispatcher and queue run; only the
/// sender is replaced by <see cref="RecordingNotificationSender"/>. Each test uses its own phone numbers.
/// </summary>
[Collection(ApiCollection.Name)]
public class NotificationTests(ApiFactory factory)
{
    private RecordingNotificationSender Sent => factory.Notifications;

    [Fact]
    public async Task Booking_rescheduling_and_cancelling_notify_the_customer()
    {
        var setup = await BookingSetup.CreateAsync(factory);
        var phone = RecordingNotificationSender.NewPhoneNumber();
        var customer = await factory.CreateCustomerClientAsync(phone);

        var booked = await (await setup.BookAsync(customer, BookingSetup.At(10, 0))).ReadAsAsync<AppointmentResponse>();
        (await customer.RescheduleAsync(booked.Id, BookingSetup.At(11, 0))).EnsureSuccessStatusCode();
        (await setup.Admin.CancelAsync(booked.Id)).EnsureSuccessStatusCode(); // by an admin: the customer is still told

        var bookedMessage = await WaitForAsync(booked.Id, AppointmentNotificationKind.Booked);
        var movedMessage = await WaitForAsync(booked.Id, AppointmentNotificationKind.Rescheduled);
        var cancelledMessage = await WaitForAsync(booked.Id, AppointmentNotificationKind.Cancelled);

        Assert.Equal(phone, bookedMessage.PhoneNumber);
        Assert.Equal(setup.Service.Name, bookedMessage.ServiceName);
        Assert.Equal(setup.Staff.FullName, bookedMessage.StaffName);
        Assert.Equal(BookingSetup.At(10, 0), bookedMessage.Start);
        Assert.Equal(TimeSpan.FromHours(3), bookedMessage.Start.Offset); // business time, not UTC
        Assert.Equal(BookingSetup.At(11, 0), movedMessage.Start);
        Assert.Equal(BookingSetup.At(10, 0), movedMessage.PreviousStart);
        Assert.Equal(BookingSetup.At(11, 0), cancelledMessage.Start);
    }

    [Fact]
    public async Task Messages_are_sent_after_the_commit_with_all_row_locks_released()
    {
        var setup = await BookingSetup.CreateAsync(factory);
        var phone = RecordingNotificationSender.NewPhoneNumber();
        var customer = await factory.CreateCustomerClientAsync(phone);
        var results = new Dictionary<AppointmentNotificationKind, TaskCompletionSource<bool>>
        {
            [AppointmentNotificationKind.Booked] = new(),
            [AppointmentNotificationKind.Rescheduled] = new(),
            [AppointmentNotificationKind.Cancelled] = new(),
        };
        // While the sender runs, another connection must see the committed row and get the customer and staff locks.
        Sent.OnSend(phone, async n => results[n.Kind].SetResult(await IsCommittedAndUnlockedAsync(n.AppointmentId)));

        var booked = await (await setup.BookAsync(customer, BookingSetup.At(10, 0))).ReadAsAsync<AppointmentResponse>();
        (await customer.RescheduleAsync(booked.Id, BookingSetup.At(11, 0))).EnsureSuccessStatusCode();
        (await customer.CancelAsync(booked.Id)).EnsureSuccessStatusCode();

        foreach (var (kind, result) in results)
        {
            Assert.True(await result.Task.WaitAsync(TimeSpan.FromSeconds(15)), $"{kind}: sent before commit or under lock");
        }
    }

    [Fact]
    public async Task A_failing_sender_does_not_affect_the_appointment()
    {
        var setup = await BookingSetup.CreateAsync(factory);
        var phone = RecordingNotificationSender.NewPhoneNumber();
        var customer = await factory.CreateCustomerClientAsync(phone);
        Sent.OnSend(phone, _ => throw new HttpRequestException("WhatsApp is not reachable."));

        var response = await setup.BookAsync(customer, BookingSetup.At(10, 0));
        var booked = await response.ReadAsAsync<AppointmentResponse>();
        await WaitForAsync(booked.Id, AppointmentNotificationKind.Booked); // the send was attempted and failed

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var stored = await (await customer.GetAsync($"/api/appointments/{booked.Id}")).ReadAsAsync<AppointmentResponse>();
        Assert.Equal(AppointmentStatus.Scheduled, stored.Status);
        Assert.Equal(HttpStatusCode.OK, (await customer.RescheduleAsync(booked.Id, BookingSetup.At(11, 0))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await customer.CancelAsync(booked.Id)).StatusCode);

        // The background dispatcher survived the errors: the next customer's message still goes out.
        var otherPhone = RecordingNotificationSender.NewPhoneNumber();
        var other = await factory.CreateCustomerClientAsync(otherPhone);
        var otherBooked = await (await setup.BookAsync(other, BookingSetup.At(14, 0))).ReadAsAsync<AppointmentResponse>();
        await WaitForAsync(otherBooked.Id, AppointmentNotificationKind.Booked);
    }

    [Fact]
    public async Task Customer_without_phone_number_books_reschedules_and_cancels_normally_and_gets_no_message()
    {
        var setup = await BookingSetup.CreateAsync(factory);
        var customer = await factory.CreateCustomerClientAsync(phoneNumber: null);

        var response = await setup.BookAsync(customer, BookingSetup.At(10, 0));
        var booked = await response.ReadAsAsync<AppointmentResponse>();
        var rescheduled = await customer.RescheduleAsync(booked.Id, BookingSetup.At(11, 0));
        var cancelled = await customer.CancelAsync(booked.Id);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, rescheduled.StatusCode);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);

        // One dispatcher sends in queue order: once a later message has arrived, an earlier one would have too.
        var marker = await factory.CreateCustomerClientAsync(RecordingNotificationSender.NewPhoneNumber());
        var markerBooked = await (await setup.BookAsync(marker, BookingSetup.At(14, 0))).ReadAsAsync<AppointmentResponse>();
        await WaitForAsync(markerBooked.Id, AppointmentNotificationKind.Booked);
        Assert.DoesNotContain(Sent.Received, n => n.AppointmentId == booked.Id);
    }

    [Fact]
    public async Task The_response_does_not_wait_for_a_slow_sender()
    {
        var setup = await BookingSetup.CreateAsync(factory);
        var phone = RecordingNotificationSender.NewPhoneNumber();
        var customer = await factory.CreateCustomerClientAsync(phone);
        var release = new TaskCompletionSource();
        Sent.OnSend(phone, _ => release.Task); // the "WhatsApp call" hangs until the test releases it

        try
        {
            var booking = setup.BookAsync(customer, BookingSetup.At(10, 0));
            var first = await Task.WhenAny(booking, Task.Delay(TimeSpan.FromSeconds(10)));

            Assert.Same(booking, first); // answered while the sender is still busy
            var booked = await (await booking).ReadAsAsync<AppointmentResponse>();
            await WaitForAsync(booked.Id, AppointmentNotificationKind.Booked);
            Assert.False(release.Task.IsCompleted);
        }
        finally
        {
            release.SetResult(); // free the dispatcher for the other tests
        }
    }

    private Task<AppointmentNotification> WaitForAsync(int appointmentId, AppointmentNotificationKind kind) =>
        Sent.WaitForAsync(n => n.AppointmentId == appointmentId && n.Kind == kind);

    /// <summary>
    /// From a separate connection: reads the appointment (blocks on uncommitted data) and takes the same
    /// UPDLOCK row locks as booking. False if any of it would have to wait (lock timeout 1222).
    /// </summary>
    private async Task<bool> IsCommittedAndUnlockedAsync(int appointmentId)
    {
        await using var connection = new SqlConnection(factory.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SET LOCK_TIMEOUT 2000;
            DECLARE @customerId int, @staffId int, @lockedUser int, @lockedStaff int;
            SELECT @customerId = CustomerId, @staffId = StaffId FROM Appointments WHERE Id = @appointmentId;
            SELECT @lockedUser = Id FROM Users WITH (UPDLOCK, ROWLOCK) WHERE Id = @customerId;
            SELECT @lockedStaff = Id FROM Staff WITH (UPDLOCK, ROWLOCK) WHERE Id = @staffId;
            SELECT CASE WHEN @lockedUser IS NOT NULL AND @lockedStaff IS NOT NULL THEN 1 ELSE 0 END;
            """;
        command.Parameters.AddWithValue("@appointmentId", appointmentId);
        try
        {
            return (int)(await command.ExecuteScalarAsync())! == 1;
        }
        catch (SqlException ex) when (ex.Number == 1222) // lock request time out
        {
            return false;
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }
}

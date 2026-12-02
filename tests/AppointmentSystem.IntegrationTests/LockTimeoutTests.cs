using System.Diagnostics;
using System.Net;
using AppointmentSystem.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using static AppointmentSystem.IntegrationTests.Infrastructure.BookingSetup;

namespace AppointmentSystem.IntegrationTests;

/// <summary>The API's database commands time out after 2 seconds (own factory and database).</summary>
public class ShortTimeoutApiFactory : ApiFactory
{
    protected override string ApiConnectionString =>
        new SqlConnectionStringBuilder(ConnectionString) { CommandTimeout = 2 }.ConnectionString;
}

public class LockTimeoutTests(ShortTimeoutApiFactory factory) : IClassFixture<ShortTimeoutApiFactory>
{
    /// <summary>
    /// Simulates a booking transaction that hangs while holding the staff lock. The next booking waits
    /// for the lock, its command times out, and the API answers 503 + Retry-After without saving anything.
    /// </summary>
    [Fact]
    public async Task Waiting_too_long_for_the_staff_lock_returns_503_and_saves_nothing()
    {
        var setup = await CreateAsync(factory);
        var customer = await factory.CreateCustomerClientAsync();

        HttpResponseMessage blocked;
        var stopwatch = Stopwatch.StartNew();
        await using (var connection = new SqlConnection(factory.ConnectionString))
        {
            await connection.OpenAsync();
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
            await using (var command = new SqlCommand(
                "SELECT Id FROM Staff WITH (UPDLOCK, ROWLOCK) WHERE Id = @id", connection, transaction))
            {
                command.Parameters.AddWithValue("@id", setup.Staff.Id);
                await command.ExecuteScalarAsync(); // we now hold the lock and do not commit
            }

            blocked = await setup.BookAsync(customer, At(10, 0));
            stopwatch.Stop();
            await transaction.RollbackAsync();
        }

        Assert.Equal(HttpStatusCode.ServiceUnavailable, blocked.StatusCode);
        Assert.True(blocked.Headers.Contains("Retry-After"));
        Assert.Equal("application/problem+json", blocked.Content.Headers.ContentType?.MediaType);
        Assert.InRange(stopwatch.Elapsed, TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(15));

        // Nothing was saved, so retrying after the lock is released works.
        var retry = await setup.BookAsync(customer, At(10, 0));
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
    }
}

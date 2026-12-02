using System.Net;
using AppointmentSystem.IntegrationTests.Infrastructure;

namespace AppointmentSystem.IntegrationTests;

[Collection(ApiCollection.Name)]
public class BusinessInfoTests(ApiFactory factory)
{
    private record BusinessInfo(string TimeZone, int SlotIntervalMinutes);

    [Fact]
    public async Task Business_info_is_public_and_returns_iana_time_zone()
    {
        var response = await factory.CreateClient().GetAsync("/api/business");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var info = await response.ReadAsAsync<BusinessInfo>();
        Assert.Equal("Europe/Istanbul", info.TimeZone);
        Assert.Equal(15, info.SlotIntervalMinutes);
    }
}

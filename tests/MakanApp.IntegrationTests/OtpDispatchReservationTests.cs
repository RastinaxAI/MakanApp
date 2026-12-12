using MakanApp.Application.Identity;
using MakanApp.Domain.Identity;
using MakanApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MakanApp.IntegrationTests;

[Collection(SqlServerCollection.Name)]
public sealed class OtpDispatchReservationTests(MakanAppWebApplicationFactory factory)
{
    [Fact]
    public async Task SingleDispatchSlotSurvivesCompetingContextsAndUnknownOutcomeUntilWindowEnds()
    {
        const string recipient = "+989120000978";
        var options = new OtpOptions { MaxRequestsPerWindow = 1, RateLimitWindow = TimeSpan.FromMinutes(2), ResendDelay = TimeSpan.Zero };
        var now = factory.Clock.GetUtcNow().UtcDateTime;
        async Task<string?> Reserve(DateTime timestamp)
        {
            using var scope = factory.Services.CreateScope();
            var security = scope.ServiceProvider.GetRequiredService<IIdentitySecurity>();
            var store = scope.ServiceProvider.GetRequiredService<IIdentityStore>();
            var reservation = OtpDispatchReservation.Create(security.OtpRecipientKey(recipient), timestamp, options.RateLimitWindow);
            try
            {
                await store.ReserveOtpDispatchAsync(reservation, recipient, options, default);
                return null;
            }
            catch (IdentityException ex)
            {
                return ex.Code;
            }
        }

        var attempts = await Task.WhenAll(Reserve(now), Reserve(now));
        Assert.Single(attempts, code => code is null);
        Assert.Single(attempts, code => code == IdentityErrorCodes.OtpRateLimited);
        Assert.Equal(IdentityErrorCodes.OtpRateLimited, await Reserve(now.AddMinutes(1)));
        Assert.Null(await Reserve(now.AddMinutes(2).AddSeconds(1)));

        using var inspection = factory.Services.CreateScope();
        var key = inspection.ServiceProvider.GetRequiredService<IIdentitySecurity>().OtpRecipientKey(recipient);
        var db = inspection.ServiceProvider.GetRequiredService<MakanDbContext>();
        Assert.Equal(1, await db.OtpDispatchReservations.CountAsync(x => x.RecipientKey == key));
        Assert.False(await db.OtpChallenges.AnyAsync(x => x.NormalizedPhoneNumber == recipient));
    }
}

using AppointmentSystem.Api.Domain;
using AppointmentSystem.Api.Features.Auth;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace AppointmentSystem.UnitTests;

public class TokenServiceTests
{
    private static readonly DateTimeOffset Now = new(2030, 1, 7, 9, 0, 0, TimeSpan.Zero);

    private static TokenService CreateService(int minutes = 60) => new(
        Options.Create(new JwtOptions
        {
            Issuer = "issuer",
            Audience = "audience",
            SigningKey = new string('k', 32),
            AccessTokenMinutes = minutes,
        }),
        new FixedTimeProvider(Now));

    private static User Customer() => new()
    {
        Id = 42,
        FullName = "Ada Lovelace",
        Email = "ada@example.com",
        PasswordHash = "hash",
        Role = Role.Customer,
    };

    [Fact]
    public void Token_contains_user_id_email_name_and_role()
    {
        var (token, _) = CreateService().CreateAccessToken(Customer());

        var jwt = new JsonWebToken(token);
        Assert.Equal("42", jwt.Subject);
        Assert.Equal("ada@example.com", jwt.GetClaim("email").Value);
        Assert.Equal("Ada Lovelace", jwt.GetClaim("name").Value);
        Assert.Equal("Customer", jwt.GetClaim("role").Value);
        Assert.Equal("issuer", jwt.Issuer);
        Assert.Equal("audience", jwt.Audiences.Single());
    }

    [Fact]
    public void Token_expires_after_configured_minutes()
    {
        var (token, expiresAt) = CreateService(minutes: 30).CreateAccessToken(Customer());

        Assert.Equal(Now.AddMinutes(30), expiresAt);
        Assert.Equal(Now.AddMinutes(30).UtcDateTime, new JsonWebToken(token).ValidTo);
    }

    [Fact]
    public void Token_does_not_contain_the_password_hash()
    {
        var (token, _) = CreateService().CreateAccessToken(Customer());

        Assert.DoesNotContain(new JsonWebToken(token).Claims, c => c.Value == "hash");
    }

    [Theory]
    [InlineData("  Ada@Example.COM ", "ada@example.com")]
    [InlineData("bob@example.com", "bob@example.com")]
    public void Email_is_normalized_to_trimmed_lower_case(string input, string expected)
    {
        Assert.Equal(expected, PasswordRules.NormalizeEmail(input));
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

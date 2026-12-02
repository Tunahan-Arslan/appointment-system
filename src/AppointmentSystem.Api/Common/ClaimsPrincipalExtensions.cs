using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace AppointmentSystem.Api.Common;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// The id of the logged-in user, taken from the token's "sub" claim.
    /// Ownership checks always use this value, never an id sent by the client.
    /// </summary>
    public static int GetUserId(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return int.TryParse(value, out var id)
            ? id
            : throw new InvalidOperationException("Authenticated user has no valid 'sub' claim.");
    }
}

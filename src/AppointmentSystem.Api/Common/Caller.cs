using System.Security.Claims;
using AppointmentSystem.Api.Domain;
using AppointmentSystem.Api.Features.Auth;

namespace AppointmentSystem.Api.Common;

/// <summary>Who is making the request, taken from the validated token (never from the request body).</summary>
public record Caller(int UserId, Role Role)
{
    public bool IsAdmin => Role == Role.Admin;
}

public static class CallerExtensions
{
    public static Caller ToCaller(this ClaimsPrincipal user) =>
        new(user.GetUserId(), Enum.Parse<Role>(user.FindFirstValue(TokenService.RoleClaim)!));
}

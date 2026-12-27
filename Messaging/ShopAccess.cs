using System.Security.Claims;
using ServiceMitra.Security;

namespace ServiceMitra.Messaging;

public static class ShopAccess
{
    public static long? UserId(this ClaimsPrincipal user) =>
        long.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;

    /// <summary>Admins manage only shops assigned to them; SuperAdmin manages all.</summary>
    public static long? AdminScope(this ClaimsPrincipal user) =>
        user.IsInRole(AppRoles.SuperAdmin) ? null : user.UserId() ?? 0;
}

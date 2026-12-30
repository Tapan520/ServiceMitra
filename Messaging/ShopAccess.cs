using System.Security.Claims;
using ServiceMitra.Models.Admin;
using ServiceMitra.Security;

namespace ServiceMitra.Messaging;

public static class ShopAccess
{
    public static long? UserId(this ClaimsPrincipal user) =>
        long.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;

    /// <summary>Admins manage only shops assigned to them; SuperAdmin manages all.</summary>
    public static long? AdminScope(this ClaimsPrincipal user) =>
        user.IsInRole(AppRoles.SuperAdmin) ? null : user.UserId() ?? 0;

    /// <summary>
    /// SuperAdmin may edit any shop owner. An Admin may edit an owner only if every shop of that
    /// owner is assigned to them, or the owner has no shop yet.
    /// </summary>
    public static bool CanEditShopOwner(this ClaimsPrincipal user, long ownerUserId, IEnumerable<ShopItem> shops)
    {
        if (user.IsInRole(AppRoles.SuperAdmin))
        {
            return true;
        }

        return user.IsInRole(AppRoles.Admin)
            && shops.Where(x => x.ShopOwnerUserId == ownerUserId).All(x => x.AdminUserId == user.UserId());
    }
}

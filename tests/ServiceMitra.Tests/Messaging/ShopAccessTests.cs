using System.Security.Claims;
using ServiceMitra.Messaging;
using ServiceMitra.Models.Admin;
using ServiceMitra.Security;

namespace ServiceMitra.Tests.Messaging;

public sealed class ShopAccessTests
{
    [Fact]
    public void CanEditShopOwner_ReturnsTrue_ForSuperAdmin()
    {
        var user = BuildUser(99, AppRoles.SuperAdmin);
        var shops = new List<ShopItem>
        {
            new() { Id = 1, AdminUserId = 12, ShopOwnerUserId = 1001 },
            new() { Id = 2, AdminUserId = 25, ShopOwnerUserId = 1001 }
        };

        var canEdit = user.CanEditShopOwner(1001, shops);

        Assert.True(canEdit);
    }

    [Fact]
    public void CanEditShopOwner_ReturnsTrue_ForAdmin_WhenAllOwnerShopsBelongToAdmin()
    {
        var user = BuildUser(12, AppRoles.Admin);
        var shops = new List<ShopItem>
        {
            new() { Id = 1, AdminUserId = 12, ShopOwnerUserId = 1001 },
            new() { Id = 2, AdminUserId = 12, ShopOwnerUserId = 1001 }
        };

        var canEdit = user.CanEditShopOwner(1001, shops);

        Assert.True(canEdit);
    }

    [Fact]
    public void CanEditShopOwner_ReturnsFalse_ForAdmin_WhenAnyOwnerShopBelongsToAnotherAdmin()
    {
        var user = BuildUser(12, AppRoles.Admin);
        var shops = new List<ShopItem>
        {
            new() { Id = 1, AdminUserId = 12, ShopOwnerUserId = 1001 },
            new() { Id = 2, AdminUserId = 77, ShopOwnerUserId = 1001 }
        };

        var canEdit = user.CanEditShopOwner(1001, shops);

        Assert.False(canEdit);
    }

    private static ClaimsPrincipal BuildUser(long userId, params string[] roles)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString())
        };

        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }
}

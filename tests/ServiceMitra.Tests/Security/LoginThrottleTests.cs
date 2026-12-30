using System.Net;
using Microsoft.AspNetCore.Http;
using ServiceMitra.Security;

namespace ServiceMitra.Tests.Security;

public sealed class LoginThrottleTests
{
    [Fact]
    public void IsLocked_ReturnsTrue_WhenAddressLimitReached()
    {
        var locked = LoginThrottle.IsLocked((FromAddress: 5, Total: 5));

        Assert.True(locked);
    }

    [Fact]
    public void IsLocked_ReturnsTrue_WhenAccountLimitReached()
    {
        var locked = LoginThrottle.IsLocked((FromAddress: 1, Total: 20));

        Assert.True(locked);
    }

    [Fact]
    public void GateFor_SameEmail_ReturnsSameSemaphoreInstance()
    {
        var gate1 = LoginThrottle.GateFor("admin@example.com");
        var gate2 = LoginThrottle.GateFor("ADMIN@example.com");

        Assert.Same(gate1, gate2);
    }

    [Fact]
    public void ClientAddress_UsesXRealIp_OnlyForTrustedRailwayProxyAddress()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("100.64.10.5");
        context.Request.Headers["X-Real-IP"] = "203.0.113.8";

        var address = context.ClientAddress();

        Assert.Equal("203.0.113.8", address);
    }

    [Fact]
    public void ClientAddress_IgnoresXRealIp_ForNonTrustedProxyAddress()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("192.168.1.25");
        context.Request.Headers["X-Real-IP"] = "203.0.113.8";

        var address = context.ClientAddress();

        Assert.Equal("192.168.1.25", address);
    }
}

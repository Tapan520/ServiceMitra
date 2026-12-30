using System.Net;
using System.Net.Sockets;

namespace ServiceMitra.Security;

/// <summary>Limits password guessing. Failures are counted from the access log over a short window.</summary>
public static class LoginThrottle
{
    public const int WindowMinutes = 15;
    private const int MaxPerAddress = 5;
    private const int MaxPerAccount = 20;

    // Attempts for one account run one at a time, so a burst of guesses cannot slip past the count.
    private static readonly SemaphoreSlim[] Gates = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    public static SemaphoreSlim GateFor(string email) =>
        Gates[(uint)StringComparer.OrdinalIgnoreCase.GetHashCode(email.Trim()) % (uint)Gates.Length];

    public static bool IsLocked((int FromAddress, int Total) failures) =>
        failures.FromAddress >= MaxPerAddress || failures.Total >= MaxPerAccount;

    /// <summary>
    /// The visitor's address. X-Real-IP is trusted only when the request comes from a proxy on
    /// the 100.64.0.0/10 network that Railway uses, so a direct caller cannot fake it.
    /// </summary>
    public static string ClientAddress(this HttpContext context)
    {
        var remote = context.Connection.RemoteIpAddress;
        if (remote is null)
        {
            return string.Empty;
        }

        var v4 = remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote;
        if (v4.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = v4.GetAddressBytes();
            if (bytes[0] == 100 && bytes[1] is >= 64 and <= 127
                && IPAddress.TryParse(context.Request.Headers["X-Real-IP"].ToString(), out var real))
            {
                return real.ToString();
            }
        }

        return remote.ToString();
    }
}

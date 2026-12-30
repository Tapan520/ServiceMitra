using System.Security.Cryptography;
using System.Text;

namespace ServiceMitra.Security;

/// <summary>
/// Kept in the login cookie so a password change signs out every other session of that account.
/// </summary>
public static class PasswordStamp
{
    public const string ClaimType = "servicemitra:pwd";

    public static string From(string passwordHash) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)));
}

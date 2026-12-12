namespace Punchcard.Api.Security;

/// <summary>Password hashes: bcrypt. The work factor is kept in the hash, so raising it later does not break old ones.</summary>
public static class Passwords
{
    public const int WorkFactor = 11;

    public static string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);

    public static bool Verify(string password, string hash) => BCrypt.Net.BCrypt.Verify(password, hash);
}

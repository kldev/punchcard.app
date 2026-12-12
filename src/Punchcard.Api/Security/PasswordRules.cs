using Punchcard.Api.Errors;

namespace Punchcard.Api.Security;

/// <summary>
/// The rules of a new password (docs/domain-library.md, 51051 and 51052). Checked in .NET: the database never sees the
/// password, only its hash.
/// </summary>
public static class PasswordRules
{
    public const int MinLength = 12;
    public const int MaxLength = 128;

    /// <summary>Every broken rule as a problem on #/password; empty when the password is fine.</summary>
    public static IReadOnlyList<Problem> Check(string username, string password)
    {
        var problems = new List<Problem>();
        if (password.Length is < MinLength or > MaxLength)
            problems.Add(new Problem(51051, "#/password", $"A password has {MinLength} to {MaxLength} characters."));
        // Usernames are unique without regard to letter case (51904), so the comparison ignores it too.
        if (string.Equals(password, username, StringComparison.OrdinalIgnoreCase))
            problems.Add(new Problem(51052, "#/password", "A password is not the username."));
        return problems;
    }

    /// <summary>Refuses the request (400 with the problems) when a rule is broken.</summary>
    public static void Ensure(string username, string password)
    {
        if (Check(username, password) is { Count: > 0 } problems)
            throw new RefusedException(problems);
    }
}

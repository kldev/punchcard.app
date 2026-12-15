using System.ComponentModel.DataAnnotations;
using Punchcard.Api.Errors;

namespace Punchcard.Api.Security;

/// <summary>
/// The password policy (Passwords__MinLength, Passwords__RequireLetterAndDigit). The defaults are those of
/// docs/domain.md: at least 6 characters with a letter and a digit.
/// </summary>
public sealed class PasswordOptions
{
    [Range(1, PasswordRules.MaxLength)]
    public int MinLength { get; init; } = 6;

    public bool RequireLetterAndDigit { get; init; } = true;
}

/// <summary>
/// The rules of a new password (docs/domain-library.md, 51051, 51052 and 51057). Checked in .NET: the database never sees
/// the password, only its hash.
/// </summary>
public static class PasswordRules
{
    /// <summary>The longest password, whatever the policy: a longer one is not hashed (bcrypt reads 72 bytes anyway).</summary>
    public const int MaxLength = 128;

    /// <summary>Every broken rule as a problem on #/password; empty when the password is fine.</summary>
    public static IReadOnlyList<Problem> Check(string username, string password, PasswordOptions policy)
    {
        var problems = new List<Problem>();
        if (password.Length < policy.MinLength || password.Length > MaxLength)
            problems.Add(
                new Problem(51051, "#/password", $"A password has {policy.MinLength} to {MaxLength} characters.")
            );
        if (policy.RequireLetterAndDigit && !(password.Any(char.IsLetter) && password.Any(char.IsDigit)))
            problems.Add(new Problem(51057, "#/password", "A password has at least one letter and one digit."));
        // Usernames are unique without regard to letter case (51904), so the comparison ignores it too.
        if (string.Equals(password, username, StringComparison.OrdinalIgnoreCase))
            problems.Add(new Problem(51052, "#/password", "A password is not the username."));
        return problems;
    }
}

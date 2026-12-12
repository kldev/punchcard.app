using System.ComponentModel.DataAnnotations;

namespace Punchcard.Api.Security;

/// <summary>
/// Locking sign-in after wrong passwords (SignIn__MaxFailedAttempts, SignIn__LockDuration as hh:mm:ss). The defaults are
/// those of docs/domain.md: after 5 wrong passwords in a row, signing in waits 15 minutes.
/// </summary>
public sealed class SignInLockOptions
{
    [Range(1, 100)]
    public int MaxFailedAttempts { get; init; } = 5;

    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan LockDuration { get; init; } = TimeSpan.FromMinutes(15);
}

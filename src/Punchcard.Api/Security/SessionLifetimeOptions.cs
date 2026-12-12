using System.ComponentModel.DataAnnotations;

namespace Punchcard.Api.Security;

/// <summary>How long a session lives (Session__MaxAge, Session__IdleTimeout, as hh:mm:ss).</summary>
public sealed class SessionLifetimeOptions
{
    /// <summary>From sign-in; after it the person signs in again whatever they do.</summary>
    [Range(typeof(TimeSpan), "00:05:00", "7.00:00:00")]
    public TimeSpan MaxAge { get; init; } = TimeSpan.FromHours(8);

    /// <summary>Without a request for this long the session ends.</summary>
    [Range(typeof(TimeSpan), "00:02:00", "1.00:00:00")]
    public TimeSpan IdleTimeout { get; init; } = TimeSpan.FromMinutes(30);
}

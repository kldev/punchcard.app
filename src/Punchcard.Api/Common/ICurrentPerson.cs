namespace Punchcard.Api.Common;

/// <summary>Who acts in this request: the account of its session and its roles, or nobody without one.</summary>
public interface ICurrentPerson
{
    long? UserId { get; }

    /// <summary>Role codes (<see cref="AccountRole"/>), read with the session on every request; empty without one.</summary>
    IReadOnlyList<string> Roles { get; }

    bool HasRole(string role);

    /// <summary>The session of this request; null without one, and for the system account.</summary>
    long? SessionId { get; }

    /// <summary>
    /// An owner gave a temporary password: until it is changed, only the endpoints marked
    /// <c>AllowedBeforePasswordChange</c> answer; the others refuse with 51306.
    /// </summary>
    bool MustChangePassword { get; }

    /// <summary>
    /// The owner who acts as <see cref="UserId"/> in this session (app.session_act_as); null when the account acts for
    /// itself. <see cref="UserId"/> and <see cref="Roles"/> are then the other account's, so the owner has exactly its
    /// rights; the audit records the owner as acted_by.
    /// </summary>
    long? ActedBy { get; }
}

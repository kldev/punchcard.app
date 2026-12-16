using Punchcard.Api.Common;

namespace Punchcard.Api.Security;

/// <summary>
/// The signed-in account of this request. Scoped: one per request, filled once by <see cref="SessionMiddleware"/> (or
/// by the seed, as the system account) and read by everybody else as <see cref="ICurrentPerson"/>.
/// </summary>
internal sealed class CurrentPerson : ICurrentPerson
{
    public long? UserId { get; private set; }

    public IReadOnlyList<string> Roles { get; private set; } = [];

    public bool HasRole(string role) => Roles.Contains(role);

    public long? SessionId { get; private set; }

    public bool MustChangePassword { get; private set; }

    public long? ActedBy { get; private set; }

    internal void SignedIn(
        long userId,
        IReadOnlyList<string> roles,
        long? sessionId = null,
        bool mustChangePassword = false,
        long? actedBy = null
    )
    {
        if (UserId is not null)
            throw new InvalidOperationException("The person of a request is set once.");

        UserId = userId;
        Roles = roles;
        SessionId = sessionId;
        MustChangePassword = mustChangePassword;
        ActedBy = actedBy;
    }
}

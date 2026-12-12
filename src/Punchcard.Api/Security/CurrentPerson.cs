using Punchcard.Api.Common;

namespace Punchcard.Api.Security;

/// <summary>
/// The signed-in account of this request. Scoped: one per request, filled once by <see cref="SessionMiddleware"/> (or
/// by the seed, as the system account) and read by everybody else as <see cref="ICurrentPerson"/>.
/// </summary>
internal sealed class CurrentPerson : ICurrentPerson
{
    public long? UserId { get; private set; }

    internal void SignedIn(long userId)
    {
        if (UserId is not null)
            throw new InvalidOperationException("The person of a request is set once.");

        UserId = userId;
    }
}

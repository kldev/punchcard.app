using Punchcard.Api.Common;

namespace Punchcard.Api.Security;

internal sealed class CurrentPerson : ICurrentPerson
{
    public long? UserId { get; private set; }

    public bool SeesEveryone { get; private set; }

    internal void SignedIn(long userId, IReadOnlyCollection<string> roles)
    {
        if (UserId is not null)
            throw new InvalidOperationException("The person of a request is set once.");

        UserId = userId;
        SeesEveryone = roles.Contains(Roles.Manager) || roles.Contains(Roles.Owner);
    }
}

/// <summary>Role codes as stored in the database.</summary>
internal static class Roles
{
    public const string Employee = "employee";
    public const string Manager = "manager";
    public const string Owner = "owner";
}

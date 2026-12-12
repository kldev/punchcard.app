namespace Punchcard.Api.Common;

/// <summary>Who acts in this request: the account of its session and its roles, or nobody without one.</summary>
public interface ICurrentPerson
{
    long? UserId { get; }

    /// <summary>Role codes (<see cref="AccountRole"/>), read with the session on every request; empty without one.</summary>
    IReadOnlyList<string> Roles { get; }

    bool HasRole(string role);
}

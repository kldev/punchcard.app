namespace Punchcard.Api.Common;

/// <summary>Who acts in this request: the account of its session, or null without one.</summary>
public interface ICurrentPerson
{
    long? UserId { get; }
}

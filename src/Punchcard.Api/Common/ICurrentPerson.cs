namespace Punchcard.Api.Common;

public interface ICurrentPerson
{
    long? UserId { get; }

    /// <summary>True for a manager or an owner: they see the hours and months of everybody.</summary>
    bool SeesEveryone { get; }
}

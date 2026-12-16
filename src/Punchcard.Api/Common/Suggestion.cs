namespace Punchcard.Api.Common;

/// <summary>
/// One suggestion of a search field (a picker that suggests as one types): what is chosen (Id), what is shown (Label)
/// and a second line that tells similar ones apart (SubTitle). One model for every such field.
/// </summary>
public sealed record Suggestion(string Id, string Label, string? SubTitle);

public static class Suggestions
{
    /// <summary>At most this many: without a search the first ones by label; the rest are found by typing.</summary>
    public const int Top = 25;
}

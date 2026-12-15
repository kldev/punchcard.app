using Punchcard.Api.Security;

namespace Punchcard.Tests.Security;

public sealed class PasswordRulesTest
{
    private static readonly PasswordOptions Default = new();

    [Theory]
    [InlineData("anna.nowak", "abc123", new int[0])]
    [InlineData("anna.nowak", "Łódź12", new int[0])]
    [InlineData("anna.nowak", "abc12", new[] { 51051 })]
    [InlineData("anna.nowak", "abcdefgh", new[] { 51057 })]
    [InlineData("anna.nowak", "12345678", new[] { 51057 })]
    [InlineData("anna.nowak", "a1", new[] { 51051 })]
    [InlineData("anna1", "anna1", new[] { 51051, 51052 })]
    [InlineData("long.username.1", "long.username.1", new[] { 51052 })]
    [InlineData("long.username.1", "Long.Username.1", new[] { 51052 })]
    [InlineData("anna", "anna", new[] { 51051, 51057, 51052 })]
    public void BrokenRulesOfTheDefaultPolicyComeWithTheirNumbers(string username, string password, int[] numbers)
    {
        Assert.Equal(numbers, PasswordRules.Check(username, password, Default).Select(p => p.Number));
    }

    [Fact]
    public void LongestPasswordIsAllowedAndOneMoreCharacterIsNot()
    {
        var longest = new string('p', PasswordRules.MaxLength - 1) + "1";

        Assert.Empty(PasswordRules.Check("anna.nowak", longest, Default));
        Assert.Equal([51051], PasswordRules.Check("anna.nowak", longest + "1", Default).Select(p => p.Number));
    }

    [Fact]
    public void PolicyComesFromTheOptions()
    {
        var strict = new PasswordOptions { MinLength = 12, RequireLetterAndDigit = false };

        Assert.Equal([51051], PasswordRules.Check("anna.nowak", "abc123", strict).Select(p => p.Number));
        Assert.Empty(PasswordRules.Check("anna.nowak", "only-letters-here", strict));
    }
}

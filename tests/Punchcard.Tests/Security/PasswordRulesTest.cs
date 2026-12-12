using Punchcard.Api.Security;

namespace Punchcard.Tests.Security;

public sealed class PasswordRulesTest
{
    [Theory]
    [InlineData("anna.nowak", "a-good-password", new int[0])]
    [InlineData("anna.nowak", "12345678901", new[] { 51051 })]
    [InlineData("anna.nowak", "123456789012", new int[0])]
    [InlineData("long.username.1", "long.username.1", new[] { 51052 })]
    [InlineData("long.username.1", "Long.Username.1", new[] { 51052 })]
    [InlineData("anna", "anna", new[] { 51051, 51052 })]
    public void BrokenRulesComeWithTheirNumbers(string username, string password, int[] numbers)
    {
        Assert.Equal(numbers, PasswordRules.Check(username, password).Select(p => p.Number));
    }

    [Fact]
    public void LongestPasswordIsAllowedAndOneMoreCharacterIsNot()
    {
        Assert.Empty(PasswordRules.Check("anna.nowak", new string('p', PasswordRules.MaxLength)));
        Assert.Equal(
            [51051],
            PasswordRules.Check("anna.nowak", new string('p', PasswordRules.MaxLength + 1)).Select(p => p.Number)
        );
    }
}

using Punchcard.Api.Features.Auth;

namespace Punchcard.Tests.Security;

public sealed class SignInCommandTest
{
    [Fact]
    public void ToStringShowsTheUsernameAndNeverThePassword()
    {
        var text = new SignIn.Command("anna.nowak", "a-secret-password").ToString();

        Assert.Contains("anna.nowak", text);
        Assert.DoesNotContain("a-secret-password", text);
    }
}

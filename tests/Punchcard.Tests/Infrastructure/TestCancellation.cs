namespace Punchcard.Tests.Infrastructure;

/// <summary>Imported with using static in every test file (Punchcard.Tests.csproj): <c>Ct</c> is the test's token.</summary>
public static class TestCancellation
{
    public static CancellationToken Ct => TestContext.Current.CancellationToken;
}

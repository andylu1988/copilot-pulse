using System;
using System.Web;
using Xunit;

namespace CopilotPulse.Tests;

public sealed class SsoPolicyTests
{
    private const string Root = "https://login.microsoftonline.com/organizations/oauth2/v2.0/authorize?client_id=2efaf292-00a0-426c-ba7d-f5d2b214b8fc&redirect_uri=https%3A%2F%2Fcopilot.github.microsoft.com%2Fauth%2Fentra-id%2Fcallback&state=state%2Bvalue&nonce=nonce-123";

    [Fact]
    public void HintForCopilotAuthorizationEnforcesStrictOriginAndParameters()
    {
        string? hint = WindowsSso.HintForCopilotAuthorization(Root, "example@example.test");
        Assert.NotNull(hint);
        Assert.Equal("example@example.test", HttpUtility.ParseQueryString(new Uri(hint).Query)["login_hint"]);
        Assert.Contains("state=state%2Bvalue&nonce=nonce-123", hint);

        Assert.Null(WindowsSso.HintForCopilotAuthorization(Root + "&login_hint=chosen", "a@b.test"));
        Assert.Null(WindowsSso.HintForCopilotAuthorization(Root + "&prompt=select_account", "a@b.test"));
        Assert.Null(WindowsSso.HintForCopilotAuthorization(Root.Replace("2efaf292-00a0-426c-ba7d-f5d2b214b8fc", "other-app"), "a@b.test"));
        Assert.Null(WindowsSso.HintForCopilotAuthorization(Root.Replace("copilot.github.microsoft.com", "example.org"), "a@b.test"));
        Assert.Null(WindowsSso.HintForCopilotAuthorization(Root.Replace("login.microsoftonline.com", "example.org"), "a@b.test"));
        Assert.Null(WindowsSso.HintForCopilotAuthorization(Root.Replace("https:", "http:"), "a@b.test"));
        Assert.Null(WindowsSso.HintForCopilotAuthorization(Root, null));
    }
}

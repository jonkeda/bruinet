using Bruinet.Html.Testing;

namespace Bruinet.Html.UITests.Tests.Scenarios;

public sealed class WebAppHostCommandTests
{
    [Fact]
    public async Task AnAppStartedByItsCommand_AnswersOnTheFreePort()
    {
        using var host = WebAppHost.Start(new WebCommandOptions
        {
            FileName = "dotnet",
            Arguments = [WebAppHost.FindBuiltApp("tests/Bruinet.ControlContracts.Html.Site"), "--urls", "{url}"],
            Name = "Contracts site by command",
        });

        using var client = new HttpClient();
        using var response = await client.GetAsync(new Uri(host.BaseUrl + "/"));

        Assert.True(response.IsSuccessStatusCode, $"{host.Name} answered {(int)response.StatusCode} at {host.BaseUrl}.");
    }

    [Fact]
    public async Task AnAppThatAnswersOnlyToLocalhost_IsAskedThere()
    {
        // IIS Express answers 400 "Invalid Hostname" to any other name than the one it is bound to.
        using var host = WebAppHost.Start(new WebCommandOptions
        {
            FileName = "dotnet",
            Arguments = [WebAppHost.FindBuiltApp("tests/Bruinet.ControlContracts.Html.Site"), "--urls", "{url}"],
            Host = "localhost",
            Name = "Contracts site on localhost",
        });

        Assert.StartsWith("http://localhost:", host.BaseUrl, StringComparison.Ordinal);
        using var client = new HttpClient();
        using var response = await client.GetAsync(new Uri(host.BaseUrl + "/"));
        Assert.True(response.IsSuccessStatusCode, $"{host.Name} answered {(int)response.StatusCode} at {host.BaseUrl}.");
    }

    [Fact]
    public void AProgramThatIsNotThere_IsNamedInTheFailure()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => WebAppHost.Start(new WebCommandOptions
        {
            FileName = "bruinet-no-such-program",
            Arguments = ["{port}"],
        }));

        Assert.Contains("bruinet-no-such-program", failure.Message, StringComparison.Ordinal);
    }
}

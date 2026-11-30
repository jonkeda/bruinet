namespace Bruinet.FlaUI.Tests;

/// <summary>
/// An app started with a clean environment gets none of what the test host adds, and keeps what the
/// user or the machine has set under the same names.
/// </summary>
public class LaunchEnvironmentTests
{
    private static string? Nothing(string name) => null;

    [Fact]
    public void WhatTheTestHostAdds_IsTakenOut_AndTheRestStays()
    {
        var environment = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["MSBuildSDKsPath"] = @"C:\Program Files\dotnet\sdk\10.0.404\Sdks",
            ["MSBUILDENSURESTDOUTFORTASKPROCESSES"] = "1",
            ["DOTNET_HOST_PATH"] = @"C:\Program Files\dotnet\dotnet.exe",
            ["VSTEST_DOTNET_ROOT_PATH"] = @"C:\Program Files\dotnet",
            ["COREHOST_TRACE"] = "0",
            ["NUGET_XMLDOC_MODE"] = "skip",
            ["BRUINET_RECORD"] = "script.video.md",
            ["PATH"] = @"C:\Windows",
            ["USERPROFILE"] = @"C:\Users\someone",
            ["DOTNETISNOTAPREFIX"] = "kept",
        };

        var removed = LaunchEnvironment.RemoveTestHost(environment, Nothing);

        Assert.Equal(["DOTNETISNOTAPREFIX", "PATH", "USERPROFILE"], environment.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(7, removed.Count);
        Assert.Contains("MSBuildSDKsPath", removed);
    }

    [Fact]
    public void AVariableTheUserHasSet_GoesBackToTheirValue()
    {
        var environment = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["DOTNET_ROOT"] = @"C:\what\the\test\host\set",
            ["DOTNET_HOST_PATH"] = @"C:\Program Files\dotnet\dotnet.exe",
        };

        LaunchEnvironment.RemoveTestHost(environment, name => name == "DOTNET_ROOT" ? @"D:\dotnet" : null);

        Assert.Equal(@"D:\dotnet", environment["DOTNET_ROOT"]);
        Assert.False(environment.ContainsKey("DOTNET_HOST_PATH"));
    }

    [Theory]
    [InlineData("MSBuildExtensionsPath", true)]
    [InlineData("msbuildloadmicrosofttargetsreadonly", true)]
    [InlineData("DOTNET_ROOT", true)]
    [InlineData("VSTEST_ARTIFACTS_DIRECTORY", true)]
    [InlineData("BRUINET_AUT_WINDOW", true)]
    [InlineData("PATH", false)]
    [InlineData("TEMP", false)]
    [InlineData("VSTESTHOST", false)]
    public void ANameIsTheTestHosts_ByItsStart_WithoutCase(string name, bool expected)
        => Assert.Equal(expected, LaunchEnvironment.IsTestHost(name));

    [Fact]
    public void AnEnvironmentWithNothingOfTheTestHost_IsLeftAsItIs()
    {
        var environment = new Dictionary<string, string?> { ["PATH"] = @"C:\Windows", ["TEMP"] = @"C:\Temp" };

        Assert.Empty(LaunchEnvironment.RemoveTestHost(environment, Nothing));
        Assert.Equal(2, environment.Count);
    }
}

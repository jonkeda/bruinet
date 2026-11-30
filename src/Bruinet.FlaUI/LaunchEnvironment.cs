namespace Bruinet.FlaUI;

/// <summary>
/// The environment an app is started with when it should not inherit the test host's: what
/// <c>dotnet test</c>, VSTest, MSBuild and Bruinet's own tools add for their children is taken out.
/// </summary>
/// <remarks>
/// <para>
/// A test host runs with variables meant for the processes it starts itself: <c>MSBuildSDKsPath</c>,
/// <c>MSBUILDENSURESTDOUTFORTASKPROCESSES</c>, <c>DOTNET_HOST_PATH</c>, <c>VSTEST_*</c>. An app the suite
/// built does not mind them. An app the suite did not build may: a Visual Studio started with them opened
/// an empty console window for each MSBuild worker node, on every build.
/// </para>
/// <para>
/// A variable that is taken out goes back to what the user or the machine has set for it (a
/// <c>DOTNET_ROOT</c> of their own), so the app starts as it would from the Start menu.
/// </para>
/// </remarks>
public static class LaunchEnvironment
{
    /// <summary>The starts of the names a test host adds, compared without case.</summary>
    public static IReadOnlyList<string> TestHostPrefixes { get; } = ["MSBUILD", "DOTNET_", "VSTEST_", "COREHOST_", "NUGET_", "BRUINET_"];

    /// <summary>
    /// Takes the test host's variables out of <paramref name="environment"/>, each going back to its
    /// persisted value when it has one.
    /// </summary>
    /// <param name="environment">The environment a process is about to be started with.</param>
    /// <param name="persisted">
    /// Reads what the user or the machine has set for a name, or null; the registry's values (the user's, then the
    /// machine's) when left out.
    /// </param>
    /// <returns>The names that were taken out or set back, in the order they were found.</returns>
    public static IReadOnlyList<string> RemoveTestHost(IDictionary<string, string?> environment, Func<string, string?>? persisted = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        persisted ??= Persisted;

        var names = environment.Keys.Where(IsTestHost).ToList();
        foreach (var name in names)
        {
            if (persisted(name) is { Length: > 0 } own)
            {
                environment[name] = own;
            }
            else
            {
                environment.Remove(name);
            }
        }

        return names;
    }

    /// <summary>Whether a test host adds a variable of this name.</summary>
    /// <param name="name">The variable's name.</param>
    public static bool IsTestHost(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return TestHostPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    private static string? Persisted(string name)
        => Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User)
           ?? Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.Machine);
}

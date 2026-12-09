using Bruinet.Core.Artifacts;

namespace Bruinet.Narrator;

/// <summary>Where recordings go, and the narration a scenario has.</summary>
public static class BddRecordings
{
    /// <summary>The folder a suite's videos are written in by people and agents: a script under it makes its video in <see cref="OutputFolderName"/> beside it.</summary>
    public const string ScriptsFolderName = "VideoScripts";

    /// <summary>The folder beside <see cref="ScriptsFolderName"/> that gets what its scripts make.</summary>
    public const string OutputFolderName = "VideoOutput";

    /// <summary>
    /// Where a script or reel under a <c>VideoScripts</c> folder writes what it makes: <c>VideoOutput</c> beside that
    /// folder, with the same path under it as the file's folder has under <c>VideoScripts</c>. Null for a file elsewhere.
    /// </summary>
    /// <param name="scriptPath">The video script or reel.</param>
    public static string? OutputFolder(string scriptPath)
    {
        ArgumentNullException.ThrowIfNull(scriptPath);
        var folder = Path.GetDirectoryName(Path.GetFullPath(scriptPath));
        for (var above = folder; above is not null; above = Path.GetDirectoryName(above))
        {
            // The nearest VideoScripts above the script: a group of videos keeps its path under it.
            if (string.Equals(Path.GetFileName(above), ScriptsFolderName, StringComparison.OrdinalIgnoreCase) && Path.GetDirectoryName(above) is { } beside)
            {
                return Path.GetFullPath(Path.Combine(beside, OutputFolderName, Path.GetRelativePath(above, folder!)));
            }
        }

        return null;
    }

    /// <summary>
    /// The one rule of where a script's video, captions, timeline, pictures, drafts, review page and kept scenes go:
    /// the folder that was named (<c>--out</c>, <c>--recordings</c>, <c>BRUINET_RECORD_DIR</c>, a setting), else
    /// <see cref="OutputFolder"/> for a script under <c>VideoScripts</c>, else where the caller wrote before.
    /// </summary>
    /// <param name="scriptPath">The video script or reel.</param>
    /// <param name="named">The folder a person or a host named; null or empty for none.</param>
    /// <param name="elsewhere">The folder of a script that is not under <c>VideoScripts</c>.</param>
    public static string FolderFor(string scriptPath, string? named, Func<string> elsewhere)
    {
        ArgumentNullException.ThrowIfNull(elsewhere);
        return named is { Length: > 0 } ? named : OutputFolder(scriptPath) ?? elsewhere();
    }

    /// <summary>The folder <c>bruinet video</c> reads and writes for a script when none is named: <see cref="FolderFor(string, string?, Func{string})"/>, and for a script elsewhere <c>TestResults/recordings</c> in the suite's folder.</summary>
    /// <param name="scriptPath">The video script.</param>
    /// <param name="named">The folder that was named; null for none.</param>
    /// <param name="configDirectory">The suite's folder (where its <c>bdd.config.md</c> is); null for the script's own.</param>
    public static string FolderFor(string scriptPath, string? named = null, string? configDirectory = null)
        => FolderFor(scriptPath, named, () => Path.Combine(configDirectory ?? BddVideoScriptCheck.FindConfigDirectory(Path.GetDirectoryName(Path.GetFullPath(scriptPath))) ?? Path.GetDirectoryName(Path.GetFullPath(scriptPath))!, "TestResults", "recordings"));

    /// <summary>
    /// The Recordings folder when no setting names one: <c>recordings</c> in the <c>TestResults</c>
    /// folder a suite's runs write (<c>BRUINET_TEST_RESULTS_DIR</c>, else at the nearest folder above
    /// the project with <c>.git</c> or a <c>.sln</c>).
    /// </summary>
    /// <param name="projectDirectory">The suite's project folder.</param>
    public static string DefaultFolder(string projectDirectory)
    {
        if (Environment.GetEnvironmentVariable(TestArtifactOptions.RootDirectoryEnvironmentVariable) is { Length: > 0 } configured)
        {
            return Path.Combine(configured, "recordings");
        }

        for (var folder = new DirectoryInfo(projectDirectory); folder is not null; folder = folder.Parent)
        {
            if (Path.Exists(Path.Combine(folder.FullName, ".git")) || folder.EnumerateFiles("*.sln").Any())
            {
                return Path.Combine(folder.FullName, "TestResults", "recordings");
            }
        }

        return Path.Combine(projectDirectory, "TestResults", "recordings");
    }

    /// <summary>
    /// The scene a video script of the suite has for a scenario, so a scenario recorded on its own
    /// is narrated as in the video; null when no script has one. The first script by name wins.
    /// </summary>
    /// <param name="configDirectory">The suite's folder.</param>
    /// <param name="featureFile">The scenario's feature file.</param>
    /// <param name="scenarioName">The scenario's name.</param>
    public static (BddVideoScript Script, BddVideoScenePlan Scene)? FindScene(string configDirectory, string featureFile, string scenarioName)
    {
        var address = BddScenarioAddress.Of(Path.GetRelativePath(configDirectory, featureFile), scenarioName);
        var scripts = Directory.EnumerateFiles(configDirectory, "*" + BddVideoScript.Extension, SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(configDirectory, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Order(StringComparer.OrdinalIgnoreCase);
        foreach (var path in scripts)
        {
            var check = BddVideoScriptCheck.Check(File.ReadAllText(path), path, configDirectory);
            var scene = check.Scenes.FirstOrDefault(plan => string.Equals(
                BddScenarioAddress.Of(Path.GetRelativePath(configDirectory, plan.FeatureFile), plan.Scenario.Name), address, StringComparison.OrdinalIgnoreCase));
            if (check.Script is { } script && scene is not null)
            {
                return (script, scene);
            }
        }

        return null;
    }
}

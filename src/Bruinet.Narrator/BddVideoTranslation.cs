using System.Text.RegularExpressions;

namespace Bruinet.Narrator;

/// <summary>
/// A video script in another language: <c>how.nl.video.md</c> beside <c>how.video.md</c>. It is a
/// script like any other, with its own voice and its lines translated, and is recorded as one. What
/// makes it a translation is that it follows its original: the same scenes in the same order, a line
/// for every step the original speaks over, and the same speeds, so the two videos show the same
/// thing. This says where it does not.
/// </summary>
public static partial class BddVideoTranslation
{
    /// <summary>A scene of the translation is not the scene the original has in that place.</summary>
    public const string SceneCode = "VID060";

    /// <summary>A line of the original has no translation, or the translation has a line or a speed the original has not.</summary>
    public const string LineCode = "VID061";

    /// <summary>A line reads exactly as the original's: it may not be translated yet.</summary>
    public const string SameCode = "VID062";

    /// <summary>The language a script's file name says it is in: <c>nl</c> for <c>how.nl.video.md</c>, <c>pt-BR</c> for <c>how.pt-BR.video.md</c>; null for a script that names none.</summary>
    /// <param name="path">The script's path.</param>
    public static string? LanguageOf(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var name = Path.GetFileName(path);
        if (!BddVideoScript.IsVideoScript(name))
        {
            return null;
        }

        var stem = name[..^BddVideoScript.Extension.Length];
        var dot = stem.LastIndexOf('.');
        return dot > 0 && Language().IsMatch(stem[(dot + 1)..]) ? stem[(dot + 1)..] : null;
    }

    /// <summary>The script a translation follows: the same name without the language; null for a script that names no language.</summary>
    /// <param name="path">The translation's path.</param>
    public static string? OriginalOf(string path)
    {
        if (LanguageOf(path) is not { } language)
        {
            return null;
        }

        var name = Path.GetFileName(path);
        var stem = name[..^(BddVideoScript.Extension.Length + language.Length + 1)];
        return Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, stem + BddVideoScript.Extension);
    }

    /// <summary>Where a translation does not follow its original.</summary>
    /// <param name="translation">The translated script.</param>
    /// <param name="original">The script it follows.</param>
    /// <param name="report">Takes a problem: its severity, code, message and line in the translation.</param>
    public static void Check(BddVideoScript translation, BddVideoScript original, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        ArgumentNullException.ThrowIfNull(translation);
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(report);
        var originalName = Path.GetFileName(original.FilePath);
        if (translation.Scenes.Count != original.Scenes.Count)
        {
            report(BddDiagnosticSeverity.Error, SceneCode, $"{originalName} has {original.Scenes.Count} scenes and slides; this translation has {translation.Scenes.Count}.", 1);
        }

        for (var index = 0; index < Math.Min(translation.Scenes.Count, original.Scenes.Count); index++)
        {
            var (ours, theirs) = (translation.Scenes[index], original.Scenes[index]);
            if (!string.Equals(ours.Scenario, theirs.Scenario, StringComparison.OrdinalIgnoreCase) || ours.Slide?.Layout != theirs.Slide?.Layout)
            {
                report(BddDiagnosticSeverity.Error, SceneCode,
                    $"Number {index + 1} is '{theirs.Name}' in {originalName} ({What(theirs)}); here it is {What(ours)}.", ours.Line);
                continue;
            }

            Lines(ours, theirs, originalName, report);
        }
    }

    private static string What(BddVideoScene scene)
        => scene.Slide is { } slide ? $"a {slide.Layout} slide" : $"the scenario {scene.Scenario}";

    // What is said: before, over each step, and after. A line for each of the original's, and no other.
    private static void Lines(BddVideoScene ours, BddVideoScene theirs, string originalName, Action<BddDiagnosticSeverity, string, string, int> report)
    {
        Spoken("opening line", ours.Intro, theirs.Intro, ours.Line);
        Spoken("closing line", ours.Outro, theirs.Outro, ours.Line);
        var translated = ours.Lines.ToLookup(line => Normal(line.Step), StringComparer.OrdinalIgnoreCase);
        foreach (var line in theirs.Lines)
        {
            if (translated[Normal(line.Step)].FirstOrDefault() is not { } mine)
            {
                report(BddDiagnosticSeverity.Error, LineCode, $"'{ours.Name}' has no row for the step '{line.Step}', which {originalName} has.", ours.Line);
                continue;
            }

            if (mine.Speed != line.Speed)
            {
                report(BddDiagnosticSeverity.Error, LineCode, $"The Speed of '{line.Step}' is not the original's: the two videos would not show the same.", mine.Line);
            }

            Spoken($"line for '{line.Step}'", mine.Say.Length > 0 ? mine.Say : null, line.Say.Length > 0 ? line.Say : null, mine.Line);
        }

        var known = theirs.Lines.Select(line => Normal(line.Step)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var extra in ours.Lines.Where(line => !known.Contains(Normal(line.Step))))
        {
            report(BddDiagnosticSeverity.Error, LineCode, $"{originalName} has no row for the step '{extra.Step}': steps are written as the scenario writes them, and are not translated.", extra.Line);
        }

        void Spoken(string what, string? mine, string? original, int line)
        {
            if (original is not null && mine is null)
            {
                report(BddDiagnosticSeverity.Error, LineCode, $"The {what} of '{ours.Name}' is not translated: {originalName} says \"{original}\".", line);
            }
            else if (original is null && mine is not null)
            {
                report(BddDiagnosticSeverity.Error, LineCode, $"'{ours.Name}' has a {what} that {originalName} has not.", line);
            }
            else if (original is not null && string.Equals(original.Trim(), mine!.Trim(), StringComparison.Ordinal) && original.Contains(' ', StringComparison.Ordinal))
            {
                report(BddDiagnosticSeverity.Warning, SameCode, $"The {what} of '{ours.Name}' reads as the original's: is it translated?", line);
            }
        }
    }

    private static string Normal(string step) => string.Join(' ', step.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    [GeneratedRegex("^[a-z]{2,3}(-[A-Za-z0-9]{2,8})*$")]
    private static partial Regex Language();
}

using System.Globalization;
using Bruinet.Recording;

namespace Bruinet.Narrator;

/// <summary>
/// A kept scene spoken again in another voice, its pictures as they were recorded (<c>video revoice</c>): each line is
/// said anew and put where the old one began. A line that is longer than its place, up to where the next one begins
/// or the scene ends, is said faster to fit.
/// </summary>
public static class BddSceneRevoice
{
    /// <summary>How much faster a line may be said before a warning says so.</summary>
    public const double NoticedTempo = 1.25;

    /// <summary>The fastest a line is said; a line that needs more runs over the next.</summary>
    public const double MaxTempo = 2.0;

    /// <summary>The quiet kept between a line and the next.</summary>
    public const double Gap = 0.05;

    /// <summary>How much faster each new clip is said to fit its place: 1 when it fits as it is.</summary>
    /// <param name="clips">The scene's clips as recorded, in the order they are said.</param>
    /// <param name="lengths">How long each new clip is, in the same order, in seconds.</param>
    /// <param name="sceneDuration">How long the scene is.</param>
    public static IReadOnlyList<double> Tempos(IReadOnlyList<BddTimedClip> clips, IReadOnlyList<double> lengths, double sceneDuration)
    {
        ArgumentNullException.ThrowIfNull(clips);
        ArgumentNullException.ThrowIfNull(lengths);
        var tempos = new double[clips.Count];
        for (var index = 0; index < clips.Count; index++)
        {
            var end = index + 1 < clips.Count ? clips[index + 1].Start - Gap : sceneDuration;
            var room = end - clips[index].Start;
            tempos[index] = room <= 0 || lengths[index] <= room ? 1 : Math.Min(MaxTempo, Math.Round(lengths[index] / room, 3));
        }

        return tempos;
    }

    /// <summary>Says a kept scene again: the new clips over the old ones, each fitted to its place, and the scene's timeline in the new voice.</summary>
    /// <param name="kept">The scene's timeline as it was recorded.</param>
    /// <param name="folder">The scene's folder.</param>
    /// <param name="spoken">The scene's lines said in the new voice, in a folder of their own.</param>
    /// <param name="voice">The new voice's name.</param>
    /// <param name="hash">What a recording in the new voice is made from (<see cref="BddKeptScenes.Hash"/>).</param>
    /// <param name="cancellationToken">Cancels the fitting.</param>
    /// <returns>The scene's new timeline, saved.</returns>
    public static async Task<BddSceneTimeline> ApplyAsync(BddSceneTimeline kept, string folder, BddSceneClips spoken, string? voice, string? hash, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(spoken);
        var byFile = new Dictionary<string, SpeechClip>(StringComparer.OrdinalIgnoreCase);
        foreach (var clip in new[] { spoken.Intro, spoken.Outro }.Concat(spoken.Says.Values))
        {
            if (clip?.WavPath is { } path)
            {
                byFile[Path.GetFileName(path)] = clip;
            }
        }

        var clips = kept.Clips.ToList();
        var fresh = clips.Select(clip => clip.Wav is { } wav && byFile.TryGetValue(wav, out var said) ? said : null).ToList();
        var tempos = Tempos(clips, [.. clips.Select((clip, index) => fresh[index]?.Duration.TotalSeconds ?? clip.End - clip.Start)], kept.Duration);
        var warnings = new List<string>(kept.Warnings);
        for (var index = 0; index < clips.Count; index++)
        {
            if (fresh[index] is not { WavPath: { } source } said)
            {
                warnings.Add($"The line \"{clips[index].Text}\" was not said again: it keeps its old voice.");
                continue;
            }

            var target = Path.Combine(folder, clips[index].Wav!);
            var words = target + ".words.json";
            if (File.Exists(words))
            {
                File.Delete(words);
            }

            var tempo = tempos[index];
            if (tempo > 1)
            {
                await Ffmpeg.RunAsync(["-y", "-v", "error", "-i", source, "-filter:a", string.Create(CultureInfo.InvariantCulture, $"atempo={tempo:0.###}"), target], cancellationToken).ConfigureAwait(false);
                if (tempo > NoticedTempo)
                {
                    warnings.Add(string.Create(CultureInfo.InvariantCulture, $"The line \"{clips[index].Text}\" is said {tempo:0.##} times as fast to fit where it was{(tempo >= MaxTempo ? ", and still runs over the next" : string.Empty)}."));
                }
            }
            else
            {
                File.Copy(source, target, overwrite: true);
                if (File.Exists(source + ".words.json"))
                {
                    File.Copy(source + ".words.json", words, overwrite: true);
                }
            }

            clips[index] = clips[index] with { Text = said.Text, End = Math.Round(clips[index].Start + (said.Duration.TotalSeconds / tempo), 7) };
        }

        var timeline = kept with { Clips = clips, Warnings = warnings, Hash = hash ?? kept.Hash, Voice = voice };
        timeline.Save(Path.Combine(folder, BddSceneTimeline.FileName));
        return timeline;
    }
}

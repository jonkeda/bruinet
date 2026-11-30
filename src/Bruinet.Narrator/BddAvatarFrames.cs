using System.Globalization;
using System.Text;
using Bruinet.Core.Recording;
using Bruinet.Recording;

namespace Bruinet.Narrator;

/// <summary>
/// Draws a video's avatar: a page with a character, photographed for every moment of the video, with
/// its mouth following the loudness of each spoken line and its eyes going to what is acted on. The
/// pictures have no background, and ffmpeg lays them over the video in the avatar's corner. Made from
/// the timeline when the video is made: no scene is recorded again for it.
/// </summary>
public static class BddAvatarFrames
{
    // How long before an action the avatar looks at it, and how long after.
    private const double LookBefore = 0.7;
    private const double LookAfter = 0.9;

    /// <summary>
    /// How loud a WAV is at each frame, 0 to 1 against its own loudest moments: what opens a mouth.
    /// Empty for a file that is no 16-bit PCM WAV.
    /// </summary>
    /// <param name="wavPath">The WAV file.</param>
    /// <param name="framesPerSecond">How many values a second.</param>
    public static IReadOnlyList<double> Loudness(string wavPath, int framesPerSecond)
    {
        ArgumentException.ThrowIfNullOrEmpty(wavPath);
        var bytes = File.ReadAllBytes(wavPath);
        if (!TryFindSamples(bytes, out var start, out var length, out var channels, out var rate))
        {
            return [];
        }

        var frameSamples = Math.Max(1, rate / framesPerSecond);
        var total = length / 2 / channels;
        var loudness = new List<double>();
        for (var first = 0; first < total; first += frameSamples)
        {
            var sum = 0d;
            var count = Math.Min(frameSamples, total - first);
            for (var sample = 0; sample < count; sample++)
            {
                var value = BitConverter.ToInt16(bytes, start + ((first + sample) * channels * 2)) / 32768d;
                sum += value * value;
            }

            loudness.Add(Math.Sqrt(sum / count));
        }

        // Against the loud moments, not the single loudest: one pop would close the mouth for the rest.
        var loud = loudness.Order().ElementAtOrDefault((int)(loudness.Count * 0.9));
        return loud <= 0 ? [.. loudness.Select(_ => 0d)] : [.. loudness.Select(value => Math.Round(Math.Pow(Math.Min(1, value / loud), 0.7), 3))];
    }

    /// <summary>
    /// The avatar's tracks for a video, a value for each frame: how far its mouth is open, and where
    /// it looks (left to right and up to down, -1 to 1).
    /// </summary>
    /// <param name="timeline">The video's timeline, every scene on one clock.</param>
    /// <param name="clips">Each spoken line: when it starts in the video, and its WAV when there is one.</param>
    /// <param name="box">Where the avatar stands, in the video's pixels.</param>
    /// <param name="framesPerSecond">How many frames a second.</param>
    public static (IReadOnlyList<double> Mouth, IReadOnlyList<(double X, double Y)> Look) Tracks(BddVideoTimeline timeline, IReadOnlyList<(double Start, double End, string? Wav)> clips, BddBox box, int framesPerSecond)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        ArgumentNullException.ThrowIfNull(clips);
        ArgumentNullException.ThrowIfNull(box);
        var frames = Math.Max(1, (int)Math.Ceiling(timeline.Scenes.Sum(scene => scene.Duration) * framesPerSecond));
        var mouth = new double[frames];
        foreach (var (start, end, wav) in clips)
        {
            var first = (int)Math.Round(start * framesPerSecond);
            var heard = wav is not null && File.Exists(wav) ? Loudness(wav, framesPerSecond) : [];
            var count = heard.Count > 0 ? heard.Count : (int)Math.Round((end - start) * framesPerSecond);
            for (var index = 0; index < count && first + index < frames; index++)
            {
                // A line with no sound to measure still moves the mouth: open and shut, a few times a second.
                mouth[first + index] = heard.Count > 0 ? heard[index] : 0.35 + (0.3 * Math.Sin(index * 1.9));
            }
        }

        var look = new (double X, double Y)[frames];
        var (centreX, centreY) = (box.X + (box.Width / 2d), box.Y + (box.Height / 2d));
        var offset = 0d;
        foreach (var scene in timeline.Scenes)
        {
            foreach (var interaction in scene.Interactions ?? [])
            {
                if (interaction.Kind == InteractionKind.Key || interaction.Bounds.IsEmpty || scene.Width <= 0)
                {
                    continue;
                }

                // Where the action is in the picture: through the area the scene's video shows.
                var source = scene.Source ?? new BddBox(0, 0, scene.Width, scene.Height);
                var x = (interaction.Bounds.X + (interaction.Bounds.Width / 2d) - source.X) * scene.Width / Math.Max(1, source.Width);
                var y = (interaction.Bounds.Y + (interaction.Bounds.Height / 2d) - source.Y) * scene.Height / Math.Max(1, source.Height);
                var (dx, dy) = (x - centreX, y - centreY);
                var far = Math.Max(1, Math.Sqrt((dx * dx) + (dy * dy)));
                var reach = Math.Min(1, far / (scene.Width * 0.25));
                var from = Math.Max(0, (int)((interaction.At - LookBefore) * framesPerSecond));
                var to = Math.Min(frames - 1, (int)((interaction.At + LookAfter) * framesPerSecond));
                for (var frame = from; frame <= to; frame++)
                {
                    look[frame] = (Math.Round(dx / far * reach, 3), Math.Round(dy / far * reach, 3));
                }
            }

            offset += scene.Duration;
        }

        // Eyes do not jump: each frame goes part of the way from where they were.
        for (var frame = 1; frame < frames; frame++)
        {
            look[frame] = (Math.Round(look[frame - 1].X + ((look[frame].X - look[frame - 1].X) * 0.35), 3), Math.Round(look[frame - 1].Y + ((look[frame].Y - look[frame - 1].Y) * 0.35), 3));
        }

        return (mouth, look);
    }

    /// <summary>The tracks as the page reads them: <c>{ "fps": 15, "mouth": [...], "look": [[x, y], ...] }</c>.</summary>
    /// <param name="mouth">How far the mouth is open, a value for each frame.</param>
    /// <param name="look">Where the eyes go, a pair for each frame.</param>
    /// <param name="framesPerSecond">How many frames a second.</param>
    public static string Data(IReadOnlyList<double> mouth, IReadOnlyList<(double X, double Y)> look, int framesPerSecond)
    {
        ArgumentNullException.ThrowIfNull(mouth);
        ArgumentNullException.ThrowIfNull(look);
        string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
        var json = new StringBuilder();
        json.Append(CultureInfo.InvariantCulture, $"{{\"fps\":{framesPerSecond},\"mouth\":[").AppendJoin(',', mouth.Select(Number))
            .Append("],\"look\":[").AppendJoin(',', look.Select(pair => $"[{Number(pair.X)},{Number(pair.Y)}]")).Append("]}");
        return json.ToString();
    }

    /// <summary>The page of the avatar Bruinet brings.</summary>
    public static string BuiltInPage()
    {
        using var stream = typeof(BddAvatarFrames).Assembly.GetManifestResourceStream("Bruinet.Narrator.Slides.avatar.html")
            ?? throw new InvalidOperationException("Bruinet.Narrator has no avatar page.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>Draws the avatar's pictures for a video into <paramref name="folder"/>, replacing what was there.</summary>
    /// <param name="timeline">The video's timeline, every scene on one clock.</param>
    /// <param name="scenes">The scenes the video is made of, with their folders: where each line's WAV is.</param>
    /// <param name="avatar">The avatar.</param>
    /// <param name="box">Where it stands, in the video's pixels.</param>
    /// <param name="folder">Where the pictures go.</param>
    /// <param name="renderer">Draws the page.</param>
    /// <param name="cancellationToken">Stops the drawing.</param>
    public static async Task RenderAsync(BddVideoTimeline timeline, IReadOnlyList<(string Folder, BddSceneTimeline Scene)> scenes, BddAvatar avatar, BddBox box, string folder, IFrameRenderer renderer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        ArgumentNullException.ThrowIfNull(scenes);
        ArgumentNullException.ThrowIfNull(avatar);
        ArgumentNullException.ThrowIfNull(box);
        ArgumentNullException.ThrowIfNull(renderer);
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        Directory.CreateDirectory(folder);
        var page = avatar.Page;
        if (page is null)
        {
            page = Path.Combine(folder, "avatar.html");
            await File.WriteAllTextAsync(page, BuiltInPage(), cancellationToken).ConfigureAwait(false);
        }

        const int fps = BddVideoComposer.AvatarFramesPerSecond;
        var (mouth, look) = Tracks(timeline, Clips(timeline, scenes), box, fps);
        var length = TimeSpan.FromSeconds(timeline.Scenes.Sum(scene => scene.Duration));
        await renderer.RenderAsync(
            new FrameRequest(page, folder, box.Width, box.Height, fps, length) { Transparent = true, Data = Data(mouth, look, fps) },
            cancellationToken).ConfigureAwait(false);
    }

    // Each line of the video with its WAV: the made timeline has the times, the scene's folder the sound.
    private static List<(double Start, double End, string? Wav)> Clips(BddVideoTimeline timeline, IReadOnlyList<(string Folder, BddSceneTimeline Scene)> scenes)
    {
        var clips = new List<(double, double, string?)>();
        foreach (var made in timeline.Scenes)
        {
            var (folder, recorded) = scenes.FirstOrDefault(scene => scene.Scene.Number == made.Number && scene.Scene.Name == made.Name);
            for (var index = 0; index < made.Clips.Count; index++)
            {
                var wav = recorded is not null && index < recorded.Clips.Count ? recorded.Clips[index].Wav : null;
                clips.Add((made.Clips[index].Start, made.Clips[index].End, wav is null ? null : Path.IsPathRooted(wav) ? wav : Path.Combine(folder, wav)));
            }
        }

        return clips;
    }

    // The samples of a 16-bit PCM WAV: where they start, how many bytes, how many channels, how many a second.
    private static bool TryFindSamples(byte[] bytes, out int start, out int length, out int channels, out int rate)
    {
        (start, length, channels, rate) = (0, 0, 1, 0);
        if (bytes.Length < 44 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" || Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
        {
            return false;
        }

        var bits = 0;
        for (var at = 12; at + 8 <= bytes.Length;)
        {
            var name = Encoding.ASCII.GetString(bytes, at, 4);
            var size = BitConverter.ToInt32(bytes, at + 4);
            if (name == "fmt " && at + 24 <= bytes.Length)
            {
                channels = Math.Max(1, (int)BitConverter.ToInt16(bytes, at + 10));
                rate = BitConverter.ToInt32(bytes, at + 12);
                bits = BitConverter.ToInt16(bytes, at + 22);
            }
            else if (name == "data")
            {
                start = at + 8;

                // A header written before the sound was (a stream) says 0 or more than there is: take what is there.
                length = size <= 0 || start + size > bytes.Length ? bytes.Length - start : size;
                return bits == 16 && rate > 0 && length > 0;
            }

            if (size < 0)
            {
                return false;
            }

            at += 8 + size + (size % 2);
        }

        return false;
    }
}

using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Bruinet.Core.Composition;

/// <summary>
/// A program run from a copy of its build folder, so a build of the program goes through while it runs. A command that
/// runs for a long time (an app it started, a parity run) holds the files of the folder it runs from; from its build
/// folder, the next build of it fails on locked files (MSB3021, MSB3027).
/// </summary>
/// <remarks>
/// <para>
/// One copy per build: <see cref="Of(string, string?)"/> makes a copy when the build folder has none for what it holds
/// now, and hands out the same copy until a build changes the folder. The copies go beside the build folder, in <c>run</c>
/// (<c>bin/Debug/run</c> for <c>bin/Debug/net10.0</c>).
/// </para>
/// <para>
/// The program, started from a copy, holds it (<see cref="Hold"/>): a file in the copy's <c>.held</c> folder, open and
/// locked for as long as the process lives. A copy that nobody holds and that was not handed out in the last
/// <see cref="Fresh"/> is removed when another copy is handed out; a held one never is, since only the files it has not
/// loaded yet would go.
/// </para>
/// </remarks>
public static class ProgramCopy
{
    /// <summary>The file that marks a finished copy; its write time is when the copy was last handed out.</summary>
    public const string MarkFile = ".bruinet-copy";

    private const string HeldFolder = ".held";

    /// <summary>How long a copy that was handed out is kept for the process that has not started from it yet.</summary>
    public static TimeSpan Fresh { get; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// The copy of <paramref name="build"/> as it is now: made when there is none for this build, the same one when there
    /// is. Other copies nobody holds are removed.
    /// </summary>
    /// <param name="build">The program's build folder (<c>bin/Debug/net10.0</c>).</param>
    /// <param name="copies">Where the copies go; the build folder's sibling <c>run</c> when left out.</param>
    /// <returns>The copy's folder.</returns>
    /// <exception cref="IOException">
    /// The build folder changed during each of three copies: a build is writing it. Or the finished copy could not be moved
    /// into place for half a minute.
    /// </exception>
    public static string Of(string build, string? copies = null) => Of(build, copies, Directory.Move, MovePatience);

    // How long a denied move of a finished copy into place is tried again: on Windows a scanner holds the files it has just
    // seen written, and a folder with an open file in it is not moved.
    private static readonly TimeSpan MovePatience = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan MoveInterval = TimeSpan.FromMilliseconds(200);

    internal static string Of(string build, string? copies, Action<string, string> move, TimeSpan patience)
    {
        ArgumentException.ThrowIfNullOrEmpty(build);
        build = Path.TrimEndingDirectorySeparator(Path.GetFullPath(build));
        if (!Directory.Exists(build))
        {
            throw new DirectoryNotFoundException($"There is no build folder {build}: build the program first.");
        }

        copies = copies is null ? Path.Combine(Path.GetDirectoryName(build)!, "run") : Path.GetFullPath(copies);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var stamp = Stamp(build);
            var copy = Path.Combine(copies, stamp);
            if (!File.Exists(Path.Combine(copy, MarkFile)) && !Made(build, copy, stamp, move, patience))
            {
                continue;
            }

            File.SetLastWriteTimeUtc(Path.Combine(copy, MarkFile), DateTime.UtcNow);
            Clean(copies, copy);
            return copy;
        }

        throw new IOException($"{build} changed while it was copied, three times: a build is writing it. Run again when the build is done.");
    }

    /// <summary>
    /// Holds the copy this process runs from, for as long as the result is not disposed (the process's life): no
    /// <see cref="Of(string, string?)"/> removes it. Null when <paramref name="folder"/> is no copy (a build folder, an
    /// installed tool).
    /// </summary>
    /// <param name="folder">The folder the process runs from; the process's own when left out.</param>
    public static IDisposable? Hold(string? folder = null)
    {
        folder ??= AppContext.BaseDirectory;
        if (!File.Exists(Path.Combine(folder, MarkFile)))
        {
            return null;
        }

        var held = Directory.CreateDirectory(Path.Combine(folder, HeldFolder)).FullName;
        var name = $"{Environment.ProcessId.ToString(CultureInfo.InvariantCulture)}-{Guid.NewGuid():N}";
        return new FileStream(Path.Combine(held, name), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
    }

    /// <summary>Whether a process holds the copy (<see cref="Hold"/>). A hold left by a process that ended is removed.</summary>
    /// <param name="copy">The copy's folder.</param>
    public static bool IsHeld(string copy)
    {
        var held = Path.Combine(copy, HeldFolder);
        if (!Directory.Exists(held))
        {
            return false;
        }

        var any = false;
        foreach (var file in Directory.EnumerateFiles(held))
        {
            try
            {
                // Only a living holder keeps it locked; the file of one that ended is opened and removed.
                using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                }

                File.Delete(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                any = true;
            }
        }

        return any;
    }

    /// <summary>What the build folder holds now, short: its files' count, sizes and newest write; a build changes it.</summary>
    /// <param name="build">The build folder.</param>
    public static string Stamp(string build)
    {
        long count = 0, length = 0, newest = 0;
        foreach (var file in new DirectoryInfo(build).EnumerateFiles("*", SearchOption.AllDirectories))
        {
            count++;
            length += file.Length;
            newest = Math.Max(newest, file.LastWriteTimeUtc.Ticks);
        }

        var said = string.Create(CultureInfo.InvariantCulture, $"{count}-{length}-{newest}");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(said)))[..12].ToLowerInvariant();
    }

    // Copies into a folder of its own and moves it into place, so a copy is whole or not there; false when a build wrote
    // the folder meanwhile. Another process that made the same copy first wins. The making folder never stays behind.
    private static bool Made(string build, string copy, string stamp, Action<string, string> move, TimeSpan patience)
    {
        var making = $"{copy}.making-{Guid.NewGuid().ToString("N")[..8]}";
        try
        {
            foreach (var file in new DirectoryInfo(build).EnumerateFiles("*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(making, Path.GetRelativePath(build, file.FullName));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                file.CopyTo(target);
            }

            if (Stamp(build) != stamp)
            {
                return false;
            }

            File.WriteAllText(Path.Combine(making, MarkFile), string.Empty);
            MoveIntoPlace(making, copy, move, patience);
            return true;
        }
        finally
        {
            if (Directory.Exists(making))
            {
                TryDelete(making);
            }
        }
    }

    private static void MoveIntoPlace(string making, string copy, Action<string, string> move, TimeSpan patience)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                move(making, copy);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                if (File.Exists(Path.Combine(copy, MarkFile)))
                {
                    return;
                }

                if (waited.Elapsed >= patience)
                {
                    throw new IOException($"The copy {making} could not be moved to {copy} for {patience.TotalSeconds:0} s: {exception.Message} Run again.", exception);
                }

                Thread.Sleep(MoveInterval);
            }
        }
    }

    // Every other copy, and every copy left half made, that was not handed out lately and that nobody holds.
    private static void Clean(string copies, string keep)
    {
        foreach (var other in Directory.EnumerateDirectories(copies).Where(other => !string.Equals(other, keep, StringComparison.OrdinalIgnoreCase)))
        {
            var mark = Path.Combine(other, MarkFile);
            var handed = File.Exists(mark) ? File.GetLastWriteTimeUtc(mark) : Directory.GetLastWriteTimeUtc(other);
            if (DateTime.UtcNow - handed >= Fresh && !IsHeld(other))
            {
                TryDelete(other);
            }
        }
    }

    private static void TryDelete(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Still in use: the next hand-out tries again.
        }
    }
}

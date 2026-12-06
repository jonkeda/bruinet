using Bruinet.Core.Composition;
using Xunit;

namespace Bruinet.Core.Tests.Composition;

/// <summary>A program run from a copy of its build folder, so a build of it goes through while it runs.</summary>
public sealed class ProgramCopyTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bruinet-program-copy-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string _build;
    private readonly string _copies;

    public ProgramCopyTests()
    {
        _build = Path.Combine(_root, "bin", "Debug", "net10.0");
        _copies = Path.Combine(_root, "bin", "Debug", "run");
        Directory.CreateDirectory(Path.Combine(_build, "sub"));
        File.WriteAllText(Path.Combine(_build, "tool.dll"), "one");
        File.WriteAllText(Path.Combine(_build, "sub", "data.json"), "{}");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void A_build_is_copied_once_beside_it_and_again_after_the_next_build()
    {
        var first = ProgramCopy.Of(_build);

        Assert.Equal(_copies, Path.GetDirectoryName(first));
        Assert.Equal("one", File.ReadAllText(Path.Combine(first, "tool.dll")));
        Assert.True(File.Exists(Path.Combine(first, "sub", "data.json")));
        Assert.True(File.Exists(Path.Combine(first, ProgramCopy.MarkFile)));
        Assert.Equal(first, ProgramCopy.Of(_build));

        File.WriteAllText(Path.Combine(_build, "tool.dll"), "two, a new build");
        var second = ProgramCopy.Of(_build);

        Assert.NotEqual(first, second);
        Assert.Equal("two, a new build", File.ReadAllText(Path.Combine(second, "tool.dll")));

        // The first was handed out a moment ago: a process may be starting from it.
        Assert.Equal("one", File.ReadAllText(Path.Combine(first, "tool.dll")));
        Assert.Equal(2, Directory.GetDirectories(_copies).Length);
    }

    [Fact]
    public void A_build_goes_through_while_a_program_runs_from_its_copy()
    {
        var copy = ProgramCopy.Of(_build);

        // The running program's file, open as a loaded assembly is: the build's own file is free.
        using (new FileStream(Path.Combine(copy, "tool.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            File.WriteAllText(Path.Combine(_build, "tool.dll"), "built while it ran");
        }

        Assert.Equal("built while it ran", File.ReadAllText(Path.Combine(_build, "tool.dll")));
    }

    [Fact]
    public void An_old_copy_nobody_holds_is_removed_and_a_held_one_is_kept()
    {
        var held = ProgramCopy.Of(_build);
        File.WriteAllText(Path.Combine(_build, "tool.dll"), "two");
        var left = ProgramCopy.Of(_build);
        Long(held);
        Long(left);

        using (var hold = ProgramCopy.Hold(held))
        {
            Assert.NotNull(hold);
            Assert.True(ProgramCopy.IsHeld(held));
            File.WriteAllText(Path.Combine(_build, "tool.dll"), "three");
            var newest = ProgramCopy.Of(_build);

            Assert.True(Directory.Exists(held));
            Assert.False(Directory.Exists(left));
            Assert.True(Directory.Exists(newest));
        }

        Assert.False(ProgramCopy.IsHeld(held));
        ProgramCopy.Of(_build);
        Assert.False(Directory.Exists(held));
    }

    [Fact]
    public void A_hold_left_by_a_process_that_ended_holds_nothing()
    {
        var copy = ProgramCopy.Of(_build);
        var left = Path.Combine(copy, ".held", "4242-ended");
        Directory.CreateDirectory(Path.GetDirectoryName(left)!);
        File.WriteAllText(left, string.Empty);

        Assert.False(ProgramCopy.IsHeld(copy));
        Assert.False(File.Exists(left));
    }

    [Fact]
    public void A_build_folder_or_an_installed_tool_is_not_held()
    {
        Assert.Null(ProgramCopy.Hold(_build));
    }

    [Fact]
    public void A_copy_left_half_made_is_removed_once_old()
    {
        var half = Path.Combine(_copies, "0123456789ab.making-dead");
        Directory.CreateDirectory(half);
        File.WriteAllText(Path.Combine(half, "tool.dll"), "half");
        Directory.SetLastWriteTimeUtc(half, DateTime.UtcNow - ProgramCopy.Fresh - TimeSpan.FromMinutes(1));

        ProgramCopy.Of(_build);

        Assert.False(Directory.Exists(half));
    }

    [Fact]
    public void A_move_denied_for_a_moment_is_tried_again_and_leaves_no_making_folder()
    {
        var denied = 0;
        var copy = ProgramCopy.Of(_build, null, (making, target) =>
        {
            // A scanner holds the new files for a moment: the move is denied, then goes through.
            if (denied++ < 2)
            {
                throw new UnauthorizedAccessException($"Access to the path '{making}' is denied.");
            }

            Directory.Move(making, target);
        }, TimeSpan.FromSeconds(10));

        Assert.Equal(3, denied);
        Assert.Equal("one", File.ReadAllText(Path.Combine(copy, "tool.dll")));
        Assert.Equal([copy], Directory.GetDirectories(_copies));
    }

    [Fact]
    public void A_move_denied_for_longer_than_the_patience_fails_and_leaves_no_making_folder()
    {
        var failed = Assert.Throws<IOException>(() => ProgramCopy.Of(_build, null, (making, _) =>
            throw new UnauthorizedAccessException($"Access to the path '{making}' is denied."), TimeSpan.Zero));

        Assert.Contains("could not be moved", failed.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetDirectories(_copies));
    }

    [Fact]
    public void A_copy_another_process_made_first_is_used_and_the_own_making_folder_removed()
    {
        var copy = ProgramCopy.Of(_build, null, (making, target) =>
        {
            // The other process's copy lands first; the move onto it is denied.
            Directory.CreateDirectory(target);
            File.WriteAllText(Path.Combine(target, "tool.dll"), "the other one");
            File.WriteAllText(Path.Combine(target, ProgramCopy.MarkFile), string.Empty);
            throw new UnauthorizedAccessException($"Access to the path '{making}' is denied.");
        }, TimeSpan.FromSeconds(10));

        Assert.Equal("the other one", File.ReadAllText(Path.Combine(copy, "tool.dll")));
        Assert.Equal([copy], Directory.GetDirectories(_copies));
    }

    [Fact]
    public void A_missing_build_folder_says_build_first()
    {
        var missing = Assert.Throws<DirectoryNotFoundException>(() => ProgramCopy.Of(Path.Combine(_root, "none")));
        Assert.Contains("build the program first", missing.Message, StringComparison.Ordinal);
    }

    // Handed out longer ago than a starting process needs.
    private static void Long(string copy)
        => File.SetLastWriteTimeUtc(Path.Combine(copy, ProgramCopy.MarkFile), DateTime.UtcNow - ProgramCopy.Fresh - TimeSpan.FromMinutes(1));
}

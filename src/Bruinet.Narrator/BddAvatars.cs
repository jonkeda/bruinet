namespace Bruinet.Narrator;

/// <summary>An avatar a script can name, and what its <c>avatar.md</c> says about it.</summary>
/// <param name="Name">The name a script's <c>Avatar</c> field gives it: its folder's.</param>
/// <param name="Page">Its page, a full path; null for one Bruinet brings.</param>
public sealed record BddAvatarInfo(string Name, string? Page)
{
    /// <summary>The voices it goes with (<c>Voices</c>), each a voice name or the start of one; none when it goes with any.</summary>
    public IReadOnlyList<string> Voices { get; init; } = [];

    /// <summary>How many mouth shapes its page draws (<c>Mouths</c>); 0 when it follows the loudness only.</summary>
    public int Mouths { get; init; }

    /// <summary>Where it came from (<c>Source</c>).</summary>
    public string? Source { get; init; }

    /// <summary>Under which licence it is used (<c>Licence</c>).</summary>
    public string? Licence { get; init; }

    /// <summary>Whether Bruinet brings it.</summary>
    public bool IsBuiltIn => Page is null;

    /// <summary>Whether a voice is one of its own; true for an avatar that names none, and for no voice.</summary>
    /// <param name="voice">The voice a script speaks with.</param>
    public bool GoesWith(string? voice)
        => voice is null || Voices.Count == 0 || Voices.Any(own => voice.Contains(own, StringComparison.OrdinalIgnoreCase) || own.Contains(voice.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// The avatars a script can name. An avatar is a folder: <c>avatars/&lt;name&gt;/avatar.html</c>, with an
/// <c>avatar.md</c> beside it, in the script's folder or a folder above it up to the repository's root. After
/// those come the ones Bruinet brings. So adding an avatar is adding a folder.
/// </summary>
public static class BddAvatars
{
    /// <summary>The folder avatars are in.</summary>
    public const string FolderName = "avatars";

    /// <summary>An avatar's page.</summary>
    public const string PageName = "avatar.html";

    /// <summary>What an avatar says about itself.</summary>
    public const string InfoName = "avatar.md";

    // In a page Bruinet brings: where the part every avatar shares goes when the page is written out.
    private const string SharedMark = "/*bruinet-avatar*/";

    /// <summary>The avatars Bruinet brings: Bruin the bear first, then a woman and a man.</summary>
    public static IReadOnlyList<string> BuiltIn { get; } = [BddAvatar.BuiltIn, "emma", "finn"];

    /// <summary>The avatar a name means for a script, or null when there is none of that name.</summary>
    /// <param name="name">The name, as the <c>Avatar</c> field gives it.</param>
    /// <param name="scriptPath">The script's (or the settings file's) path: where the search starts.</param>
    public static BddAvatarInfo? Find(string name, string scriptPath)
    {
        ArgumentNullException.ThrowIfNull(name);
        var wanted = name.Trim();
        if (wanted.Length == 0 || wanted.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return null;
        }

        foreach (var folder in BddVideoSettings.Folders(scriptPath))
        {
            var page = Path.Combine(folder, FolderName, wanted, PageName);
            if (File.Exists(page))
            {
                var info = Path.Combine(folder, FolderName, wanted, InfoName);
                return ReadInfo(Path.GetFileName(Path.GetDirectoryName(page))!, page, File.Exists(info) ? File.ReadAllText(info) : null);
            }
        }

        return BuiltIn.FirstOrDefault(own => own.Equals(wanted, StringComparison.OrdinalIgnoreCase)) is { } builtIn
            ? ReadInfo(builtIn, null, Resource(builtIn + ".md"))
            : null;
    }

    /// <summary>Every avatar a script can name: the suite's own, the nearest first, then the ones Bruinet brings. A name is listed once.</summary>
    /// <param name="scriptPath">The script's (or the settings file's) path.</param>
    public static IReadOnlyList<BddAvatarInfo> All(string scriptPath)
    {
        var names = new List<string>();
        foreach (var folder in BddVideoSettings.Folders(scriptPath))
        {
            var avatars = Path.Combine(folder, FolderName);
            if (Directory.Exists(avatars))
            {
                names.AddRange(Directory.EnumerateDirectories(avatars).Where(avatar => File.Exists(Path.Combine(avatar, PageName))).Select(avatar => Path.GetFileName(avatar)!).Order(StringComparer.OrdinalIgnoreCase));
            }
        }

        return [.. names.Concat(BuiltIn).Distinct(StringComparer.OrdinalIgnoreCase).Select(name => Find(name, scriptPath)!)];
    }

    /// <summary>The page of an avatar Bruinet brings, whole: its drawing with the part every avatar shares written in.</summary>
    /// <param name="name">One of <see cref="BuiltIn"/>.</param>
    /// <exception cref="ArgumentException">Bruinet brings no avatar of that name.</exception>
    public static string Page(string name)
    {
        var builtIn = BuiltIn.FirstOrDefault(own => own.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Bruinet brings no avatar '{name}': {string.Join(", ", BuiltIn)} are the ones it brings.", nameof(name));
        return Resource(builtIn + ".html").Replace(SharedMark, Resource("avatar.js"), StringComparison.Ordinal);
    }

    /// <summary>
    /// Starts an avatar of a suite's own from one Bruinet brings: <c>avatars/&lt;name&gt;/avatar.html</c>, the
    /// page whole (its drawing and the part every avatar shares, so it stands alone), and an <c>avatar.md</c>
    /// to fill in. The drawing is then the suite's to change.
    /// </summary>
    /// <param name="folder">The folder that gets the <c>avatars</c> folder: the suite's, or one above it.</param>
    /// <param name="name">The new avatar's name: letters, digits and <c>-</c>.</param>
    /// <param name="from">The avatar of <see cref="BuiltIn"/> to start from.</param>
    /// <returns>The new page's path.</returns>
    /// <exception cref="ArgumentException">The name cannot be a folder's, or Bruinet brings no avatar <paramref name="from"/>.</exception>
    /// <exception cref="InvalidOperationException">The folder already has an avatar of that name.</exception>
    public static string Create(string folder, string name, string from = BddAvatar.BuiltIn)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(name);
        var wanted = name.Trim().ToLowerInvariant();
        if (wanted.Length == 0 || !wanted.All(letter => char.IsAsciiLetterOrDigit(letter) || letter == '-') || wanted is "on" or "off")
        {
            throw new ArgumentException($"An avatar's name is letters, digits and '-', and not on or off: not '{name}'.", nameof(name));
        }

        var page = Path.Combine(Path.GetFullPath(folder), FolderName, wanted, PageName);
        if (File.Exists(page))
        {
            throw new InvalidOperationException($"There is an avatar '{wanted}' already: {page}.");
        }

        var html = Page(from);
        Directory.CreateDirectory(Path.GetDirectoryName(page)!);
        File.WriteAllText(page, html);
        File.WriteAllText(
            Path.Combine(Path.GetDirectoryName(page)!, InfoName),
            $"# Avatar: {wanted}\n\n| Field | Value |\n| --- | --- |\n| Voices | |\n| Mouths | {ReadInfo(from, null, Resource(from.ToLowerInvariant() + ".md")).Mouths} |\n| Source | started from Bruinet's {from.ToLowerInvariant()}, {DateTime.Today:yyyy-MM} |\n| Licence | |\n");
        return page;
    }

    /// <summary>What an <c>avatar.md</c> says: its <c>Field | Value</c> rows.</summary>
    /// <param name="name">The avatar's name.</param>
    /// <param name="page">Its page; null for one Bruinet brings.</param>
    /// <param name="text">The file's text; null when the avatar has none.</param>
    public static BddAvatarInfo ReadInfo(string name, string? page, string? text)
    {
        var info = new BddAvatarInfo(name, page);
        foreach (var field in BddVideoSettings.Read(text ?? string.Empty, string.Empty))
        {
            info = field.Field.ToLowerInvariant() switch
            {
                "voices" => info with { Voices = [.. field.Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)] },
                "mouths" when int.TryParse(field.Value, out var mouths) && mouths >= 0 => info with { Mouths = mouths },
                "source" => info with { Source = field.Value },
                "licence" or "license" => info with { Licence = field.Value },
                _ => info,
            };
        }

        return info;
    }

    private static string Resource(string name)
    {
        using var stream = typeof(BddAvatars).Assembly.GetManifestResourceStream("Bruinet.Narrator.Avatars." + name)
            ?? throw new InvalidOperationException($"Bruinet.Narrator has no avatar file '{name}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

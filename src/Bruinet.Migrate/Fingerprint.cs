using System.Security.Cryptography;
using System.Text;

namespace Bruinet.Migrate;

// What a set of files was when something was made from them: a mark per file, and one mark of all. A report or a
// stamp keeps it, and a check computes it again: the report is of these files or it is not, whatever git says. A
// file of code is marked without its comments (AD-061). Bytes has, for such a file as it is now, the mark of its
// bytes as well: a report or a stamp written before AD-061 has that one.
internal sealed record Fingerprint(IReadOnlyDictionary<string, string> Files, IReadOnlyDictionary<string, string>? Bytes = null)
{
    // One mark of every file and its name.
    public string All => Mark(Encoding.UTF8.GetBytes(string.Join('\n', Files.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key} {pair.Value}"))));

    // The first file that is not what this fingerprint has, with why; null when every file is the same.
    public string? FirstChange(Fingerprint now)
    {
        foreach (var (file, mark) in Files.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (!now.Files.TryGetValue(file, out var other))
            {
                return $"`{file}` is no longer there";
            }

            if (other != mark && now.Bytes?.GetValueOrDefault(file) != mark)
            {
                return $"`{file}` is not what was compared";
            }
        }

        return now.Files.Keys.Order(StringComparer.Ordinal).FirstOrDefault(file => !Files.ContainsKey(file)) is { } added ? $"`{added}` was not there when it was compared" : null;
    }

    // Every file under the folders, but for what is left out, named from `root` with forward slashes. A folder or a
    // file that is not there adds nothing: what was there when the fingerprint was kept then shows as gone.
    public static Fingerprint Of(string root, IEnumerable<string> places, IReadOnlyList<string> leftOut)
    {
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var bytes = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var skipped = leftOut.Select(Path.GetFullPath).ToList();
        bool Skipped(string path) => skipped.Exists(left => path.Equals(left, StringComparison.OrdinalIgnoreCase) || path.StartsWith(left + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
        foreach (var place in places.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var file in Directory.Exists(place) ? Walk(place, Skipped) : File.Exists(place) ? [place] : [])
            {
                if (!Skipped(file))
                {
                    var name = Path.GetRelativePath(root, file).Replace('\\', '/');
                    var content = File.ReadAllBytes(file);
                    var plain = Mark(content);
                    files[name] = CodeMark(Path.GetExtension(file), content) ?? plain;
                    if (files[name] != plain)
                    {
                        bytes[name] = plain;
                    }
                }
            }
        }

        return new Fingerprint(files, bytes);
    }

    // The mark of a file of code without its comments; null when its form is not known or it is no UTF-8 text. A file
    // without comments has the mark of its bytes.
    public static string? CodeMark(string extension, byte[] content)
    {
        if (!CodeText.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        string text;
        try
        {
            text = Strict.GetString(content);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }

        return CodeText.WithoutComments(extension, text) is { } code ? Mark(Strict.GetBytes(code)) : null;
    }

    private static readonly UTF8Encoding Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    // The mark of some bytes. A line end counts as one whatever its form: a checkout that writes CR LF is the same
    // files.
    public static string Mark(byte[] bytes)
    {
        var plain = new byte[bytes.Length];
        var length = 0;
        for (var index = 0; index < bytes.Length; index++)
        {
            if (bytes[index] == (byte)'\r' && index + 1 < bytes.Length && bytes[index + 1] == (byte)'\n')
            {
                continue;
            }

            plain[length++] = bytes[index];
        }

        return Convert.ToHexStringLower(SHA256.HashData(plain.AsSpan(0, length)))[..16];
    }

    private static IEnumerable<string> Walk(string folder, Func<string, bool> skipped)
    {
        foreach (var file in Directory.GetFiles(folder).Order(StringComparer.Ordinal))
        {
            yield return file;
        }

        foreach (var child in Directory.GetDirectories(folder).Order(StringComparer.Ordinal).Where(child => !skipped(child) && Path.GetFileName(child) != ".git"))
        {
            foreach (var file in Walk(child, skipped))
            {
                yield return file;
            }
        }
    }
}

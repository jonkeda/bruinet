using System.Collections.Concurrent;

namespace Bruinet.Samples.Html.App;

/// <summary>One note of one user.</summary>
public sealed record Note(int Id, string Owner, string Title, string Body, string Category, bool Pinned, string Priority, DateOnly? Due);

/// <summary>The notes of one test: its own copy of the seed data, so tests never see each other's changes.</summary>
public sealed class Notes
{
    public static readonly string[] Categories = ["Work", "Home", "Other"];
    public static readonly string[] Priorities = ["low", "normal", "high"];

    private readonly List<Note> _notes = [];
    private readonly object _gate = new();
    private int _nextId = 1;

    public Notes()
    {
        string[] titles = ["Apple pie", "Book the hall", "Call the plumber", "Draft the plan", "Email Daan", "Fix the gate",
            "Go for a run", "Hang the lamp", "Iron the shirts", "Join the call", "Keep the receipt", "Lock the shed"];
        for (var i = 0; i < titles.Length; i++)
        {
            Add("ada", titles[i], $"About {titles[i].ToLowerInvariant()}.", Categories[i % 3], pinned: i == 0, Priorities[i % 3], new DateOnly(2026, 6, 1).AddDays(i));
        }

        Add("ben", "Ben's own note", "Only Ben may open this.", "Other", pinned: false, "normal", null);
    }

    public IReadOnlyList<Note> Of(string owner)
    {
        lock (_gate)
        {
            return _notes.Where(note => note.Owner == owner).ToList();
        }
    }

    public Note? Find(int id)
    {
        lock (_gate)
        {
            return _notes.FirstOrDefault(note => note.Id == id);
        }
    }

    public Note Add(string owner, string title, string body, string category, bool pinned, string priority, DateOnly? due)
    {
        lock (_gate)
        {
            var note = new Note(_nextId++, owner, title, body, category, pinned, priority, due);
            _notes.Add(note);
            return note;
        }
    }

    public void Replace(Note note)
    {
        lock (_gate)
        {
            _notes[_notes.FindIndex(old => old.Id == note.Id)] = note;
        }
    }

    public void Remove(int id)
    {
        lock (_gate)
        {
            _notes.RemoveAll(note => note.Id == id);
        }
    }
}

/// <summary>
/// One <see cref="Notes"/> per test. A request says which test it belongs to with the header
/// <c>X-Bruinet-Test</c>, or with the cookie <c>bruinet-test</c> that <c>/_test/use/{id}</c> sets; without
/// either it uses the data everybody shares.
/// </summary>
public sealed class NoteStores
{
    public const string Header = "X-Bruinet-Test";
    public const string Cookie = "bruinet-test";

    private readonly ConcurrentDictionary<string, Notes> _byTest = new(StringComparer.Ordinal);

    public Notes For(HttpContext context)
    {
        var test = context.Request.Headers[Header].FirstOrDefault() is { Length: > 0 } header ? header
            : context.Request.Cookies[Cookie] is { Length: > 0 } cookie ? cookie
            : string.Empty;
        return _byTest.GetOrAdd(test, _ => new Notes());
    }
}

/// <summary>The sample's two users. Their passwords are test data, written here on purpose.</summary>
public static class Users
{
    private static readonly Dictionary<string, string> Passwords = new(StringComparer.Ordinal)
    {
        ["ada"] = "ada-pass",
        ["ben"] = "ben-pass",
    };

    public static bool Knows(string? name, string? password)
        => name is not null && Passwords.TryGetValue(name, out var expected) && expected == password;
}

/// <summary>Opening one note as a user: the note, or why not.</summary>
public static class NoteAccess
{
    /// <summary>The note when it exists and is the user's; else a 404 or a 403 for the page to return.</summary>
    public static (Note? Note, Microsoft.AspNetCore.Mvc.IActionResult? Refusal) Open(this Notes notes, int id, System.Security.Claims.ClaimsPrincipal user)
    {
        var note = notes.Find(id);
        if (note is null)
        {
            return (null, new Microsoft.AspNetCore.Mvc.StatusCodeResult(StatusCodes.Status404NotFound));
        }

        return note.Owner == user.Identity?.Name
            ? (note, null)
            : (null, new Microsoft.AspNetCore.Mvc.StatusCodeResult(StatusCodes.Status403Forbidden));
    }
}

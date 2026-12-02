namespace Bruinet.Samples.Html.App;

/// <summary>What a note's form sends, and what the server says about it.</summary>
public sealed class NoteInput
{
    public string? Title { get; set; }

    public string? Body { get; set; }

    public string Category { get; set; } = Notes.Categories[0];

    public bool Pinned { get; set; }

    public string Priority { get; set; } = "normal";

    public DateOnly? Due { get; set; }

    public List<string> Errors { get; } = [];

    public static NoteInput From(Note note) => new()
    {
        Title = note.Title,
        Body = note.Body,
        Category = note.Category,
        Pinned = note.Pinned,
        Priority = note.Priority,
        Due = note.Due,
    };

    /// <summary>The server's own check: the rules the HTML also states, and one it cannot.</summary>
    public bool Check()
    {
        Errors.Clear();
        if (string.IsNullOrWhiteSpace(Title))
        {
            Errors.Add("Title is required.");
        }
        else if (Title.Length > 40)
        {
            Errors.Add("Title is too long.");
        }

        if (!Notes.Categories.Contains(Category))
        {
            Errors.Add("Category is unknown.");
        }

        if (!Notes.Priorities.Contains(Priority))
        {
            Errors.Add("Priority is unknown.");
        }

        return Errors.Count == 0;
    }
}

namespace Bruinet.Samples.Html.UITests.PageObjects;

/// <summary>The fields of a note, on the New page and the Edit page alike.</summary>
public abstract class NoteFormPage<TSelf>(IHtmlTestContext context, string url) : SamplePage<TSelf>(context, url)
    where TSelf : NoteFormPage<TSelf>
{
    public TextInputControl<TSelf> Title => new(Self, "[data-testid='title']");

    public TextAreaControl<TSelf> Body => new(Self, "[data-testid='body']");

    public SelectControl<TSelf> Category => new(Self, "[data-testid='category']");

    public CheckBoxControl<TSelf> Pinned => new(Self, "[data-testid='pinned']");

    public RadioGroupControl<TSelf> Priority => new(Self, "[data-testid='priority']");

    public ButtonControl<TSelf> SaveButton => new(Self, "[data-testid='save']");

    /// <summary>What the server says is wrong with the form.</summary>
    public LabelControl<TSelf> Errors => new(Self, "[data-testid='errors']");

    /// <summary>Sends the form without the browser's own checks, as a client without them would (the plain HTML head only).</summary>
    [BddWhen("I send the form unchecked")]
    public TSelf SendUnchecked()
    {
        SkipNextFormChecks();
        SaveButton.Click();
        return Self;
    }
}

[TestPage("New Note")]
public sealed class NewNotePage(IHtmlTestContext context) : NoteFormPage<NewNotePage>(context, "/notes/new");

/// <summary>One note's edit page. It is reached from the note; it has no address of its own.</summary>
[TestPage("Edit Note")]
public sealed class EditNotePage(IHtmlTestContext context) : NoteFormPage<EditNotePage>(context, "/notes/{id}/edit")
{
    /// <summary>Delete at once, behind a question only a browser can ask.</summary>
    public ButtonControl<EditNotePage> DeleteNowButton => new(this, "[data-testid='delete-now']");

    [BddWhen("I delete the note at once and confirm")]
    public NotesPage DeleteNowAndConfirm()
    {
        AnswerNextDialog(accept: true);
        DeleteNowButton.Click();
        return new NotesPage(Context);
    }
}

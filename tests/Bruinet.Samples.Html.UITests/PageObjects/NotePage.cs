namespace Bruinet.Samples.Html.UITests.PageObjects;

/// <summary>One note. It is reached from the notes; it has no address of its own.</summary>
[TestPage("Note")]
public sealed class NotePage(IHtmlTestContext context) : SamplePage<NotePage>(context, "/notes/{id}")
{
    public LabelControl<NotePage> Body => new(this, "[data-testid='body']");

    public LabelControl<NotePage> Category => new(this, "[data-testid='category']");

    public LabelControl<NotePage> Priority => new(this, "[data-testid='priority']");

    public LabelControl<NotePage> Pinned => new(this, "[data-testid='pinned']");

    [BddControl("Edit")]
    public LinkControl<NotePage> EditLink => new(this, "[data-testid='edit']");

    [BddControl("Delete")]
    public LinkControl<NotePage> DeleteLink => new(this, "[data-testid='delete']");
}

/// <summary>The question before a note is deleted: a page, so it needs no script.</summary>
[TestPage("Delete Note")]
public sealed class DeleteNotePage(IHtmlTestContext context) : SamplePage<DeleteNotePage>(context, "/notes/{id}/delete")
{
    public LabelControl<DeleteNotePage> Question => new(this, "[data-testid='question']");

    [BddControl("Yes")]
    public ButtonControl<DeleteNotePage> YesButton => new(this, "[data-testid='yes']");

    [BddControl("Cancel")]
    public LinkControl<DeleteNotePage> CancelLink => new(this, "[data-testid='cancel']");
}

/// <summary>What the app answers when it refuses: a heading with the reason.</summary>
[TestPage("Error")]
public sealed class ErrorPage(IHtmlTestContext context) : PageObjectBase<ErrorPage>(context)
{
    public LabelControl<ErrorPage> Reason => new(this, "[data-testid='heading']");

    [BddThen("the app should have answered {status}")]
    public void AssertAnswered(int status) => AssertStatus(status);
}

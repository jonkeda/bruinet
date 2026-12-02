namespace Bruinet.Samples.Html.UITests.PageObjects;

/// <summary>The user's notes, five to a page.</summary>
[TestPage("Notes")]
public sealed class NotesPage(IHtmlTestContext context) : SamplePage<NotesPage>(context, "/notes")
{
    [BddControl("New")]
    public LinkControl<NotesPage> NewLink => new(this, "[data-testid='new']");

    public TextInputControl<NotesPage> Search => new(this, "[data-testid='search']");

    [BddControl("Search Go")]
    public ButtonControl<NotesPage> SearchButton => new(this, "[data-testid='search-go']");

    /// <summary>"Showing 1 to 5 of 12".</summary>
    public LabelControl<NotesPage> Count => new(this, "[data-testid='count']");

    [BddControl("Page Number")]
    public LabelControl<NotesPage> PageNumber => new(this, "[data-testid='page']");

    [BddControl("Empty")]
    public LabelControl<NotesPage> EmptyMessage => new(this, "[data-testid='empty']");

    [BddControl("Next")]
    public LinkControl<NotesPage> NextLink => new(this, "[data-testid='next']");

    [BddControl("Previous")]
    public LinkControl<NotesPage> PreviousLink => new(this, "[data-testid='previous']");

    [BddControl("Sort By Title")]
    public LinkControl<NotesPage> SortByTitleLink => new(this, "[data-testid='sort-title']");

    [BddControl("First Note")]
    public LinkControl<NotesPage> FirstNoteLink => new(this, "[data-testid='notes'] tbody tr:first-child [data-col='title']");

    [BddControl("First Note Category")]
    public LabelControl<NotesPage> FirstNoteCategory => new(this, "[data-testid='notes'] tbody tr:first-child [data-col='category']");

    [BddControl("First Note Pinned")]
    public LabelControl<NotesPage> FirstNotePinned => new(this, "[data-testid='notes'] tbody tr:first-child [data-col='pinned']");
}

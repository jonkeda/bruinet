using Bruinet.Samples.Html.UITests.PageObjects;

namespace Bruinet.Samples.Html.UITests.TestBase;

/// <summary>A test on the sample: a context of the run's head, with data of its own.</summary>
public abstract class SampleTestBase : IAsyncLifetime
{
    private IHtmlTestContext? _context;

    protected IHtmlTestContext Context => _context ?? throw new InvalidOperationException("The context is made in InitializeAsync.");

    protected static string BaseUrl => HtmlSample.BaseUrl;

    public async Task InitializeAsync() => _context = await HtmlSample.OpenAsync();

    public async Task DisposeAsync()
    {
        if (_context is IAsyncDisposable browser)
        {
            await browser.DisposeAsync();
        }
        else
        {
            _context?.Dispose();
        }
    }

    protected void Open(string path) => Context.NavigateTo(BaseUrl + path);

    /// <summary>Signs in through the page, as a user does, and lands on the notes.</summary>
    protected NotesPage SignIn(string user = "ada")
    {
        Open("/sign-in");
        var page = new SignInPage(Context);
        page.Username.Enter(user);
        page.Password.Enter(user + "-pass");
        page.SignInButton.Click();
        var notes = new NotesPage(Context);
        notes.User.AssertText(user);
        return notes;
    }
}

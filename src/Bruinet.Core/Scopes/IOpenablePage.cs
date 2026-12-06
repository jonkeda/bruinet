namespace Bruinet.Core.Scopes;

/// <summary>
/// A page that knows how to open itself, such as a web page at its path, so <c>Given I am on the … page</c>
/// needs no fixture method for it.
/// </summary>
public interface IOpenablePage : ITestPage
{
    /// <summary>Whether the page knows where it is, and so can open itself.</summary>
    bool CanOpen { get; }

    /// <summary>Opens the page where it is, in the current app.</summary>
    void Open();

    /// <summary>
    /// Opens the page at an address a step names (<c>When I open the Create page at /Catalog/Create.aspx</c>), in the
    /// current app. A page that has no addresses cannot.
    /// </summary>
    /// <param name="address">A path on the current site, or a whole address.</param>
    void OpenAt(string address) => throw new NotSupportedException($"{GetType().Name} has no addresses: it cannot be opened at '{address}'.");

    /// <summary>
    /// Whether the app is at the page's address already, loaded or still loading. A page that is there is not opened
    /// again: opening it would throw away what the steps before set up on it (a tab chosen, a filter typed).
    /// </summary>
    bool IsAtItsAddress() => IsLoaded();
}

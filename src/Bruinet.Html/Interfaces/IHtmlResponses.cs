namespace Bruinet.Html.Interfaces;

/// <summary>A context that knows how the server answered the page that is open now.</summary>
public interface IHtmlResponses
{
    /// <summary>The HTTP status of the last page load (200, 403, 404), or <c>null</c> before the first.</summary>
    int? LastStatus { get; }
}

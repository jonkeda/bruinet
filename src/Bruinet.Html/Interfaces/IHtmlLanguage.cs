namespace Bruinet.Html.Interfaces;

/// <summary>
/// A context that can be told, while it runs, which language to ask its pages in: the <c>Accept-Language</c> the app
/// sees on every request from then on. It starts with the options' <c>Locale</c>. The browser head and the plain HTML
/// head can.
/// </summary>
public interface IHtmlLanguage
{
    /// <summary>Asks for <paramref name="language"/> from the next request on, as <c>es</c> or <c>es-ES,es;q=0.9</c>; null puts back what the context started with.</summary>
    void SetLanguage(string? language);
}

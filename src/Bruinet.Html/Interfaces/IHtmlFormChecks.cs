namespace Bruinet.Html.Interfaces;

/// <summary>
/// A context that can send a form without the browser's own checks (<c>required</c>, <c>pattern</c>, a type), as a
/// client without them would: how the server's own check is reached. Only the plain HTML head can; a browser never
/// sends such a form.
/// </summary>
public interface IHtmlFormChecks
{
    /// <summary>The next form is sent as it is, unchecked; it holds for one form.</summary>
    void SkipNextFormChecks();
}

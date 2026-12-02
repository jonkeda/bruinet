namespace Bruinet.Html.Interfaces;

/// <summary>
/// A context that can answer the page's JavaScript dialogs (<c>alert</c>, <c>confirm</c>, <c>prompt</c>).
/// A dialog nobody said how to answer is dismissed. Only a browser has them.
/// </summary>
public interface IHtmlDialogs
{
    /// <summary>The message of the last dialog the page showed, or <c>null</c> when it showed none.</summary>
    string? LastDialogMessage { get; }

    /// <summary>Says how the next dialog is answered; it holds for one dialog.</summary>
    /// <param name="accept"><c>true</c> for OK, <c>false</c> for Cancel.</param>
    /// <param name="promptText">What is typed into a <c>prompt</c> before it is accepted.</param>
    void AnswerNextDialog(bool accept, string? promptText = null);
}

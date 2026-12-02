using Bruinet.Core.Exceptions;

namespace Bruinet.Html;

/// <summary>
/// Something only a browser can answer (layout, style sheets, script, pixels), asked on a head without one: the test
/// needs the browser head, which it says rather than passing wrongly. It ends the call at once: no wait makes a
/// browser appear.
/// </summary>
public class NeedsBrowserException : BruinetException, IEndsCall
{
    /// <param name="message">What was asked and why it needs a browser.</param>
    public NeedsBrowserException(string message)
        : base(message)
    {
    }
}

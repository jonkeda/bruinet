using System.Runtime.CompilerServices;
using Microsoft.Playwright;

namespace Bruinet.Html.Playwright;

// One per page, however many contexts drive it (a frame's context shares its page): a dialog is answered once.
internal sealed class PageDialogs
{
    private static readonly ConditionalWeakTable<IPage, PageDialogs> ByPage = [];

    private readonly object _gate = new();
    private (bool Accept, string? PromptText)? _next;
    private string? _lastMessage;

    private PageDialogs(IPage page)
    {
        page.Dialog += (_, dialog) => _ = AnswerAsync(dialog);
    }

    public string? LastMessage
    {
        get
        {
            lock (_gate)
            {
                return _lastMessage;
            }
        }
    }

    public static PageDialogs For(IPage page) => ByPage.GetValue(page, static created => new PageDialogs(created));

    public void AnswerNext(bool accept, string? promptText)
    {
        lock (_gate)
        {
            _next = (accept, promptText);
        }
    }

    private Task AnswerAsync(IDialog dialog)
    {
        (bool Accept, string? PromptText)? answer;
        lock (_gate)
        {
            _lastMessage = dialog.Message;
            answer = _next;
            _next = null;
        }

        // Without an answer, what a browser driven by Playwright does when nobody listens: dismiss.
        return answer is { Accept: true } ? dialog.AcceptAsync(answer.Value.PromptText) : dialog.DismissAsync();
    }
}

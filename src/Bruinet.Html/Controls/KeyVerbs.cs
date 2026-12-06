using Bruinet.Html.Interfaces;
using Bruinet.Bdd;

namespace Bruinet.Html.Controls;

/// <summary>
/// The keys a user presses in a control, written once (<see cref="BddVerbsAttribute"/>) for every web control. In C# they
/// are extension methods: <c>page.Price.PressEnter()</c>.
/// </summary>
[BddVerbs]
public static class KeyVerbs
{
    /// <summary>
    /// Presses Enter in the control, as a keyboard does: in a form's field it may send the form, so the step can lead to
    /// another page; what the page checks on Enter (a validator's script) runs first.
    /// </summary>
    /// <param name="control">The control, which has the focus while the key is pressed.</param>
    /// <typeparam name="TScope">The control's scope.</typeparam>
    [BddWhen("I press Enter in {control}", Navigates = true)]
    public static void PressEnter<TScope>(this ViewBase<TScope> control)
        where TScope : IHtmlScope<TScope>
    {
        ArgumentNullException.ThrowIfNull(control);
        control.PressKey("Enter");
    }
}

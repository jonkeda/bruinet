using Bruinet.ControlContracts.Html;

namespace Bruinet.Samples.Html.UITests.Tests.Contracts;

public sealed class HttpElementContract : HtmlElementBinding<PlainHttpHead>;

public sealed class HttpClickableContract : HtmlClickableBinding<PlainHttpHead>
{
    private const string NoPointer = "The plain HTML head has no pointer: NeedsBrowserException. Chromium runs it on the Blazor page.";

    [Fact(Skip = NoPointer)]
    public override void DoubleClick_DoubleClicksIt() => base.DoubleClick_DoubleClicksIt();

    [Fact(Skip = NoPointer)]
    public override void RightClick_RightClicksIt() => base.RightClick_RightClicksIt();

    [Fact(Skip = NoPointer)]
    public override void Hover_HoversIt() => base.Hover_HoversIt();

    [Fact(Skip = NoPointer)]
    public override void LongPress_PressesIt() => base.LongPress_PressesIt();
}

public sealed class HttpFocusableContract : HtmlFocusableBinding<PlainHttpHead>
{
    private const string NoFocus = "Nothing has the focus without a browser. Chromium runs it on this page.";

    [Fact(Skip = NoFocus)]
    public override void IsFocused_FalseAtTheStart() => base.IsFocused_FalseAtTheStart();

    [Fact(Skip = NoFocus)]
    public override void Focus_GivesItTheFocus() => base.Focus_GivesItTheFocus();

    [Fact(Skip = NoFocus)]
    public override void Blur_TakesTheFocusAway() => base.Blur_TakesTheFocusAway();

    [Fact(Skip = NoFocus)]
    public override void WaitFocused_FalseWhenItDoesNotHold() => base.WaitFocused_FalseWhenItDoesNotHold();

    [Fact(Skip = NoFocus)]
    public override void AssertFocused_PassesWhenItHolds_FailsWhenItDoesNot() => base.AssertFocused_PassesWhenItHolds_FailsWhenItDoesNot();
}

public sealed class HttpTextContract : HtmlTextBinding<PlainHttpHead>;

public sealed class HttpTextInputContract : HtmlTextInputBinding<PlainHttpHead>;

public sealed class HttpTextAreaContract : HtmlTextAreaBinding<PlainHttpHead>;

public sealed class HttpCheckBoxContract : HtmlCheckBoxBinding<PlainHttpHead>;

public sealed class HttpRangeInputContract : HtmlRangeInputBinding<PlainHttpHead>;

public sealed class HttpSelectContract : HtmlSelectBinding<PlainHttpHead>;

public sealed class HttpRadioGroupContract : HtmlRadioGroupBinding<PlainHttpHead>;

public sealed class HttpProgressContract : HtmlProgressBinding<PlainHttpHead>;

public sealed class HttpDateInputContract : HtmlDateInputBinding<PlainHttpHead>;

public sealed class HttpTimeInputContract : HtmlTimeInputBinding<PlainHttpHead>;

public sealed class HttpSelectorEdgeContract : HtmlSelectorEdgeBinding<PlainHttpHead>;

public sealed class HttpRangeEdgeContract : HtmlRangeEdgeBinding<PlainHttpHead>;

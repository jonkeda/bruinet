using Bruinet.ControlContracts.Html;

namespace Bruinet.Samples.Html.UITests.Tests.Contracts;

public sealed class ChromiumElementContract : HtmlElementBinding<PlainChromiumHead>;

public sealed class ChromiumClickableContract : HtmlClickableBinding<PlainChromiumHead>
{
    private const string NoHandler = "The plain page has no script to tell these from a click. Chromium runs them on the Blazor page.";

    [Fact(Skip = NoHandler)]
    public override void DoubleClick_DoubleClicksIt() => base.DoubleClick_DoubleClicksIt();

    [Fact(Skip = NoHandler)]
    public override void RightClick_RightClicksIt() => base.RightClick_RightClicksIt();

    [Fact(Skip = NoHandler)]
    public override void Hover_HoversIt() => base.Hover_HoversIt();

    [Fact(Skip = NoHandler)]
    public override void LongPress_PressesIt() => base.LongPress_PressesIt();
}

public sealed class ChromiumFocusableContract : HtmlFocusableBinding<PlainChromiumHead>;

public sealed class ChromiumTextContract : HtmlTextBinding<PlainChromiumHead>;

public sealed class ChromiumTextInputContract : HtmlTextInputBinding<PlainChromiumHead>;

public sealed class ChromiumTextAreaContract : HtmlTextAreaBinding<PlainChromiumHead>;

public sealed class ChromiumCheckBoxContract : HtmlCheckBoxBinding<PlainChromiumHead>;

public sealed class ChromiumRangeInputContract : HtmlRangeInputBinding<PlainChromiumHead>;

public sealed class ChromiumSelectContract : HtmlSelectBinding<PlainChromiumHead>;

public sealed class ChromiumRadioGroupContract : HtmlRadioGroupBinding<PlainChromiumHead>;

public sealed class ChromiumProgressContract : HtmlProgressBinding<PlainChromiumHead>;

public sealed class ChromiumDateInputContract : HtmlDateInputBinding<PlainChromiumHead>;

public sealed class ChromiumTimeInputContract : HtmlTimeInputBinding<PlainChromiumHead>;

public sealed class ChromiumSelectorEdgeContract : HtmlSelectorEdgeBinding<PlainChromiumHead>;

public sealed class ChromiumRangeEdgeContract : HtmlRangeEdgeBinding<PlainChromiumHead>;

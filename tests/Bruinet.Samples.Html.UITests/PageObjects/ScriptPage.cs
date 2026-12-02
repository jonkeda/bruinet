namespace Bruinet.Samples.Html.UITests.PageObjects;

/// <summary>The script corner: where only script gives the answer.</summary>
public sealed class ScriptPage(IHtmlTestContext context) : PageObjectBase<ScriptPage>(context, "/script")
{
    public ButtonControl<ScriptPage> Scripted => new(this, "[data-testid='scripted']");

    public LabelControl<ScriptPage> ScriptedResult => new(this, "[data-testid='scripted-result']");

    public LabelControl<ScriptPage> FirstFilledItem => new(this, "[data-testid='filled'] li:first-child");

    public LabelControl<ScriptPage> CssHidden => new(this, "[data-testid='css-hidden']");

    public TextInputControl<ScriptPage> Code => new(this, "[data-testid='code']");

    public ButtonControl<ScriptPage> SendCode => new(this, "[data-testid='send-code']");

    public TextInputControl<ScriptPage> Age => new(this, "[data-testid='age']");

    public ButtonControl<ScriptPage> SendAge => new(this, "[data-testid='send-age']");

    public LabelControl<ScriptPage> Received => new(this, "[data-testid='received']");
}

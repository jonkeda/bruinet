namespace Bruinet.Samples.Html.UITests.PageObjects;

/// <summary>The page that shows the language its request asked for.</summary>
public sealed class LanguagePage(IHtmlTestContext context) : PageObjectBase<LanguagePage>(context, "/language")
{
    /// <summary>The <c>Accept-Language</c> the app got, or "(none)".</summary>
    public LabelControl<LanguagePage> Asked => new(this, "[data-testid='asked']");
}

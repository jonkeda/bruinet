namespace Bruinet.Samples.Html.UITests.PageObjects;

[TestPage("Sign In")]
public sealed class SignInPage(IHtmlTestContext context) : SamplePage<SignInPage>(context, "/sign-in")
{
    public TextInputControl<SignInPage> Username => new(this, "[data-testid='username']");

    public TextInputControl<SignInPage> Password => new(this, "[data-testid='password']");

    public ButtonControl<SignInPage> SignInButton => new(this, "[data-testid='sign-in']");

    public LabelControl<SignInPage> Error => new(this, "[data-testid='error']");
}

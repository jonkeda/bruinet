namespace Bruinet.Samples.Html.UITests.PageObjects;

/// <summary>What every page of the sample's app has: the heading, the navigation bar and the message.</summary>
public abstract class SamplePage<TSelf> : PageObjectBase<TSelf>
    where TSelf : SamplePage<TSelf>
{
    protected SamplePage(IHtmlTestContext context, string url)
        : base(context, url)
    {
    }

    public LabelControl<TSelf> Heading => new(Self, "[data-testid='heading']");

    /// <summary>The name of who is signed in.</summary>
    public LabelControl<TSelf> User => new(Self, "[data-testid='user']");

    public ButtonControl<TSelf> SignOutButton => new(Self, "[data-testid='sign-out']");

    [BddControl("Sign In link")]
    public LinkControl<TSelf> SignInLink => new(Self, "[data-testid='nav-sign-in']");

    /// <summary>What the app says after an action: "Note saved."</summary>
    public LabelControl<TSelf> Message => new(Self, "[data-testid='message']");
}

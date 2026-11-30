namespace Bruinet.Wpf.UITests.PageObjects;

/// <summary>The sample's tool window: a second top-level window, which the main window does not own.</summary>
public class ToolWindowPage : PageObjectBase<ToolWindowPage>
{
    public Label<ToolWindowPage> ToolWindowText => Label("ToolWindowText");
    public Button<ToolWindowPage> CloseButton => Button("ToolWindowCloseButton");

    public ToolWindowPage(IWpfTestContext context) : base(context) { }

    protected override Locator ReadyLocator => Locator.ByAutomationId("ToolWindowText");

    /// <summary>Closes the window and waits until it has gone.</summary>
    public void Close()
    {
        CloseButton.Click();
        AssertLoaded(false);
    }
}

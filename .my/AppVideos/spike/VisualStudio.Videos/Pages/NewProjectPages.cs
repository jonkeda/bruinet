using VisualStudio.Videos.Stage;

namespace VisualStudio.Videos.Pages;

/// <summary>"Create a new project": the template list.</summary>
public sealed class NewProjectPage(IWpfTestContext context) : PageObjectBase<NewProjectPage>(context)
{
    protected override Locator ReadyLocator => Locator.ByAutomationId("ListViewTemplates");

    public Button<NewProjectPage> NextButton => Button("button_Next");

    [BddWhen("I pick the {template} template")]
    public void Pick(string template)
    {
        Button(Locator.ByControlTypeAndName("ListItem", template)).Click();
    }
}

/// <summary>"Configure your new project": its name and where it goes.</summary>
public sealed class ConfigureProjectPage(IWpfTestContext context) : PageObjectBase<ConfigureProjectPage>(context)
{
    protected override Locator ReadyLocator => Locator.ByAutomationId("projectNameText");

    public TextBox<ConfigureProjectPage> ProjectNameTextBox => TextBox("projectNameText");

    public Button<ConfigureProjectPage> NextButton => Button("button_Next");

    [BddWhen("I save it in the videos folder")]
    public void SaveInVideosFolder() => TextBox("locationCmb").SetText(VisualStudioStage.ProjectsFolder);
}

/// <summary>"Additional information": the framework, and Create.</summary>
public sealed class AdditionalInformationPage(IWpfTestContext context) : PageObjectBase<AdditionalInformationPage>(context)
{
    protected override Locator ReadyLocator => Locator.ByAutomationId("ItemsControl_1");

    public Button<AdditionalInformationPage> CreateButton => Button("button_Next");
}

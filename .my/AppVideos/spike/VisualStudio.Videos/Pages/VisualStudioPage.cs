using VisualStudio.Videos.Stage;

namespace VisualStudio.Videos.Pages;

/// <summary>The main window: its menus, the toolbar's run button, the document tabs.</summary>
public sealed class VisualStudioPage(IWpfTestContext context) : PageObjectBase<VisualStudioPage>(context)
{
    private const int BuildTimeoutMs = 120_000;

    protected override Locator ReadyLocator => Locator.ByAutomationId("MenuBar");

    public Button<VisualStudioPage> StartWithoutDebuggingButton => Button(Locator.ByName("Start Without Debugging"));

    /// <summary>A menu path as a user reads it: <c>File &gt; New &gt; Project...</c>. A generic step in the making.</summary>
    [BddWhen("I choose {path}")]
    public void Choose(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        foreach (var item in path.Split('>', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            Button(Locator.ByControlTypeAndName("MenuItem", item)).Click();
        }
    }

    /// <summary>A keyboard shortcut, as Visual Studio's menus write it: <c>Ctrl+F5</c>, <c>Ctrl+K, Ctrl+C</c>.</summary>
    [BddWhen("I press {keys}")]
    public void Press(string keys)
    {
        // Real keys go to the window in front: a recording of the screen has the desktop to itself, but make sure.
        VisualStudioStage.EnsureInFront();
        StartWithoutDebuggingButton.PressKeys(keys);
    }

    [BddThen("the editor should show {file}")]
    public void EditorShows(string file)
        => TabItem(Locator.ByControlTypeAndName("TabItem", file)).AssertVisible(timeoutMs: BuildTimeoutMs);

    [BddThen("the console should say {text}")]
    public void ConsoleSays(string text) => VisualStudioStage.WaitForConsole(text, TimeSpan.FromMilliseconds(BuildTimeoutMs));
}

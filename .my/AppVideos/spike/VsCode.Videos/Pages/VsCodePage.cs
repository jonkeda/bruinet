using VsCode.Videos.Stage;

namespace VsCode.Videos.Pages;

/// <summary>
/// The workbench: the activity bar's views, the Explorer, Search, the editor's tabs, the panel and the
/// command palette. Names are the ones VS Code gives its controls, shortcut and all.
/// </summary>
public sealed class VsCodePage(IWpfTestContext context) : PageObjectBase<VsCodePage>(context)
{
    private const int SearchTimeoutMs = 15_000;

    protected override Locator ReadyLocator => Locator.ByControlTypeAndName("Tab", "Active View Switcher");

    public TabItem<VsCodePage> ExplorerView => TabItem(Locator.ByControlTypeAndName("TabItem", "Explorer (Ctrl+Shift+E)"));

    public TabItem<VsCodePage> SearchView => TabItem(Locator.ByControlTypeAndName("TabItem", "Search (Ctrl+Shift+F)"));

    public TabItem<VsCodePage> ExtensionsView => TabItem(Locator.ByControlTypeAndName("TabItem", "Extensions (Ctrl+Shift+X)"));

    public TextBox<VsCodePage> SearchTextBox => TextBox(Locator.ByControlTypeAndName("Edit", "Search: Type Search Term and press Enter to search"));

    public Button<VsCodePage> TogglePanelButton => Button(Locator.ByControlTypeAndName("Button", "Toggle Panel (Ctrl+J)"));

    /// <summary>
    /// Back to how VS Code started, through its own controls: the Explorer in view, nothing searched for, no
    /// editor and no panel open. A scene begins here whatever an earlier scene left behind.
    /// </summary>
    public void StartOver()
    {
        // Choosing a view also closes a command palette left open.
        SearchView.Click();
        if (Button(Locator.ByControlTypeAndName("Button", "Clear Search Results")).IsEnabled())
        {
            Button(Locator.ByControlTypeAndName("Button", "Clear Search Results")).Click();
        }

        ExplorerView.Click();
        var close = Button(Locator.ByControlTypeAndName("Button", "Close (Ctrl+F4)"));
        if (close.IsVisible())
        {
            close.Click();
        }

        if (TabItem(Locator.ByControlTypeAndName("TabItem", "Terminal (Ctrl+`)")).IsVisible())
        {
            TogglePanelButton.Click();
        }
    }

    [BddWhen("I open the {view} view")]
    public void OpenView(string view) => View(view).Click();

    [BddWhen("I search for {text}")]
    public void SearchFor(string text) => SearchTextBox.SetText(text);

    [BddThen("the search should say {summary}")]
    public void SearchSays(string summary)
        // A search of a folder is long by nature: it starts a moment after the last character and reads every file.
        => Label(Locator.ByControlTypeAndName("Text", summary)).AssertVisible(timeoutMs: SearchTimeoutMs);

    [BddThen("the search should list {file}")]
    public void SearchLists(string file)
        => TreeViewItem(Locator.ByControlTypeAndName("TreeItem", $"1 matches in file {file} of folder ., Search result")).AssertVisible();

    [BddWhen("I toggle the panel")]
    public void TogglePanel() => TogglePanelButton.Click();

    [BddThen("the panel should show the {tab} tab")]
    public void PanelShows(string tab) => TabItem(Locator.ByControlTypeAndName("TabItem", tab switch
    {
        "Terminal" => "Terminal (Ctrl+`)",
        "Problems" => "Problems (Ctrl+Shift+M)",
        "Output" => "Output (Ctrl+Shift+U)",
        _ => tab,
    })).AssertVisible();

    /// <summary>A file of the Explorer, opened as a user does to keep it open: with a double click of the pointer.</summary>
    [BddWhen("I open {file} in the Explorer")]
    public void Open(string file)
    {
        // VS Code's rows answer to the pointer only, and the pointer goes to the window in front.
        VsCodeStage.EnsureInFront();
        TreeViewItem(Locator.ByControlTypeAndName("TreeItem", file)).DoubleClick();
    }

    /// <summary>The editor's tab in front is closed, by its own button: the next file has the editor to itself.</summary>
    [BddWhen("I close the editor")]
    public void CloseEditor() => Button(Locator.ByControlTypeAndName("Button", "Close (Ctrl+F4)")).Click();

    [BddThen("the editor should show {file}")]
    public void EditorShows(string file) => TabItem(Locator.ByControlTypeAndName("TabItem", file)).AssertVisible();

    /// <summary>A keyboard shortcut, as VS Code's menus write it: <c>Ctrl+Shift+P</c>.</summary>
    [BddWhen("I press {keys}")]
    public void Press(string keys)
    {
        VsCodeStage.EnsureInFront();
        TogglePanelButton.PressKeys(keys);
    }

    [BddThen("the command palette should be open")]
    public void CommandPaletteIsOpen()
        => TextBox(Locator.ByControlTypeAndName("Edit", "Type the name of a command to run.")).AssertVisible();

    private TabItem<VsCodePage> View(string view) => view switch
    {
        "Explorer" => ExplorerView,
        "Search" => SearchView,
        "Extensions" => ExtensionsView,
        _ => throw new ArgumentException($"The VS Code page knows the Explorer, Search and Extensions views, not '{view}'.", nameof(view)),
    };
}

using System.Diagnostics;
using Bruinet.Maui.Configuration;
using Bruinet.Maui.DevFlow;
using Bruinet.Maui.Enums;
using Microsoft.Maui.DevFlow.Driver;

namespace Bruinet.Maui.Tests;

/// <summary>
/// The DevFlow runner over a fake agent: which elements a lookup finds in the agent's tree, what an
/// action asks of the agent, and how the runner is chosen (AD-037).
/// </summary>
public class DevFlowRunnerTests
{
    [Fact]
    public void ApplyEnvironment_WithDevFlowRunnerAndPort_ChoosesDevFlow()
    {
        var options = new MauiDriverOptions();
        var variables = new Dictionary<string, string?> { ["BRUINET_MAUI_RUNNER"] = "DevFlow", ["BRUINET_DEVFLOW_PORT"] = "10230" };

        options.ApplyEnvironment(name => variables.GetValueOrDefault(name));

        Assert.Equal(MauiRunner.DevFlow, options.Runner);
        Assert.Equal(10230, options.DevFlowPort);
    }

    [Fact]
    public void ApplyEnvironment_WithUnknownRunner_Throws()
    {
        var options = new MauiDriverOptions();

        Assert.Throws<InvalidOperationException>(() => options.ApplyEnvironment(name => name == "BRUINET_MAUI_RUNNER" ? "selenium" : null));
    }

    /// <summary>
    /// A relaunch on Android installs the APK only when the device does not have that build yet: a
    /// reinstall on each launch made every start cold, slow enough to be stopped as not responding.
    /// </summary>
    [Fact]
    public void ApkInstalls_InstallsABuildOncePerDevice_AndAgainWhenItChanges()
    {
        var apk = Path.GetTempFileName();
        try
        {
            File.WriteAllText(apk, "build 1");
            var installs = new ApkInstalls();

            Assert.True(installs.ShouldInstall("emulator-5554", apk));
            installs.Installed("emulator-5554", apk);
            Assert.False(installs.ShouldInstall("emulator-5554", apk));
            Assert.True(installs.ShouldInstall("emulator-5556", apk));

            File.WriteAllText(apk, "build 2, longer");
            Assert.True(installs.ShouldInstall("emulator-5554", apk));
        }
        finally
        {
            File.Delete(apk);
        }
    }

    /// <summary>
    /// A read that cannot reach the agent of an app that has exited ends as an unavailable app, so the
    /// fixture relaunches it: on Android an app stopped as not responding failed every later test.
    /// </summary>
    [Fact]
    public void Tree_WhenTheLaunchedAppHasExited_ReportsTheAppUnavailable()
    {
        using var agent = new DevFlowAgent(LaunchedApp.FreePort()) { AppGone = () => "'com.example' stopped on the device" };

        var error = Assert.Throws<Bruinet.Core.Exceptions.AppUnavailableException>(() => agent.Tree(includeNative: false));

        Assert.Contains("stopped on the device", error.Message, StringComparison.Ordinal);
        Assert.True(Bruinet.Maui.Testing.MauiTestFixtureBase.IsSessionLost(error));
    }

    [Fact]
    public void Tree_WhileTheAppRuns_AndItsAgentDoesNotAnswerYet_IsEmpty()
    {
        using var agent = new DevFlowAgent(LaunchedApp.FreePort()) { AppGone = () => null };

        Assert.Empty(agent.Tree(includeNative: false));
    }

    [Fact]
    public void FindElements_AfterASlowTreeRead_LeavesTheAppAsLongBeforeReadingAgain()
    {
        var agent = new FakeAgent(Stack()) { TreeTakes = TimeSpan.FromMilliseconds(400) };
        var driver = Driver(agent);

        driver.FindElements(Locator.ByAutomationId("PrimaryButton"));
        var firstEnded = Stopwatch.GetTimestamp();
        Thread.Sleep(150);
        driver.FindElements(Locator.ByAutomationId("PrimaryButton"));

        Assert.Equal(2, agent.TreeReads);
        Assert.True(Stopwatch.GetElapsedTime(firstEnded, agent.LastReadStarted) >= TimeSpan.FromMilliseconds(380),
            "The second read started before the app had the UI thread as long as the first read held it.");
    }

    [Fact]
    public void FindElements_OnACoveredPage_FindsNothing()
    {
        var driver = Driver(new FakeAgent(Stack()));

        Assert.Empty(driver.FindElements(Locator.ByAutomationId("Open_Buttons")));
        Assert.Single(driver.FindElements(Locator.ByAutomationId("PrimaryButton")));
    }

    [Fact]
    public void NavigationStackOfAppPageViews_CoversAllButTheTopOne()
    {
        // MauiCore's page type is named PageView; a NavigationPage holds only pages, whatever their names.
        static ElementInfo PageView(string id, string buttonId)
            => Node(id, "PageView", children: [Node(buttonId, "Button", text: id, automationId: "OpenButton")]);
        var driver = Driver(new FakeAgent(
        [
            Node("w", "Window", visible: false, enabled: false, children:
            [
                Node("nav", "BackAwareNavigationPage", children: [PageView("More", "b1"), PageView("OldDeveloper", "b2"), PageView("Developer", "b3")]),
            ]),
        ]));

        Assert.Equal(3, driver.NavigationDepth());
        Assert.Equal("Developer", Assert.Single(driver.FindElements(Locator.ByAutomationId("OpenButton"))).Text);
    }

    [Fact]
    public void FindElements_UnderAnInvisibleLayout_FindsNothing()
    {
        var driver = Driver(new FakeAgent(Stack()));

        Assert.Empty(driver.FindElements(Locator.ByAutomationId("HiddenLabel")));
    }

    [Fact]
    public void FindElements_ASwipeItemTheBridgeNamed_IsFoundAndEnabled()
    {
        // The agent sends SwipeItems as no view (hidden, disabled); its items, named by the bridge, say (D33).
        var driver = Driver(new FakeAgent(
        [
            Node("w", "Window", visible: false, enabled: false, children:
            [
                Node("Page", "ContentPage", children:
                [
                    Node("swipe_1", "SwipeView", children:
                    [
                        Node("items_1", "SwipeItems", visible: false, enabled: false, children: [Node("Remove", "SwipeItem")]),
                        Node("Row", "Grid"),
                    ]),
                ]),
            ]),
        ]));

        Assert.True(Assert.Single(driver.FindElements(Locator.ByAutomationId("Remove"))).Enabled);
    }

    [Fact]
    public void FindElements_ByText_MatchesTheWholeText()
    {
        var driver = Driver(new FakeAgent(Stack()));

        Assert.Single(driver.FindElements(Locator.ByText("Primary")));
        Assert.Empty(driver.FindElements(Locator.ByText("Prim")));
    }

    [Fact]
    public void FindElements_ByWindowsBackButtonId_FindsTheAgentsBackButton()
    {
        var driver = Driver(new FakeAgent(Stack()));

        var back = Assert.Single(driver.FindElements(Locator.ByAutomationId("NavigationViewBackButton")));
        Assert.Equal("BackButton", back.TagName);
    }

    [Fact]
    public void FindElements_ByAnXPath_HasNoRoute()
    {
        var driver = Driver(new FakeAgent(Stack()));

        Assert.Throws<RouteUnavailableException>(() => driver.FindElements(Locator.ByXPath("//Button")));
    }

    [Fact]
    public void FindElements_ChildrenPath_GivesTheShownDirectChildren()
    {
        var driver = Driver(new FakeAgent(Stack()));
        var layout = Assert.Single(driver.FindElements(Locator.ByAutomationId("ButtonsLayout")));

        Assert.Equal(["PrimaryButton", "DisabledButton", "NameEntry"], layout.FindElements(Locator.ByXPath("./*")).Select(e => e.AutomationId));
    }

    [Fact]
    public void Click_OnAnEnabledButton_TapsItInTheTreeItWasRead()
    {
        var agent = new FakeAgent(Stack());
        var button = Driver(agent).FindElements(Locator.ByAutomationId("PrimaryButton")).Single();

        button.Click();

        Assert.Equal(["tap PrimaryButton@7"], agent.Calls);
    }

    [Fact]
    public void Click_OnADisabledButton_IsNotReady()
    {
        var agent = new FakeAgent(Stack());
        var button = Driver(agent).FindElements(Locator.ByAutomationId("DisabledButton")).Single();

        var refusal = Assert.Throws<ElementNotReadyException>(button.Click);

        Assert.Contains("disabled", refusal.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(agent.Calls);
    }

    [Fact]
    public void SendKeys_AppendsAsTyping_AndSetValueReplaces()
    {
        var agent = new FakeAgent(Stack());
        var entry = Driver(agent).FindElements(Locator.ByAutomationId("NameEntry")).Single();

        entry.SendKeys("na");
        entry.SendKeys("Ada", TextInputMethod.SetValue);

        Assert.Equal(["fill NameEntry 'Adana'", "fill NameEntry 'Ada'"], agent.Calls);
    }

    [Fact]
    public void Element_GoneFromTheTree_IsNotVisibleAndStale()
    {
        var agent = new FakeAgent(Stack());
        var driver = Driver(agent);
        var button = driver.FindElements(Locator.ByAutomationId("PrimaryButton")).Single();

        agent.Windows = [Node("w", "Window", children: [Node("nav", "NavigationPage", children: [Node("PageHub", "HubPage")])])];
        driver.Refresh();

        Assert.False(button.Visible);
        Assert.Throws<StaleElementException>(() => button.Text);
    }

    [Fact]
    public void NavigationDepthAndRoute_ComeFromTheStack()
    {
        var driver = Driver(new FakeAgent(Stack()));

        Assert.Equal(2, driver.NavigationDepth());
        Assert.Equal("ButtonsTestPage", driver.CurrentRoute());
    }

    [Fact]
    public void Swipe_TakesTheLargerMovementsDirection()
    {
        var agent = new FakeAgent(Stack());
        var layout = Driver(agent).FindElements(Locator.ByAutomationId("ButtonsLayout")).Single();

        layout.Swipe(300, 100, 20, 140);

        Assert.Equal(["swipe ButtonsLayout left 280"], agent.Calls);
    }

    [Fact]
    public void Hover_HasNoRoute()
    {
        var button = Driver(new FakeAgent(Stack())).FindElements(Locator.ByAutomationId("PrimaryButton")).Single();

        Assert.Throws<RouteUnavailableException>(button.Hover);
    }

    [Fact]
    public void ListRows_AreInReadingOrder_WithoutAParkedContainer()
    {
        // The platform's container order, and a recycled container parked far above the rows.
        var driver = Driver(new FakeAgent(ListPage(("Parked", -18793), ("Row 3", 535), ("Row 1", 415), ("Row 2", 475))));

        var rows = driver.FindElements(Locator.ByControlType("ListItem"));

        Assert.Equal(["Row 1", "Row 2", "Row 3"], rows.Select(row => row.FindElements(Locator.ByControlType("text")).Single().Text));
    }

    [Fact]
    public void LegacyListSubclass_GivesItsRealizedCellRows_InReadingOrder()
    {
        // An app's ListView subclass: the agent names its own type, and its rows are Cells with no
        // bounds whose view is placed; recycled copies have a view with no bounds.
        static ElementInfo Cell(string id, string text, double? y)
        {
            var view = Node($"Item_{id}", "Grid", children: [Node($"Caption_{id}", "Label", text: text)]);
            if (y is { } top)
            {
                Placed(view, top, 56);
                view.NativeType = "Microsoft.Maui.Platform.LayoutViewGroup";
            }

            return Node($"Cell_{id}", "MenuItemCell", visible: false, enabled: false, children: [view]);
        }

        var list = Placed(Node("Menu", "BaseListView", children:
        [
            Cell("a", "Dashboard", 239), Cell("c", "Developer", 351), Cell("b", "Settings", 295),
            Cell("c1", "Developer", null), Cell("c2", "Developer", null),
        ]), 239, 600);
        list.NativeType = "Android.Widget.ListView";
        var driver = Driver(new FakeAgent(
        [
            Node("w", "Window", visible: false, enabled: false, children: [Node("More", "ContentPage", children: [list])]),
        ]));

        var rows = driver.FindElements(Locator.ByControlType("ListItem"));

        Assert.Equal(["Dashboard", "Settings", "Developer"], rows.Select(row => row.FindElements(Locator.ByControlType("text")).Single().Text));
        var developer = driver.FindElements(Locator.ByText("Developer")).Single();
        Assert.True(developer.Visible);
        Assert.True(developer.Enabled);
    }

    [Fact]
    public void VirtualizedList_TryFindByScrolling_StepsToAnUnrealizedRow()
    {
        // A list whose long header fills the screen: its 30 items are realized only once scrolled to.
        static List<ElementInfo> Page(int? top) =>
        [
            Node("w", "Window", visible: false, enabled: false, children:
            [
                Node("Inspector", "ContentPage", children:
                [
                    Placed(Node("rights_list", "CollectionView", automationId: "rights_list", children: top is not { } first
                        ? [Placed(Node("Header_h", "VerticalStackLayout"), 150, 740)]
                        : [.. Enumerable.Range(first, 10).Select(k => Placed(Node($"right_{k}", "Label", text: $"Right {k}", automationId: $"right_{k}"), 150 + (k - first) * 70, 70))]),
                        150, 740),
                ]),
            ]),
        ];
        var agent = new FakeAgent(Page(null)) { ScrolledTo = index => Page(Math.Min(index, 20)) };
        agent.Properties["rights_list.ItemsSource.Count"] = "30";
        var list = Driver(agent).FindElements(Locator.ByAutomationId("rights_list")).Single();

        var row = list.TryFindByScrolling(Locator.ByAutomationId("right_17"));

        Assert.Equal("Right 17", row?.Text);
        Assert.Null(list.TryFindByScrolling(Locator.ByAutomationId("right_99")));
    }

    [Fact]
    public void RecycledRows_ShowingOtherItems_CountAsAMove()
    {
        // The platform recycles its row containers: after a scroll the same containers show other items.
        static List<ElementInfo> Page(int first) =>
        [
            Node("w", "Window", visible: false, enabled: false, children:
            [
                Node("Timeline", "ContentPage", children:
                [
                    Placed(Node("rows", "CollectionView", automationId: "rows", children:
                        [.. Enumerable.Range(0, 5).Select(slot => Placed(Node($"row_{slot}", "Grid", children:
                            [Node($"title_{slot}", "Label", text: $"Employee {first + slot}")]), 150 + slot * 70, 70))]),
                        150, 350),
                ]),
            ]),
        ];
        var agent = new FakeAgent(Page(0)) { ScrolledTo = index => Page(index) };
        agent.Properties["rows.ItemsSource.Count"] = "60";
        var list = (DevFlowMauiElement)Driver(agent).FindElements(Locator.ByAutomationId("rows")).Single();

        Assert.Equal(ScrollStep.Moved, list.ScrollTowards(5));
    }

    [Fact]
    public void GroupedListInAWrapper_WithItsGroupsCollapsed_IsPagedToAGroupHeader()
    {
        // Every group collapsed: no items to scroll to, and the second header lies below a long list header.
        static List<ElementInfo> Page(bool scrolled) =>
        [
            Node("w", "Window", visible: false, enabled: false, children:
            [
                // A paging list wraps its CollectionView, so the page object's scroller is the wrapper.
                Placed(Node("chapters", "PageableGroupedCollectionView", automationId: "chapters", children:
                [
                    Placed(Node("list_l", "CollectionView", children: scrolled
                        ? [Placed(Node("Chapter_2", "Grid", automationId: "Chapter_2"), 300, 80)]
                        : [Placed(Node("Header_h", "VerticalStackLayout"), 150, 740)]),
                        150, 740),
                ]), 150, 740),
            ]),
        ];
        var agent = new FakeAgent(Page(false));
        agent.Properties["list_l.IsGrouped"] = "True";
        agent.Properties["list_l.ItemsSource.Count"] = "0";
        var offset = 0.0;
        var scrolls = 0;
        agent.ScrolledBy = distance =>
        {
            Assert.True(++scrolls < 100, "paging did not stop at the end of the list");
            var before = offset;
            offset = Math.Clamp(offset + distance, 0, 1200);
            agent.Windows = Page(offset > 500);

            // iOS reports a rounding residue, not zero, when the list is already at its end.
            return offset == before && distance > 0 ? 2.8e-14 : offset - before;
        };
        var list = Driver(agent).FindElements(Locator.ByAutomationId("chapters")).Single();

        Assert.NotNull(list.TryFindByScrolling(Locator.ByAutomationId("Chapter_2")));
        Assert.Null(list.TryFindByScrolling(Locator.ByAutomationId("Chapter_9")));
    }

    [Fact]
    public void ListInAWrapper_StepsDownThroughTheListsOwnScroller()
    {
        // The wrapper does not scroll, so its first child never moves: only the native scroller's answer tells.
        static List<ElementInfo> Page(bool scrolled) =>
        [
            Node("w", "Window", visible: false, enabled: false, children:
            [
                Placed(Node("hits", "PageableCollectionView", automationId: "hits", children:
                [
                    Placed(Node("refresh", "RefreshView", children:
                    [
                        Placed(Node("list_l", "CollectionView", children: scrolled
                            ? [Placed(Node("Row_9", "Grid", automationId: "Row_9"), 300, 80)]
                            : [Placed(Node("Row_1", "Grid", automationId: "Row_1"), 300, 80)]),
                            150, 740),
                    ]), 150, 740),
                ]), 150, 740),
            ]),
        ];
        var agent = new FakeAgent(Page(false));
        var offset = 0.0;
        agent.ScrolledBy = distance =>
        {
            var before = offset;
            offset = Math.Clamp(offset + distance, 0, 500);
            agent.Windows = Page(offset > 0);
            return offset - before;
        };
        var list = Driver(agent).FindElements(Locator.ByAutomationId("hits")).Single();

        Assert.Equal(ScrollStep.Moved, list.ScrollContent(1));
        Assert.Equal(ScrollStep.NotMoved, list.ScrollContent(1));
    }

    [Fact]
    public void ListRowElement_WhenItsContainerShowsAnotherItem_IsStale()
    {
        var agent = new FakeAgent(ListPage(("Row 1", 415), ("Row 2", 475)));
        var driver = Driver(agent);
        var label = driver.FindElements(Locator.ByText("Row 1")).Single();

        // The same container, recycled for another item as the list scrolled.
        agent.Windows = ListPage(("Row 9", 415), ("Row 2", 475));
        driver.Refresh();

        Assert.False(label.Visible);
        Assert.Throws<StaleElementException>(() => label.Text);
    }

    [Fact]
    public void ListRowElement_WhoseRowChangedBeforeATap_ReportsTheTapNotDone()
    {
        var agent = new FakeAgent(ListPage(("Row 1", 415), ("Row 2", 475)));
        var driver = Driver(agent);
        var label = driver.FindElements(Locator.ByText("Row 1")).Single();

        // The list reloaded after the element was found: a not-ready report makes the call find it again.
        agent.Windows = ListPage(("Row 9", 415), ("Row 2", 475));
        driver.Refresh();

        Assert.Throws<ElementNotReadyException>(() => label.PerformGesture(MauiGesture.Tap));
        Assert.Empty(agent.Calls);
    }

    [Fact]
    public void NestedScrollView_ScrolledToItsEnd_ShowsItsContentAtTheEnd()
    {
        // A ScrollView 120 high around 200 of content, inside the page's ScrollView: the agent would
        // spend an amount on the page's, so the inner one is moved by showing a child.
        var agent = new FakeAgent(NestedScroller());
        agent.Properties["Inner.Height"] = "120";
        agent.Properties["Inner.ContentSize.Height"] = "200";
        agent.Properties["Inner.ScrollY"] = "0";
        var inner = Driver(agent).FindElements(Locator.ByAutomationId("Inner")).Single();

        inner.SetVerticalScrollPercent(100);

        Assert.Equal(["scroll InnerContent End"], agent.Calls);
    }

    [Fact]
    public void OutermostScrollView_IsScrolledByTheDistance()
    {
        var agent = new FakeAgent(NestedScroller());
        agent.Properties["Outer.Height"] = "500";
        agent.Properties["Outer.ContentSize.Height"] = "900";
        agent.Properties["Outer.ScrollY"] = "100";
        var outer = Driver(agent).FindElements(Locator.ByAutomationId("Outer")).Single();

        outer.SetVerticalScrollPercent(50);

        Assert.Equal(["scroll Outer 100"], agent.Calls);
    }

    [Fact]
    public void ShellPage_UnderShellsInvisibleStructure_IsFoundAndEnabled_ALeftTabsPageIsNot()
    {
        var driver = Driver(new FakeAgent(ShellApp()));

        var button = Assert.Single(driver.FindElements(Locator.ByAutomationId("HomeButton")));
        Assert.True(button.Enabled);
        Assert.Empty(driver.FindElements(Locator.ByAutomationId("ControlsButton")));

        // The flyout item's template repeats its id; the agent's own FlyoutItem node stands for it.
        Assert.Equal(["FlyoutItem"], driver.FindElements(Locator.ByAutomationId("ShellMainItem")).Select(e => e.TagName));
    }

    [Fact]
    public void ShellChrome_FindsTheAgentsTabsAndFlyoutItems_UnderTheShell()
    {
        var driver = Driver(new FakeAgent(ShellApp()));
        var shell = driver.FindElements(Locator.ByAutomationId("AppShell")).Single();

        var host = Assert.Single(shell.FindElements(driver.ShellChrome.TabHost));
        Assert.Equal(["Home", "Controls"], host.FindElements(driver.ShellChrome.Tab).Select(tab => tab.Text));
        Assert.Equal(["Main"], host.FindElements(driver.ShellChrome.FlyoutItem).Select(item => item.Text));
    }

    [Fact]
    public void InvokeMenuItem_GoesThroughTheAppsBridge()
    {
        var agent = new FakeAgent(Stack());
        agent.Bridge["- InvokeMenuItem"] = new BridgeAnswer(true, true, 0, string.Empty, 0, string.Empty);

        Driver(agent).InvokeMenuItem("PageMenuFileNew");

        Assert.Contains("bridge - InvokeMenuItem PageMenuFileNew", agent.Calls);
    }

    [Fact]
    public void InvokeMenuItem_WithoutABridge_HasNoRoute()
    {
        var driver = Driver(new FakeAgent(Stack()));

        Assert.Throws<RouteUnavailableException>(() => driver.InvokeMenuItem("PageMenuFileNew"));
    }

    [Fact]
    public void ReadState_TakesTheAppsAnswerFirst()
    {
        var agent = new FakeAgent(Stack());
        agent.Bridge["NameEntry GetState"] = new BridgeAnswer(true, true, 0, "2\nOne\nTwo", 0, string.Empty);
        var entry = Driver(agent).FindElements(Locator.ByAutomationId("NameEntry")).Single();

        Assert.Equal("2\nOne\nTwo", entry.ReadState("Items"));
    }

    [Fact]
    public void ClearFocus_WithoutTheUnfocusVerb_HasNoRoute()
    {
        var entry = Driver(new FakeAgent(Stack())).FindElements(Locator.ByAutomationId("NameEntry")).Single();

        Assert.Throws<RouteUnavailableException>(entry.ClearFocus);
    }

    [Fact]
    public void LongPress_OnAPlatformBehavior_RunsItsLongPressCommand()
    {
        var agent = new FakeAgent(Stack());
        agent.Bridge["NameEntry LongPressBehavior"] = new BridgeAnswer(true, true, 0, string.Empty, 0, string.Empty);
        var entry = Driver(agent).FindElements(Locator.ByAutomationId("NameEntry")).Single();

        entry.LongPress();

        Assert.Contains("bridge NameEntry LongPressBehavior", agent.Calls);
        Assert.DoesNotContain(agent.Calls, call => call.StartsWith("longpress", StringComparison.Ordinal));
    }

    [Fact]
    public void Submit_RaisesTheAppsSubmitVerb()
    {
        var agent = new FakeAgent(Stack());
        agent.Bridge["NameEntry Submit"] = new BridgeAnswer(true, true, 0, string.Empty, 0, string.Empty);
        var entry = Driver(agent).FindElements(Locator.ByAutomationId("NameEntry")).Single();

        entry.Submit();

        Assert.Contains("bridge NameEntry Submit", agent.Calls);
    }

    [Fact]
    public void Submit_WithoutTheSubmitVerb_HasNoRoute()
    {
        var entry = Driver(new FakeAgent(Stack())).FindElements(Locator.ByAutomationId("NameEntry")).Single();

        Assert.Throws<RouteUnavailableException>(entry.Submit);
    }

    [Theory]
    [InlineData("2026-11-30", false)]
    [InlineData("2026-11-29", true)]
    public void SetDate_AcceptsADateTheAppMoved_ButRaisesAClamp(string held, bool clamped)
    {
        var agent = new FakeAgent([Node("w", "Window", children: [Node("Week", "DatePicker")])]);
        agent.Properties["Week.Date"] = held;
        agent.Properties["Week.MaximumDate"] = "2026-11-29";
        var picker = Driver(agent).FindElements(Locator.ByAutomationId("Week")).Single();

        void Set() => picker.SetDate(new DateTime(2026, 12, 2));

        if (clamped)
            Assert.Throws<BruinetException>(Set);
        else
            Set();
    }

    [Fact]
    public void MediaTransport_StandsInUnderWinUIsIds_ReadingTheElementsState()
    {
        var agent = new FakeAgent(MediaPage());
        agent.Properties["Clip.CurrentState"] = "Paused";
        agent.Properties["Clip.Position"] = "00:00:03";
        agent.Properties["Clip.Duration"] = "00:00:30";
        var driver = Driver(agent);

        Assert.Equal("Play", driver.FindElements(Locator.ByAutomationId("PlayPauseButton")).Single().Name);
        Assert.Equal("0:00:03", driver.FindElements(Locator.ByAutomationId("TimeElapsedElement")).Single().Name);
        Assert.Equal("0:00:27", driver.FindElements(Locator.ByAutomationId("TimeRemainingElement")).Single().Name);
        Assert.Equal(3, driver.FindElements(Locator.ByAutomationId("ProgressSlider")).Single().RangeValue);
    }

    [Fact]
    public void MediaPlayPause_PlaysThroughTheAppsBridge()
    {
        var agent = new FakeAgent(MediaPage());
        agent.Properties["Clip.CurrentState"] = "Paused";
        agent.Bridge["Clip Media"] = new BridgeAnswer(true, true, 0, string.Empty, 0, string.Empty);

        Driver(agent).FindElements(Locator.ByAutomationId("PlayPauseButton")).Single().Click();

        Assert.Contains("bridge Clip Media Play 0", agent.Calls);
    }

    [Fact]
    public void AndroidAlert_ReadFromAScreenDump_HasTheWindowsDialogShape()
    {
        var screen = System.Xml.Linq.XDocument.Parse("""
            <hierarchy>
              <node class="android.widget.LinearLayout" resource-id="com.app:id/parentPanel" bounds="[60,800][1020,1400]">
                <node class="android.widget.TextView" resource-id="com.app:id/alertTitle" text="Confirm" bounds="[100,840][980,900]" />
                <node class="android.widget.TextView" resource-id="android:id/message" text="Proceed?" bounds="[100,920][980,980]" />
                <node class="android.widget.Button" resource-id="android:id/button2" text="No" bounds="[600,1300][780,1380]" />
                <node class="android.widget.Button" resource-id="android:id/button1" text="Yes" bounds="[800,1300][980,1380]" />
              </node>
            </hierarchy>
            """);

        var dialog = AndroidDialogs.Read(screen)!;

        Assert.Equal("Confirm", dialog.Text);
        Assert.Equal(["Text Confirm", "Text Proceed?", "Button Yes", "Button No"], dialog.Children!.Select(n => $"{n.Type} {n.Text}"));
        Assert.True(AndroidDialogs.IsDialogNode(dialog.Id));
        Assert.Equal((890, 1340), AndroidDialogs.Centre(dialog.Children![2]));
        Assert.Null(AndroidDialogs.Read(System.Xml.Linq.XDocument.Parse("<hierarchy><node class=\"x\" /></hierarchy>")));
    }

    [Fact]
    public void ListRow_PositionInSet_IsItsItemIndex_MatchedByElementId()
    {
        // The agent names the first row by its bare AutomationId and the others with their
        // Element.Id's first 8 hex digits; the app gives each Element.Id its item index.
        var agent = new FakeAgent(ListPage(("Item 8", 415), ("Item 9", 475)));
        agent.Windows[0].Children![0].Children![0].Children![0].Id = "Row";
        agent.Windows[0].Children![0].Children![0].Children![0].AutomationId = "Row";
        agent.Windows[0].Children![0].Children![0].Children![1].Id = "Row_abcdef12";
        agent.Windows[0].Children![0].Children![0].Children![1].AutomationId = "Row";
        agent.ListRows = [("abcdef12000000000000000000000000", "Row", 8), ("0123456789abcdef0123456789abcdef", "Row", 7)];
        var driver = Driver(agent);

        var rows = driver.FindElements(Locator.ByAutomationId("Row"));

        Assert.Equal([8, 9], rows.Select(row => row.PositionInSet));
    }

    [Fact]
    public void ListRow_WithItsBareAutomationId_AmongOffScreenCells_TakesTheIndexBetweenItsNeighbours()
    {
        // iOS keeps realized cells off screen, so the app lists more rows named "Row" than the tree shows.
        var agent = new FakeAgent(ListPage(("Item 5", 415), ("Item 6", 475), ("Item 7", 535)));
        var rows = agent.Windows[0].Children![0].Children![0].Children!;
        (rows[0].Id, rows[1].Id, rows[2].Id) = ("Row_aaaaaaaa", "Row", "Row_bbbbbbbb");
        foreach (var row in rows)
            row.AutomationId = "Row";
        agent.ListRows =
        [
            ("aaaaaaaa000000000000000000000000", "Row", 4),
            ("bbbbbbbb000000000000000000000000", "Row", 6),
            ("cccccccc000000000000000000000000", "Row", 20),
            ("dddddddd000000000000000000000000", "Row", 5),
        ];

        var found = Driver(agent).FindElements(Locator.ByAutomationId("Row"));

        Assert.Equal([5, 6, 7], found.Select(row => row.PositionInSet));
    }

    [Fact]
    public void GroupHeader_WithItsBareAutomationId_AndAMeasuringCopyOutsideTheTree_IsFound()
    {
        // iOS keeps a group header it made only to measure: the app lists two "Month" headers, the tree one.
        var agent = new FakeAgent(ListPage(("Item 1", 415), ("October", 475)));
        var rows = agent.Windows[0].Children![0].Children![0].Children!;
        (rows[0].Id, rows[1].Id) = ("Row_aaaaaaaa", "Month");
        (rows[0].AutomationId, rows[1].AutomationId) = ("Row", "Month");
        agent.ListRows =
        [
            ("aaaaaaaa000000000000000000000000", "Row", 0),
            ("bbbbbbbb000000000000000000000000", "Month", -1),
            ("cccccccc000000000000000000000000", "Month", -1),
        ];

        Assert.Single(Driver(agent).FindElements(Locator.ByAutomationId("Month")));
    }

    [Fact]
    public void GroupHeader_WithItsBareAutomationId_IsFound_WhenACopyWithoutBoundsHoldsARemovedGroup()
    {
        // After a search iOS keeps the old "Month" header without bounds; the tree leaves it out, but it
        // still claims the row the app lists for it, a group no longer in the list.
        var agent = new FakeAgent(ListPage(("October", 431), ("Old October", 0), ("Item 1", 475)));
        var rows = agent.Windows[0].Children![0].Children![0].Children!;
        (rows[0].Id, rows[1].Id, rows[2].Id) = ("Month", "Month_bbbbbbbb", "Row");
        (rows[0].AutomationId, rows[1].AutomationId, rows[2].AutomationId) = ("Month", "Month", "Row");
        rows[1].WindowBounds = null;
        agent.ListRows =
        [
            ("aaaaaaaa000000000000000000000000", "Month", -1),
            ("bbbbbbbb000000000000000000000000", "Month", -2),
            ("cccccccc000000000000000000000000", "Row", 0),
        ];

        Assert.Single(Driver(agent).FindElements(Locator.ByAutomationId("Month")));
    }

    [Fact]
    public void GroupHeader_WhoseAutomationIdEndsInADate_IsFound_ByItsBareAutomationId()
    {
        // "Week_20261123" ends in '_' and 8 hex digits, as an id the agent makes for a repeated AutomationId.
        var agent = new FakeAgent(ListPage(("Week", 431), ("Old week", 0), ("Item 1", 475)));
        var rows = agent.Windows[0].Children![0].Children![0].Children!;
        (rows[0].Id, rows[1].Id, rows[2].Id) = ("Week_20261123", "Week_20261123_bbbbbbbb", "Row");
        (rows[0].AutomationId, rows[1].AutomationId, rows[2].AutomationId) = ("Week_20261123", "Week_20261123", "Row");
        rows[1].WindowBounds = null;
        agent.ListRows =
        [
            ("aaaaaaaa000000000000000000000000", "Week_20261123", -1),
            ("bbbbbbbb000000000000000000000000", "Week_20261123", -2),
            ("cccccccc000000000000000000000000", "Row", 0),
        ];

        Assert.Single(Driver(agent).FindElements(Locator.ByAutomationId("Week_20261123")));
    }

    [Fact]
    public void EntrySubclass_IsAnEntry_ByItsPlatformTextField()
    {
        var entry = Placed(Node("PromptField", "BorderlessEntry", text: "12.5"), 100);
        entry.NativeType = "Microsoft.Maui.Platform.MauiTextField";
        var agent = new FakeAgent(
        [
            Node("w", "Window", visible: false, enabled: false, children:
            [
                Placed(Node("Page", "ContentPage", children: [entry, Placed(Node("Title", "Label", text: "Amount"), 50)]), 0, 800),
            ]),
        ]);

        Assert.Equal("PromptField", Driver(agent).FindElements(Locator.ByControlType("entry")).Single().AutomationId);
    }

    [Fact]
    public void ActiveDialog_IsThePopupOnTop_WhenNoAlertIsOpen()
    {
        // A Mopups sheet sits in the window beside the page, as a modal page does; the bridge names it.
        var agent = new FakeAgent(
        [
            Node("w", "Window", visible: false, enabled: false, children:
            [
                Placed(Node("Page", "ContentPage", children: [Placed(Node("Title", "Label", text: "Hours"), 0)]), 0, 800),
                Placed(Node("aaaaaaaaaaaa", "DrawerView", children: [Placed(Node("Option", "Label", text: "Equipment"), 700)]), 600, 200),
            ]),
        ]);
        agent.Windows[0].Children![1].AutomationId = null;
        var app = new DevFlowMauiElement(Driver(agent), null);
        Assert.Null(app.TryFindActiveDialog());

        agent.PopupIds = ["aaaaaaaaaaaa00000000000000000000"];

        Assert.Equal("Equipment", app.TryFindActiveDialog()!.FindElements(Locator.ByText("Equipment")).Single().Text);
    }

    [Fact]
    public void Name_IsTheSemanticDescription_OfTheElementItsIdNames()
    {
        // The agent reads no attached property; the bridge gives each "Row" its description by Element.Id,
        // including a cell iOS keeps off screen, which no node claims.
        var agent = new FakeAgent(ListPage(("5", 415), ("2", 475)));
        var rows = agent.Windows[0].Children![0].Children![0].Children!;
        (rows[0].Id, rows[1].Id) = ("Row", "Row_bbbbbbbb");
        foreach (var row in rows)
            row.AutomationId = "Row";
        agent.SemanticList =
        [
            ("bbbbbbbb000000000000000000000000", "Tue, 2", null),
            ("aaaaaaaa000000000000000000000000", "Mon, 5", "Opens the day"),
        ];

        var found = Driver(agent).FindElements(Locator.ByAutomationId("Row"));

        Assert.Equal(["Mon, 5", "Tue, 2"], found.Select(row => row.GetAttribute("Name")));
        Assert.Equal("Opens the day", found[0].GetAttribute("HelpText"));
    }

    [Fact]
    public void IosAlert_ReadFromTheBridge_HasTheWindowsDialogShape()
    {
        var dialog = IosDialogs.Read("""
            {"open":true,"title":"Name","message":"Who?","hasField":true,"field":"Ann","buttons":["OK","Cancel"],
             "x":20,"y":300,"width":270,"height":180}
            """)!;

        Assert.Equal("Name", dialog.Text);
        Assert.Equal(["Text Name", "Text Who?", "Edit Ann", "Button OK", "Button Cancel"], dialog.Children!.Select(n => $"{n.Type} {n.Text}"));
        Assert.True(IosDialogs.IsDialogNode(dialog.Children![3].Id));
        Assert.Null(IosDialogs.Read("""{"open":false}"""));
    }

    private static DevFlowMauiDriver Driver(FakeAgent agent) => new(agent, MauiPlatform.Windows);

    // A page with one MediaElement, whose transport controls the agent's tree does not show.
    private static List<ElementInfo> MediaPage() =>
    [
        Node("w", "Window", visible: false, enabled: false, children:
        [
            Node("MediaPage", "ContentPage", children: [Placed(Node("Clip", "MediaElement"), 140, 120)]),
        ]),
    ];

    // A Shell as the agent shows it: its structure reported invisible and disabled, the Home tab's
    // page on screen, the Controls tab's page left (no height), and the agent's own chrome nodes.
    private static List<ElementInfo> ShellApp() =>
    [
        Node("w", "Window", visible: false, enabled: false, children:
        [
            Placed(Node("AppShell", "AppShell", children:
            [
                Shell("Main", "FlyoutItem", children:
                [
                    Shell("Home", "Tab", children:
                    [
                        Shell("", "ShellContent", children:
                        [
                            Placed(Node("HomePage", "HomePage", children: [Placed(Node("HomeButton", "Button", text: "Go"), 100)]), 80, 520),
                        ]),
                    ]),
                    Shell("Controls", "Tab", children:
                    [
                        Shell("", "ShellContent", children:
                        [
                            Placed(Node("ControlsPage", "ControlsPage", children: [Node("ControlsButton", "Button", text: "Go")]), 80, 0),
                        ]),
                    ]),
                    Node("ShellMainItem", "Grid", children: [Node("MainLabel", "Label", text: "Main")]),
                ]),
                Node("Tab_home", "Tab", text: "Home", automationId: "ShellHomeTab", synthetic: true),
                Node("Tab_controls", "Tab", text: "Controls", automationId: "ShellControlsTab", synthetic: true),
                Node("FlyoutItem_main", "FlyoutItem", text: "Main", automationId: "ShellMainItem", synthetic: true),
            ]), 0, 650),
        ]),
    ];

    private static ElementInfo Shell(string title, string type, List<ElementInfo> children)
        => Node($"{type}_{title}_s", type, text: title, visible: false, enabled: false, children: children);

    // The page's ScrollView around an inner one whose content (at window Y 300) holds two labels.
    private static List<ElementInfo> NestedScroller() =>
    [
        Node("w", "Window", visible: false, enabled: false, children:
        [
            Node("ScrollPage", "ContentPage", children:
            [
                Placed(Node("Outer", "ScrollView", children:
                [
                    Placed(Node("Inner", "ScrollView", children:
                    [
                        Placed(Node("InnerContent", "VerticalStackLayout", children:
                        [
                            Placed(Node("First", "Label", text: "First"), 300, 20),
                            Placed(Node("Last", "Label", text: "Last"), 480, 20),
                        ]), 300, 200),
                    ]), 300, 120),
                ]), 0, 500),
            ]),
        ]),
    ];

    // A page with one CollectionView whose rows (containers c0, c1, ...) each hold a label, at the given window Y.
    private static List<ElementInfo> ListPage(params (string Text, double Y)[] rows) =>
    [
        Node("w", "Window", visible: false, enabled: false, children:
        [
            Node("ListPage", "ContentPage", children:
            [
                Placed(Node("Products", "CollectionView", children:
                [
                    .. rows.Select((row, index) => Placed(
                        Node($"Row_c{index}", "Grid", children: [Placed(Node($"Label_c{index}", "Label", text: row.Text), row.Y)]),
                        row.Y)),
                ]), 415, 320),
            ]),
        ]),
    ];

    private static ElementInfo Placed(ElementInfo node, double y, double height = 60)
    {
        node.WindowBounds = new BoundsInfo { X = 20, Y = y, Width = 400, Height = height };
        return node;
    }

    // A NavigationPage with the hub under the Buttons page, as the sample app's tree is after one push.
    private static List<ElementInfo> Stack() =>
    [
        Node("w", "Window", visible: false, enabled: false, children:
        [
            Node("nav", "NavigationPage", children:
            [
                Node("NavBarTitle_nav", "NavBarTitle", text: "Buttons", synthetic: true),
                Node("BackButton_nav", "BackButton", automationId: "BackButton", synthetic: true),
                Node("PageHub", "HubPage", children: [Node("Open_Buttons", "Button", text: "Buttons")]),
                Node("ButtonsTestPage", "ButtonsPage", children:
                [
                    Node("ButtonsLayout", "VerticalStackLayout", children:
                    [
                        Node("PrimaryButton", "Button", text: "Primary"),
                        Node("DisabledButton", "Button", text: "Off", enabled: false),
                        Node("NameEntry", "Entry", text: "Ada"),
                        Node("HiddenLayout", "Grid", visible: false, children: [Node("HiddenLabel", "Label", text: "Secret")]),
                    ]),
                ]),
            ]),
        ]),
    ];

    private static ElementInfo Node(
        string id, string type, string? text = null, string? automationId = null, bool visible = true, bool enabled = true,
        bool synthetic = false, List<ElementInfo>? children = null)
        => new()
        {
            Id = id,
            Type = type,
            FullType = (synthetic ? "Microsoft.Maui.DevFlow.Agent.Core." : "Microsoft.Maui.Controls.") + type,
            AutomationId = automationId ?? (id.Contains('_', StringComparison.Ordinal) || id is "w" or "nav" ? null : id),
            Text = text,
            IsVisible = visible,
            IsEnabled = enabled,
            CaptureEpoch = 7,
            Children = children,
        };

    private sealed class FakeAgent(List<ElementInfo> windows) : IDevFlowAgent
    {
        public List<ElementInfo> Windows { get; set; } = windows;

        public List<string> Calls { get; } = [];

        public AgentStatus? Status() => new() { Running = true };

        public int TreeReads { get; private set; }

        /// <summary>How long a tree read takes, as the app's UI thread spends it on the walk.</summary>
        public TimeSpan TreeTakes { get; set; }

        public long LastReadStarted { get; private set; }

        public IReadOnlyList<ElementInfo> Tree(bool includeNative)
        {
            TreeReads++;
            LastReadStarted = Stopwatch.GetTimestamp();
            if (TreeTakes > TimeSpan.Zero)
                Thread.Sleep(TreeTakes);
            return Windows;
        }

        public IReadOnlyList<string> QueryCss(string selector) => [];

        public bool Tap(ElementInfo element) => Record($"tap {element.Id}@{element.CaptureEpoch}");

        public bool Fill(ElementInfo element, string text) => Record($"fill {element.Id} '{text}'");

        public bool Clear(ElementInfo element) => Record($"clear {element.Id}");

        public bool Focus(ElementInfo element) => Record($"focus {element.Id}");

        public bool Gesture(ElementInfo element, string type, string? direction = null, double? distance = null, int? durationMs = null)
            => Record($"{type} {element.Id} {direction} {distance}");

        /// <summary>What the list shows once scrolled to an item, when the test models it.</summary>
        public Func<int, List<ElementInfo>>? ScrolledTo { get; set; }

        public bool Scroll(ElementInfo? element, double deltaX, double deltaY, int? itemIndex = null, string? position = null)
        {
            if (itemIndex is { } index && ScrolledTo is { } scrolled)
                Windows = scrolled(index);
            return Record($"scroll {element?.Id} {position ?? deltaY.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        }

        public bool Navigate(string route) => Record($"navigate {route}");

        public bool Back() => Record("back");

        public Dictionary<string, string> Properties { get; } = [];

        public string? GetProperty(string elementId, string name) => Properties.GetValueOrDefault($"{elementId}.{name}");

        public bool SetProperty(ElementInfo element, string name, string value) => Record($"set {element.Id}.{name}={value}");

        public byte[] Screenshot(string? elementId = null) => [];

        public void ReleaseLease()
        {
        }

        /// <summary>What the app's bridge answers, by "automationId verb" ("- verb" anywhere); none declares by default.</summary>
        public Dictionary<string, BridgeAnswer> Bridge { get; } = [];

        public BridgeAnswer TapBehavior(string? automationId, string? idPrefix, IReadOnlyList<string> exclude, bool longPress = false)
            => Answer(automationId, longPress ? "LongPressBehavior" : "TapBehavior", string.Empty);

        public BridgeAnswer BridgeInvoke(string? automationId, string verb, int arg1 = 0, int arg2 = 0)
            => Answer(automationId, verb, $"{arg1},{arg2}");

        public BridgeAnswer BridgeExchange(string? automationId, string verb, string argument = "")
            => Answer(automationId, verb, argument);

        public List<string>? PopupIds { get; set; }

        public IReadOnlyList<string>? Popups() => PopupIds;

        public bool BridgeDeclares(string? automationId, string verb) => Bridge.ContainsKey($"{automationId ?? "-"} {verb}");

        public List<(string ElementId, string? AutomationId, int Index)>? ListRows { get; set; }

        public IReadOnlyList<(string ElementId, string? AutomationId, int Index)>? Rows(string listAutomationId) => ListRows;

        public List<(string ElementId, string? Description, string? Hint)>? SemanticList { get; set; }

        public IReadOnlyList<(string ElementId, string? Description, string? Hint)>? Semantics(string automationId) => SemanticList;

        /// <summary>How the list's native scroller moves by an amount, when the test models it; answers the distance moved.</summary>
        public Func<double, double>? ScrolledBy { get; set; }

        public BridgeAnswer ScrollBy(string listAutomationId, double distance)
            => ScrolledBy is { } scroll
                ? new BridgeAnswer(true, true, 0, scroll(distance).ToString(System.Globalization.CultureInfo.InvariantCulture), 0, string.Empty)
                : BridgeAnswer.None("no scroll-by route");

        public BridgeAnswer Media(string automationId, string action, double seconds = 0)
            => Answer(automationId, "Media", $"{action} {seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}");

        private BridgeAnswer Answer(string? automationId, string verb, string argument)
        {
            if (!Bridge.TryGetValue($"{automationId ?? "-"} {verb}", out var answer))
                return BridgeAnswer.None("no bridge");
            Calls.Add($"bridge {automationId ?? "-"} {verb} {argument}".TrimEnd());
            return answer;
        }

        public void Dispose()
        {
        }

        private bool Record(string call)
        {
            Calls.Add(call);
            return true;
        }
    }
}

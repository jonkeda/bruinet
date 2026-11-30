using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Bruinet.Samples.Wpf.App.Features.Shell.ViewModels;

namespace Bruinet.Samples.Wpf.App.Features.Shell.Views;

/// <summary>
/// Interaction logic for ShellWindow.xaml
/// </summary>
public partial class ShellWindow : Window
{
    public ShellWindow()
    {
        InitializeComponent();
        DataContext = new ShellViewModel(App.NavigationService);
        MainWindowNumber.Text = $"Main window {_generation}";
    }

    private static int _generation = 1;

    /// <summary>
    /// Opens a second top-level window with no owner, as a tool window or a second document window
    /// is: UI Automation shows it beside the main window, not inside it.
    /// </summary>
    private void OpenToolWindow(object sender, RoutedEventArgs e)
    {
        var text = new TextBlock { Text = "A window of its own", Margin = new Thickness(16) };
        AutomationProperties.SetAutomationId(text, "ToolWindowText");
        var close = new Button { Content = "Close", Margin = new Thickness(16), HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetAutomationId(close, "ToolWindowCloseButton");
        var panel = new StackPanel();
        panel.Children.Add(text);
        panel.Children.Add(close);
        var tool = new Window { Title = "Tool", Width = 320, Height = 180, Content = panel, ShowActivated = false };
        AutomationProperties.SetAutomationId(tool, "ToolWindow");
        close.Click += (_, _) => tool.Close();
        tool.Show();
    }

    /// <summary>
    /// Replaces the main window by a new one and closes this one, as an app does that goes from a
    /// start window to its real window. The new window says which it is ("Main window 2").
    /// </summary>
    private void ReplaceMainWindow(object sender, RoutedEventArgs e)
    {
        _generation++;
        var next = new ShellWindow { ShowActivated = false };
        AutomationProperties.SetAutomationId(next, $"ShellWindow{_generation}");
        Application.Current.MainWindow = next;
        next.Show();
        Close();
    }
}

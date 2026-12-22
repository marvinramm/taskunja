using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Taskunja.App.Controls;
using Taskunja.App.Services;

namespace Taskunja.App.Views;

/// <summary>Small window for adding a task from anywhere (global shortcut, tray, "taskunja --quick-add").</summary>
public sealed class QuickAddWindow : Window
{
    private readonly QuickAddBox _box = new();
    private readonly TextBlock _confirmation = Ui.Text("").Res(TextBlock.ForegroundProperty, "Success");
    private bool _closeForReal;

    public QuickAddWindow()
    {
        Title = L.S("new_task");
        Icon = MainWindow.LoadIcon();
        Width = 620;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        Topmost = true;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = new Border
        {
            Padding = new Thickness(18, 14, 18, 18), MinHeight = 120,
            Child = Ui.Col(10, Ui.Row(10, new Image { Source = MainWindow.LoadLogo(), Width = 20, Height = 20 }, Ui.Text(L.S("new_task"), "strong"), _confirmation), _box),
        };
        _box.Created += _ =>
        {
            _confirmation.Text = "✓ " + L.S("task_created");
            Ui.After(TimeSpan.FromMilliseconds(700), Hide);
        };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Hide(); };
        Closing += (_, e) =>
        {
            if (_closeForReal) return;
            e.Cancel = true;
            Hide();
        };
    }

    public void Open()
    {
        _confirmation.Text = "";
        Show();
        Activate();
        _box.FocusInput("");
    }

    public void CloseForReal()
    {
        _closeForReal = true;
        Close();
    }
}

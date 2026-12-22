using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Taskunja.App.Services;

namespace Taskunja.App.Controls;

/// <summary>Modal question inside the main window (works the same on every window manager).</summary>
public sealed class DialogHost : Panel
{
    private TaskCompletionSource<bool>? _result;
    private IInputElement? _focusBefore;

    public bool IsOpen => _result is not null;

    public DialogHost()
    {
        IsVisible = false;
        Background = new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0));
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { Close(false); e.Handled = true; }
            else if (e.Key == Key.Enter && e.Source is TextBox { AcceptsReturn: false }) { Close(true); e.Handled = true; }
        };
    }

    /// <returns>true when the user confirmed.</returns>
    public Task<bool> ShowAsync(string title, Control content, string primary, bool danger = false)
    {
        Close(false);
        _result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _focusBefore = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();

        var ok = Ui.Button(primary, () => Close(true), "accent");
        var cancel = Ui.Button(L.S("cancel"), () => Close(false));
        ok.HorizontalAlignment = cancel.HorizontalAlignment = HorizontalAlignment.Stretch;
        ok.HorizontalContentAlignment = cancel.HorizontalContentAlignment = HorizontalAlignment.Center;
        var card = new Border
        {
            Width = 460, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(24, 20), CornerRadius = new CornerRadius(12),
            Child = Ui.Col(16, Ui.Wrapped(title, "h2"), content, Ui.Columns("*,*", 10, ok, cancel)),
        }.Cls("card");
        Children.Clear();
        Children.Add(card);
        IsVisible = true;
        // Dangerous questions start on "Cancel".
        Dispatcher.UIThread.Post(() => (FindInput(content) ?? (danger ? cancel : ok)).Focus(NavigationMethod.Tab), DispatcherPriority.Loaded);
        return _result.Task;
    }

    public Task<bool> ConfirmAsync(string title, string text, string primary) => ShowAsync(title, Ui.Wrapped(text), primary, danger: true);

    /// <summary>Asks for one line of text; null when cancelled or empty.</summary>
    public async Task<string?> PromptAsync(string title, Control field, TextBox input, string primary) =>
        await ShowAsync(title, field, primary) && !string.IsNullOrWhiteSpace(input.Text) ? input.Text.Trim() : null;

    private static Control? FindInput(Control c) => c is TextBox ? c : c is Panel p ? p.Children.Select(FindInput).FirstOrDefault(x => x is not null) : null;

    internal void Close(bool ok)
    {
        if (_result is not { } result) return;
        _result = null;
        IsVisible = false;
        Children.Clear();
        _focusBefore?.Focus();
        result.TrySetResult(ok);
    }
}

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Threading;
using Taskunja.App.Services;
using Taskunja.App.ViewModels;

namespace Taskunja.App.Controls;

/// <summary>Vector icon (20 px grid) in the current text color.</summary>
public sealed class Icon : Control
{
    private static readonly Dictionary<string, Geometry> Cache = [];

    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<Icon>();
    public static readonly StyledProperty<string> KindProperty = AvaloniaProperty.Register<Icon, string>(nameof(Kind), "");

    static Icon() => AffectsRender<Icon>(ForegroundProperty, KindProperty);

    public Icon() { }

    public Icon(string kind, double size = 16)
    {
        Kind = kind;
        Width = Height = size;
        VerticalAlignment = VerticalAlignment.Center;
    }

    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    public string Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }

    public override void Render(DrawingContext context)
    {
        if (!IconData.Paths.TryGetValue(Kind, out var data)) return;
        if (!Cache.TryGetValue(Kind, out var geometry)) Cache[Kind] = geometry = Geometry.Parse("F1 " + data);
        using (context.PushTransform(Matrix.CreateScale(Bounds.Width / 20, Bounds.Height / 20)))
            context.DrawGeometry(Foreground, null, geometry);
    }
}

/// <summary>Small helpers for views that are built in code.</summary>
public static class Ui
{
    public static readonly Color StarColor = Color.FromRgb(0xFF, 0xB3, 0x00);

    public static T Cls<T>(this T control, params string[] classes) where T : StyledElement
    {
        control.Classes.AddRange(classes);
        return control;
    }

    /// <summary>Binds a property to a theme resource.</summary>
    public static T Res<T>(this T control, AvaloniaProperty property, string key) where T : AvaloniaObject
    {
        control[!property] = new DynamicResourceExtension(key);
        return control;
    }

    public static T At<T>(this T control, int column = 0, int row = 0, int columnSpan = 1) where T : Control
    {
        Grid.SetColumn(control, column);
        Grid.SetRow(control, row);
        Grid.SetColumnSpan(control, columnSpan);
        return control;
    }

    public static T Tip<T>(this T control, string text) where T : Control
    {
        ToolTip.SetTip(control, text);
        AutomationProperties.SetName(control, text);
        return control;
    }

    public static TextBlock Text(string text, params string[] classes) =>
        new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center }.Cls(classes);

    public static TextBlock Wrapped(string text, params string[] classes)
    {
        var t = Text(text, classes);
        t.TextWrapping = TextWrapping.Wrap;
        return t;
    }

    public static StackPanel Row(double spacing, params Control[] children)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
        p.Children.AddRange(children);
        return p;
    }

    public static StackPanel Col(double spacing, params Control[] children)
    {
        var p = new StackPanel { Spacing = spacing };
        p.Children.AddRange(children);
        return p;
    }

    public static Grid Columns(string definitions, double spacing, params Control[] children)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(definitions), ColumnSpacing = spacing };
        for (var i = 0; i < children.Length; i++)
        {
            Grid.SetColumn(children[i], i);
            g.Children.Add(children[i]);
        }
        return g;
    }

    /// <summary>Label above an input.</summary>
    public static StackPanel Field(string label, Control input)
    {
        AutomationProperties.SetName(input, label);
        return Col(4, Text(label), input);
    }

    public static Button IconButton(string icon, string tip, Action click, double size = 16)
    {
        var b = new Button { Content = new Icon(icon, size) }.Cls("flat").Tip(tip);
        b.Click += (_, _) => click();
        return b;
    }

    public static Button Button(string text, Action click, params string[] classes)
    {
        var b = new Button { Content = text }.Cls(classes);
        b.Click += (_, _) => click();
        return b;
    }

    public static MenuItem Item(string text, string icon, Action click)
    {
        var item = new MenuItem { Header = text.Replace("_", "__"), Icon = new Icon(icon) };
        item.Click += (_, _) => click();
        return item;
    }

    public static Ellipse Dot(IBrush? fill, double size = 9) => new() { Width = size, Height = size, Fill = fill, VerticalAlignment = VerticalAlignment.Center };

    public static StackPanel IconText(string icon, string text, IBrush brush, double size = 13) =>
        Row(4, new Icon(icon, size) { Foreground = brush }, new TextBlock { Text = text, FontSize = 12, Foreground = brush, VerticalAlignment = VerticalAlignment.Center });

    public static Border LabelChip(string title, string hex)
    {
        var color = Palette.Parse(hex) ?? Palette.NeutralLabel;
        return new Border
        {
            Background = Palette.Brush(Color.FromArgb(40, color.R, color.G, color.B)),
            CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 0, 6, 1), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = title, FontSize = 11, Foreground = Palette.Brush(Palette.Readable(color)) },
        };
    }

    /// <summary>Round color buttons; the first one ("") means no color.</summary>
    public static WrapPanel Swatches(string selected, bool allowNone, Action<string> pick)
    {
        var panel = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        var all = new List<(string Hex, Border Ring)>();
        void Select(string hex)
        {
            foreach (var (h, ring) in all) ring.BorderThickness = new Thickness(h.Equals(hex, StringComparison.OrdinalIgnoreCase) ? 2 : 0);
        }
        foreach (var hex in allowNone ? Palette.Swatches.Prepend("") : Palette.Swatches)
        {
            var dot = new Ellipse { Width = 20, Height = 20, Fill = Palette.Brush(hex) ?? Brushes.Transparent, Stroke = hex.Length == 0 ? Palette.Outline : null, StrokeThickness = 1 };
            var ring = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), BorderBrush = Palette.Accent, Child = dot };
            var b = new Button { Content = ring, Padding = new Thickness(0), CornerRadius = new CornerRadius(14), Tag = hex }.Cls("flat");
            AutomationProperties.SetName(b, hex.Length == 0 ? L.S("not_set") : "#" + hex);
            b.Click += (_, _) => { Select(hex); pick(hex); };
            all.Add((hex, ring));
            panel.Children.Add(b);
        }
        Select(selected.TrimStart('#'));
        return panel;
    }

    /// <summary>Runs a task from an event handler; errors end up in the log instead of being lost.</summary>
    public static async void Fire(this Task task)
    {
        try { await task; }
        catch (Exception e) { LinuxPaths.LogError(e); }
    }

    public static void After(TimeSpan delay, Action action) => DispatcherTimer.RunOnce(action, delay);
}

/// <summary>Dragging tasks between days or columns, inside the app.</summary>
public static class TaskDrag
{
    private static long _taskId;

    /// <summary>A click calls <paramref name="click"/>, moving the pressed mouse starts a drag.</summary>
    public static void Source(Control control, long taskId, Action click)
    {
        PointerPressedEventArgs? pressed = null;
        control.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(control).Properties.IsLeftButtonPressed) return;
            pressed = e;
            e.Handled = true;
        };
        control.PointerMoved += async (_, e) =>
        {
            if (pressed is not { } start) return;
            var delta = e.GetPosition(control) - start.GetPosition(control);
            if (Math.Abs(delta.X) + Math.Abs(delta.Y) < 8) return;
            pressed = null;
            _taskId = taskId;
            try
            {
                var data = new DataTransfer();
                data.Add(DataTransferItem.CreateText(taskId.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                await DragDrop.DoDragDropAsync(start, data, DragDropEffects.Move);
            }
            catch (Exception ex) { LinuxPaths.LogError(ex); }
            finally { _taskId = 0; }
        };
        control.PointerReleased += (_, e) =>
        {
            if (pressed is null) return;
            pressed = null;
            e.Handled = true;
            click();
        };
        control.PointerCaptureLost += (_, _) => pressed = null;
    }

    public static void Target(Control control, Action<long> drop)
    {
        DragDrop.SetAllowDrop(control, true);
        void Over(object? s, DragEventArgs e)
        {
            e.DragEffects = _taskId != 0 ? DragDropEffects.Move : DragDropEffects.None;
            control.Classes.Set("drop", _taskId != 0);
            e.Handled = true;
        }
        control.AddHandler(DragDrop.DragEnterEvent, Over);
        control.AddHandler(DragDrop.DragOverEvent, Over);
        control.AddHandler(DragDrop.DragLeaveEvent, (_, _) => control.Classes.Remove("drop"));
        control.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            control.Classes.Remove("drop");
            e.Handled = true;
            if (_taskId != 0) drop(_taskId);
        });
    }
}

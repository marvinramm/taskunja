using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Taskunja.App.Controls;
using Taskunja.App.Services;
using Taskunja.App.ViewModels;
using Taskunja.Core;
using Taskunja.Core.Logic;

namespace Taskunja.App.Views;

/// <summary>One task in the list. Rebuilds itself when its row changes.</summary>
public sealed class TaskRowView : UserControl
{
    private readonly Action<TaskRow> _toggle;
    public TaskRow Row { get; }

    public TaskRowView(TaskRow row, Action<TaskRow> toggle)
    {
        Row = row;
        _toggle = toggle;
        Build();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Row.PropertyChanged += OnRowChanged;
        Build(); // the row may have changed while this view was not shown
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Row.PropertyChanged -= OnRowChanged;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e) => Build();

    /// <summary>Ring in the priority color, filled with a check mark when done.</summary>
    public static Panel CheckRing(TaskItem t, double size) => new()
    {
        Width = size, Height = size,
        Children =
        {
            new Ellipse
            {
                StrokeThickness = 2,
                Stroke = t.Done ? Palette.Accent : Palette.Priority(t.Priority) is { } c ? Palette.Brush(c) : Palette.Outline,
                Fill = t.Done ? Palette.Accent : Brushes.Transparent,
            },
            new Icon("checkmark", size * 0.65) { Foreground = Palette.Dark ? Brushes.Black : Brushes.White, IsVisible = t.Done, HorizontalAlignment = HorizontalAlignment.Center },
        },
    };

    public static TextBlock TitleText(TaskItem t, int maxLines) => new()
    {
        Text = t.Title, TextWrapping = TextWrapping.Wrap, MaxLines = maxLines, TextTrimming = TextTrimming.CharacterEllipsis,
        Opacity = t.Done ? 0.55 : 1,
        TextDecorations = t.Done ? TextDecorations.Strikethrough : null,
        FontWeight = t.Priority >= 3 ? FontWeight.SemiBold : FontWeight.Normal,
    };

    /// <summary>Due date and small symbols, shared by list rows and Kanban cards.</summary>
    public static List<Control> Meta(TaskItem t)
    {
        var meta = new List<Control>();
        var gray = Palette.Secondary;
        if (t.DueDate is { } due)
            meta.Add(Ui.IconText("calendar_day", L.Friendly(due), !t.Done && due < DateTimeOffset.Now ? Palette.Brush(Palette.Overdue) : gray));
        if (HtmlText.HasText(t.Description)) meta.Add(new Icon("text_description", 14) { Foreground = gray });
        if (t.IsRepeating) meta.Add(new Icon("arrow_repeat_all", 14) { Foreground = gray });
        if (t.Reminders.Count > 0) meta.Add(new Icon("alert", 14) { Foreground = gray });
        if (t.CommentCount > 0) meta.Add(Ui.IconText("comment", t.CommentCount.ToString(CultureInfo.CurrentCulture), gray));
        if (t.AttachmentCount > 0) meta.Add(Ui.IconText("attach", t.AttachmentCount.ToString(CultureInfo.CurrentCulture), gray));
        return meta;
    }

    private void Build()
    {
        var t = Row.Task;
        var check = new Button
        {
            Content = CheckRing(t, 20), Width = 30, Height = 30, Padding = new Thickness(0), CornerRadius = new CornerRadius(15),
            VerticalAlignment = VerticalAlignment.Top, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false, // Space on the row does the same
        }.Cls("flat");
        AutomationProperties.SetName(check, L.S("action_done"));
        check.Click += (_, _) => _toggle(Row);

        Control title = TitleText(t, 2);
        if (Palette.Brush(t.HexColor) is { } color)
        {
            var dot = Ui.Dot(color);
            dot.VerticalAlignment = VerticalAlignment.Top;
            dot.Margin = new Thickness(0, 6, 0, 0);
            title = Ui.Columns("Auto,*", 7, dot, title);
        }

        var meta = new WrapPanel { ItemSpacing = 12, LineSpacing = 2 };
        meta.Children.AddRange(Meta(t));
        foreach (var l in t.Labels) meta.Children.Add(Ui.LabelChip(l.Title, l.HexColor));
        if (Row is { ShowProject: true, Project: { } p })
            meta.Children.Add(Ui.Row(5, Ui.Dot(Palette.Brush(p.HexColor) ?? Palette.Secondary, 8), Ui.Text(p.Title, "caption")));
        if (t.HasPendingChanges) meta.Children.Add(new Icon("cloud_arrow_up", 14) { Foreground = Palette.Secondary, Opacity = 0.7 }.Tip(L.S("not_synced_yet")));

        var body = Ui.Col(3, title);
        body.VerticalAlignment = VerticalAlignment.Center;
        if (meta.Children.Count > 0) body.Children.Add(meta);
        if (t.PercentDone > 0 && !t.Done)
            body.Children.Add(new ProgressBar { Value = t.PercentDone * 100, Width = 160, MinWidth = 0, HorizontalAlignment = HorizontalAlignment.Left }.Cls("thin"));

        var grid = Ui.Columns("Auto,*,Auto", 10, check, body,
            new Icon("star_filled", 15) { Foreground = Palette.Brush(Ui.StarColor), IsVisible = t.IsFavorite });
        Content = new Border { Background = Brushes.Transparent, Padding = new Thickness(0, 7), Child = grid };
        AutomationProperties.SetName(this, t.Title);
    }
}

using Microsoft.Maui.Controls.Shapes;

namespace Most.Benefits;

internal static class Ui
{
    internal static readonly Color Forest = Color.FromArgb("#194B3C");
    internal static readonly Color Ink = Color.FromArgb("#182C25");
    internal static readonly Color Muted = Color.FromArgb("#52665C");
    internal static readonly Color Paper = Color.FromArgb("#F8F7F2");
    internal static readonly Color Sage = Color.FromArgb("#DDE9D9");
    internal static readonly Color Line = Color.FromArgb("#CFDAD0");

    internal static Label Text(string value, double size = 15, Color? color = null, bool bold = false)
        => new()
        {
            Text = value, FontSize = size, TextColor = color ?? Ink,
            FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None,
            LineBreakMode = LineBreakMode.WordWrap
        };

    internal static Label Heading(string value)
    {
        var label = Text(value, 33, Forest);
        label.FontFamily = "serif";
        SemanticProperties.SetHeadingLevel(label, SemanticHeadingLevel.Level1);
        return label;
    }

    internal static VerticalStackLayout Stack(double spacing, params View[] children)
    {
        var result = new VerticalStackLayout { Spacing = spacing };
        foreach (var child in children) result.Add(child);
        return result;
    }

    internal static Border Panel(View content, Color? fill = null)
        => new()
        {
            Content = content, BackgroundColor = fill ?? Colors.White,
            Stroke = new SolidColorBrush(Line), StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 16 }, Padding = 16
        };

    internal static View Field(string caption, string value)
        => Stack(3, Text(caption, 13, Muted), Text(value, 16));

    internal static ScrollView Scroll(View content)
        => new()
        {
            Content = new ContentView { Padding = new Thickness(18, 18, 18, 22), Content = content }
        };

    internal static Button Action(string caption, string id, Func<Task> invoke, bool secondary = false)
    {
        var button = new Button
        {
            Text = caption, AutomationId = id, FontSize = 15, FontAttributes = FontAttributes.Bold,
            MinimumHeightRequest = 48, CornerRadius = 12, Padding = new Thickness(12, 8),
            TextTransform = TextTransform.None, LineBreakMode = LineBreakMode.WordWrap,
            BackgroundColor = secondary ? Sage : Forest,
            TextColor = secondary ? Forest : Colors.White
        };
        bool running = false;
        button.Clicked += async (_, _) =>
        {
            if (running) return;
            running = true;
            try { await invoke(); }
            finally { running = false; }
        };
        return button;
    }

    internal static Grid WithFooter(View content, View footer)
    {
        var grid = new Grid { RowDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
        grid.Add(content);
        grid.Add(footer, 0, 1);
        return grid;
    }

    internal static View Footer(View content)
        => new ContentView { BackgroundColor = Colors.White, Padding = new Thickness(16, 8), Content = content };
}

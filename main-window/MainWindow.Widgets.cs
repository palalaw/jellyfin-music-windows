using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace JellyfinMusic;

public partial class MainWindow
{
    // A palette brush from Theme.xaml: Text, Muted, Faint, Accent, Selected, ...
    private Brush Tone(string key) => (Brush)FindResource(key);

    // A colour that comes from data, such as an album's placeholder colour.
    private static Brush Ink(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;

    private Style Look(string key) => (Style)FindResource(key);

    private TextBlock Label(string text, double size = 14, string tone = "Text") =>
        new()
        {
            Text = text,
            FontSize = size,
            Foreground = Tone(tone),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

    private Button ActionButton(string text, Action action, bool accent = false)
    {
        var button = new Button
        {
            Content = text,
            Margin = new Thickness(0, 0, 8, 8),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        if (accent)
            button.Style = Look("AccentButton");
        button.Click += (_, _) => action();
        return button;
    }

    // Icon with a text caption, for the primary actions of a page.
    private Button CaptionButton(
        string icon,
        string caption,
        string label,
        Action action,
        bool accent = false
    )
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(PlayerIcons.Create(icon, 16));
        var text = new TextBlock { Text = caption, Margin = new Thickness(8, 0, 2, 0) };
        content.Children.Add(text);
        var button = ActionButton("", action, accent);
        button.Content = content;
        button.Margin = new Thickness(0, 0, 8, 0);
        button.ToolTip = label;
        AutomationProperties.SetName(button, label);
        return button;
    }

    private Button IconButton(string icon, string label, Action action)
    {
        var button = new Button { Style = Look("IconButton") };
        button.Click += (_, _) => action();
        PlayerIcons.Set(button, icon, label);
        return button;
    }

    // On/off state of the shuffle and loop buttons.
    private void SetToggle(Button button, bool on)
    {
        button.Foreground = Tone(on ? "Accent" : "Muted");
        button.Background = on ? Tone("Selected") : Brushes.Transparent;
    }
}

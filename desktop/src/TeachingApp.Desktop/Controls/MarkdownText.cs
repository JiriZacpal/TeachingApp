using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace TeachingApp.Desktop.Controls;

/// <summary>Displays the common Markdown formatting used in lesson descriptions without executing HTML.</summary>
public sealed partial class MarkdownText : StackPanel
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(MarkdownText), new PropertyMetadata("", OnTextChanged));
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    private static void OnTextChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) => ((MarkdownText)sender).Render((string?)e.NewValue ?? "");
    private void Render(string markdown)
    {
        Children.Clear();
        if (string.IsNullOrWhiteSpace(markdown)) { Children.Add(new TextBlock { Text = "—" }); return; }
        var lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var code = false;
        foreach (var line in lines)
        {
            if (line.TrimStart().StartsWith("```", StringComparison.Ordinal)) { code = !code; continue; }
            if (string.IsNullOrWhiteSpace(line)) { Children.Add(new Border { Height = 6 }); continue; }
            var text = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 2) };
            if (code) { text.FontFamily = new FontFamily("Consolas"); text.Background = new SolidColorBrush(Color.FromRgb(244, 245, 246)); text.Text = line; Children.Add(text); continue; }
            var value = line;
            var heading = Heading().Match(value);
            if (heading.Success)
            {
                value = heading.Groups[2].Value; text.FontWeight = FontWeights.SemiBold;
                text.FontSize = heading.Groups[1].Length switch { 1 => 20, 2 => 18, 3 => 16, _ => 14 };
                text.Margin = new Thickness(0, 5, 0, 3);
            }
            else
            {
                var list = ListItem().Match(value);
                if (list.Success)
                {
                    text.Margin = new Thickness(Math.Min(list.Groups[1].Length * 5 + 10, 60), 0, 0, 2);
                    text.Inlines.Add(new Run(list.Groups[2].Value.EndsWith('.') ? list.Groups[2].Value + " " : "•  "));
                    value = list.Groups[3].Value;
                }
                else if (value.StartsWith("> ", StringComparison.Ordinal)) { text.Margin = new Thickness(12, 0, 0, 2); text.Foreground = Brushes.DimGray; value = value[2..]; }
            }
            AddInlines(text, value);
            Children.Add(text);
        }
    }
    private static void AddInlines(TextBlock block, string text)
    {
        var offset = 0;
        foreach (Match match in Inline().Matches(text))
        {
            block.Inlines.Add(new Run(text[offset..match.Index]));
            if (match.Groups[1].Success) block.Inlines.Add(new Bold(new Run(match.Groups[1].Value)));
            else if (match.Groups[2].Success) block.Inlines.Add(new Italic(new Run(match.Groups[2].Value)));
            else if (match.Groups[3].Success) block.Inlines.Add(new Run(match.Groups[3].Value) { FontFamily = new FontFamily("Consolas"), Background = Brushes.Gainsboro });
            else if (match.Groups[4].Success) block.Inlines.Add(new Run(match.Groups[4].Value) { TextDecorations = TextDecorations.Underline, Foreground = Brushes.SteelBlue, ToolTip = match.Groups[5].Value });
            offset = match.Index + match.Length;
        }
        block.Inlines.Add(new Run(text[offset..]));
    }
    [GeneratedRegex(@"^(#{1,6})\s+(.+)$")] private static partial Regex Heading();
    [GeneratedRegex(@"^(\s*)([-+*]|\d+\.)\s+(.+)$")] private static partial Regex ListItem();
    [GeneratedRegex(@"\*\*(.+?)\*\*|(?<!\*)\*([^*]+)\*|`([^`]+)`|\[([^\]]+)\]\(([^)]+)\)")] private static partial Regex Inline();
}

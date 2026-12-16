using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ChiyuriPlayer.PC;

public sealed class LyricsViewerWindow : Window
{
    public LyricsViewerWindow(string title, string artist, string lyrics)
    {
        Title = "Текст песни";
        Width = 640;
        Height = 720;
        MinWidth = 420;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(16, 9, 12));
        Foreground = Brushes.White;

        var root = new DockPanel { Margin = new Thickness(22) };
        var heading = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        heading.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(title) ? "Текст песни" : title,
            FontSize = 21,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(232, 170, 184))
        });
        heading.Children.Add(new TextBlock
        {
            Text = artist ?? string.Empty,
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.FromRgb(185, 158, 166))
        });
        DockPanel.SetDock(heading, Dock.Top);
        root.Children.Add(heading);

        var text = new TextBox
        {
            Text = string.IsNullOrWhiteSpace(lyrics) ? "В файле нет встроенного текста или файла .lrc." : lyrics,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 16,
            Padding = new Thickness(14),
            Background = new SolidColorBrush(Color.FromRgb(27, 16, 21)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(75, 23, 37)),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        root.Children.Add(text);
        Content = root;
    }
}

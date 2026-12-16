using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ChiyuriPlayer.PC.Services;

namespace ChiyuriPlayer.PC;

public sealed class MetadataEditorWindow : Window
{
    private readonly TextBox _title = new();
    private readonly TextBox _artist = new();
    private readonly TextBox _album = new();
    private readonly TextBox _year = new();
    private readonly TextBox _track = new();
    private readonly TextBox _genres = new();
    private readonly TextBox _lyrics = new();

    public MediaMetadata Result { get; private set; }

    public MetadataEditorWindow(MediaMetadata metadata)
    {
        Result = metadata;
        Title = "Редактор метаданных";
        Width = 620;
        Height = 760;
        MinWidth = 540;
        MinHeight = 620;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(25, 12, 17));
        Foreground = Brushes.White;
        ResizeMode = ResizeMode.CanResize;

        _title.Text = metadata.Title;
        _artist.Text = metadata.Artist;
        _album.Text = metadata.Album;
        _year.Text = metadata.Year == 0 ? string.Empty : metadata.Year.ToString();
        _track.Text = metadata.Track == 0 ? string.Empty : metadata.Track.ToString();
        _genres.Text = string.Join("; ", metadata.Genres);
        _lyrics.Text = metadata.Lyrics;

        var root = new DockPanel { Margin = new Thickness(22) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "Отмена", MinWidth = 90, Margin = new Thickness(5) };
        cancel.Click += (_, _) => DialogResult = false;
        var save = new Button { Content = "Сохранить", MinWidth = 110, Margin = new Thickness(5), IsDefault = true };
        save.Click += Save_Click;
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var fields = new StackPanel();
        fields.Children.Add(new TextBlock
        {
            Text = "МЕТАДАННЫЕ И ТЕКСТ",
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 12),
            Foreground = new SolidColorBrush(Color.FromRgb(224, 120, 145))
        });
        AddField(fields, "Название", _title);
        AddField(fields, "Исполнитель", _artist);
        AddField(fields, "Альбом", _album);
        AddField(fields, "Год", _year);
        AddField(fields, "Номер дорожки", _track);
        AddField(fields, "Жанры (через точку с запятой)", _genres);
        fields.Children.Add(new TextBlock
        {
            Text = "Текст песни / Lyrics",
            Margin = new Thickness(0, 10, 0, 4),
            Foreground = Brushes.Gainsboro
        });
        _lyrics.AcceptsReturn = true;
        _lyrics.TextWrapping = TextWrapping.Wrap;
        _lyrics.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _lyrics.MinHeight = 210;
        _lyrics.Padding = new Thickness(8);
        _lyrics.Background = new SolidColorBrush(Color.FromRgb(43, 25, 32));
        _lyrics.Foreground = Brushes.White;
        _lyrics.BorderBrush = new SolidColorBrush(Color.FromRgb(112, 32, 51));
        fields.Children.Add(_lyrics);
        scroll.Content = fields;
        root.Children.Add(scroll);
        Content = root;
    }

    private static void AddField(Panel panel, string label, TextBox input)
    {
        panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 5, 0, 3), Foreground = Brushes.Gainsboro });
        input.Height = 30;
        input.Padding = new Thickness(7, 4, 7, 4);
        input.Background = new SolidColorBrush(Color.FromRgb(43, 25, 32));
        input.Foreground = Brushes.White;
        input.BorderBrush = new SolidColorBrush(Color.FromRgb(112, 32, 51));
        panel.Children.Add(input);
    }

    private void Save_Click(object? sender, RoutedEventArgs e)
    {
        if ((!string.IsNullOrWhiteSpace(_year.Text) && !uint.TryParse(_year.Text, out _)) ||
            (!string.IsNullOrWhiteSpace(_track.Text) && !uint.TryParse(_track.Text, out _)))
        {
            MessageBox.Show(this, "Год и номер дорожки должны быть целыми неотрицательными числами.",
                "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        uint.TryParse(_year.Text, out var year);
        uint.TryParse(_track.Text, out var track);
        Result = new MediaMetadata(
            _title.Text.Trim(), _artist.Text.Trim(), _album.Text.Trim(), year, track,
            _genres.Text.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
            _lyrics.Text);
        DialogResult = true;
    }
}

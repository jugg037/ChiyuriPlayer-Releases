using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;
using System.Windows.Media.Imaging;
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
    private readonly Image _artworkPreview = new() { Width = 150, Height = 150, Stretch = Stretch.Uniform };
    private readonly TextBlock _artworkStatus = new() { Text = "Обложка не изменена", Foreground = Brushes.Gainsboro, Margin = new Thickness(0, 6, 0, 0) };
    private string? _selectedArtworkPath;
    private bool _removeArtwork;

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
        _artworkPreview.Source = CreateBitmap(metadata.ArtworkData);
        _artworkStatus.Text = metadata.ArtworkData is { Length: > 0 }
            ? "Текущая встроенная обложка"
            : "Обложка не задана";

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
            Text = "Обложка альбома",
            Margin = new Thickness(0, 12, 0, 5),
            Foreground = Brushes.Gainsboro
        });
        var artworkPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        _artworkPreview.Background = new SolidColorBrush(Color.FromRgb(43, 25, 32));
        _artworkPreview.Margin = new Thickness(0, 0, 12, 0);
        artworkPanel.Children.Add(_artworkPreview);
        var artworkButtons = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var chooseArtwork = new Button { Content = "Выбрать изображение", MinWidth = 160, Margin = new Thickness(0, 0, 0, 6) };
        chooseArtwork.Click += ChooseArtwork_Click;
        var removeArtwork = new Button { Content = "Удалить обложку", MinWidth = 160, Margin = new Thickness(0, 0, 0, 6) };
        removeArtwork.Click += (_, _) =>
        {
            _removeArtwork = true;
            _selectedArtworkPath = null;
            _artworkPreview.Source = null;
            _artworkStatus.Text = "Обложка будет удалена при сохранении";
        };
        artworkButtons.Children.Add(chooseArtwork);
        artworkButtons.Children.Add(removeArtwork);
        artworkButtons.Children.Add(_artworkStatus);
        artworkPanel.Children.Add(artworkButtons);
        fields.Children.Add(artworkPanel);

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

    private void ChooseArtwork_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Выберите обложку альбома",
            Filter = "Изображения|*.jpg;*.jpeg;*.png;*.gif;*.bmp|Все файлы|*.*",
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var info = new FileInfo(dialog.FileName);
            if (info.Length > 20 * 1024 * 1024)
            {
                MessageBox.Show(this, "Размер изображения не должен превышать 20 МБ.",
                    "Слишком большой файл", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var bytes = File.ReadAllBytes(dialog.FileName);
            var preview = CreateBitmap(bytes);
            if (preview is null) throw new InvalidDataException("Выбранный файл не удалось прочитать как изображение.");
            _artworkPreview.Source = preview;
            _selectedArtworkPath = dialog.FileName;
            _removeArtwork = false;
            _artworkStatus.Text = info.Name;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось открыть изображение: " + ex.Message,
                "Обложка", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static BitmapImage? CreateBitmap(byte[]? data)
    {
        if (data is not { Length: > 0 }) return null;
        using var stream = new MemoryStream(data);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.DecodePixelWidth = 400;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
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
            _lyrics.Text, Result.ArtworkData, _selectedArtworkPath, _removeArtwork);
        DialogResult = true;
    }
}

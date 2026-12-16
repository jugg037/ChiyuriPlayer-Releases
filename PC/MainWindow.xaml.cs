using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using LibVLCSharp.Shared;
using Microsoft.Win32;
using ChiyuriPlayer.PC.Services;

namespace ChiyuriPlayer.PC;

public partial class MainWindow : Window
{
    private readonly LibVLC _libVlc = new("--no-video-title-show");
    private readonly MediaPlayer _player;
    private readonly MediaLibrary _library = new();
    private readonly MetadataService _metadata = new();
    private bool _suppressSelection;
    private readonly ObservableCollection<MediaEntry> _items = new();
    private readonly List<string> _folders = new();
    private int _current = -1;

    public MainWindow()
    {
        InitializeComponent();
        _player = new MediaPlayer(_libVlc);
        VideoSurface.MediaPlayer = _player;
        LibraryList.ItemsSource = _items;
        _player.Volume = 80;
        _player.LengthChanged += (_, e) => Dispatcher.Invoke(() => SeekSlider.Maximum = Math.Max(1, e.Length));
        _player.TimeChanged += (_, e) => Dispatcher.Invoke(() =>
        {
            if (_player.IsSeekable) SeekSlider.Value = e.Time;
        });
        _player.EndReached += (_, _) => Dispatcher.BeginInvoke(Next);
        Closed += (_, _) => { _player.Dispose(); _libVlc.Dispose(); };
    }

    private async void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog { Description = "Выберите папку медиатеки" };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK && !_folders.Contains(dialog.SelectedPath))
        { _folders.Add(dialog.SelectedPath); await ScanAsync(); }
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await ScanAsync();

    private async Task ScanAsync()
    {
        StatusText.Text = "Сканирование медиатеки…";
        try
        {
            var entries = await _library.ScanAsync(_folders);
            _items.Clear();
            foreach (var item in entries) _items.Add(item);
            StatusText.Text = $"Найдено файлов: {_items.Count}";
        }
        catch (Exception ex) { StatusText.Text = "Ошибка сканирования: " + ex.Message; }
    }

    private void OpenFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Медиафайлы|*.mp3;*.flac;*.wav;*.m4a;*.aac;*.ogg;*.opus;*.mp4;*.mkv;*.avi;*.mov;*.webm|Все файлы|*.*" };
        if (dialog.ShowDialog() == true) PlayPath(dialog.FileName);
    }

    private void LibraryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppressSelection && LibraryList.SelectedItem is MediaEntry entry)
        {
            _current = _items.IndexOf(entry);
            PlayPath(entry.Path);
        }
    }

    private void PlayPath(string path)
    {
        using var media = new Media(_libVlc, new Uri(path));
        _player.Play(media);
        NowPlayingText.Text = System.IO.Path.GetFileName(path);
        StatusText.Text = "Воспроизведение";
    }

    private void PlayPause_Click(object sender, RoutedEventArgs e)
    {
        if (_player.Media is null && _items.Count > 0) { _current = 0; PlayPath(_items[0].Path); }
        else if (_player.IsPlaying) _player.Pause();
        else _player.Play();
    }

    private void Previous_Click(object sender, RoutedEventArgs e) => PlayIndex(_current - 1);
    private void Next_Click(object sender, RoutedEventArgs e) => PlayIndex(_current + 1);
    private void Next() => PlayIndex(_current + 1);
    private void PlayIndex(int index)
    {
        if (_items.Count == 0) return;
        _current = (index + _items.Count) % _items.Count;
        _suppressSelection = true;
        LibraryList.SelectedIndex = _current;
        _suppressSelection = false;
        PlayPath(_items[_current].Path);
    }

    private void Subtitles_Click(object sender, RoutedEventArgs e)
    {
        if (_player.Media is null)
        {
            StatusText.Text = "Сначала запустите видео.";
            return;
        }
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Файлы субтитров|*.srt;*.vtt;*.ass;*.ssa;*.sub|Все файлы|*.*",
            Title = "Выберите файл субтитров"
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var added = _player.AddSlave(MediaSlaveType.Subtitle, new Uri(dialog.FileName), true);
            StatusText.Text = added ? "Внешние субтитры подключены." : "Не удалось подключить субтитры.";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Ошибка субтитров: " + ex.Message;
        }
    }

    private void EditMetadata_Click(object sender, RoutedEventArgs e)
    {
        if (LibraryList.SelectedItem is not MediaEntry entry)
        {
            StatusText.Text = "Сначала выберите файл в медиатеке.";
            return;
        }
        try
        {
            var editor = new MetadataEditorWindow(_metadata.Read(entry.Path)) { Owner = this };
            if (editor.ShowDialog() == true)
            {
                _metadata.Save(entry.Path, editor.Result);
                StatusText.Text = "Метаданные сохранены.";
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось прочитать или сохранить метаданные: " + ex.Message,
                "ChiyuriPlayer", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Volume_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_player is not null) _player.Volume = (int)e.NewValue;
    }

    private void Seek_Changed(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_player.IsSeekable) _player.Time = (long)SeekSlider.Value;
    }
}
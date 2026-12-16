using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using ChiyuriPlayer.PC.Services;

namespace ChiyuriPlayer.PC;

public partial class MainWindow : Window
{
    private enum RepeatMode { Off, All, One }

    private readonly LibVLC _libVlc = new("--no-video-title-show");
    private readonly Equalizer _equalizer = new();
    private readonly MediaPlayer _player;
    private readonly MediaLibrary _library = new();
    private readonly MetadataService _metadata = new();
    private readonly PlaylistImportService _playlistImportService = new();
    private readonly PlaylistStore _playlistStore = new();
    private readonly PlayerSettingsStore _settingsStore = new();
    private readonly EqualizerSettingsStore _equalizerSettingsStore = new();
    private readonly ObservableCollection<MediaEntry> _items = new();
    private ICollectionView _libraryView = null!;
    private readonly List<string> _folders = new();
    private readonly Random _random = new();

    private Media? _currentMedia;
    private CancellationTokenSource? _scanCancellation;
    private string? _currentPath;
    private int _current = -1;
    private bool _suppressSelection;
    private bool _isFullscreen;
    private WindowState _fullscreenPreviousWindowState;
    private WindowStyle _fullscreenPreviousWindowStyle;
    private RepeatMode _repeatMode;
    private bool _shuffle;
    private bool _seekUpdateInProgress;
    private readonly DispatcherTimer _fullscreenHideTimer = new();
    private static readonly HashSet<string> NetworkSchemes = new(StringComparer.OrdinalIgnoreCase)
        { "http", "https", "rtsp", "rtmp", "udp", "tcp", "mms", "smb", "ftp" };

    public MainWindow()
    {
        InitializeComponent();
        _player = new MediaPlayer(_libVlc);
        VideoSurface.MediaPlayer = _player;
        LibraryList.ItemsSource = _items;
        _libraryView = CollectionViewSource.GetDefaultView(_items);
        _libraryView.Filter = FilterMediaEntry;
        _player.Volume = 80;
        VolumeSlider.Value = 80;
        VolumeText.Text = "80%";
        _fullscreenHideTimer.Interval = TimeSpan.FromSeconds(3);
        _fullscreenHideTimer.Tick += (_, _) => HideFullscreenControls();

        _player.LengthChanged += (_, e) => Dispatcher.BeginInvoke(new Action(() =>
        {
            SeekSlider.Maximum = Math.Max(1, e.Length);
            FullscreenSeekSlider.Maximum = Math.Max(1, e.Length);
            DurationText.Text = FormatTime(e.Length);
            FullscreenDurationText.Text = FormatTime(e.Length);
        }));
        _player.TimeChanged += (_, e) => Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_player.IsSeekable &&
                !SeekSlider.IsMouseCaptureWithin &&
                !FullscreenSeekSlider.IsMouseCaptureWithin)
            {
                _seekUpdateInProgress = true;
                var position = Math.Clamp(e.Time, 0, Math.Max(1, SeekSlider.Maximum));
                SeekSlider.Value = position;
                FullscreenSeekSlider.Value = position;
                _seekUpdateInProgress = false;
            }
            PositionText.Text = FormatTime(e.Time);
            FullscreenPositionText.Text = FormatTime(e.Time);
        }));
        _player.EndReached += (_, _) => Dispatcher.BeginInvoke(new Action(HandleEndReached));
        _player.Playing += (_, _) => Dispatcher.BeginInvoke(new Action(() => PlayPauseButton.Content = "❚❚"));
        _player.Paused += (_, _) => Dispatcher.BeginInvoke(new Action(() => PlayPauseButton.Content = "▶"));
        _player.Stopped += (_, _) => Dispatcher.BeginInvoke(new Action(() => PlayPauseButton.Content = "▶"));

        Loaded += async (_, _) => await LoadStateAsync();
        Closed += async (_, _) =>
        {
            _scanCancellation?.Cancel();
            _scanCancellation?.Dispose();
            _fullscreenHideTimer.Stop();
            Mouse.OverrideCursor = null;
            await SaveStateAsync();
            _player.Stop();
            _currentMedia?.Dispose();
            _player.UnsetEqualizer();
            _equalizer.Dispose();
            _player.Dispose();
            _libVlc.Dispose();
        };
    }

    private async Task LoadStateAsync()
    {
        try
        {
            var settings = await _settingsStore.LoadAsync();
            _folders.Clear();
            _folders.AddRange(settings.Folders.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase));
            VolumeSlider.Value = Math.Clamp(settings.Volume, 0, 200);
            _shuffle = settings.Shuffle;
            _repeatMode = Enum.IsDefined(typeof(RepeatMode), settings.RepeatMode)
                ? (RepeatMode)settings.RepeatMode : RepeatMode.Off;
            var equalizer = await _equalizerSettingsStore.LoadAsync();
            _equalizer.SetPreamp(equalizer.Preamp);
            for (var i = 0; i < Math.Min((int)_equalizer.BandCount, equalizer.Bands.Length); i++)
                _equalizer.SetAmp(equalizer.Bands[i], (uint)i);
            if (equalizer.Enabled) _player.SetEqualizer(_equalizer);
            else _player.UnsetEqualizer();
            UpdateTransportModeLabels();
            if (_folders.Count > 0) await ScanAsync();
            await RefreshPlaylistsAsync();
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось восстановить настройки: " + ex.Message;
        }
    }

    private async Task SaveStateAsync()
    {
        try
        {
            await _settingsStore.SaveAsync(new PlayerSettings(
                _folders.ToArray(), (int)VolumeSlider.Value, _shuffle, (int)_repeatMode));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine("Settings save failed: " + ex);
        }
    }

    private async Task RefreshPlaylistsAsync(string? selectName = null)
    {
        try
        {
            var playlists = await _playlistStore.LoadAllAsync();
            PlaylistCombo.ItemsSource = playlists.Select(x => x.Name).ToArray();
            if (!string.IsNullOrWhiteSpace(selectName)) PlaylistCombo.SelectedItem = selectName;
            else if (PlaylistCombo.Items.Count > 0 && PlaylistCombo.SelectedIndex < 0)
                PlaylistCombo.SelectedIndex = 0;
        }
        catch (Exception ex) { StatusText.Text = "Ошибка списка плейлистов: " + ex.Message; }
    }

    private void MainWindow_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private async void MainWindow_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop) ||
            e.Data.GetData(DataFormats.FileDrop) is not string[] paths)
            return;

        var foldersChanged = false;
        string? playlistToImport = null;
        var droppedFiles = new List<string>();

        foreach (var path in paths)
        {
            if (Directory.Exists(path))
            {
                if (!_folders.Contains(path, StringComparer.OrdinalIgnoreCase))
                {
                    _folders.Add(path);
                    foldersChanged = true;
                }
                continue;
            }

            if (!File.Exists(path)) continue;
            var extension = Path.GetExtension(path);
            if (playlistToImport is null &&
                new[] { ".m3u", ".m3u8", ".pls" }.Contains(extension, StringComparer.OrdinalIgnoreCase))
            {
                playlistToImport = path;
                continue;
            }
            droppedFiles.Add(path);
        }

        if (foldersChanged)
        {
            await ScanAsync();
            await SaveStateAsync();
        }

        if (playlistToImport is not null)
        {
            await LoadExternalPlaylistAsync(playlistToImport);
            return;
        }

        var firstIndex = -1;
        foreach (var path in droppedFiles)
        {
            var entry = CreateEntry(path);
            if (entry is null) continue;
            var existing = _items.ToList().FindIndex(x =>
                StringComparer.OrdinalIgnoreCase.Equals(x.Path, entry.Path));
            var index = existing >= 0 ? existing : _items.Count;
            if (existing < 0) _items.Add(entry);
            if (firstIndex < 0) firstIndex = index;
        }

        if (firstIndex >= 0)
        {
            PlayIndex(firstIndex);
            StatusText.Text = "Добавлено перетаскиванием файлов.";
        }
        else if (foldersChanged)
        {
            StatusText.Text = "Добавленные папки просканированы.";
        }
    }

    private async void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Выберите папку медиатеки",
            Multiselect = false
        };
        if (dialog.ShowDialog(this) == true &&
            !_folders.Contains(dialog.FolderName, StringComparer.OrdinalIgnoreCase))
        {
            _folders.Add(dialog.FolderName);
            await ScanAsync();
            await SaveStateAsync();
        }
    }

    private async void AddNetworkShare_Click(object sender, RoutedEventArgs e)
    {
        var prompt = new InputPromptWindow("Сетевая папка SMB / UNC",
            "Путь к общей папке Windows (\\\\server\\share):", "\\\\server\\share") { Owner = this };
        if (prompt.ShowDialog() != true) return;
        var path = prompt.Value.Trim();
        if (!path.StartsWith(@"\\", StringComparison.Ordinal))
        {
            MessageBox.Show(this, "Для общей папки укажите UNC-путь вида \\\\server\\share.",
                "Неверный сетевой путь", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!Directory.Exists(path))
        {
            StatusText.Text = "Общая папка недоступна. Проверьте сеть и права Windows.";
            return;
        }
        if (!_folders.Contains(path, StringComparer.OrdinalIgnoreCase)) _folders.Add(path);
        await ScanAsync();
        await SaveStateAsync();
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await ScanAsync();

    private async Task ScanAsync()
    {
        _scanCancellation?.Cancel();
        _scanCancellation?.Dispose();
        _scanCancellation = new CancellationTokenSource();
        var token = _scanCancellation.Token;
        StatusText.Text = "Сканирование медиатеки…";
        try
        {
            var entries = await _library.ScanAsync(_folders, token);
            if (token.IsCancellationRequested) return;
            _items.Clear();
            foreach (var item in entries) _items.Add(item);
            _current = -1;
            StatusText.Text = "Найдено файлов: " + _items.Count;
        }
        catch (OperationCanceledException) { StatusText.Text = "Сканирование отменено."; }
        catch (Exception ex) { StatusText.Text = "Ошибка сканирования: " + ex.Message; }
    }

    private async void OpenFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Медиа и плейлисты|*.mp3;*.flac;*.wav;*.m4a;*.aac;*.ogg;*.opus;*.wma;*.mp4;*.mkv;*.avi;*.mov;*.webm;*.m3u;*.m3u8;*.pls|Плейлисты|*.m3u;*.m3u8;*.pls|Все файлы|*.*",
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;
        var extension = Path.GetExtension(dialog.FileName);
        if (new[] { ".m3u", ".m3u8", ".pls" }.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            await LoadExternalPlaylistAsync(dialog.FileName);
            return;
        }
        var entry = CreateEntry(dialog.FileName);
        if (entry is not null)
        {
            var existing = _items.ToList().FindIndex(x => StringComparer.OrdinalIgnoreCase.Equals(x.Path, entry.Path));
            if (existing < 0) _items.Add(entry);
            PlayIndex(existing >= 0 ? existing : _items.Count - 1);
        }
    }

    private static MediaEntry? CreateEntry(string path)
    {
        if (Uri.TryCreate(path, UriKind.Absolute, out var networkUri) &&
            NetworkSchemes.Contains(networkUri.Scheme) && string.IsNullOrEmpty(networkUri.UserInfo))
        {
            var name = Path.GetFileName(networkUri.AbsolutePath.TrimEnd('/'));
            if (string.IsNullOrWhiteSpace(name)) name = networkUri.Host;
            return new MediaEntry(name, networkUri.AbsoluteUri, "Сеть", 0);
        }

        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return null;
            var ext = info.Extension;
            var audio = new[] { ".mp3", ".flac", ".wav", ".m4a", ".aac", ".ogg", ".opus", ".wma", ".aiff" };
            var video = new[] { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".m4v", ".mpeg", ".mpg" };
            if (!audio.Contains(ext, StringComparer.OrdinalIgnoreCase) &&
                !video.Contains(ext, StringComparer.OrdinalIgnoreCase)) return null;
            return new MediaEntry(info.Name, info.FullName,
                audio.Contains(ext, StringComparer.OrdinalIgnoreCase) ? "Аудио" : "Видео", info.Length);
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    private async Task LoadExternalPlaylistAsync(string playlistPath)
    {
        try
        {
            var paths = await Task.Run(() => _playlistImportService.ReadEntries(playlistPath));
            var entries = paths.Select(CreateEntry).Where(x => x is not null).Cast<MediaEntry>().ToArray();
            _items.Clear();
            foreach (var item in entries) _items.Add(item);
            _current = -1;
            if (_items.Count > 0) PlayIndex(0);
            StatusText.Text = "Импортирован плейлист. Дорожек: " + _items.Count;
            if (_items.Count == 0) StatusText.Text += " (подходящие файлы не найдены)";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось импортировать плейлист: " + ex.Message;
        }
    }

    private bool FilterMediaEntry(object item)
    {
        if (item is not MediaEntry entry) return false;
        var query = SearchBox?.Text?.Trim();
        if (string.IsNullOrWhiteSpace(query)) return true;
        return entry.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
               entry.Kind.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
               entry.Path.Contains(query, StringComparison.CurrentCultureIgnoreCase);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _libraryView?.Refresh();
    }

    private void LibraryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelection || LibraryList.SelectedItem is not MediaEntry entry) return;
        _current = _items.IndexOf(entry);
        PlayPath(entry.Path);
    }

    private void PlayPath(string path)
    {
        try
        {
            ArtworkSurface.Source = null;
            ArtworkSurface.Visibility = Visibility.Collapsed;
            AudioFallback.Visibility = Visibility.Collapsed;
            var extensionPath = Uri.TryCreate(path, UriKind.Absolute, out var mediaUri) && !mediaUri.IsFile
                ? mediaUri.AbsolutePath : path;
            var isAudio = new[] { ".mp3", ".flac", ".wav", ".m4a", ".aac", ".ogg", ".opus", ".wma", ".aiff" }
                .Contains(Path.GetExtension(extensionPath), StringComparer.OrdinalIgnoreCase);
            VideoSurface.Visibility = isAudio ? Visibility.Collapsed : Visibility.Visible;
            if (isAudio) AudioFallback.Visibility = Visibility.Visible;

            _player.Stop();
            _currentMedia?.Dispose();
            _currentMedia = new Media(_libVlc, new Uri(path, UriKind.Absolute));
            if (!_player.Play(_currentMedia))
            {
                StatusText.Text = "Не удалось начать воспроизведение.";
                return;
            }
            _currentPath = path;
            NowPlayingText.Text = Uri.TryCreate(path, UriKind.Absolute, out var uri) && !uri.IsFile
                ? uri.Host + uri.AbsolutePath : Path.GetFileName(path);
            TrackDetailsText.Text = File.Exists(path) ? new FileInfo(path).DirectoryName ?? "Локальный файл" : "Сетевой источник";
            StatusText.Text = "Воспроизведение";
            FavoriteButton.Content = "☆";
            _ = UpdateFavoriteButtonAsync(path);
            SeekSlider.Value = 0;
            PositionText.Text = "00:00";
            DurationText.Text = "—";
            if (File.Exists(path))
            {
                try
                {
                    var metadata = _metadata.Read(path);
                    if (!string.IsNullOrWhiteSpace(metadata.Title)) NowPlayingText.Text = metadata.Title;
                    var details = new[] { metadata.Artist, metadata.Album }.Where(x => !string.IsNullOrWhiteSpace(x));
                    if (details.Any()) TrackDetailsText.Text = string.Join("  •  ", details);
                    if (isAudio)
                    {
                        var artwork = CreateArtworkBitmap(metadata.ArtworkData);
                        if (artwork is not null)
                        {
                            ArtworkSurface.Source = artwork;
                            ArtworkSurface.Visibility = Visibility.Visible;
                            AudioFallback.Visibility = Visibility.Collapsed;
                        }
                    }
                }
                catch { }
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = "Ошибка воспроизведения: " + ex.Message;
        }
    }

    private static BitmapImage? CreateArtworkBitmap(byte[]? data)
    {
        if (data is not { Length: > 0 } || data.Length > 20 * 1024 * 1024) return null;
        try
        {
            using var stream = new MemoryStream(data);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 1000;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private void PlayPause_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMedia is null)
        {
            if (_items.Count > 0) PlayIndex(_current >= 0 ? _current : 0);
            return;
        }
        if (_player.IsPlaying) _player.Pause();
        else _player.Play();
    }

    private void Previous_Click(object sender, RoutedEventArgs e)
    {
        if (_player.Time > 5000) { _player.Time = 0; return; }
        PlayRelative(-1);
    }

    private void Next_Click(object sender, RoutedEventArgs e) => PlayRelative(1);

    private void PlayRelative(int direction)
    {
        if (_items.Count == 0) return;
        int next;
        if (_current < 0) next = 0;
        else if (_shuffle && _items.Count > 1)
        {
            do { next = _random.Next(_items.Count); } while (next == _current);
        }
        else
        {
            next = _current + direction;
            if (next < 0 || next >= _items.Count)
            {
                if (_repeatMode == RepeatMode.All) next = (next + _items.Count) % _items.Count;
                else { StatusText.Text = "Конец очереди."; return; }
            }
        }
        PlayIndex(next);
    }

    private void PlayIndex(int index)
    {
        if (index < 0 || index >= _items.Count) return;
        _current = index;
        _suppressSelection = true;
        LibraryList.SelectedItem = _items[_current];
        if (_libraryView.Contains(_items[_current]))
            LibraryList.ScrollIntoView(LibraryList.SelectedItem);
        _suppressSelection = false;
        PlayPath(_items[_current].Path);
    }

    private void HandleEndReached()
    {
        if (_repeatMode == RepeatMode.One && !string.IsNullOrWhiteSpace(_currentPath))
        {
            _player.Stop();
            PlayPath(_currentPath);
            return;
        }
        if (_items.Count == 0 || _current < 0) { StatusText.Text = "Сетевой поток завершён."; return; }
        if (_shuffle || _current < _items.Count - 1 || _repeatMode == RepeatMode.All)
            PlayRelative(1);
        else
        {
            StatusText.Text = "Воспроизведение завершено.";
            PlayPauseButton.Content = "▶";
        }
    }

    private void Shuffle_Click(object sender, RoutedEventArgs e)
    {
        _shuffle = !_shuffle;
        UpdateTransportModeLabels();
        _ = SaveStateAsync();
    }

    private void Repeat_Click(object sender, RoutedEventArgs e)
    {
        _repeatMode = _repeatMode switch
        {
            RepeatMode.Off => RepeatMode.All,
            RepeatMode.All => RepeatMode.One,
            _ => RepeatMode.Off
        };
        UpdateTransportModeLabels();
        _ = SaveStateAsync();
    }

    private void UpdateTransportModeLabels()
    {
        ShuffleButton.Content = _shuffle ? "Перемешать: вкл." : "Перемешать: выкл.";
        RepeatButton.Content = _repeatMode switch
        {
            RepeatMode.All => "Повтор: всё",
            RepeatMode.One => "Повтор: трек",
            _ => "Повтор: выкл."
        };
    }

    private async void SavePlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (_items.Count == 0)
        {
            StatusText.Text = "Список пуст. Сначала добавьте медиафайлы.";
            return;
        }
        var prompt = new InputPromptWindow("Сохранить плейлист", "Название плейлиста:", "Избранное") { Owner = this };
        if (prompt.ShowDialog() != true) return;
        try
        {
            var name = prompt.Value.Trim();
            await _playlistStore.SaveAsync(new PlaylistData(name, _items.Select(x => x.Path).ToArray()));
            await RefreshPlaylistsAsync(name);
            StatusText.Text = "Плейлист «" + name + "» сохранён.";
        }
        catch (Exception ex) { StatusText.Text = "Не удалось сохранить плейлист: " + ex.Message; }
    }

    private async void LoadPlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (PlaylistCombo.SelectedItem is not string name) return;
        try
        {
            var all = await _playlistStore.LoadAllAsync();
            var playlist = all.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
            if (playlist is null) { StatusText.Text = "Плейлист не найден."; return; }
            var entries = playlist.Tracks.Select(CreateEntry).Where(x => x is not null).Cast<MediaEntry>().ToArray();
            _items.Clear();
            foreach (var entry in entries) _items.Add(entry);
            _current = -1;
            if (_items.Count > 0) PlayIndex(0);
            StatusText.Text = "Загружен плейлист «" + name + "». Файлов: " + _items.Count;
            if (_items.Count == 0) StatusText.Text += " (файлы недоступны)";
        }
        catch (Exception ex) { StatusText.Text = "Не удалось загрузить плейлист: " + ex.Message; }
    }

    private async void DeletePlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (PlaylistCombo.SelectedItem is not string name) return;
        if (MessageBox.Show(this, "Удалить плейлист «" + name + "»? Файлы не будут удалены.",
            "ChiyuriPlayer", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            await _playlistStore.DeleteAsync(name);
            await RefreshPlaylistsAsync();
            StatusText.Text = "Плейлист удалён.";
        }
        catch (Exception ex) { StatusText.Text = "Ошибка удаления плейлиста: " + ex.Message; }
    }

    private void OpenWebDav_Click(object sender, RoutedEventArgs e)
    {
        var browser = new WebDavBrowserWindow { Owner = this };
        if (browser.ShowDialog() != true) return;

        var firstIndex = -1;
        foreach (var address in browser.SelectedUris)
        {
            var entry = CreateEntry(address);
            if (entry is null) continue;
            var existing = _items.ToList().FindIndex(x =>
                StringComparer.OrdinalIgnoreCase.Equals(x.Path, entry.Path));
            var index = existing >= 0 ? existing : _items.Count;
            if (existing < 0) _items.Add(entry);
            if (firstIndex < 0) firstIndex = index;
        }

        if (firstIndex >= 0)
        {
            PlayIndex(firstIndex);
            StatusText.Text = $"Добавлено из WebDAV: {browser.SelectedUris.Count}";
        }
        else
        {
            StatusText.Text = "В выбранной папке нет поддерживаемых медиафайлов.";
        }
    }

    private async Task UpdateFavoriteButtonAsync(string path)
    {
        try
        {
            var playlists = await _playlistStore.LoadAllAsync();
            var favorite = playlists.FirstOrDefault(x =>
                string.Equals(x.Name, "Избранное", StringComparison.OrdinalIgnoreCase));
            var isFavorite = favorite?.Tracks.Any(x =>
                StringComparer.OrdinalIgnoreCase.Equals(x, path)) == true;
            if (StringComparer.OrdinalIgnoreCase.Equals(_currentPath, path))
                FavoriteButton.Content = isFavorite ? "★" : "☆";
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine("Favorite state refresh failed: " + ex);
        }
    }

    private async void ToggleFavorite_Click(object sender, RoutedEventArgs e)
    {
        var path = _currentPath;
        if (string.IsNullOrWhiteSpace(path))
        {
            StatusText.Text = "Сначала запустите медиафайл.";
            return;
        }

        try
        {
            var playlists = await _playlistStore.LoadAllAsync();
            var favorite = playlists.FirstOrDefault(x =>
                string.Equals(x.Name, "Избранное", StringComparison.OrdinalIgnoreCase));
            var tracks = favorite?.Tracks.ToList() ?? new List<string>();
            var existing = tracks.FindIndex(x =>
                StringComparer.OrdinalIgnoreCase.Equals(x, path));

            if (existing >= 0)
            {
                tracks.RemoveAt(existing);
                StatusText.Text = "Удалено из избранного.";
            }
            else
            {
                tracks.Add(path);
                StatusText.Text = "Добавлено в избранное.";
            }

            if (tracks.Count == 0)
                await _playlistStore.DeleteAsync("Избранное");
            else
                await _playlistStore.SaveAsync(new PlaylistData("Избранное", tracks));

            await RefreshPlaylistsAsync();
            await UpdateFavoriteButtonAsync(path);
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось обновить избранное: " + ex.Message;
        }
    }

    private async void ShowFavorites_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var playlists = await _playlistStore.LoadAllAsync();
            if (!playlists.Any(x => string.Equals(x.Name, "Избранное", StringComparison.OrdinalIgnoreCase)))
            {
                StatusText.Text = "В избранном пока нет файлов.";
                return;
            }
            await RefreshPlaylistsAsync("Избранное");
            LoadPlaylist_Click(this, new RoutedEventArgs());
        }
        catch (Exception ex)
        {
            StatusText.Text = "Не удалось открыть избранное: " + ex.Message;
        }
    }

    private void OpenNetwork_Click(object sender, RoutedEventArgs e)
    {
        var prompt = new InputPromptWindow("Сетевой источник", "Введите URL потока или сетевого файла:",
            "https://example.com/media/stream.m3u8") { Owner = this };
        if (prompt.ShowDialog() != true) return;
        var address = prompt.Value.Trim();
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || !NetworkSchemes.Contains(uri.Scheme) || !string.IsNullOrEmpty(uri.UserInfo))
        {
            MessageBox.Show(this, "Поддерживаются URL со схемами HTTP(S), RTSP, RTMP, UDP, TCP, MMS, SMB и FTP.",
                "Неверный адрес", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var entry = CreateEntry(uri.AbsoluteUri);
        if (entry is null) { StatusText.Text = "Не удалось добавить сетевой источник."; return; }
        var existing = _items.ToList().FindIndex(x => StringComparer.OrdinalIgnoreCase.Equals(x.Path, entry.Path));
        if (existing < 0) _items.Add(entry);
        PlayIndex(existing >= 0 ? existing : _items.Count - 1);
    }

    private void Subtitles_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMedia is null)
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
            var added = _player.AddSlave(MediaSlaveType.Subtitle, new Uri(dialog.FileName).AbsoluteUri, true);
            StatusText.Text = added ? "Внешние субтитры подключены." : "Не удалось подключить субтитры.";
        }
        catch (Exception ex) { StatusText.Text = "Ошибка субтитров: " + ex.Message; }
    }

    private void EditMetadata_Click(object sender, RoutedEventArgs e)
    {
        if (LibraryList.SelectedItem is not MediaEntry entry)
        {
            StatusText.Text = "Выберите локальный файл в медиатеке.";
            return;
        }
        try
        {
            var wasPlaying = string.Equals(_currentPath, entry.Path, StringComparison.OrdinalIgnoreCase);
            if (wasPlaying)
            {
                _player.Stop();
                _currentMedia?.Dispose();
                _currentMedia = null;
            }
            var editor = new MetadataEditorWindow(_metadata.Read(entry.Path)) { Owner = this };
            if (editor.ShowDialog() == true)
            {
                _metadata.Save(entry.Path, editor.Result);
                StatusText.Text = "Метаданные сохранены. Резервная копия создана в папке ChiyuriPlayer/Backups.";
                if (wasPlaying) PlayPath(entry.Path);
            }
            else if (wasPlaying) PlayPath(entry.Path);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось прочитать или сохранить метаданные: " + ex.Message,
                "ChiyuriPlayer", MessageBoxButton.OK, MessageBoxImage.Error);
            if (string.Equals(_currentPath, entry.Path, StringComparison.OrdinalIgnoreCase) && _currentMedia is null)
                PlayPath(entry.Path);
        }
    }

    private void ShowLyrics_Click(object sender, RoutedEventArgs e)
    {
        var path = LibraryList.SelectedItem is MediaEntry entry ? entry.Path : _currentPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            StatusText.Text = "Текст доступен для локального аудиофайла с сохранёнными текстами.";
            return;
        }
        try
        {
            var metadata = _metadata.Read(path);
            var viewer = new LyricsViewerWindow(metadata.Title, metadata.Artist, metadata.Lyrics) { Owner = this };
            viewer.ShowDialog();
        }
        catch (Exception ex) { StatusText.Text = "Не удалось прочитать текст: " + ex.Message; }
    }

    private void Equalizer_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var window = new AudioEqualizerWindow(_player, _equalizer) { Owner = this };
            window.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Эквалайзер недоступен: " + ex.Message,
                "ChiyuriPlayer", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Fullscreen_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();

    private void ToggleFullscreen()
    {
        if (!_isFullscreen)
        {
            _fullscreenPreviousWindowState = WindowState;
            _fullscreenPreviousWindowStyle = WindowStyle;
            WindowStyle = WindowStyle.None;
            WindowState = WindowState.Maximized;
            HeaderBar.Visibility = Visibility.Collapsed;
            FooterBar.Visibility = Visibility.Collapsed;
            SidebarBorder.Visibility = Visibility.Collapsed;
            MainLayout.ColumnDefinitions[0].Width = new GridLength(0);
            _isFullscreen = true;
            ShowFullscreenControls();
        }
        else
        {
            _fullscreenHideTimer.Stop();
            FullscreenControls.BeginAnimation(UIElement.OpacityProperty, null);
            FullscreenControls.Visibility = Visibility.Collapsed;
            Mouse.OverrideCursor = null;
            WindowStyle = _fullscreenPreviousWindowStyle;
            WindowState = _fullscreenPreviousWindowState;
            HeaderBar.Visibility = Visibility.Visible;
            FooterBar.Visibility = Visibility.Visible;
            SidebarBorder.Visibility = Visibility.Visible;
            MainLayout.ColumnDefinitions[0].Width = new GridLength(330);
            _isFullscreen = false;
        }
    }

    private void VideoStage_MouseMove(object sender, MouseEventArgs e)
    {
        if (_isFullscreen) ShowFullscreenControls();
    }

    private void ShowFullscreenControls()
    {
        if (!_isFullscreen) return;
        Mouse.OverrideCursor = null;
        _fullscreenHideTimer.Stop();
        FullscreenControls.BeginAnimation(UIElement.OpacityProperty, null);
        FullscreenControls.Visibility = Visibility.Visible;
        FullscreenControls.Opacity = 1;
        FullscreenTrackText.Text = NowPlayingText.Text;
        _fullscreenHideTimer.Start();
    }

    private void HideFullscreenControls()
    {
        _fullscreenHideTimer.Stop();
        if (!_isFullscreen) return;
        var animation = new DoubleAnimation(0, TimeSpan.FromMilliseconds(450));
        animation.Completed += (_, _) =>
        {
            if (_isFullscreen) FullscreenControls.Visibility = Visibility.Collapsed;
        };
        FullscreenControls.BeginAnimation(UIElement.OpacityProperty, animation);
        Mouse.OverrideCursor = Cursors.None;
    }

    private void FullscreenExit_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();

    private void FullscreenPlayPause_Click(object sender, RoutedEventArgs e)
    {
        PlayPause_Click(sender, e);
        ShowFullscreenControls();
    }

    private void FullscreenSubtitles_Click(object sender, RoutedEventArgs e)
    {
        Subtitles_Click(sender, e);
        ShowFullscreenControls();
    }

    private void MainWindow_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _isFullscreen) { ToggleFullscreen(); e.Handled = true; return; }
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.O) { OpenFile_Click(this, new RoutedEventArgs()); e.Handled = true; }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.K) { OpenNetwork_Click(this, new RoutedEventArgs()); e.Handled = true; }
        else if (Keyboard.Modifiers == ModifierKeys.None && e.Key == Key.Space) { PlayPause_Click(this, new RoutedEventArgs()); e.Handled = true; }
        else if (Keyboard.Modifiers == ModifierKeys.None && e.Key == Key.Left && _player.IsSeekable) { _player.Time = Math.Max(0, _player.Time - 5000); e.Handled = true; }
        else if (Keyboard.Modifiers == ModifierKeys.None && e.Key == Key.Right && _player.IsSeekable) { _player.Time = Math.Min(_player.Length, _player.Time + 5000); e.Handled = true; }
    }

    private void Volume_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_player is null) return;
        var value = (int)Math.Clamp(e.NewValue, 0, 200);
        _player.Volume = value;
        VolumeText.Text = value.ToString() + "%";
    }

    private void Seek_Changed(object sender, MouseButtonEventArgs e)
    {
        if (!_seekUpdateInProgress && _player.IsSeekable)
            _player.Time = (long)SeekSlider.Value;
    }

    private void FullscreenSeek_Changed(object sender, MouseButtonEventArgs e)
    {
        if (!_seekUpdateInProgress && _player.IsSeekable)
            _player.Time = (long)FullscreenSeekSlider.Value;
    }

    private static string FormatTime(long milliseconds)
    {
        if (milliseconds < 0) milliseconds = 0;
        var time = TimeSpan.FromMilliseconds(milliseconds);
        return time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"mm\:ss");
    }
}

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ChiyuriPlayer.PC.Services;

namespace ChiyuriPlayer.PC;

public sealed class WebDavBrowserWindow : Window
{
    private readonly WebDavService _service = new();
    private readonly CancellationTokenSource _lifetime = new();
    private readonly TextBox _address = new() { Text = "https://example.com/webdav/" };
    private readonly TextBox _username = new();
    private readonly PasswordBox _password = new();
    private readonly ListBox _items = new() { SelectionMode = SelectionMode.Extended };
    private readonly TextBlock _status = new() { Text = "Введите адрес WebDAV и нажмите «Подключиться»." };
    private readonly ObservableCollection<WebDavEntry> _entries = new();
    private Uri? _currentFolder;

    public IReadOnlyList<string> SelectedUris { get; private set; } = Array.Empty<string>();

    public WebDavBrowserWindow()
    {
        Title = "ChiyuriPlayer - WebDAV";
        Width = 760;
        Height = 680;
        MinWidth = 580;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(18, 10, 14));
        Foreground = Brushes.White;

        var root = new Grid { Margin = new Thickness(18) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var addressPanel = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var connect = MakeButton("Подключиться");
        connect.Click += async (_, _) => await ConnectAsync();
        DockPanel.SetDock(connect, Dock.Right);
        addressPanel.Children.Add(connect);
        _address.Margin = new Thickness(0, 0, 8, 0);
        _address.Padding = new Thickness(8);
        StyleInput(_address);
        addressPanel.Children.Add(_address);
        root.Children.Add(addressPanel);

        var credentials = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        credentials.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        credentials.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        credentials.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var usernamePanel = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        usernamePanel.Children.Add(new TextBlock { Text = "Пользователь", Foreground = Brushes.Gainsboro, Margin = new Thickness(0, 0, 0, 4) });
        _username.Padding = new Thickness(8);
        StyleInput(_username);
        usernamePanel.Children.Add(_username);
        credentials.Children.Add(usernamePanel);

        var passwordPanel = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        passwordPanel.Children.Add(new TextBlock { Text = "Пароль (не сохраняется)", Foreground = Brushes.Gainsboro, Margin = new Thickness(0, 0, 0, 4) });
        _password.Padding = new Thickness(8);
        _password.Background = new SolidColorBrush(Color.FromRgb(43, 25, 32));
        _password.Foreground = Brushes.White;
        _password.BorderBrush = new SolidColorBrush(Color.FromRgb(112, 32, 51));
        passwordPanel.Children.Add(_password);
        Grid.SetColumn(passwordPanel, 1);
        credentials.Children.Add(passwordPanel);

        var up = MakeButton("Вверх");
        up.VerticalAlignment = VerticalAlignment.Bottom;
        up.Click += async (_, _) => await GoUpAsync();
        Grid.SetColumn(up, 2);
        credentials.Children.Add(up);
        Grid.SetRow(credentials, 1);
        root.Children.Add(credentials);

        _items.ItemsSource = _entries;
        _items.DisplayMemberPath = nameof(WebDavEntry.Name);
        _items.Background = new SolidColorBrush(Color.FromRgb(27, 16, 21));
        _items.Foreground = Brushes.White;
        _items.BorderBrush = new SolidColorBrush(Color.FromRgb(75, 23, 37));
        _items.MouseDoubleClick += async (_, _) =>
        {
            if (_items.SelectedItem is WebDavEntry selected && selected.IsCollection)
                await LoadFolderAsync(selected.Uri);
            else
                AddSelection();
        };
        Grid.SetRow(_items, 2);
        root.Children.Add(_items);

        var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        var add = MakeButton("Добавить выбранные файлы");
        add.Click += (_, _) => AddSelection();
        DockPanel.SetDock(add, Dock.Right);
        footer.Children.Add(add);
        var cancel = MakeButton("Закрыть");
        cancel.Margin = new Thickness(0, 0, 8, 0);
        cancel.Click += (_, _) => DialogResult = false;
        DockPanel.SetDock(cancel, Dock.Right);
        footer.Children.Add(cancel);
        _status.TextWrapping = TextWrapping.Wrap;
        _status.VerticalAlignment = VerticalAlignment.Center;
        _status.Foreground = new SolidColorBrush(Color.FromRgb(197, 163, 173));
        footer.Children.Add(_status);
        Grid.SetRow(footer, 3);
        root.Children.Add(footer);

        Content = root;
        Closed += (_, _) =>
        {
            _lifetime.Cancel();
            _password.Clear();
            _service.Dispose();
            _lifetime.Dispose();
        };
    }

    private async Task ConnectAsync()
    {
        var address = _address.Text.Trim();
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo))
        {
            _status.Text = "Нужен корректный HTTP(S) URL без логина и пароля внутри адреса.";
            return;
        }
        await LoadFolderAsync(uri);
    }

    private async Task LoadFolderAsync(Uri folder)
    {
        _status.Text = "Подключение к WebDAV…";
        _entries.Clear();
        _items.IsEnabled = false;
        try
        {
            var results = await _service.ListAsync(
                folder, _username.Text.Trim(), _password.Password, _lifetime.Token);
            _currentFolder = EnsureDirectoryUri(folder);
            _address.Text = _currentFolder.AbsoluteUri;
            foreach (var entry in results) _entries.Add(entry);
            _status.Text = $"Папка: {_currentFolder.AbsolutePath}   •   Элементов: {_entries.Count}";
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            _status.Text = "Запрос WebDAV отменён.";
        }
        catch (Exception ex)
        {
            _currentFolder = folder;
            _status.Text = "Ошибка WebDAV: " + ex.Message;
        }
        finally
        {
            _items.IsEnabled = true;
        }
    }

    private async Task GoUpAsync()
    {
        if (_currentFolder is null) return;
        var path = _currentFolder.AbsolutePath.TrimEnd('/');
        var slash = path.LastIndexOf('/');
        var parentPath = slash <= 0 ? "/" : path[..(slash + 1)];
        var parent = new UriBuilder(_currentFolder) { Path = parentPath, Query = string.Empty, Fragment = string.Empty }.Uri;
        await LoadFolderAsync(parent);
    }

    private void AddSelection()
    {
        var selected = _items.SelectedItems.Cast<WebDavEntry>()
            .Where(x => !x.IsCollection)
            .Select(x => x.Uri.AbsoluteUri)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (selected.Length == 0)
        {
            _status.Text = "Выберите один или несколько медиафайлов. Папки открываются двойным нажатием.";
            return;
        }

        SelectedUris = selected;
        DialogResult = true;
    }

    private static Uri EnsureDirectoryUri(Uri uri)
    {
        if (uri.AbsolutePath.EndsWith('/')) return uri;
        return new UriBuilder(uri) { Path = uri.AbsolutePath + "/" }.Uri;
    }

    private static Button MakeButton(string text)
    {
        return new Button
        {
            Content = text,
            MinHeight = 32,
            Padding = new Thickness(10, 4, 10, 4),
            Margin = new Thickness(3),
            Background = new SolidColorBrush(Color.FromRgb(77, 22, 39)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(145, 49, 73))
        };
    }

    private static void StyleInput(TextBox input)
    {
        input.Background = new SolidColorBrush(Color.FromRgb(43, 25, 32));
        input.Foreground = Brushes.White;
        input.BorderBrush = new SolidColorBrush(Color.FromRgb(112, 32, 51));
    }
}

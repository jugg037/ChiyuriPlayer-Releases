using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LibVLCSharp.Shared;
using ChiyuriPlayer.PC.Services;
using VlcMediaPlayer = LibVLCSharp.Shared.MediaPlayer;

namespace ChiyuriPlayer.PC;

public sealed class AudioEqualizerWindow : Window
{
    private readonly VlcMediaPlayer _player;
    private readonly Equalizer _equalizer;
    private readonly EqualizerSettingsStore _settingsStore = new();
    private readonly StackPanel _bands = new();
    private readonly ComboBox _presets = new();
    private readonly Slider _preamp = new() { Minimum = -20, Maximum = 20, Value = 0, Width = 220 };
    private readonly CheckBox _enabled = new() { Content = "Эквалайзер включён", IsChecked = true, Foreground = Brushes.White };
    private bool _loading;

    public AudioEqualizerWindow(VlcMediaPlayer player, Equalizer equalizer)
    {
        _player = player ?? throw new ArgumentNullException(nameof(player));
        _equalizer = equalizer ?? throw new ArgumentNullException(nameof(equalizer));

        Title = "ChiyuriPlayer - Эквалайзер";
        Width = 820;
        Height = 520;
        MinWidth = 680;
        MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(16, 9, 12));
        Foreground = Brushes.White;

        var root = new DockPanel { Margin = new Thickness(20) };
        var top = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        top.Children.Add(new TextBlock { Text = "Профиль:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        _presets.Width = 210;
        _presets.Margin = new Thickness(0, 0, 18, 0);
        top.Children.Add(_presets);
        top.Children.Add(_enabled);
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);

        var preampPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 12) };
        preampPanel.Children.Add(new TextBlock { Text = "Предусиление", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) });
        _preamp.ValueChanged += (_, _) => ApplyPreamp();
        preampPanel.Children.Add(_preamp);
        DockPanel.SetDock(preampPanel, Dock.Bottom);
        root.Children.Add(preampPanel);

        var footer = new TextBlock
        {
            Text = "Диапазон полос: от −20 до +20 dB. Сильное усиление может вызвать клиппинг.",
            Foreground = new SolidColorBrush(Color.FromRgb(185, 158, 166)),
            Margin = new Thickness(0, 10, 0, 0)
        };
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        var scroll = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
        _bands.Orientation = Orientation.Horizontal;
        _bands.HorizontalAlignment = HorizontalAlignment.Center;
        scroll.Content = _bands;
        root.Children.Add(scroll);
        Content = root;

        _enabled.Checked += (_, _) => Apply();
        _enabled.Unchecked += (_, _) => _player.UnsetEqualizer();
        BuildPresets();
        BuildBands();
        Loaded += async (_, _) => await RestoreSettingsAsync();
        Closed += async (_, _) => await SaveSettingsAsync();
    }

    private async Task RestoreSettingsAsync()
    {
        try
        {
            var settings = await _settingsStore.LoadAsync();
            _loading = true;
            _equalizer.SetPreamp(settings.Preamp);
            _preamp.Value = settings.Preamp;
            var count = Math.Min((int)_equalizer.BandCount, settings.Bands.Length);
            for (var i = 0; i < count; i++)
                _equalizer.SetAmp(settings.Bands[i], (uint)i);
            _enabled.IsChecked = settings.Enabled;
            BuildBands();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine("Equalizer settings restore failed: " + ex);
        }
        finally
        {
            _loading = false;
        }
        Apply();
    }

    private async Task SaveSettingsAsync()
    {
        try
        {
            var bands = new float[_equalizer.BandCount];
            for (uint i = 0; i < _equalizer.BandCount; i++)
                bands[i] = _equalizer.Amp(i);
            await _settingsStore.SaveAsync(new EqualizerSettings(
                _enabled.IsChecked == true, _equalizer.Preamp, bands));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine("Equalizer settings save failed: " + ex);
        }
    }

    private void BuildPresets()
    {
        _loading = true;
        _presets.Items.Clear();
        _presets.Items.Add("Пользовательский");
        for (uint i = 0; i < _equalizer.PresetCount; i++)
            _presets.Items.Add(_equalizer.PresetName(i) ?? ("Preset " + i));
        _presets.SelectedIndex = 0;
        _presets.SelectionChanged += (_, _) => ApplyPreset();
        _loading = false;
    }

    private void BuildBands()
    {
        _bands.Children.Clear();
        for (uint i = 0; i < _equalizer.BandCount; i++)
        {
            var index = i;
            var frequency = _equalizer.BandFrequency(i);
            var label = frequency >= 1000
                ? (frequency / 1000).ToString("0.#") + " kHz"
                : frequency.ToString("0") + " Hz";
            var panel = new StackPanel { Width = 66, Margin = new Thickness(5), HorizontalAlignment = HorizontalAlignment.Center };
            var valueText = new TextBlock
            {
                Text = "0.0 dB",
                TextAlignment = TextAlignment.Center,
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromRgb(232, 170, 184))
            };
            var slider = new Slider
            {
                Orientation = Orientation.Vertical,
                Minimum = -20,
                Maximum = 20,
                Value = _equalizer.Amp(i),
                Height = 220,
                Width = 38,
                TickFrequency = 1,
                IsSnapToTickEnabled = false
            };
            slider.ValueChanged += (_, e) =>
            {
                if (_loading) return;
                _equalizer.SetAmp((float)e.NewValue, index);
                valueText.Text = e.NewValue.ToString("+0.0;-0.0;0.0") + " dB";
                _presets.SelectedIndex = 0;
                Apply();
            };
            valueText.Text = slider.Value.ToString("+0.0;-0.0;0.0") + " dB";
            panel.Children.Add(valueText);
            panel.Children.Add(slider);
            panel.Children.Add(new TextBlock
            {
                Text = label,
                TextAlignment = TextAlignment.Center,
                FontSize = 10,
                Foreground = Brushes.Gainsboro
            });
            _bands.Children.Add(panel);
        }
    }

    private void ApplyPreset()
    {
        if (_loading || _presets.SelectedIndex <= 0) return;
        var presetIndex = (uint)(_presets.SelectedIndex - 1);
        using var preset = new Equalizer(presetIndex);
        _loading = true;
        _equalizer.SetPreamp(preset.Preamp);
        _preamp.Value = preset.Preamp;
        for (uint i = 0; i < _equalizer.BandCount; i++)
            _equalizer.SetAmp(preset.Amp(i), i);
        BuildBands();
        _loading = false;
        Apply();
    }

    private void ApplyPreamp()
    {
        if (_loading) return;
        _equalizer.SetPreamp((float)_preamp.Value);
        Apply();
    }

    private void Apply()
    {
        if (_enabled.IsChecked == true) _player.SetEqualizer(_equalizer);
    }
}

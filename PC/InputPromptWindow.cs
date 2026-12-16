using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ChiyuriPlayer.PC;

public sealed class InputPromptWindow : Window
{
    private readonly TextBox _input = new();
    public string Value => _input.Text;

    public InputPromptWindow(string title, string prompt, string initialValue = "")
    {
        Title = title;
        Width = 480;
        Height = 190;
        MinWidth = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        Background = new SolidColorBrush(Color.FromRgb(25, 12, 17));
        Foreground = Brushes.White;

        var root = new DockPanel { Margin = new Thickness(18) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "Отмена", MinWidth = 85, Margin = new Thickness(4) };
        cancel.Click += (_, _) => DialogResult = false;
        var accept = new Button { Content = "Продолжить", MinWidth = 110, Margin = new Thickness(4), IsDefault = true };
        accept.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_input.Text))
            {
                MessageBox.Show(this, "Поле не должно быть пустым.", title,
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            DialogResult = true;
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(accept);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);

        var body = new StackPanel();
        body.Children.Add(new TextBlock { Text = prompt, Margin = new Thickness(0, 0, 0, 8) });
        _input.Text = initialValue;
        _input.Padding = new Thickness(8);
        _input.Background = new SolidColorBrush(Color.FromRgb(43, 25, 32));
        _input.Foreground = Brushes.White;
        _input.BorderBrush = new SolidColorBrush(Color.FromRgb(112, 32, 51));
        body.Children.Add(_input);
        root.Children.Add(body);
        Content = root;
        Loaded += (_, _) => { _input.Focus(); _input.SelectAll(); };
    }
}

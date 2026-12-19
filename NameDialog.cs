using System.Windows;
using System.Windows.Controls;

namespace DesktopDog;

/// <summary>Asks what the dog should be called.</summary>
public sealed class NameDialog : Window
{
    readonly TextBox _name = new() { MaxLength = 16, FontSize = 16, Padding = new Thickness(6, 4, 6, 4) };

    NameDialog(string current)
    {
        Title = "Name your dog";
        Width = 320;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;

        var save = new Button { Content = "Save", IsDefault = true, Width = 80, Padding = new Thickness(0, 4, 0, 4) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, Width = 80, Margin = new Thickness(8, 0, 0, 0) };
        save.Click += (_, _) => DialogResult = true;

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0),
        };
        buttons.Children.Add(save);
        buttons.Children.Add(cancel);

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = "What should I be called?", FontSize = 14, Margin = new Thickness(0, 0, 0, 8) });
        panel.Children.Add(_name);
        panel.Children.Add(buttons);
        Content = panel;

        _name.Text = current;
        _name.TextChanged += (_, _) => save.IsEnabled = Memory.Tidy(_name.Text) != "";
        save.IsEnabled = Memory.Tidy(current) != "";
        Loaded += (_, _) => { Activate(); _name.Focus(); _name.SelectAll(); };
    }

    /// <summary>Returns the new name, or null if cancelled.</summary>
    public static string? Ask(string current)
    {
        var dialog = new NameDialog(current);
        return dialog.ShowDialog() == true ? Memory.Tidy(dialog._name.Text) : null;
    }
}

using System.Windows;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Settings;
using PlainStart.Core.Storage;
using PlainStart.Shell;

namespace PlainStart.UI;

/// <summary>The few options PlainStart has. Every change applies and saves immediately.</summary>
public partial class SettingsWindow : Window
{
    readonly AppServices _services;
    readonly Action _rerender;
    readonly Action _applyBackground;
    bool _loading = true;

    public SettingsWindow(AppServices services, Action rerender, Action applyBackground)
    {
        _services = services;
        _rerender = rerender;
        _applyBackground = applyBackground;
        InitializeComponent();

        var settings = services.Settings;
        StartWithWindows.IsChecked = Autostart.IsEnabled();
        WinKey.IsChecked = settings.OpenWithWinKey;
        StartButton.IsChecked = settings.OpenWithStartButton;
        PinInExplorer.IsChecked = settings.ShowPinInExplorer;
        TilesPerRow.Value = settings.TilesPerRow;
        PositionLeft.IsChecked = settings.Position == MenuPosition.Left;
        PositionCenter.IsChecked = settings.Position == MenuPosition.Center;
        PositionRight.IsChecked = settings.Position == MenuPosition.Right;
        TilesValue.Text = settings.TilesPerRow.ToString();
        RemoveBackground.IsEnabled = settings.BackgroundImage is not null;
        _loading = false;

        StartWithWindows.Click += (_, _) =>
        {
            if (StartWithWindows.IsChecked == true && Environment.ProcessPath is { } exe)
                Autostart.Enable(exe);
            else
                Autostart.Disable();
        };
        PositionLeft.Checked += (_, _) => SetPosition(MenuPosition.Left);
        PositionCenter.Checked += (_, _) => SetPosition(MenuPosition.Center);
        PositionRight.Checked += (_, _) => SetPosition(MenuPosition.Right);
        PinInExplorer.Click += (_, _) =>
        {
            settings.ShowPinInExplorer = PinInExplorer.IsChecked == true;
            services.SaveSettings();
            if (settings.ShowPinInExplorer && Environment.ProcessPath is { } exe)
                ExplorerVerb.Register(exe);
            else
                ExplorerVerb.Unregister();
        };
        WinKey.Click += (_, _) => ApplyInput();
        StartButton.Click += (_, _) => ApplyInput();
        TilesPerRow.ValueChanged += (_, _) =>
        {
            if (_loading)
                return;
            settings.TilesPerRow = (int)TilesPerRow.Value;
            TilesValue.Text = settings.TilesPerRow.ToString();
            services.SaveSettings();
            _rerender();
        };
        ChooseBackground.Click += (_, _) => ChooseBackgroundImage();
        RemoveBackground.Click += (_, _) => SetBackground(null);
        Exit.Click += (_, _) => App.Quit();
    }

    void ChooseBackgroundImage()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Choose a background image", Filter = BackgroundStore.DialogFilter };
        if (dialog.ShowDialog(this) != true)
            return;
        if (MenuBackground.Load(dialog.FileName) is null)
        {
            MessageBox.Show(this, "PlainStart can't read this picture. Choose a different file.",
                "PlainStart", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        string name;
        try
        {
            name = BackgroundStore.Save(dialog.FileName, AppPaths.DataDir);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Log.Write(ex, "Saving background image");
            MessageBox.Show(this, $"Couldn't save the picture: {ex.Message}", "PlainStart", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        SetBackground(name);
    }

    /// <summary>Stores the choice (null = none, which also deletes the copy) and updates the menu at once.</summary>
    void SetBackground(string? name)
    {
        if (name is null)
        {
            try { BackgroundStore.Clear(AppPaths.DataDir); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Write(ex, "Removing background image"); }
        }
        _services.Settings.BackgroundImage = name;
        _services.SaveSettings();
        _applyBackground();
        RemoveBackground.IsEnabled = name is not null;
    }

    void SetPosition(MenuPosition position)
    {
        if (_loading)
            return;
        _services.Settings.Position = position;
        _services.SaveSettings();
    }

    void ApplyInput()
    {
        _services.Settings.OpenWithWinKey = WinKey.IsChecked == true;
        _services.Settings.OpenWithStartButton = StartButton.IsChecked == true;
        _services.SaveSettings();
        _services.ApplyInputSettings();
    }
}

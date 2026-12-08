using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls.Primitives;
using NitroTray.ViewModels;

namespace NitroTray;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    public bool AllowClose { get; set; }

    public event EventHandler? HiddenToTray;

    public void ShowFromTray()
    {
        Show();

        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;

        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        App.Log($"OnClosing AllowClose={AllowClose}");
        if (!AllowClose)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        base.OnClosing(e);
    }

    private void HideToTray()
    {
        App.Log("HideToTray");
        Hide();
        HiddenToTray?.Invoke(this, EventArgs.Empty);
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => HideToTray();

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Refresh_Click(object sender, RoutedEventArgs e) => _ = _viewModel.RefreshNowAsync();

    private async void ApplyFan_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.ApplyManualAsync();
    }

    private void Slider_DragStarted(object sender, DragStartedEventArgs e)
    {
        _viewModel.IsSliderDragging = true;
    }

    private void Slider_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        _viewModel.IsSliderDragging = false;
        _ = _viewModel.ApplyManualAsync();
    }
}

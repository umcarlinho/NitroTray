using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using NitroTray.Core;
using NitroTray.ViewModels;

namespace NitroTray.Services;

public sealed class TrayIcon : IDisposable
{
    private readonly MainViewModel _viewModel;
    private readonly Action _showWindow;
    private readonly Action _exitApplication;
    private readonly NotifyIcon _notifyIcon;
    private readonly Icon _icon;
    private readonly ContextMenuStrip _menu = new();
    private readonly CancelEventHandler _menuOpeningHandler;
    private bool _hiddenHintShown;

    public TrayIcon(MainViewModel viewModel, Action showWindow, Action exitApplication)
    {
        _viewModel = viewModel;
        _showWindow = showWindow;
        _exitApplication = exitApplication;

        try
        {
            _icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!)
                    ?? (Icon)SystemIcons.Application.Clone();
        }
        catch
        {
            _icon = (Icon)SystemIcons.Application.Clone();
        }

        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Visible = true,
            Text = "NitroTray",
            ContextMenuStrip = _menu,
        };

        _notifyIcon.DoubleClick += (_, _) => _showWindow();
        _menuOpeningHandler = (_, _) => BuildMenu();
        _menu.Opening += _menuOpeningHandler;
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        _viewModel.OperationFailed += OnOperationFailed;
        UpdateText();
    }

    public void ShowHiddenHint()
    {
        if (_hiddenHintShown)
            return;

        _hiddenHintShown = true;
        _notifyIcon.BalloonTipTitle = "NitroTray";
        _notifyIcon.BalloonTipText = "O aplicativo continua ativo na bandeja. Botão direito no ícone para sair.";
        _notifyIcon.BalloonTipIcon = ToolTipIcon.Info;
        _notifyIcon.ShowBalloonTip(3500);
    }

    private void BuildMenu()
    {
        _menu.Items.Clear();

        var openItem = new ToolStripMenuItem("Abrir NitroTray")
        {
            Font = new Font(_menu.Font, System.Drawing.FontStyle.Bold),
        };
        openItem.Click += (_, _) => _showWindow();
        _menu.Items.Add(openItem);
        _menu.Items.Add(new ToolStripSeparator());

        var modeMenu = new ToolStripMenuItem("Modo de operação");
        foreach (ModeOption option in _viewModel.Modes)
        {
            var item = new ToolStripMenuItem(option.Name)
            {
                Checked = _viewModel.SelectedMode == option.Mode,
            };

            OperatingMode mode = option.Mode;
            item.Click += (_, _) => _viewModel.SelectedMode = mode;
            modeMenu.DropDownItems.Add(item);
        }

        _menu.Items.Add(modeMenu);

        var fanMenu = new ToolStripMenuItem("Ventoinhas");
        foreach (FanOption option in _viewModel.FanOptions)
        {
            var item = new ToolStripMenuItem(option.Name)
            {
                Checked = _viewModel.SelectedFanBehavior == option.Behavior,
            };

            FanBehavior behavior = option.Behavior;
            item.Click += (_, _) => _viewModel.SelectedFanBehavior = behavior;
            fanMenu.DropDownItems.Add(item);
        }

        fanMenu.DropDownItems.Add(new ToolStripSeparator());
        fanMenu.DropDownItems.Add(new ToolStripMenuItem($"CPU  {_viewModel.CpuRpmText}") { Enabled = false });
        fanMenu.DropDownItems.Add(new ToolStripMenuItem($"GPU  {_viewModel.GpuRpmText}") { Enabled = false });
        fanMenu.DropDownItems.Add(new ToolStripSeparator());

        var manualItem = new ToolStripMenuItem("Ajustar manualmente...");
        manualItem.Click += (_, _) => _showWindow();
        fanMenu.DropDownItems.Add(manualItem);

        _menu.Items.Add(fanMenu);

        var tempMenu = new ToolStripMenuItem("Temperaturas");
        tempMenu.DropDownItems.Add(new ToolStripMenuItem($"CPU  {_viewModel.CpuTempText} °C") { Enabled = false });
        tempMenu.DropDownItems.Add(new ToolStripMenuItem($"GPU  {_viewModel.GpuTempText} °C") { Enabled = false });
        tempMenu.DropDownItems.Add(new ToolStripMenuItem($"Sistema  {_viewModel.SystemTempText} °C") { Enabled = false });
        _menu.Items.Add(tempMenu);

        _menu.Items.Add(new ToolStripSeparator());

        var exitItem = new ToolStripMenuItem("Sair");
        exitItem.Click += (_, _) => _exitApplication();
        _menu.Items.Add(exitItem);
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.TrayText) or null)
            UpdateText();
    }

    private void OnOperationFailed(string message)
    {
        _notifyIcon.BalloonTipTitle = "NitroTray";
        _notifyIcon.BalloonTipText = message.Length > 220 ? message[..220] : message;
        _notifyIcon.BalloonTipIcon = ToolTipIcon.Warning;
        _notifyIcon.ShowBalloonTip(4000);
    }

    private void UpdateText()
    {
        string text = _viewModel.TrayText;
        _notifyIcon.Text = text.Length > 63 ? text[..63] : text;
    }

    public void Dispose()
    {
        _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        _viewModel.OperationFailed -= OnOperationFailed;
        _menu.Opening -= _menuOpeningHandler;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _icon.Dispose();
    }
}

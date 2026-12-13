using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using NitroTray.Services;
using NitroTray.ViewModels;

namespace NitroTray;

public partial class App : Application
{
    private const string MutexName = @"Local\NitroTray.SingleInstance";
    private const string ShowEventName = @"Local\NitroTray.ShowWindow";

    private static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NitroTray", "startup.log");

    private Mutex? _mutex;
    private bool _ownsMutex;
    private EventWaitHandle? _showEvent;
    private CancellationTokenSource? _showListenerCts;
    private MainViewModel? _viewModel;
    private MainWindow? _window;
    private TrayIcon? _tray;

    internal static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.AppendAllText(
                LogPath,
                $"[{DateTime.Now:HH:mm:ss.fff}] [{Environment.ProcessId}] {message}{Environment.NewLine}");
        }
        catch
        {
            // log é best-effort
        }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        _mutex = new Mutex(true, MutexName, out bool createdNew);
        _ownsMutex = createdNew;

        if (!createdNew)
        {
            SignalExistingInstance();
            Environment.Exit(0);
            return;
        }

        try
        {
            File.Delete(LogPath);
        }
        catch
        {
            // ignora
        }

        Log($"OnStartup início (session {System.Diagnostics.Process.GetCurrentProcess().SessionId})");
        Log("Mutex criado=True");

        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _showListenerCts = new CancellationTokenSource();
        CancellationToken showToken = _showListenerCts.Token;
        _ = System.Threading.Tasks.Task.Run(() => ListenForShowRequests(showToken));

        try
        {
            _viewModel = new MainViewModel();
            Log("View model criado.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Não foi possível acessar a interface AcerGamingFunction (WMI).\n\n" +
                "Verifique se o aplicativo está sendo executado como administrador.\n\n" +
                ex.Message,
                "NitroTray",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown();
            return;
        }

        if (Array.IndexOf(e.Args, "--self-test") >= 0)
        {
            _ = RunSelfTestAsync();
            return;
        }

        bool startHidden = Array.IndexOf(e.Args, "--tray") >= 0
            || Array.IndexOf(e.Args, "--start-minimized") >= 0;

        // O app vive na bandeja: fechar a janela não deve encerrar o processo.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _window = new MainWindow(_viewModel);
        Log("Janela criada.");
        _tray = new TrayIcon(_viewModel, ShowWindow, ExitApplication);
        Log("Ícone de bandeja instalado.");

        _window.HiddenToTray += (_, _) => _tray.ShowHiddenHint();

        if (startHidden)
        {
            Log("Iniciado oculto, apenas na bandeja.");
        }
        else
        {
            _window.Show();
            Log($"Janela exibida (Visible={_window.IsVisible}).");
        }

        _ = _viewModel.InitializeAsync();
        Log("InitializeAsync disparado.");

        if (Array.IndexOf(e.Args, "--dump-ui") >= 0)
            _ = DumpUiAsync();
    }

    private async System.Threading.Tasks.Task DumpUiAsync()
    {
        await System.Threading.Tasks.Task.Delay(3500);
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NitroTray");
            Directory.CreateDirectory(dir);
            UiDiagnostics.Dump(_window!, Path.Combine(dir, "ui-dump"));
            Log("Dump de UI gravado.");
        }
        catch (Exception ex)
        {
            Log("Falha no dump de UI: " + ex);
        }
    }

    private async System.Threading.Tasks.Task RunSelfTestAsync()
    {
        int exitCode = 1;
        try
        {
            string report = await _viewModel!.RunSelfTestAsync();
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NitroTray");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "self-test.log"), report, new System.Text.UTF8Encoding(true));
            exitCode = report.Contains("RESULTADO: OK") ? 0 : 2;
        }
        catch (Exception ex)
        {
            Log("Self-test falhou: " + ex);
            exitCode = 3;
        }

        await Dispatcher.InvokeAsync(() => Shutdown(exitCode));
    }

    private void ShowWindow()
    {
        if (_window is null)
            return;

        _window.ShowFromTray();
    }

    private static void SignalExistingInstance()
    {
        try
        {
            using EventWaitHandle handle = EventWaitHandle.OpenExisting(ShowEventName);
            handle.Set();
        }
        catch
        {
            // a outra instância pode ainda não ter criado o evento
        }
    }

    private void ListenForShowRequests(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (!_showEvent!.WaitOne(250))
                    continue;

                if (token.IsCancellationRequested)
                    break;

                Dispatcher.InvokeAsync(() =>
                {
                    try
                    {
                        ShowWindow();
                    }
                    catch
                    {
                        // janela em processo de fechamento
                    }
                });
            }
        }
        catch (ObjectDisposedException)
        {
            // encerrando
        }
    }

    private void ExitApplication()
    {
        Log("Sair solicitado pela bandeja.");
        if (_window is not null)
            _window.AllowClose = true;

        Shutdown();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log("EXCEÇÃO NÃO TRATADA: " + e.Exception);
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NitroTray");
            Directory.CreateDirectory(dir);
            File.AppendAllText(
                Path.Combine(dir, "error.log"),
                $"[{DateTime.Now:u}] {e.Exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // log é best-effort
        }

        MessageBox.Show(
            "Ocorreu um erro inesperado no NitroTray:\n\n" + e.Exception.Message,
            "NitroTray",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);

        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log($"OnExit (código {e.ApplicationExitCode}).");

        try { _showListenerCts?.Cancel(); } catch { /* ignorado */ }
        try { _showEvent?.Set(); } catch { /* ignorado */ }

        _tray?.Dispose();
        _viewModel?.Dispose();

        _showEvent?.Dispose();
        _showListenerCts?.Dispose();

        if (_mutex is not null)
        {
            if (_ownsMutex)
            {
                try { _mutex.ReleaseMutex(); } catch { /* já liberado */ }
            }

            _mutex.Dispose();
        }

        base.OnExit(e);
    }
}

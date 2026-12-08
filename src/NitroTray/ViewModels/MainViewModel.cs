using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Threading;
using NitroTray.Core;

namespace NitroTray.ViewModels;

public sealed record ModeOption(OperatingMode Mode, string Name, string Description);

public sealed record FanOption(FanBehavior Behavior, string Name);

public sealed record UsbChargeOption(int Percent, string Name);

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private static readonly (OperatingMode Mode, string Name, string Description)[] AllModes =
    {
        (OperatingMode.Quiet, "Silencioso", "Menor ruído"),
        (OperatingMode.Balanced, "Equilibrado", "Uso diário"),
        (OperatingMode.Performance, "Desempenho", "Máximo do hardware"),
        (OperatingMode.Turbo, "Turbo", "Desempenho extremo"),
        (OperatingMode.Eco, "Eco", "Economia de energia"),
    };

    private static readonly Brush TempCool = CreateBrush("#F4F5F7");
    private static readonly Brush TempWarm = CreateBrush("#F5A524");
    private static readonly Brush TempHot = CreateBrush("#FF5A67");
    private static readonly Brush StatusOk = CreateBrush("#37D67A");
    private static readonly Brush StatusError = CreateBrush("#FF5A67");

    private readonly AcerGaming _gaming;
    private readonly SemaphoreSlim _io = new(1, 1);
    private readonly DispatcherTimer _timer;

    private bool _suppressSelection = true;
    private bool _suppressPower = true;
    private uint _knownMask;

    private string _modelName = "ANV15-51";
    private OperatingMode _selectedMode = OperatingMode.Balanced;
    private FanBehavior _selectedFanBehavior = FanBehavior.Auto;
    private double _manualCpu = 50;
    private double _manualGpu = 50;

    private bool _batterySupported;
    private bool _batteryLimitEnabled;
    private bool _usbChargeSupported;
    private bool _usbChargeEnabled;
    private int _selectedUsbChargeLimit = 30;

    private string _cpuTempText = "—";
    private string _gpuTempText = "—";
    private string _systemTempText = "—";
    private double _cpuTempBar;
    private double _gpuTempBar;
    private double _systemTempBar;
    private Brush _cpuTempBrush = TempCool;
    private Brush _gpuTempBrush = TempCool;
    private Brush _systemTempBrush = TempCool;

    private string _cpuRpmText = "—";
    private string _gpuRpmText = "—";
    private string _cpuFanDetail = "Lendo...";
    private string _gpuFanDetail = "Lendo...";
    private string _systemFanDetail = "Sensor do chassi";

    private string _statusMessage = "Inicializando...";
    private Brush _statusBrush = StatusOk;

    public MainViewModel()
    {
        _gaming = new AcerGaming();

        UpdateModeOptions(0x53);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _timer.Tick += async (_, _) => await RefreshAsync();
        _timer.Start();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public event Action<string>? OperationFailed;

    public ObservableCollection<ModeOption> Modes { get; } = new();

    public IReadOnlyList<FanOption> FanOptions { get; } = new[]
    {
        new FanOption(FanBehavior.Auto, "Automático"),
        new FanOption(FanBehavior.Max, "Máximo"),
        new FanOption(FanBehavior.Manual, "Manual"),
    };

    public IReadOnlyList<UsbChargeOption> UsbChargeOptions { get; } = new[]
    {
        new UsbChargeOption(10, "10%"),
        new UsbChargeOption(20, "20%"),
        new UsbChargeOption(30, "30%"),
    };

    public string ModelName
    {
        get => _modelName;
        private set => Set(ref _modelName, value);
    }

    public OperatingMode SelectedMode
    {
        get => _selectedMode;
        set
        {
            if (_selectedMode == value)
                return;

            OperatingMode previous = _selectedMode;
            _selectedMode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TrayText));

            if (!_suppressSelection)
                _ = ApplyModeAsync(value, previous);
        }
    }

    public FanBehavior SelectedFanBehavior
    {
        get => _selectedFanBehavior;
        set
        {
            if (_selectedFanBehavior == value)
                return;

            FanBehavior previous = _selectedFanBehavior;
            _selectedFanBehavior = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsManual));
            OnPropertyChanged(nameof(FanFootnote));
            OnPropertyChanged(nameof(TrayText));

            if (!_suppressSelection)
                _ = ApplyFanBehaviorAsync(value, previous);
        }
    }

    public bool IsManual => SelectedFanBehavior == FanBehavior.Manual;

    public bool IsSliderDragging { get; set; }

    public double ManualCpu
    {
        get => _manualCpu;
        set => Set(ref _manualCpu, Math.Clamp(Math.Round(value), 30, 100));
    }

    public double ManualGpu
    {
        get => _manualGpu;
        set => Set(ref _manualGpu, Math.Clamp(Math.Round(value), 30, 100));
    }

    public string FanFootnote => SelectedFanBehavior switch
    {
        FanBehavior.Auto => "As ventoinhas seguem o perfil térmico.",
        FanBehavior.Max => "Velocidade máxima fixa. Ruído elevado.",
        FanBehavior.Manual => "Controle manual entre 30% e 100%.",
        _ => string.Empty,
    };

    // ------------------------------- Bateria / USB -------------------------------

    public bool BatterySupported
    {
        get => _batterySupported;
        private set
        {
            if (Set(ref _batterySupported, value))
                OnPropertyChanged(nameof(BatteryHint));
        }
    }

    public bool BatteryLimitEnabled
    {
        get => _batteryLimitEnabled;
        set
        {
            if (_batteryLimitEnabled == value)
                return;

            _batteryLimitEnabled = value;
            OnPropertyChanged();

            if (!_suppressPower && _batterySupported)
                _ = ApplyBatteryLimitAsync(value);
        }
    }

    public string BatteryHint => _batterySupported
        ? "Limita a carga a 80% para prolongar a vida da bateria."
        : "Controle de carga não disponível neste modelo.";

    public bool UsbChargeSupported
    {
        get => _usbChargeSupported;
        private set
        {
            if (Set(ref _usbChargeSupported, value))
                OnPropertyChanged(nameof(UsbChargeHint));
        }
    }

    public bool UsbChargeEnabled
    {
        get => _usbChargeEnabled;
        set
        {
            if (_usbChargeEnabled == value)
                return;

            _usbChargeEnabled = value;
            OnPropertyChanged();

            if (!_suppressPower && _usbChargeSupported)
                _ = ApplyUsbChargeAsync(value, _selectedUsbChargeLimit);
        }
    }

    public int SelectedUsbChargeLimit
    {
        get => _selectedUsbChargeLimit;
        set
        {
            if (_selectedUsbChargeLimit == value)
                return;

            _selectedUsbChargeLimit = value;
            OnPropertyChanged();

            if (!_suppressPower && _usbChargeSupported)
                _ = ApplyUsbChargeAsync(_usbChargeEnabled, value);
        }
    }

    public string UsbChargeHint => _usbChargeSupported
        ? "Alimenta as portas USB enquanto o notebook está desligado."
        : "Não disponível neste modelo.";

    public string CpuTempText
    {
        get => _cpuTempText;
        private set => Set(ref _cpuTempText, value);
    }

    public string GpuTempText
    {
        get => _gpuTempText;
        private set => Set(ref _gpuTempText, value);
    }

    public string SystemTempText
    {
        get => _systemTempText;
        private set => Set(ref _systemTempText, value);
    }

    public double CpuTempBar
    {
        get => _cpuTempBar;
        private set => Set(ref _cpuTempBar, value);
    }

    public double GpuTempBar
    {
        get => _gpuTempBar;
        private set => Set(ref _gpuTempBar, value);
    }

    public double SystemTempBar
    {
        get => _systemTempBar;
        private set => Set(ref _systemTempBar, value);
    }

    public Brush CpuTempBrush
    {
        get => _cpuTempBrush;
        private set => Set(ref _cpuTempBrush, value);
    }

    public Brush GpuTempBrush
    {
        get => _gpuTempBrush;
        private set => Set(ref _gpuTempBrush, value);
    }

    public Brush SystemTempBrush
    {
        get => _systemTempBrush;
        private set => Set(ref _systemTempBrush, value);
    }

    public string CpuRpmText
    {
        get => _cpuRpmText;
        private set => Set(ref _cpuRpmText, value);
    }

    public string GpuRpmText
    {
        get => _gpuRpmText;
        private set => Set(ref _gpuRpmText, value);
    }

    public string CpuFanDetail
    {
        get => _cpuFanDetail;
        private set => Set(ref _cpuFanDetail, value);
    }

    public string GpuFanDetail
    {
        get => _gpuFanDetail;
        private set => Set(ref _gpuFanDetail, value);
    }

    public string SystemFanDetail
    {
        get => _systemFanDetail;
        private set => Set(ref _systemFanDetail, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => Set(ref _statusMessage, value);
    }

    public Brush StatusBrush
    {
        get => _statusBrush;
        private set => Set(ref _statusBrush, value);
    }

    public string TrayText
    {
        get
        {
            string cpu = CpuTempText == "—" ? "—" : CpuTempText + "°C";
            string gpu = GpuTempText == "—" ? "—" : GpuTempText + "°C";
            return $"NitroTray • {ModeName(SelectedMode)} • {cpu} / {gpu}";
        }
    }

    public async Task InitializeAsync()
    {
        try
        {
            ModelName = await Task.Run(() => _gaming.ModelName);
            App.Log($"ModelName={ModelName}");
            await RefreshAsync();
            App.Log("InitializeAsync concluído.");
        }
        catch (Exception ex)
        {
            SetError("Falha ao inicializar", ex, notify: false);
        }
    }

    public Task RefreshNowAsync() => RefreshAsync();

    // Exercita os mesmos caminhos usados pela interface (aplicar + verificar + restaurar).
    internal async Task<string> RunSelfTestAsync()
    {
        var report = new StringBuilder();
        void Line(string text)
        {
            report.AppendLine(text);
            App.Log("[selftest] " + text);
        }

        GamingSnapshot original = await Task.Run(() => _gaming.Read());
        Line($"Estado inicial: modo={original.Mode} fans={original.FanBehavior} manual={original.CpuFanPercent}/{original.GpuFanPercent}");

        bool ok = true;

        OperatingMode testMode = original.Mode == OperatingMode.Quiet ? OperatingMode.Balanced : OperatingMode.Quiet;
        await ApplyModeAsync(testMode, original.Mode);
        GamingSnapshot afterMode = await Task.Run(() => _gaming.Read());
        OperatingMode modeAfter = afterMode.Mode;
        ok &= modeAfter == testMode;
        Line($"Modo: aplicado {testMode}, lido {modeAfter} -> {(modeAfter == testMode ? "OK" : "FALHA")}");

        FanBehavior testFan = original.FanBehavior == FanBehavior.Auto ? FanBehavior.Max : FanBehavior.Auto;
        await ApplyFanBehaviorAsync(testFan, original.FanBehavior);
        GamingSnapshot afterFan = await Task.Run(() => _gaming.Read());
        FanBehavior fanAfter = afterFan.FanBehavior;
        ok &= fanAfter == testFan;
        Line($"Fans: aplicado {testFan}, lido {fanAfter} -> {(fanAfter == testFan ? "OK" : "FALHA")}");

        int savedCpu = original.CpuFanPercent is >= 30 and <= 100 ? original.CpuFanPercent : 35;
        int savedGpu = original.GpuFanPercent is >= 30 and <= 100 ? original.GpuFanPercent : 36;

        ManualCpu = 35;
        ManualGpu = 36;
        await ApplyManualAsync();
        GamingSnapshot manualAfter = await Task.Run(() => _gaming.Read());
        bool manualOk = manualAfter.FanBehavior == FanBehavior.Manual
                        && manualAfter.CpuFanPercent == 35
                        && manualAfter.GpuFanPercent == 36;
        ok &= manualOk;
        Line($"Manual 35/36: comportamento={manualAfter.FanBehavior}, lido={manualAfter.CpuFanPercent}/{manualAfter.GpuFanPercent} -> {(manualOk ? "OK" : "FALHA")}");

        // Restaura o estado original.
        if (original.FanBehavior == FanBehavior.Manual)
        {
            ManualCpu = savedCpu;
            ManualGpu = savedGpu;
            await ApplyManualAsync();
        }
        else
        {
            await ApplyFanBehaviorAsync(original.FanBehavior, FanBehavior.Manual);
        }

        await ApplyModeAsync(original.Mode, testMode);

        GamingSnapshot restored = await Task.Run(() => _gaming.Read());
        bool restoredOk = restored.Mode == original.Mode && restored.FanBehavior == original.FanBehavior;
        ok &= restoredOk;
        Line($"Restaurado: modo={restored.Mode} fans={restored.FanBehavior} -> {(restoredOk ? "OK" : "FALHA")}");
        Line(ok ? "RESULTADO: OK" : "RESULTADO: FALHA");

        return report.ToString();
    }

    public async Task ApplyManualAsync()
    {
        int cpu = (int)Math.Clamp(Math.Round(ManualCpu), 30, 100);
        int gpu = (int)Math.Clamp(Math.Round(ManualGpu), 30, 100);

        await _io.WaitAsync();
        try
        {
            await Task.Run(() =>
            {
                _gaming.SetFanSpeed(cpu, gpu);
                _gaming.SetFanBehavior(FanBehavior.Manual);
            });

            _suppressSelection = true;
            SelectedFanBehavior = FanBehavior.Manual;
            _suppressSelection = false;

            StatusBrush = StatusOk;
            StatusMessage = $"Velocidade manual aplicada: CPU {cpu}% / GPU {gpu}%.";
        }
        catch (Exception ex)
        {
            SetError("Falha ao aplicar a velocidade manual", ex);
            return;
        }
        finally
        {
            _io.Release();
        }

        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (!await _io.WaitAsync(0))
            return;

        try
        {
            GamingSnapshot snapshot = await Task.Run(() => _gaming.Read());
            ApplySnapshot(snapshot);

            try
            {
                BatteryStatus battery = await Task.Run(() => _gaming.ReadBatteryStatus());
                UsbChargeStatus usb = await Task.Run(() => _gaming.ReadUsbCharge());
                ApplyPower(battery, usb);
            }
            catch (Exception ex)
            {
                App.Log("Falha ao ler bateria/USB: " + ex.Message);
                BatterySupported = false;
                UsbChargeSupported = false;
            }
        }
        catch (Exception ex)
        {
            SetError("Falha ao ler os sensores", ex, notify: false);
        }
        finally
        {
            _io.Release();
        }
    }

    private void ApplySnapshot(GamingSnapshot snapshot)
    {
        // A troca de ItemsSource pode reescrever SelectedValue; nunca deixe isso
        // disparar uma escrita no hardware.
        _suppressSelection = true;
        try
        {
            UpdateModeOptions(snapshot.SupportedModesMask);
            EnsureModePresent(snapshot.Mode);
            SelectedMode = snapshot.Mode;
            SelectedFanBehavior = snapshot.FanBehavior;
        }
        finally
        {
            _suppressSelection = false;
        }

        CpuTempText = FormatTemp(snapshot.CpuTemperature);
        GpuTempText = FormatTemp(snapshot.GpuTemperature);
        SystemTempText = FormatTemp(snapshot.SystemTemperature);

        CpuTempBar = Math.Clamp(snapshot.CpuTemperature, 0, 100);
        GpuTempBar = Math.Clamp(snapshot.GpuTemperature, 0, 100);
        SystemTempBar = Math.Clamp(snapshot.SystemTemperature, 0, 100);

        CpuTempBrush = TempBrush(snapshot.CpuTemperature);
        GpuTempBrush = TempBrush(snapshot.GpuTemperature);
        SystemTempBrush = TempBrush(snapshot.SystemTemperature);

        CpuRpmText = FormatRpm(snapshot.CpuFanRpm);
        GpuRpmText = FormatRpm(snapshot.GpuFanRpm);
        CpuFanDetail = snapshot.CpuFanRpm > 0 ? FormatRpm(snapshot.CpuFanRpm) : "Ventoinha parada";
        GpuFanDetail = snapshot.GpuTemperature <= 0
            ? "dGPU inativa"
            : snapshot.GpuFanRpm > 0 ? FormatRpm(snapshot.GpuFanRpm) : "Ventoinha parada";
        SystemFanDetail = "Sensor do chassi";

        if (!IsSliderDragging)
        {
            ManualCpu = NormalizeManual(snapshot.CpuFanPercent);
            ManualGpu = NormalizeManual(snapshot.GpuFanPercent);
        }

        StatusBrush = StatusOk;
        StatusMessage = $"Sincronizado às {DateTime.Now:HH:mm:ss}";
        OnPropertyChanged(nameof(TrayText));
    }

    private void ApplyPower(BatteryStatus battery, UsbChargeStatus usb)
    {
        // A sincronização não deve disparar escritas no firmware.
        _suppressPower = true;
        try
        {
            BatterySupported = battery.HealthLimitSupported;
            UsbChargeSupported = usb.Supported;

            BatteryLimitEnabled = battery.HealthLimitEnabled;
            UsbChargeEnabled = usb.Enabled;
            SelectedUsbChargeLimit = usb.Percent;
        }
        finally
        {
            _suppressPower = false;
        }
    }

    private async Task ApplyBatteryLimitAsync(bool enabled)
    {
        await _io.WaitAsync();
        try
        {
            await Task.Run(() => _gaming.SetBatteryLimit(enabled));
            StatusBrush = StatusOk;
            StatusMessage = enabled
                ? "Limite de carga em 80% ativado."
                : "Limite de carga desativado (100%).";
        }
        catch (Exception ex)
        {
            _suppressPower = true;
            BatteryLimitEnabled = !enabled;
            _suppressPower = false;
            SetError("Falha ao alterar o limite de bateria", ex);
            return;
        }
        finally
        {
            _io.Release();
        }

        await RefreshAsync();
    }

    private async Task ApplyUsbChargeAsync(bool enabled, int percent)
    {
        await _io.WaitAsync();
        try
        {
            await Task.Run(() => _gaming.SetUsbCharge(enabled, percent));
            StatusBrush = StatusOk;
            StatusMessage = enabled
                ? $"Carregamento USB ligado (limite {percent}%)."
                : "Carregamento USB com o PC desligado desativado.";
        }
        catch (Exception ex)
        {
            SetError("Falha ao alterar o carregamento USB", ex);
        }
        finally
        {
            _io.Release();
        }

        await RefreshAsync();
    }

    internal async Task ApplyModeAsync(OperatingMode mode, OperatingMode previous)
    {
        await _io.WaitAsync();
        try
        {
            StatusMessage = $"Aplicando modo {ModeName(mode)}...";
            await Task.Run(() => _gaming.SetMode(mode));
            StatusBrush = StatusOk;
            StatusMessage = $"Modo {ModeName(mode)} aplicado.";
        }
        catch (Exception ex)
        {
            _suppressSelection = true;
            SelectedMode = previous;
            _suppressSelection = false;
            SetError($"Falha ao aplicar o modo {ModeName(mode)}", ex);
            return;
        }
        finally
        {
            _io.Release();
        }

        await RefreshAsync();
    }

    internal async Task ApplyFanBehaviorAsync(FanBehavior behavior, FanBehavior previous)
    {
        await _io.WaitAsync();
        try
        {
            int cpu = (int)Math.Clamp(Math.Round(ManualCpu), 30, 100);
            int gpu = (int)Math.Clamp(Math.Round(ManualGpu), 30, 100);

            await Task.Run(() =>
            {
                if (behavior == FanBehavior.Manual)
                    _gaming.SetFanSpeed(cpu, gpu);

                _gaming.SetFanBehavior(behavior);
            });

            StatusBrush = StatusOk;
            StatusMessage = behavior switch
            {
                FanBehavior.Auto => "Ventoinhas em automático.",
                FanBehavior.Max => "Ventoinhas no máximo.",
                _ => $"Ventoinhas em manual: CPU {cpu}% / GPU {gpu}%.",
            };
        }
        catch (Exception ex)
        {
            _suppressSelection = true;
            SelectedFanBehavior = previous;
            _suppressSelection = false;
            SetError("Falha ao alterar as ventoinhas", ex);
            return;
        }
        finally
        {
            _io.Release();
        }

        await RefreshAsync();
    }

    private void UpdateModeOptions(uint mask)
    {
        if (mask == 0 || mask == _knownMask)
            return;

        _knownMask = mask;

        List<ModeOption> supported = AllModes
            .Where(m => (mask & (1u << (int)m.Mode)) != 0)
            .Select(m => new ModeOption(m.Mode, m.Name, m.Description))
            .ToList();

        if (supported.Count == 0)
        {
            supported = AllModes
                .Where(m => m.Mode != OperatingMode.Turbo)
                .Select(m => new ModeOption(m.Mode, m.Name, m.Description))
                .ToList();
        }

        Modes.Clear();
        foreach (ModeOption option in supported)
            Modes.Add(option);
    }

    private void EnsureModePresent(OperatingMode mode)
    {
        if (Modes.Any(m => m.Mode == mode))
            return;

        var entry = AllModes.First(m => m.Mode == mode);
        Modes.Add(new ModeOption(entry.Mode, entry.Name, entry.Description));
    }

    private void SetError(string context, Exception ex, bool notify = true)
    {
        App.Log($"ERRO {context}: {ex.GetType().Name}: {ex.Message}");
        StatusBrush = StatusError;
        StatusMessage = $"{context}: {ex.Message}";

        if (notify)
            OperationFailed?.Invoke(StatusMessage);
    }

    private static string FormatTemp(int value)
        => value is > 0 and <= 130 ? value.ToString(PtBr) : "—";

    private static string FormatRpm(int rpm)
        => rpm <= 0 ? "0 RPM" : rpm.ToString("N0", PtBr) + " RPM";

    private static double NormalizeManual(int percent)
        => percent is >= 30 and <= 100 ? percent : 50;

    private static Brush TempBrush(int temperature)
    {
        if (temperature <= 0)
            return TempCool;

        if (temperature >= 88)
            return TempHot;

        return temperature >= 75 ? TempWarm : TempCool;
    }

    private static string ModeName(OperatingMode mode)
        => AllModes.FirstOrDefault(m => m.Mode == mode).Name ?? mode.ToString();

    private static Brush CreateBrush(string color)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(color)!;
        brush.Freeze();
        return brush;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    public void Dispose()
    {
        _timer.Stop();
        _gaming.Dispose();
        _io.Dispose();
    }
}

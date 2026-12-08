namespace NitroTray.Core;

/// <summary>Modos de operação expostos pelo firmware (valores=bits do mask 0x0A).</summary>
public enum OperatingMode
{
    Quiet = 0,
    Balanced = 1,
    Performance = 4,
    Turbo = 5,
    Eco = 6,
}

/// <summary>Comportamento das ventoinhas (método WMI 14/15).</summary>
public enum FanBehavior
{
    Auto = 1,
    Max = 2,
    Manual = 3,
}

public sealed record GamingSnapshot(
    OperatingMode Mode,
    uint SupportedModesMask,
    FanBehavior FanBehavior,
    int CpuFanPercent,
    int GpuFanPercent,
    int CpuTemperature,
    int GpuTemperature,
    int SystemTemperature,
    int CpuFanRpm,
    int GpuFanRpm)
{
    public bool CpuTemperatureAvailable => CpuTemperature >= 0;
    public bool GpuTemperatureAvailable => GpuTemperature >= 0;
    public bool SystemTemperatureAvailable => SystemTemperature >= 0;
}

/// <summary>Estado do controle de saúde da bateria (limite de carga em 80% — WMI BatteryControl).</summary>
public sealed record BatteryStatus(
    bool HealthLimitSupported,
    bool HealthLimitEnabled,
    bool CalibrationSupported,
    bool CalibrationEnabled);

/// <summary>Carregamento USB com o notebook desligado (APGeAction, função 4).</summary>
public sealed record UsbChargeStatus(
    bool Supported,
    bool Enabled,
    int Percent);

public sealed class AcerWmiException(string message, uint status) : Exception(message)
{
    public uint Status { get; } = status;
}

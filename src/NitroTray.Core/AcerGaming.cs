using System.Management;

namespace NitroTray.Core;

/// <summary>
/// Acesso ao WMI ACPI <c>AcerGamingFunction</c> (GUID 7A4DDFE7-5B5D-40B4-8595-4408E0CC7F56).
/// Todas as chamadas são serializadas: o firmware compartilha o caminho SMM entre os
/// métodos e chamadas concorrentes corrompem as respostas.
/// </summary>
public sealed class AcerGaming : IDisposable
{
    private const string WmiNamespace = @"root\WMI";
    private const string WmiClass = "AcerGamingFunction";
    private const string BatteryClass = "BatteryControl";
    private const string ApgeClass = "APGeAction";

    // Bitmap de ventoinhas: bit 0 = fan id 1 (CPU), bit 3 = fan id 4 (GPU).
    private const uint FanBitmap = 0x09;
    private const int CpuFanId = 1;
    private const int GpuFanId = 4;

    // BatteryControl: índice fixo de bateria usado pelo software da Acer.
    private const byte BatteryIndex = 0x01;
    private const byte BatteryHealthFunction = 0x01;

    // APGeAction: função 4 = carregamento USB com o notebook desligado.
    private const uint ApgeUsbFunction = 0x04;
    private const uint ApgeUsbOn = 0x0F;
    private const uint ApgeUsbOff = 0x1F;

    private readonly object _gate = new();
    private readonly ManagementScope _scope;
    private readonly ManagementPath _path;
    private readonly ManagementPath? _batteryPath;
    private readonly ManagementPath? _apgePath;

    public AcerGaming()
    {
        _scope = new ManagementScope(WmiNamespace);
        _scope.Connect();

        _path = FindInstancePath(WmiClass)
            ?? throw new NotSupportedException("A classe WMI AcerGamingFunction não foi encontrada neste equipamento.");

        // Bateria e USB são opcionais: nem toda máquina expõe as duas classes.
        _batteryPath = FindInstancePath(BatteryClass);
        _apgePath = FindInstancePath(ApgeClass);
    }

    private ManagementPath? FindInstancePath(string className)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(_scope, new ObjectQuery($"SELECT * FROM {className}"));
            using var results = searcher.Get();

            foreach (ManagementObject instance in results)
                return instance.Path;
        }
        catch (ManagementException)
        {
            // classe ausente neste firmware
        }

        return null;
    }

    public string ModelName => ReadModelName();

    /// <summary>Lê temperatura, ventoinhas, modo e comportamento em uma única passada serializada.</summary>
    public GamingSnapshot Read()
    {
        lock (_gate)
        {
            ulong maskResult = InvokeCore("GetGamingSysInfo", 0); // cmd 0 => máscara de sensores
            uint mask = (uint)((maskResult >> 24) & 0xFFFF);

            int cpuTemp = HasSensor(mask, 1) ? (int)((InvokeCore("GetGamingSysInfo", 1UL | (1UL << 8)) >> 8) & 0xFFFF) : -1;
            int cpuRpm = HasSensor(mask, 2) ? (int)((InvokeCore("GetGamingSysInfo", 1UL | (2UL << 8)) >> 8) & 0xFFFF) : -1;
            int systemTemp = HasSensor(mask, 3) ? (int)((InvokeCore("GetGamingSysInfo", 1UL | (3UL << 8)) >> 8) & 0xFFFF) : -1;
            int gpuRpm = HasSensor(mask, 6) ? (int)((InvokeCore("GetGamingSysInfo", 1UL | (6UL << 8)) >> 8) & 0xFFFF) : -1;
            int gpuTemp = HasSensor(mask, 10) ? (int)((InvokeCore("GetGamingSysInfo", 1UL | (10UL << 8)) >> 8) & 0xFFFF) : -1;

            uint supportedModes = ReadMiscCore(0x0A);
            int modeValue = (int)ReadMiscCore(0x0B);

            OperatingMode mode = Enum.IsDefined(typeof(OperatingMode), modeValue)
                ? (OperatingMode)modeValue
                : OperatingMode.Balanced;

            byte behaviorRaw = (byte)ReadRawCore("GetGamingFanBehavior", FanBitmap);
            FanBehavior behavior = DecodeFanBehavior(behaviorRaw);

            int cpuPct = (int)ReadRawCore("GetGamingFanSpeed", CpuFanId);
            int gpuPct = (int)ReadRawCore("GetGamingFanSpeed", GpuFanId);

            return new GamingSnapshot(
                mode,
                supportedModes,
                behavior,
                ClampPercent(cpuPct),
                ClampPercent(gpuPct),
                SanitizeTemperature(cpuTemp),
                SanitizeTemperature(gpuTemp),
                SanitizeTemperature(systemTemp),
                Math.Max(0, cpuRpm),
                Math.Max(0, gpuRpm));
        }
    }

    public void SetMode(OperatingMode mode)
    {
        if (!SupportsMode(mode))
            throw new NotSupportedException($"O modo {mode} não é suportado por este modelo.");

        lock (_gate)
        {
            ulong input = (uint)(0x0B | ((int)mode << 8));
            uint status = (uint)InvokeCore("SetGamingMiscSetting", input);
            if ((status & 0xFF) != 0)
                throw new AcerWmiException($"O firmware recusou o modo {mode} (status {status & 0xFF}).", status);

            Thread.Sleep(120);
            int check = (int)ReadMiscCore(0x0B);
            if (check != (int)mode)
                throw new AcerWmiException($"O modo não foi aplicado: esperado {(int)mode}, lido {check}.", 0);
        }
    }

    public void SetFanBehavior(FanBehavior behavior)
    {
        lock (_gate)
        {
            ulong input = BuildFanBehaviorInput(behavior);
            uint status = (uint)InvokeCore("SetGamingFanBehavior", input);
            if ((status & 0xFF) != 0)
                throw new AcerWmiException($"O firmware recusou o comportamento de ventoinha {behavior} (status {status & 0xFF}).", status);

            Thread.Sleep(120);
            byte check = (byte)ReadRawCore("GetGamingFanBehavior", FanBitmap);
            FanBehavior applied = DecodeFanBehavior(check);
            // O firmware desta linha pode reportar 0 em vez de 1 quando está em automático.
            bool matches = behavior == FanBehavior.Auto
                ? applied == FanBehavior.Auto
                : applied == behavior;
            if (!matches)
                throw new AcerWmiException($"Comportamento não aplicado: esperado {behavior}, lido {applied} (0x{check:X2}).", 0);
        }
    }

    public void SetFanSpeed(int cpuPercent, int gpuPercent)
    {
        cpuPercent = ClampPercent(cpuPercent);
        gpuPercent = ClampPercent(gpuPercent);

        lock (_gate)
        {
            WriteFanSpeedCore(CpuFanId, cpuPercent);
            WriteFanSpeedCore(GpuFanId, gpuPercent);

            Thread.Sleep(120);
            int cpu = (int)ReadRawCore("GetGamingFanSpeed", CpuFanId);
            int gpu = (int)ReadRawCore("GetGamingFanSpeed", GpuFanId);
            if (Math.Abs(cpu - cpuPercent) > 1 || Math.Abs(gpu - gpuPercent) > 1)
                throw new AcerWmiException(
                    $"Velocidade não aplicada: pedido {cpuPercent}/{gpuPercent}, lido {cpu}/{gpu}.", 0);
        }
    }

    public bool SupportsMode(OperatingMode mode)
    {
        uint mask = ReadSupportedModes();
        return (mask & (1u << (int)mode)) != 0;
    }

    public uint ReadSupportedModes()
    {
        lock (_gate) { return ReadMiscCore(0x0A); }
    }

    // ------------------------- Bateria (BatteryControl) -------------------------

    public BatteryStatus ReadBatteryStatus()
    {
        lock (_gate) { return ReadBatteryStatusCore(); }
    }

    /// <summary>Liga/desliga o limite de carga em 80% e confirma por leitura de retorno.</summary>
    public void SetBatteryLimit(bool enabled)
    {
        lock (_gate)
        {
            if (_batteryPath is null)
                throw new NotSupportedException("O controle de carga da bateria não está disponível neste equipamento.");

            if (!ReadBatteryStatusCore().HealthLimitSupported)
                throw new NotSupportedException("Limite de carga indisponível.");
            WriteBatteryControlCore(BatteryHealthFunction, enabled);

            Thread.Sleep(150);
            BatteryStatus check = ReadBatteryStatusCore();
            if (!check.HealthLimitSupported || check.HealthLimitEnabled != enabled)
                throw new AcerWmiException(
                    $"O limite de carga não foi aplicado: esperado {(enabled ? "ligado" : "desligado")}, " +
                    $"lido {(check.HealthLimitEnabled ? "ligado" : "desligado")}.", 0);
        }
    }

    private BatteryStatus ReadBatteryStatusCore()
    {
        if (_batteryPath is null)
            return new BatteryStatus(false, false, false, false);

        try
        {
            using var instance = new ManagementObject(_scope, _batteryPath, null);
            using var inParams = instance.GetMethodParameters("GetBatteryHealthControlStatus");
            inParams["uBatteryNo"] = BatteryIndex;
            inParams["uFunctionQuery"] = BatteryHealthFunction;
            inParams["uReserved"] = new byte[2];

            using var outParams = instance.InvokeMethod("GetBatteryHealthControlStatus", inParams, null);

            byte list = (byte)outParams["uFunctionList"];
            if (outParams["uFunctionStatus"] is not byte[] { Length: >= 2 } status ||
                outParams["uReturn"] is not byte[] { Length: 2 } result || result.Any(b => b != 0))
                throw new AcerWmiException("Resposta de bateria inválida.", 0);

            bool healthSupported = (list & 0x01) != 0;
            bool calibrationSupported = (list & 0x02) != 0;
            bool healthEnabled = healthSupported && status.Length > 0 && status[0] > 0;
            bool calibrationEnabled = calibrationSupported && status.Length > 1 && status[1] > 0;

            return new BatteryStatus(healthSupported, healthEnabled, calibrationSupported, calibrationEnabled);
        }
        catch (ManagementException ex)
        {
            throw new AcerWmiException($"Falha ao ler o estado da bateria: {ex.Message}", 0);
        }
    }

    private void WriteBatteryControlCore(byte functionMask, bool status)
    {
        using var instance = new ManagementObject(_scope, _batteryPath!, null);
        using var inParams = instance.GetMethodParameters("SetBatteryHealthControl");
        inParams["uBatteryNo"] = BatteryIndex;
        inParams["uFunctionMask"] = functionMask;
        inParams["uFunctionStatus"] = (byte)(status ? 1 : 0);
        inParams["uReservedIn"] = new byte[5];

        using var outParams = instance.InvokeMethod("SetBatteryHealthControl", inParams, null);
        ushort ret = (ushort)outParams["uReturn"];
        if (ret != 0)
            throw new AcerWmiException($"O firmware recusou o controle de carga da bateria (retorno 0x{ret:X4}).", ret);
    }

    // --------------------- USB com o notebook desligado (APGeAction) ---------------------

    public UsbChargeStatus ReadUsbCharge()
    {
        lock (_gate) { return ReadUsbChargeCore(); }
    }

    /// <summary>Liga/desliga o carregamento USB com o notebook desligado e confirma por leitura.</summary>
    public void SetUsbCharge(bool enabled, int percent)
    {
        if (percent is not (10 or 20 or 30))
            throw new ArgumentOutOfRangeException(nameof(percent));

        lock (_gate)
        {
            if (_apgePath is null)
                throw new NotSupportedException("O carregamento USB com o notebook desligado não está disponível neste equipamento.");

            WriteUsbChargeCore(enabled, percent);

            Thread.Sleep(150);
            UsbChargeStatus check = ReadUsbChargeCore();
            bool matches = check.Supported
                && check.Enabled == enabled
                && (!enabled || check.Percent == percent);
            if (!matches)
                throw new AcerWmiException(
                    $"O carregamento USB não foi aplicado: esperado {(enabled ? "ligado" : "desligado")} " +
                    $"{percent}%, lido {(check.Enabled ? "ligado" : "desligado")} {check.Percent}%.", 0);
        }
    }

    private UsbChargeStatus ReadUsbChargeCore()
    {
        if (_apgePath is null)
            return new UsbChargeStatus(false, false, 30);

        try
        {
            using var instance = new ManagementObject(_scope, _apgePath, null);
            using var inParams = instance.GetMethodParameters("GetFunction");
            inParams["uiInput"] = ApgeUsbFunction;

            using var outParams = instance.InvokeMethod("GetFunction", inParams, null);
            ulong value = Convert.ToUInt64(outParams["uiOutput"]);
            byte[] bytes = BitConverter.GetBytes(value);

            bool supported = bytes[0] == 0 && bytes[1] is 0x0F or 0x1F && bytes[2] is 10 or 20 or 30;
            bool enabled = (bytes[1] & 0x10) == 0;
            int percent = supported ? NormalizeUsbPercent(bytes[2]) : 30;

            return new UsbChargeStatus(supported, enabled, percent);
        }
        catch (ManagementException ex)
        {
            throw new AcerWmiException($"Falha ao ler o carregamento USB: {ex.Message}", 0);
        }
    }

    private void WriteUsbChargeCore(bool enabled, int percent)
    {
        ulong input = ApgeUsbFunction
                      | ((enabled ? ApgeUsbOn : ApgeUsbOff) << 8)
                      | ((ulong)percent << 16);

        using var instance = new ManagementObject(_scope, _apgePath!, null);
        using var inParams = instance.GetMethodParameters("SetFunction");
        inParams["uiInput"] = input;

        using var outParams = instance.InvokeMethod("SetFunction", inParams, null);
        uint ret = Convert.ToUInt32(outParams["uiOutput"]);
        if (ret != 0)
            throw new AcerWmiException($"O firmware recusou o carregamento USB (retorno 0x{ret:X}).", ret);
    }

    private static int NormalizeUsbPercent(int percent)
        => percent is 10 or 20 or 30 ? percent : 30;

    private void WriteFanSpeedCore(int fanId, int percent)
    {
        ulong input = (uint)fanId | ((uint)percent << 8);
        uint status = (uint)InvokeCore("SetGamingFanSpeed", input);
        if ((status & 0xFF) != 0)
            throw new AcerWmiException($"O firmware recusou a velocidade {percent}% do fan {fanId} (status {status & 0xFF}).", status);
    }

    private static ulong BuildFanBehaviorInput(FanBehavior behavior)
    {
        const int fan1Bit = 0;
        const int fan4Bit = 3;
        ulong mode = (ulong)behavior;
        return FanBitmap | (mode << (16 + 2 * fan1Bit)) | (mode << (16 + 2 * fan4Bit));
    }

    private static FanBehavior DecodeFanBehavior(byte raw)
    {
        int cpu = raw & 0x03;
        int gpu = (raw >> 6) & 0x03; // fan id 4 = bit 3 do bitmap => 2*3 = 6
        return (cpu, gpu) switch
        {
            (2, 2) => FanBehavior.Max,
            (3, 3) => FanBehavior.Manual,
            _ => FanBehavior.Auto,
        };
    }

    private uint ReadMiscCore(byte index)
    {
        ulong result = InvokeCore("GetGamingMiscSetting", index);
        return (uint)((result >> 8) & 0xFF);
    }

    private int ReadRawCore(string method, ulong input)
    {
        ulong result = InvokeCore(method, input);
        return (int)((result >> 8) & 0xFF);
    }

    private ulong InvokeCore(string method, ulong input)
    {
        try
        {
            using var instance = new ManagementObject(_scope, _path, null);
            using var inParams = instance.GetMethodParameters(method);

            // Métodos Get recebem UInt32; métodos Set recebem UInt64.
            if (method.StartsWith("Set", StringComparison.Ordinal))
                inParams["gmInput"] = input;
            else
                inParams["gmInput"] = (uint)input;

            using var outParams = instance.InvokeMethod(method, inParams, null);

            object? output = null;
            foreach (var name in new[] { "gmOutput", "gmReturn", "ReturnValue" })
            {
                try { output = outParams[name]; } catch (ManagementException) { }
                if (output is not null) break;
            }

            if (output is null)
                throw new AcerWmiException($"O método {method} não retornou valor.", 0);

            return Convert.ToUInt64(output);
        }
        catch (ManagementException ex)
        {
            throw new AcerWmiException($"Falha ao chamar {method}: {ex.Message}", 0);
        }
    }

    private static string ReadModelName()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                @"root\CIMV2", "SELECT Name FROM Win32_ComputerSystemProduct");
            foreach (ManagementObject mo in searcher.Get())
            {
                string name = mo["Name"]?.ToString() ?? "";
                return name.Replace("Nitro ", "", StringComparison.OrdinalIgnoreCase).Trim();
            }
        }
        catch
        {
            // apenas informativo
        }

        return "Acer Nitro";
    }

    private static bool HasSensor(uint mask, int id) => (mask & (1u << (id - 1))) != 0;

    private static int ClampPercent(int value) => Math.Clamp(value, 0, 100);

    private static int SanitizeTemperature(int value) => value is >= 0 and <= 130 ? value : -1;

    public void Dispose()
    {
        // ManagementScope/ManagementPath não mantêm recursos nativos persistentes.
    }
}

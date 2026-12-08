using NitroTray.Core;

// Probe elevado: valida os setters do AcerGamingFunction com read-back e restauração.
// Uso: NitroProbe.exe [--write-test]

var logPath = Path.Combine(Path.GetTempPath(), "opencode", "nitroprobe.txt");
Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
File.WriteAllText(logPath, "");

void Log(string message)
{
    Console.WriteLine(message);
    File.AppendAllText(logPath, message + Environment.NewLine);
}

void Dump(string label, GamingSnapshot s)
{
    Log($"{label}: modo={s.Mode}({(int)s.Mode}) mask=0x{s.SupportedModesMask:X2} fanBehavior={s.FanBehavior} " +
        $"cpuFan={s.CpuFanPercent}% gpuFan={s.GpuFanPercent}% " +
        $"cpu={s.CpuTemperature}C gpu={s.GpuTemperature}C sys={s.SystemTemperature}C " +
        $"cpuRpm={s.CpuFanRpm} gpuRpm={s.GpuFanRpm}");
}

Log($"NitroProbe iniciado {DateTime.Now:u}");
using var gaming = new AcerGaming();
Log($"Modelo: {gaming.ModelName}");

GamingSnapshot baseline = gaming.Read();
Dump("Baseline", baseline);

if (!args.Contains("--write-test"))
{
    Log("Somente leitura. Passe --write-test para validar os setters.");
    return 0;
}

bool restoreFanSpeeds = false;

try
{
    Log("--- [1] SetMode(modo atual) (no-op) ---");
    gaming.SetMode(baseline.Mode);
    Log($"OK: modo lido = {gaming.Read().Mode}");

    Log("--- [2] SetFanBehavior(Auto) ---");
    gaming.SetFanBehavior(FanBehavior.Auto);
    Log($"OK: comportamento lido = {gaming.Read().FanBehavior}");

    Log("--- [3] SetFanBehavior(Max) (1,5 s) ---");
    gaming.SetFanBehavior(FanBehavior.Max);
    Log($"OK: comportamento lido = {gaming.Read().FanBehavior}");
    Thread.Sleep(1500);
    Dump("Durante Max", gaming.Read());

    Log("--- [4] Velocidades manuais 42/44 + Manual (1,5 s) ---");
    gaming.SetFanSpeed(42, 44);
    gaming.SetFanBehavior(FanBehavior.Manual);
    GamingSnapshot manual = gaming.Read();
    Dump("Manual", manual);
    restoreFanSpeeds = true;
    if (manual.CpuFanPercent != 42 || manual.GpuFanPercent != 44)
        Log($"AVISO: read-back divergente (esperado 42/44, lido {manual.CpuFanPercent}/{manual.GpuFanPercent})");
    Thread.Sleep(1500);

    Log("--- [5] Troca de modo Balanced -> original (1 s) ---");
    gaming.SetMode(OperatingMode.Balanced);
    Log($"OK: modo lido = {gaming.Read().Mode}");
    Thread.Sleep(1000);
    gaming.SetMode(baseline.Mode);
    Log($"OK: modo restaurado = {gaming.Read().Mode}");
}
catch (Exception ex)
{
    Log($"ERRO: {ex.GetType().Name}: {ex.Message}");
}
finally
{
    Log("--- Restaurando estado ---");
    try
    {
        gaming.SetMode(baseline.Mode);
        Log($"Modo restaurado: {gaming.Read().Mode}");
    }
    catch (Exception ex) { Log($"Falha ao restaurar modo: {ex.Message}"); }

    try
    {
        if (baseline.FanBehavior == FanBehavior.Auto || !restoreFanSpeeds)
        {
            gaming.SetFanBehavior(FanBehavior.Auto);
            Log("Ventoinhas restauradas para Auto.");
        }
        else
        {
            gaming.SetFanSpeed(baseline.CpuFanPercent, baseline.GpuFanPercent);
            gaming.SetFanBehavior(baseline.FanBehavior);
            Log($"Ventoinhas restauradas: {baseline.FanBehavior} {baseline.CpuFanPercent}/{baseline.GpuFanPercent}");
        }
    }
    catch (Exception ex) { Log($"Falha ao restaurar ventoinhas: {ex.Message}"); }

    Dump("Final", gaming.Read());
}

Log("DONE");
return 0;

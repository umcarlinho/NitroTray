using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

internal static class Program
{
    private const int KeyboardHook = 13;
    private const int ExtendedFlag = 1;
    private const int KeyUpFlag = 0x80;
    private const int NitroScan = 0x75;
    private static readonly HookProc Callback = OnKey;
    private static bool pressed;
    private static bool launching;
    private static Control dispatcher = null!;
    private static EventWaitHandle? show;
    private static readonly int Session = Process.GetCurrentProcess().SessionId;

    [STAThread]
    private static void Main()
    {
        using var single = new Mutex(true, @"Local\NitroTray.KeyListener", out bool first);
        if (!first) return;
        using var requests = OpenShowEvent();
        show = requests;
        using var control = new Control();
        dispatcher = control;
        _ = control.Handle;
        nint hook = SetWindowsHookExW(KeyboardHook, Callback, GetModuleHandleW(null), 0);
        if (hook == 0) throw new Win32Exception();
        try { Application.Run(); }
        finally { UnhookWindowsHookEx(hook); }
    }

    private static EventWaitHandle? OpenShowEvent()
    {
        try { return new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\NitroTray.ShowWindow"); }
        catch (UnauthorizedAccessException) { return null; }
    }

    private static nint OnKey(int code, nint message, nint data)
    {
        if (code >= 0 && Marshal.ReadInt32(data, 4) == NitroScan)
        {
            int flags = Marshal.ReadInt32(data, 8);
            if ((flags & ExtendedFlag) != 0)
            {
                bool down = (flags & KeyUpFlag) == 0;
                if (down && !pressed) dispatcher.BeginInvoke((Action)Open);
                pressed = down;
                return 1;
            }
        }
        return CallNextHookEx(0, code, message, data);
    }

    private static async void Open()
    {
        if (launching) return;
        launching = true;
        try
        {
            bool running = Process.GetProcessesByName("NitroTray").Any(p =>
            {
                using (p) return p.SessionId == Session;
            });
            if (running && show != null) show.Set();
            else await Task.Run(() =>
            {
                using var process = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "NitroTray.exe"))
                    { UseShellExecute = true, Verb = "runas" });
                if (!running && process != null && !process.HasExited) process.WaitForInputIdle(5000);
            });
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { /* UAC cancelado */ }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Tecla Nitro"); }
        finally { launching = false; }
    }

    private delegate nint HookProc(int code, nint message, nint data);
    [DllImport("user32", SetLastError = true)]
    private static extern nint SetWindowsHookExW(int id, HookProc callback, nint module, uint thread);
    [DllImport("user32")] private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32")] private static extern nint CallNextHookEx(nint hook, int code, nint message, nint data);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandleW(string? name);
}

using System.Runtime.InteropServices;
using ClipboardManager.Helpers;

namespace ClipboardManager.Services;

public interface IPasteTarget
{
    bool IsValid(IntPtr target);
    bool IsOwnWindow(IntPtr target);
    bool ModifiersPressed { get; }
    IntPtr Foreground { get; }
    bool Activate(IntPtr target);
    bool SendKeys();
}

public static class PasteService
{
    public static IntPtr PreviousWindowHandle { get; set; }
    public static void CaptureForegroundWindow() => PreviousWindowHandle = NativeMethods.GetForegroundWindow();

    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, INPUT[] inputs, int size);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool GetTokenInformation(IntPtr token, uint kind, out uint value, uint size, out uint returned);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

    // INPUT's union must include MOUSEINPUT to have the correct size on both x86 and x64.
    [StructLayout(LayoutKind.Sequential)] private struct INPUT { public uint Type; public InputUnion Data; }
    [StructLayout(LayoutKind.Explicit)] private struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT Keyboard;
        [FieldOffset(0)] public MOUSEINPUT Mouse;
    }
    [StructLayout(LayoutKind.Sequential)] private struct KEYBDINPUT { public ushort Key, Scan; public uint Flags, Time; public UIntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] private struct MOUSEINPUT { public int X, Y; public uint Data, Flags, Time; public UIntPtr Extra; }

    public static bool IsTargetElevated(IntPtr? target = null)
    {
        var hwnd = target ?? PreviousWindowHandle;
        if (hwnd == IntPtr.Zero || App.IsRunningAsAdmin()) return false;
        NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
        var process = OpenProcess(0x1000, false, pid);
        if (process == IntPtr.Zero) return false;
        try
        {
            if (!OpenProcessToken(process, 0x0008, out var token)) return false;
            try { return GetTokenInformation(token, 20, out var elevated, sizeof(uint), out _) && elevated != 0; }
            finally { CloseHandle(token); }
        }
        finally { CloseHandle(process); }
    }

    private sealed class WindowsPasteTarget : IPasteTarget
    {
        public bool IsValid(IntPtr target) => target != IntPtr.Zero && IsWindow(target);
        public bool IsOwnWindow(IntPtr target)
        {
            if (target == IntPtr.Zero) return false;
            NativeMethods.GetWindowThreadProcessId(target, out var targetPid);
            return targetPid == Environment.ProcessId;
        }
        public bool ModifiersPressed =>
            (GetAsyncKeyState(0x10) & 0x8000) != 0 || (GetAsyncKeyState(0x11) & 0x8000) != 0 ||
            (GetAsyncKeyState(0x12) & 0x8000) != 0 || (GetAsyncKeyState(0x5B) & 0x8000) != 0 ||
            (GetAsyncKeyState(0x5C) & 0x8000) != 0;
        public IntPtr Foreground => NativeMethods.GetForegroundWindow();
        public bool Activate(IntPtr target) => SetForegroundWindow(target);
        public bool SendKeys()
        {
            var sent = SendInput(4, [Key(0x11, false), Key(0x56, false), Key(0x56, true), Key(0x11, true)], Marshal.SizeOf<INPUT>());
            if (sent == 4) return true;
            SendInput(2, [Key(0x56, true), Key(0x11, true)], Marshal.SizeOf<INPUT>());
            return false;
        }
    }

    public static async Task SendPasteAsync(IntPtr target, CancellationToken token = default, IPasteTarget? window = null)
    {
        window ??= new WindowsPasteTarget();
        if (target == IntPtr.Zero || !window.IsValid(target)) throw new InvalidOperationException(LocalizationManager.Instance["Error_TargetWindowUnavailable"]);
        if (window.IsOwnWindow(target)) throw new InvalidOperationException(LocalizationManager.Instance["Error_SelectExternalWindow"]);
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (window.ModifiersPressed)
        {
            if (DateTime.UtcNow > deadline) throw new InvalidOperationException(LocalizationManager.Instance["Error_ReleaseShortcutKeys"]);
            await Task.Delay(25, token);
        }
        if (window.Foreground != target && !window.Activate(target))
            throw new InvalidOperationException(LocalizationManager.Instance["Error_FocusNotGranted"]);
        await Task.Delay(100, token);
        if (window.Foreground != target || !window.IsValid(target))
            throw new InvalidOperationException(LocalizationManager.Instance["Error_ActiveWindowChanged"]);
        token.ThrowIfCancellationRequested();
        if (!window.SendKeys())
        {
            throw new InvalidOperationException(LocalizationManager.Instance["Error_SendKeysRejected"]);
        }
    }

    private static INPUT Key(ushort key, bool up) => new() { Type = 1, Data = new InputUnion { Keyboard = new KEYBDINPUT { Key = key, Flags = up ? 2u : 0u } } };
}

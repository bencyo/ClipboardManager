using System.Windows.Input;
using System.Windows.Interop;
using ClipboardManager.Helpers;

namespace ClipboardManager.Services;

public interface IHotkeyBackend
{
    bool Register(IntPtr window, int id, uint modifiers, uint key);
    void Unregister(IntPtr window, int id);
}

public sealed class WindowsHotkeyBackend : IHotkeyBackend
{
    public bool Register(IntPtr window, int id, uint modifiers, uint key) => NativeMethods.RegisterHotKey(window, id, modifiers, key);
    public void Unregister(IntPtr window, int id) => NativeMethods.UnregisterHotKey(window, id);
}

public sealed class HotkeyService : IDisposable
{
    private IntPtr _windowHandle;
    private HwndSource? _source;
    private int _nextId = 1;
    private int? _popupId;
    private (uint modifiers, uint vk) _popupCombo;
    private readonly Dictionary<int, Action> _callbacks = [];
    private readonly IHotkeyBackend _backend;
    public HotkeyService(IHotkeyBackend? backend = null) => _backend = backend ?? new WindowsHotkeyBackend();
    public event EventHandler? ShowPopupRequested;

    public void Initialize(IntPtr handle)
    {
        _windowHandle = handle;
        _source = HwndSource.FromHwnd(handle);
        _source?.AddHook(WndProc);
    }

    public bool RegisterShowPopupHotkey(string? combo = null) => ReRegisterShowPopupHotkey(combo ?? "Ctrl+Shift+V");

    public bool ReRegisterShowPopupHotkey(string text)
    {
        var combo = ParseHotkeyString(text);
        if (combo.vk == 0 || combo.modifiers == 0) return false;
        if (_popupId.HasValue && combo == _popupCombo) return true;
        var id = _nextId++;
        if (!_backend.Register(_windowHandle, id, combo.modifiers | NativeMethods.MOD_NOREPEAT, combo.vk)) return false;
        if (_popupId is int oldId)
        {
            _backend.Unregister(_windowHandle, oldId);
            _callbacks.Remove(oldId);
        }
        _callbacks[id] = () => ShowPopupRequested?.Invoke(this, EventArgs.Empty);
        _popupId = id;
        _popupCombo = combo;
        return true;
    }

    public static bool IsValidHotkey(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        var combo = ParseHotkeyString(text);
        return combo.modifiers != 0 && combo.vk != 0;
    }

    public static (uint modifiers, uint vk) ParseHotkeyString(string text)
    {
        uint modifiers = 0, vk = 0;
        foreach (var part in text.Split('+', StringSplitOptions.TrimEntries))
        {
            uint modifier = part.ToUpperInvariant() switch
            {
                "CTRL" or "CONTROL" => NativeMethods.MOD_CONTROL,
                "ALT" => NativeMethods.MOD_ALT,
                "SHIFT" => NativeMethods.MOD_SHIFT,
                "WIN" or "WINDOWS" => NativeMethods.MOD_WIN,
                _ => 0
            };
            if (modifier != 0)
            {
                if ((modifiers & modifier) != 0) return (0, 0);
                modifiers |= modifier;
                continue;
            }
            if (vk != 0 || part.Length == 0) return (0, 0);
            var name = part.ToUpperInvariant() switch
            {
                "ESC" => "Escape", "DEL" => "Delete", "INS" => "Insert", "PGUP" => "PageUp",
                "PGDN" => "PageDown", "BACKSPACE" => "Back", "ENTER" => "Return", "`" or "~" => "Oem3",
                ";" => "Oem1", "=" => "OemPlus", "," => "OemComma", "-" => "OemMinus",
                "." => "OemPeriod", "/" => "Oem2", "[" => "Oem4", "\\" => "Oem5", "]" => "Oem6", "'" => "Oem7",
                _ => part.Length == 1 && char.IsAsciiDigit(part[0]) ? "D" + part : part
            };
            if (!Enum.TryParse<Key>(name, true, out var key) || key is Key.None or Key.LeftCtrl or Key.RightCtrl
                or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return (0, 0);
            vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        }
        return (modifiers, vk);
    }

    public bool RegisterHotkey(uint modifiers, uint key, Action callback)
    {
        var id = _nextId++;
        if (!_backend.Register(_windowHandle, id, modifiers, key)) return false;
        _callbacks[id] = callback;
        return true;
    }

    public void UnregisterAll()
    {
        foreach (var id in _callbacks.Keys) _backend.Unregister(_windowHandle, id);
        _callbacks.Clear();
        _popupId = null;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && _callbacks.TryGetValue(wParam.ToInt32(), out var callback))
        {
            handled = true;
            callback();
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterAll();
        _source?.RemoveHook(WndProc);
        _source = null;
    }
}

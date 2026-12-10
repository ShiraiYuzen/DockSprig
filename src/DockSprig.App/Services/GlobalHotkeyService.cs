using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using DockSprig.Core;

namespace DockSprig.Services;

/// <summary>
/// 全局快捷键服务（通过 Win32 RegisterHotKey 挂到宿主窗口的消息循环上）。
/// 冲突时不抛异常，只记录 <see cref="LastError"/> 给设置页展示。
/// </summary>
public sealed class GlobalHotkeyService : IDisposable
{
    private const int HotkeyId = 0x5344; // 'SD' (Sprig Dock)

    private HwndSource? _source;
    private IntPtr _hwnd;
    private bool _registered;

    public static string? LastError { get; private set; }

    public event Action? Triggered;

    public void Attach(Window host)
    {
        var hwnd = new WindowInteropHelper(host).Handle;
        if (hwnd == IntPtr.Zero) return;

        _hwnd = hwnd;
        _source = HwndSource.FromHwnd(hwnd);
        _source?.AddHook(WndProc);
    }

    public bool Register(bool enabled, string gesture)
    {
        Unregister();

        if (!enabled)
        {
            LastError = null;
            return true;
        }

        if (_hwnd == IntPtr.Zero)
        {
            LastError = "窗口尚未就绪，未能注册快捷键";
            return false;
        }

        if (!TryParse(gesture, out var mods, out var key))
        {
            LastError = $"无法识别快捷键「{gesture}」";
            return false;
        }

        var vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        if (vk == 0)
        {
            LastError = $"不支持的按键「{gesture}」";
            return false;
        }

        if (!NativeMethods.RegisterHotKey(_hwnd, HotkeyId, mods | NativeMethods.MOD_NOREPEAT, vk))
        {
            LastError = $"快捷键 {gesture} 已被其他程序占用，可在设置里更换";
            App.Log($"全局快捷键注册失败：{gesture}", null);
            return false;
        }

        _registered = true;
        LastError = null;
        App.Log($"全局快捷键已注册：{gesture}", null);
        return true;
    }

    public void Unregister()
    {
        if (!_registered || _hwnd == IntPtr.Zero) return;

        NativeMethods.UnregisterHotKey(_hwnd, HotkeyId);
        _registered = false;
    }

    public static string? FormatGesture(ModifierKeys mods, Key key)
    {
        if (key is Key.None or Key.Escape
            or Key.LeftCtrl or Key.RightCtrl
            or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin
            or Key.System)
        {
            return null;
        }

        if (mods == ModifierKeys.None) return null;

        var parts = new List<string>(4);
        if (mods.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (mods.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (mods.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (mods.HasFlag(ModifierKeys.Windows)) parts.Add("Win");

        parts.Add(key.ToString());
        return string.Join("+", parts);
    }

    private static bool TryParse(string gesture, out uint mods, out Key key)
    {
        mods = 0;
        key = Key.None;

        if (string.IsNullOrWhiteSpace(gesture)) return false;

        var tokens = gesture
            .Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim())
            .Where(t => t.Length > 0)
            .ToArray();
        if (tokens.Length == 0) return false;

        for (var i = 0; i < tokens.Length; i++)
        {
            var token = tokens[i];
            if (i < tokens.Length - 1)
            {
                if (token.Equals("Ctrl", StringComparison.OrdinalIgnoreCase)
                    || token.Equals("Control", StringComparison.OrdinalIgnoreCase))
                {
                    mods |= NativeMethods.MOD_CONTROL;
                }
                else if (token.Equals("Alt", StringComparison.OrdinalIgnoreCase))
                {
                    mods |= NativeMethods.MOD_ALT;
                }
                else if (token.Equals("Shift", StringComparison.OrdinalIgnoreCase))
                {
                    mods |= NativeMethods.MOD_SHIFT;
                }
                else if (token.Equals("Win", StringComparison.OrdinalIgnoreCase)
                    || token.Equals("Windows", StringComparison.OrdinalIgnoreCase))
                {
                    mods |= NativeMethods.MOD_WIN;
                }
                else
                {
                    return false;
                }
            }
            else
            {
                if (new KeyConverter().ConvertFromInvariantString(token) is Key parsed && parsed != Key.None)
                {
                    key = parsed;
                }
                else
                {
                    return false;
                }
            }
        }

        return mods != 0 && key != Key.None;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            Triggered?.Invoke();
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Unregister();
        _source?.RemoveHook(WndProc);
        _source = null;
        _hwnd = IntPtr.Zero;
    }
}

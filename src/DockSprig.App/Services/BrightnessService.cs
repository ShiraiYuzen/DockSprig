using System.Runtime.InteropServices;
using DockSprig.Core;

namespace DockSprig.Services;

/// <summary>屏幕亮度快照。</summary>
public readonly record struct BrightnessSnapshot(bool Supported, int Percent, string Source);

/// <summary>
/// 读写屏幕亮度：
/// 1. 优先用系统内置 WMI 脚本接口（WmiMonitorBrightness / WmiMonitorBrightnessMethods）控制笔记本内置屏；
/// 2. 取不到时退回 dxva2 DDC/CI 接口控制外接显示器。
/// 不引第三方 NuGet 包，不依赖 System.Management。
/// </summary>
public static class BrightnessService
{
    public static BrightnessSnapshot Get()
    {
        var wmi = TryGetWmi();
        if (wmi.Supported) return wmi;

        var ddc = TryGetDdc();
        if (ddc.Supported) return ddc;

        return new BrightnessSnapshot(false, -1, string.Empty);
    }

    public static bool Set(int percent)
    {
        var clamped = NetFxShims.Clamp(percent, 0, 100);
        if (TrySetWmi(clamped)) return true;
        return TrySetDdc(clamped);
    }

    // ---------------- WMI（笔记本内置屏） ----------------

    private static BrightnessSnapshot TryGetWmi()
    {
        try
        {
            dynamic? service = ConnectWmi();
            if (service is null) return default;

            var items = service.ExecQuery("SELECT CurrentBrightness FROM WmiMonitorBrightness");
            foreach (var item in items)
            {
                var value = Convert.ToInt32(item.CurrentBrightness);
                return new BrightnessSnapshot(true, NetFxShims.Clamp(value, 0, 100), "内置屏幕");
            }
        }
        catch (Exception ex)
        {
            App.Trace($"亮度 WMI 读取失败：{ex.Message}");
        }

        return default;
    }

    private static bool TrySetWmi(int percent)
    {
        try
        {
            dynamic? service = ConnectWmi();
            if (service is null) return false;

            var methods = service.ExecQuery("SELECT * FROM WmiMonitorBrightnessMethods");
            foreach (var method in methods)
            {
                method.WmiSetBrightness((uint)1, (byte)percent);
                return true;
            }
        }
        catch (Exception ex)
        {
            App.Trace($"亮度 WMI 设置失败：{ex.Message}");
        }

        return false;
    }

    private static object? ConnectWmi()
    {
        var locatorType = Type.GetTypeFromProgID("WbemScripting.SWbemLocator");
        if (locatorType is null) return null;

        dynamic? locator = Activator.CreateInstance(locatorType);
        return locator?.ConnectServer(".", @"root\wmi");
    }

    // ---------------- DDC/CI（外接显示器） ----------------

    private static BrightnessSnapshot TryGetDdc()
    {
        try
        {
            var hMonitor = MonitorFromPoint(new NativeMethods.POINT { X = 0, Y = 0 }, NativeMethods.MONITOR_DEFAULTTONEAREST);
            if (hMonitor == IntPtr.Zero) return default;

            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var count) || count == 0)
                return default;

            var monitors = new PHYSICAL_MONITOR[count];
            if (!GetPhysicalMonitorsFromHMONITOR(hMonitor, count, monitors))
                return default;

            try
            {
                if (GetMonitorBrightness(monitors[0].hPhysicalMonitor, out var min, out var current, out var max)
                    && max > min)
                {
                    var pct = (int)Math.Round((current - min) * 100.0 / (max - min));
                    return new BrightnessSnapshot(true, NetFxShims.Clamp(pct, 0, 100), "外接显示器");
                }
            }
            finally
            {
                DestroyPhysicalMonitors(count, monitors);
            }
        }
        catch (Exception ex)
        {
            App.Trace($"亮度 DDC 读取失败：{ex.Message}");
        }

        return default;
    }

    private static bool TrySetDdc(int percent)
    {
        try
        {
            var hMonitor = MonitorFromPoint(new NativeMethods.POINT { X = 0, Y = 0 }, NativeMethods.MONITOR_DEFAULTTONEAREST);
            if (hMonitor == IntPtr.Zero) return false;

            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var count) || count == 0)
                return false;

            var monitors = new PHYSICAL_MONITOR[count];
            if (!GetPhysicalMonitorsFromHMONITOR(hMonitor, count, monitors))
                return false;

            try
            {
                var updated = false;
                for (var i = 0; i < count; i++)
                {
                    if (!GetMonitorBrightness(monitors[i].hPhysicalMonitor, out var min, out _, out var max)
                        || max <= min)
                    {
                        continue;
                    }

                    var target = (uint)Math.Round(min + (max - min) * (percent / 100.0));
                    if (SetMonitorBrightness(monitors[i].hPhysicalMonitor, target))
                    {
                        updated = true;
                    }
                }

                return updated;
            }
            finally
            {
                DestroyPhysicalMonitors(count, monitors);
            }
        }
        catch (Exception ex)
        {
            App.Trace($"亮度 DDC 设置失败：{ex.Message}");
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PHYSICAL_MONITOR
    {
        public IntPtr hPhysicalMonitor;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szPhysicalMonitorDescription;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativeMethods.POINT pt, uint dwFlags);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint count);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(
        IntPtr hMonitor, uint size, [Out] PHYSICAL_MONITOR[] monitors);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool DestroyPhysicalMonitors(
        uint size, [In] PHYSICAL_MONITOR[] monitors);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetMonitorBrightness(
        IntPtr hMonitor, out uint minimum, out uint current, out uint maximum);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool SetMonitorBrightness(IntPtr hMonitor, uint newBrightness);
}

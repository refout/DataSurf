using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;

namespace DataSurf.Desktop.Shell;

/// <summary>
/// 窗口材质支持度判定：把环境探测与纯策略判定分开，<see cref="Resolve"/> 不碰系统 API，便于离屏单测。
/// 回退原因码：non-windows / rdp / high-contrast / transparency-off / win10 / 空串（未回退）。
/// </summary>
internal static class MaterialSupport
{
    /// <summary>环境口径快照；由 <see cref="Detect"/> 填充，测试可直接构造。</summary>
    public sealed record Caps(
        bool IsWindows,
        int WindowsBuild,
        bool IsRdp,
        bool HighContrast,
        bool TransparencyEnabled);

    /// <summary>按当前进程环境探测支持度；自检可经 <c>DS_MATERIAL_FORCE</c> 强制模拟回退场景。</summary>
    public static Caps Detect()
    {
        var force = Environment.GetEnvironmentVariable("DS_MATERIAL_FORCE");
        var isWindows = OperatingSystem.IsWindows();
        var build = Environment.OSVersion.Version.Build;
        var sessionName = Environment.GetEnvironmentVariable("SESSIONNAME") ?? string.Empty;
        var isRdp = sessionName.StartsWith("RDP", StringComparison.OrdinalIgnoreCase);
        var highContrast = isWindows && ReadHighContrast();
        var transparency = !isWindows || ReadTransparencyEnabled();

        return force switch
        {
            "non-windows" => new Caps(false, build, false, false, true),
            "rdp" => new Caps(true, build, true, false, true),
            "high-contrast" => new Caps(true, build, false, true, true),
            "transparency-off" => new Caps(true, build, false, false, false),
            "win10" => new Caps(true, 19045, false, false, true),
            _ => new Caps(isWindows, build, isRdp, highContrast, transparency),
        };
    }

    /// <summary>把请求材质解析为实际生效材质；不被支持时回退纯色并给出原因码。</summary>
    public static (string Material, string Reason) Resolve(string requested, Caps caps)
    {
        var material = requested switch
        {
            "mica" => "mica",
            "acrylic" => "acrylic",
            _ => "solid",
        };

        if (material == "solid")
        {
            return ("solid", string.Empty);
        }

        if (!caps.IsWindows)
        {
            return ("solid", "non-windows");
        }

        if (caps.IsRdp)
        {
            return ("solid", "rdp");
        }

        if (caps.HighContrast)
        {
            return ("solid", "high-contrast");
        }

        if (!caps.TransparencyEnabled)
        {
            return ("solid", "transparency-off");
        }

        if (material == "mica" && caps.WindowsBuild < 22000)
        {
            return ("solid", "win10");
        }

        return (material, string.Empty);
    }

    private static bool ReadTransparencyEnabled()
    {
        if (!OperatingSystem.IsWindows())
        {
            return true;
        }

        try
        {
#pragma warning disable CA1416 // 注册表读取已由 IsWindows 守卫
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("EnableTransparency");
#pragma warning restore CA1416
            return value is not int enabled || enabled != 0;
        }
        catch (SecurityException)
        {
            return true;
        }
        catch (IOException)
        {
            return true;
        }
    }

    private static bool ReadHighContrast()
    {
        try
        {
            var info = new HighContrastInfo { Size = (uint)Marshal.SizeOf<HighContrastInfo>() };
            return GetSystemParametersInfo(0x0042, 0, ref info, 0) && info.HighContrastOn;
        }
        catch (DllNotFoundException)
        {
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool GetSystemParametersInfo(uint action, uint parameter, ref HighContrastInfo info, uint winIni);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct HighContrastInfo
    {
        public uint Size;
        public uint Flags;
        public IntPtr DefaultScheme;

        public bool HighContrastOn => (Flags & 0x1) != 0;
    }
}

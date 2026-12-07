using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;

namespace DataSurf.Desktop.Shell.Chrome;

/// <summary>
/// 窗口材质支持度判定：环境探测（<see cref="Detect"/>）与纯策略解析（<see cref="Resolve"/>）分开，
/// 策略入口不碰系统 API，平台信息由注入的 <see cref="PlatformSnapshot"/> 承载，便于离屏单测覆盖全矩阵。
/// 回退原因码：<c>PLATFORM_NOT_WIN11 / RDP_SESSION / HIGH_CONTRAST / TRANSPARENCY_OFF</c>；空串表示未回退。
/// </summary>
internal static class MaterialSupport
{
    /// <summary>平台与会话口径快照；由 <see cref="Detect"/> 填充，测试可直接构造。</summary>
    public sealed record PlatformSnapshot(
        bool IsWindows,
        bool IsMac,
        bool IsLinux,
        int WindowsBuild,
        bool IsRdp,
        bool IsHighContrast,
        bool TransparencyEnabled);

    /// <summary>按当前进程环境探测快照；自检可经 <c>DS_MATERIAL_FORCE</c> 强制模拟回退场景。</summary>
    public static PlatformSnapshot Detect()
    {
        var force = Environment.GetEnvironmentVariable("DS_MATERIAL_FORCE");
        var isWindows = OperatingSystem.IsWindows();
        var snapshot = new PlatformSnapshot(
            IsWindows: isWindows,
            IsMac: OperatingSystem.IsMacOS(),
            IsLinux: OperatingSystem.IsLinux(),
            WindowsBuild: Environment.OSVersion.Version.Build,
            IsRdp: (Environment.GetEnvironmentVariable("SESSIONNAME") ?? string.Empty)
                .StartsWith("RDP", StringComparison.OrdinalIgnoreCase),
            IsHighContrast: isWindows && ReadHighContrast(),
            TransparencyEnabled: !isWindows || ReadTransparencyEnabled());

        return force switch
        {
            "non-windows" => snapshot with { IsWindows = false, IsLinux = true, IsMac = false, WindowsBuild = 0 },
            "linux" => snapshot with { IsWindows = false, IsLinux = true, IsMac = false, WindowsBuild = 0 },
            "macos" => snapshot with { IsWindows = false, IsMac = true, IsLinux = false, WindowsBuild = 0 },
            "rdp" => snapshot with { IsRdp = true },
            "high-contrast" => snapshot with { IsHighContrast = true },
            "transparency-off" => snapshot with { TransparencyEnabled = false },
            "win10" => snapshot with { WindowsBuild = 19045 },
            _ => snapshot,
        };
    }

    /// <summary>
    /// 把用户选择解析为实际生效材质。平台不满足时回退纯色并给出原因码；
    /// 「跟随系统」在平台满足（Win11 22000+、透明开启、非 RDP、非高对比）时落 Mica。
    /// </summary>
    public static (string Material, string Reason) Resolve(string choice, PlatformSnapshot snapshot)
    {
        var requested = choice switch
        {
            "mica" => "mica",
            "acrylic" => "acrylic",
            "system" => "system",
            _ => "solid",
        };

        if (requested == "solid")
        {
            return ("solid", string.Empty);
        }

        if (!snapshot.IsWindows)
        {
            return ("solid", "PLATFORM_NOT_WIN11");
        }

        if (snapshot.IsRdp)
        {
            return ("solid", "RDP_SESSION");
        }

        if (snapshot.IsHighContrast)
        {
            return ("solid", "HIGH_CONTRAST");
        }

        if (!snapshot.TransparencyEnabled)
        {
            return ("solid", "TRANSPARENCY_OFF");
        }

        if (snapshot.WindowsBuild < 22000)
        {
            return ("solid", "PLATFORM_NOT_WIN11");
        }

        return requested switch
        {
            "mica" => ("mica", string.Empty),
            "acrylic" => ("acrylic", string.Empty),
            _ => ("mica", string.Empty),
        };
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

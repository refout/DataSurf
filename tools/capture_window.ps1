Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class Win32 {
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
"@

$exe = 'C:\Users\xizxi\DoubaoWork\chats\2026-12-02\new-chat\src\DataSurf\bin\Debug\net11.0\DataSurf.exe'
Start-Process -FilePath $exe | Out-Null
Start-Sleep -Seconds 14
$p = Get-Process -Name DataSurf -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $p) { throw '窗口未就绪' }

$h = $p.MainWindowHandle
[Win32]::ShowWindow($h, 9) | Out-Null
[Win32]::SetWindowPos($h, [IntPtr]::Zero, 0, 0, 1440, 900, 0x0040) | Out-Null
Start-Sleep -Seconds 2
[Win32]::SetForegroundWindow($h) | Out-Null
Start-Sleep -Seconds 2

$r = New-Object Win32+RECT
[Win32]::GetWindowRect($h, [ref]$r) | Out-Null
$w = $r.Right - $r.Left; $ht = $r.Bottom - $r.Top
$bmp = New-Object System.Drawing.Bitmap($w, $ht)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($r.Left, $r.Top, 0, 0, $bmp.Size)
$out = 'C:\Users\xizxi\DoubaoWork\chats\2026-12-02\new-chat\artifacts\ui-capture\datasurf-1440x900.png'
New-Item -ItemType Directory -Force -Path (Split-Path $out) | Out-Null
$bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
"进程 $($p.Id)  窗口 ${w}x${ht}  输出 $out"
"文件大小: " + [math]::Round((Get-Item $out).Length/1KB,1) + " KB"

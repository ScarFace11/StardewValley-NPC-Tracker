# Captures the Stardew Valley window to a PNG so the mod UI can be inspected.
param(
    [string]$OutDir = "screenshots",
    [string]$ProcessName = "",
    [switch]$Activate
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;

public static class Win32Capture
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    // Возвращает x, y, ширину и высоту окна.
    public static int[] WindowRect(IntPtr hWnd)
    {
        RECT r;
        return GetWindowRect(hWnd, out r) ? new int[] { r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top } : null;
    }

    // Возвращает ширину и высоту клиентской части.
    public static int[] ClientSize(IntPtr hWnd)
    {
        RECT r;
        return GetClientRect(hWnd, out r) ? new int[] { r.Right, r.Bottom } : null;
    }

    public static string Title(IntPtr hWnd)
    {
        var sb = new StringBuilder(512);
        GetWindowText(hWnd, sb, sb.Capacity);
        return sb.ToString();
    }
}
"@

[void][Win32Capture]::SetProcessDPIAware()

$names = if ($ProcessName) { @($ProcessName) } else { @("StardewModdingAPI", "Stardew Valley", "StardewValley") }

$target = $null
foreach ($name in $names)
{
    $target = Get-Process -Name $name -ErrorAction SilentlyContinue |
        Where-Object { $_.MainWindowHandle -ne 0 } |
        Select-Object -First 1
    if ($target) { break }
}

if (-not $target)
{
    Write-Error "No game window found. Start the game and leave the window open."
    exit 1
}

$hwnd = $target.MainWindowHandle

if ([Win32Capture]::IsIconic($hwnd))
{
    Write-Error "The game window is minimized; restore it first."
    exit 1
}

if ($Activate)
{
    [void][Win32Capture]::ShowWindow($hwnd, 9)
    [void][Win32Capture]::SetForegroundWindow($hwnd)
    Start-Sleep -Milliseconds 500
}

$bounds = [Win32Capture]::WindowRect($hwnd)
if ($bounds -eq $null)
{
    Write-Error "Could not read the window rectangle."
    exit 1
}

$width  = $bounds[2]
$height = $bounds[3]
if ($width -le 0 -or $height -le 0)
{
    Write-Error "The game window has no size (minimized or hidden)."
    exit 1
}

$bitmap   = New-Object System.Drawing.Bitmap($width, $height)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$graphics.CopyFromScreen($bounds[0], $bounds[1], 0, 0, (New-Object System.Drawing.Size($width, $height)))
$graphics.Dispose()

if (-not (Test-Path $OutDir)) { New-Item -ItemType Directory -Path $OutDir | Out-Null }

$file = Join-Path $OutDir ("game-" + (Get-Date -Format "yyyyMMdd-HHmmss") + ".png")
$bitmap.Save($file, [System.Drawing.Imaging.ImageFormat]::Png)
$bitmap.Dispose()

$client = [Win32Capture]::ClientSize($hwnd)
Write-Output ("SAVED " + (Resolve-Path $file).Path)
Write-Output ("WINDOW {0}x{1} CLIENT {2}x{3} TITLE '{4}'" -f
    $width, $height, $client[0], $client[1], [Win32Capture]::Title($hwnd))

if ([Win32Capture]::GetForegroundWindow() -ne $hwnd)
{
    Write-Output "WARNING the game is not in the foreground; the capture may show a window on top of it."
}

# Clicks a point given in game-client coordinates.
param([int]$X, [int]$Y)

$ErrorActionPreference = "Stop"

Add-Type @"
using System;
using System.Runtime.InteropServices;

public static class GameClick
{
    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X; public int Y; }

    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
}
"@

$game = Get-Process -Name StardewModdingAPI -ErrorAction Stop |
    Where-Object { $_.MainWindowHandle -ne 0 } |
    Select-Object -First 1

$handle = $game.MainWindowHandle
[void][GameClick]::SetForegroundWindow($handle)
Start-Sleep -Milliseconds 400

$point = New-Object GameClick+POINT
$point.X = $X
$point.Y = $Y
[void][GameClick]::ClientToScreen($handle, [ref]$point)
[void][GameClick]::SetCursorPos($point.X, $point.Y)
Start-Sleep -Milliseconds 200

[GameClick]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 90
[GameClick]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 500

Write-Output ("CLICK client {0},{1} -> screen {2},{3}" -f $X, $Y, $point.X, $point.Y)

# Sends one key through SendInput (vk or scancode) to the game window.
param(
    [int]$Vk = 0,
    [int]$Scan = 0,
    [int]$HoldMs = 250
)

$ErrorActionPreference = "Stop"

Add-Type @"
using System;
using System.Runtime.InteropServices;

public static class RawInput2
{
    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT { public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public IntPtr extra; }

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT { public ushort vk; public ushort scan; public uint flags; public uint time; public IntPtr extra; }

    [StructLayout(LayoutKind.Sequential)]
    public struct HARDWAREINPUT { public uint msg; public ushort lo; public ushort hi; }

    [StructLayout(LayoutKind.Explicit)]
    public struct INPUTUNION
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT { public uint type; public INPUTUNION u; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, INPUT[] inputs, int size);

    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);

    public static bool Focus(IntPtr h) { return SetForegroundWindow(h); }

    public static uint Key(ushort vk, ushort scan, bool up)
    {
        var input = new INPUT { type = 1 };
        input.u.ki.vk = vk;
        input.u.ki.scan = scan;
        input.u.ki.flags = (up ? 2u : 0u) | (scan != 0 && vk == 0 ? 8u : 0u);
        input.u.ki.time = 0;
        input.u.ki.extra = IntPtr.Zero;
        return SendInput(1, new INPUT[] { input }, Marshal.SizeOf(typeof(INPUT)));
    }
}
"@

$game = $null
foreach ($name in @("StardewModdingAPI", "Stardew Valley", "StardewValley"))
{
    $game = Get-Process -Name $name -ErrorAction SilentlyContinue |
        Where-Object { $_.MainWindowHandle -ne 0 } |
        Select-Object -First 1
    if ($game) { break }
}

if (-not $game) { Write-Error "Game window not found."; exit 1 }

[void][RawInput2]::Focus($game.MainWindowHandle)
Start-Sleep -Milliseconds 400

$down = [RawInput2]::Key([uint16]$Vk, [uint16]$Scan, $false)
Start-Sleep -Milliseconds $HoldMs
$up = [RawInput2]::Key([uint16]$Vk, [uint16]$Scan, $true)

Write-Output ("SENDINPUT vk={0} scan={1} down={2} up={3}" -f $Vk, $Scan, $down, $up)

# Focuses the game window and holds one virtual key (so XNA does not miss the press).
param(
    [Parameter(Mandatory = $true)][int]$Vk,
    [int]$HoldMs = 250
)

$ErrorActionPreference = "Stop"

Add-Type @"
using System;
using System.Runtime.InteropServices;

public static class GameKeyPress
{
    [DllImport("user32.dll")]
    private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    public static void Down(byte vk) { keybd_event(vk, 0, 0, UIntPtr.Zero); }
    public static void Up(byte vk) { keybd_event(vk, 0, 2, UIntPtr.Zero); }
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

if (-not $game)
{
    Write-Error "Game window not found."
    exit 1
}

$shell = New-Object -ComObject WScript.Shell
[void]$shell.AppActivate($game.Id)
Start-Sleep -Milliseconds 500

[GameKeyPress]::Down([byte]$Vk)
Start-Sleep -Milliseconds $HoldMs
[GameKeyPress]::Up([byte]$Vk)
Start-Sleep -Milliseconds 300

Write-Output ("PRESSED vk=0x{0:X2} hold={1}ms window='{2}'" -f $Vk, $HoldMs, $game.MainWindowTitle)

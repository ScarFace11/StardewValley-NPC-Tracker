# Opens the tracker menu in the running game and screenshots every tab.
param(
    [string]$OutDir = "screenshots",
    [int]$HoldMs = 140,
    [switch]$NoMenuKey
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Windows.Forms

Add-Type @"
using System;
using System.Runtime.InteropServices;

public static class GameKeys
{
    [DllImport("user32.dll")]
    private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    // Держим клавишу нажатой: XNA опрашивает состояние раз в кадр и мгновенное нажатие теряет.
    public static void Down(byte vk) { keybd_event(vk, 0, 0, UIntPtr.Zero); }
    public static void Up(byte vk) { keybd_event(vk, 0, 2, UIntPtr.Zero); }
}
"@

function Get-GameWindow
{
    foreach ($name in @("StardewModdingAPI", "Stardew Valley", "StardewValley"))
    {
        $found = Get-Process -Name $name -ErrorAction SilentlyContinue |
            Where-Object { $_.MainWindowHandle -ne 0 } |
            Select-Object -First 1
        if ($found) { return $found }
    }
    return $null
}

function Press-Key([byte]$vk, [int]$holdMs)
{
    [GameKeys]::Down($vk)
    Start-Sleep -Milliseconds $holdMs
    [GameKeys]::Up($vk)
    Start-Sleep -Milliseconds 250
}

function Save-Shot([string]$tag)
{
    $lines = & "$PSScriptRoot\capture-game.ps1" -OutDir $OutDir -Activate
    $saved = ($lines | Where-Object { $_ -like "SAVED *" } | Select-Object -First 1)
    if (-not $saved) { Write-Error "Capture failed for tab $tag."; exit 1 }

    $source = $saved.Substring(6).Trim()
    $target = Join-Path $OutDir ("tab-$tag.png")
    Move-Item -LiteralPath $source -Destination $target -Force
    Write-Output "TAB $tag -> $target"
}

$game = Get-GameWindow
if (-not $game)
{
    Write-Error "Game window not found. Start the game and load a save first."
    exit 1
}

$shell = New-Object -ComObject WScript.Shell
[void]$shell.AppActivate($game.Id)
Start-Sleep -Milliseconds 900

if (-not $NoMenuKey)
{
    Press-Key 0x47 $HoldMs          # G — открыть трекер
    Start-Sleep -Milliseconds 900
}

Save-Shot "0-main"

for ($i = 1; $i -le 3; $i++)
{
    Press-Key 0x27 $HoldMs          # Right — следующая вкладка
    Start-Sleep -Milliseconds 600
    Save-Shot $i.ToString()
}

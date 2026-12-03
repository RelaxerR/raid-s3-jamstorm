$ErrorActionPreference = 'Stop'
$archive = Join-Path $env:RUNNER_TEMP 'second-catch-v0.2.4.zip'
$build = Join-Path $env:RUNNER_TEMP 'second-catch-player'
$out = New-Item -Force -ItemType Directory qa-evidence
$log = Join-Path $out 'player.log'
Invoke-WebRequest 'https://github.com/RelaxerR/raid-s3-jamstorm/releases/download/v0.2.4/raid-s3-jamstorm-Windows.zip' -OutFile $archive
if ((Get-FileHash $archive).Hash -ne '317858787fd75ebfdd3bf6c5d11a93babcbbc7381b0cf62e6e45144a89deacc5') { throw 'Unexpected archive digest' }
Expand-Archive $archive $build
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class GameWindow {
    [StructLayout(LayoutKind.Sequential)] public struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref Point p);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags,int x,int y,uint data,UIntPtr extra);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk,byte scan,uint flags,UIntPtr extra);
    [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code,uint mode);
}
'@
[void][GameWindow]::SetProcessDPIAware()
function FocusGame {
    $game.Refresh()
    if ($game.HasExited -or !$game.MainWindowHandle) { throw 'Player window closed' }
    $h = $game.MainWindowHandle
    if ([GameWindow]::GetForegroundWindow() -ne $h) {
        [void][GameWindow]::SetForegroundWindow($h)
        Start-Sleep -Milliseconds 200
    }
    if ([GameWindow]::GetForegroundWindow() -ne $h) { throw 'Player does not own foreground input' }
}
function Snapshot([string]$name) {
    FocusGame
    $p = [GameWindow+Point]::new()
    $r = [GameWindow+Rect]::new()
    [void][GameWindow]::GetClientRect($game.MainWindowHandle,[ref]$r)
    [void][GameWindow]::ClientToScreen($game.MainWindowHandle,[ref]$p)
    $bmp = [Drawing.Bitmap]::new($r.Right,$r.Bottom)
    $gfx = [Drawing.Graphics]::FromImage($bmp)
    try {
        $gfx.CopyFromScreen($p.X,$p.Y,0,0,$bmp.Size)
        $bmp.Save((Join-Path $out "$name.png"),[Drawing.Imaging.ImageFormat]::Png)
    } finally { $gfx.Dispose(); $bmp.Dispose() }
    Write-Host "Captured $name ($($r.Right)x$($r.Bottom))"
}
function ClickGame([int]$x,[int]$y) {
    FocusGame
    $p = [GameWindow+Point]::new(); $p.X=$x; $p.Y=$y
    [void][GameWindow]::ClientToScreen($game.MainWindowHandle,[ref]$p)
    [void][GameWindow]::SetCursorPos($p.X,$p.Y)
    Start-Sleep -Milliseconds 400
    [GameWindow]::mouse_event(2,0,0,0,[UIntPtr]::Zero)
    Start-Sleep -Milliseconds 250
    [GameWindow]::mouse_event(4,0,0,0,[UIntPtr]::Zero)
}
function KeyState([char]$key,[bool]$down) {
    FocusGame
    $vk=[byte]$key
    $scan=[byte][GameWindow]::MapVirtualKey($vk,0)
    $flags=if ($down) { 0 } else { 2 }
    [GameWindow]::keybd_event($vk,$scan,$flags,[UIntPtr]::Zero)
}
function HoldKey([char]$key,[int]$ms) {
    KeyState $key $true
    try { Start-Sleep -Milliseconds $ms } finally { KeyState $key $false }
}
$exe=Join-Path $build 'raid-s3-jamstorm.exe'
$game=Start-Process $exe -WorkingDirectory $build -ArgumentList "-force-d3d11 -force-driver-type-warp -screen-fullscreen 0 -screen-width 1000 -screen-height 620 -logFile `"$log`"" -PassThru
try {
    Start-Sleep -Seconds 20
    Snapshot '01-menu'
    ClickGame 330 156
    Start-Sleep -Seconds 18
    Snapshot '02-port'
    ClickGame 484 418
    Start-Sleep -Seconds 3
    Snapshot '03-voyage'
    HoldKey E 150
    Start-Sleep -Milliseconds 400
    HoldKey W 22000
    Snapshot '04-outside'
    KeyState S $true
    try {
        Start-Sleep -Seconds 14
        foreach ($i in 1..6) {
            Snapshot "05-return-$i"
            Start-Sleep -Seconds 2
        }
    } finally { KeyState S $false }
    Snapshot '06-before-hold'
    HoldKey E 900
    Start-Sleep -Seconds 2
    Snapshot '07-after-hold'
} finally {
    if (!$game.HasExited) { $game.Kill(); $game.WaitForExit() }
}

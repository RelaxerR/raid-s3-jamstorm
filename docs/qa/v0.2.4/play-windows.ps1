param([int]$TurnMs = 2300)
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
function ClickGame([int]$x,[int]$y,[int]$dwell = 250) {
    FocusGame
    $p = [GameWindow+Point]::new(); $p.X=$x; $p.Y=$y
    [void][GameWindow]::ClientToScreen($game.MainWindowHandle,[ref]$p)
    [void][GameWindow]::SetCursorPos($p.X,$p.Y)
    Start-Sleep -Milliseconds $dwell
    [GameWindow]::mouse_event(2,0,0,0,[UIntPtr]::Zero)
    Start-Sleep -Milliseconds $dwell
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
    function WalkToNet {
        HoldKey W 2450
        HoldKey A 1600
        Start-Sleep -Milliseconds 400
        HoldKey E 150
        Start-Sleep -Milliseconds 800
    }
    function WalkToHelm {
        HoldKey S 2800
        HoldKey D 1050
        HoldKey S 450
        Start-Sleep -Milliseconds 400
        HoldKey E 150
        Start-Sleep -Milliseconds 800
    }
    WalkToNet
    HoldKey W 200
    Start-Sleep -Seconds 2
    Snapshot 'fish-01-deployed'
    HoldKey E 150
    Start-Sleep -Milliseconds 800
    WalkToHelm
    KeyState W $true
    try {
        Start-Sleep -Seconds 3
        HoldKey D $TurnMs
        Start-Sleep -Seconds 24
    } finally { KeyState W $false }
    Snapshot 'fish-02-school'
    HoldKey E 150
    Start-Sleep -Milliseconds 850
    WalkToNet
    Snapshot 'fish-03-net'
    HoldKey S 300
    Start-Sleep -Seconds 3
    HoldKey E 150
    Start-Sleep -Milliseconds 850
    Snapshot 'fish-04-deck'
    foreach ($y in @(343,355,367,379,391,403,415,427,439)) {
        foreach ($x in @(490,505,520,535,550,565,580)) {
            ClickGame $x $y 75
        }
    }
    Snapshot 'fish-05-loaded'
    WalkToHelm
    $ref = [Drawing.Bitmap]::FromFile((Resolve-Path 'docs/qa/v0.2.4/windows-return-hints.png'))
    function DockPromptVisible([string]$file) {
        $bmp=[Drawing.Bitmap]::FromFile($file)
        try {
            $matched=0; $total=0
            foreach ($y in 535..545) {
                foreach ($x in 544..782) {
                    if ($ref.GetPixel($x,$y).R -lt 190) { continue }
                    $total++
                    if ($bmp.GetPixel($x,$y).R -gt 165) { $matched++ }
                }
            }
            return $total -gt 70 -and ($matched / $total) -gt 0.77
        } finally { $bmp.Dispose() }
    }
    KeyState S $true
    try {
        foreach ($t in 1..22) {
            Start-Sleep -Seconds 3
            Snapshot "fish-06-return-$t"
            if (DockPromptVisible (Join-Path $out "fish-06-return-$t.png")) { break }
        }
    } finally { KeyState S $false }
    HoldKey E 120
    Start-Sleep -Milliseconds 800
    HoldKey W 1950
    HoldKey D 950
    Snapshot 'fish-07-barrel'
    HoldKey E 1000
    Start-Sleep -Seconds 2
    Snapshot 'fish-08-dock'
    ClickGame 452 292
    Start-Sleep -Seconds 2
    Snapshot 'fish-09-trade'

} finally {
    if (!$game.HasExited) { $game.Kill(); $game.WaitForExit() }
}

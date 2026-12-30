<#
.SYNOPSIS
    Opens two copies of Aimless Mech side by side on one Windows PC, to try online rooms alone.

.DESCRIPTION
    Starts the game twice, in the left and right halves of the screen, so one copy can create a room and the
    other join it with the room code. Rooms go through Unity Relay, so the PC needs to be online.

    Two ways to run the game:

    exe  Two copies of the Windows build (Builds\Windows\AimlessMech.exe, made with Mech > Build Windows
         Player). Each copy gets its own pilot name (HOST and GUEST) and its own log file.

    web  Two browser windows on the Web build (Builds\Web, made with Mech > Build Web Player), served by a
         small web server inside this script. The two windows use separate browser profiles and separate
         addresses, so each keeps its own settings and pilot name, and neither slows down when it is not the
         window in front. Close both windows, or press Ctrl+C here, to stop the server.

    With no -Mode, the script uses the Windows build when there is one and the Web build otherwise.

.PARAMETER Mode
    auto (the default), exe or web.

.PARAMETER Exe
    The game's .exe, when it is not at Builds\Windows\AimlessMech.exe.

.PARAMETER WebBuild
    The Web build folder, the one holding index.html, when it is not Builds\Web.

.PARAMETER Port
    The first of the two ports the web server listens on. The second window uses the next one. Default 8000.

.PARAMETER Browser
    The browser to open the Web build in. Default: Chrome when it is installed, otherwise Edge.

.EXAMPLE
    .\test-online-windows.ps1

.EXAMPLE
    .\test-online-windows.ps1 -Mode web -Port 8100
#>
[CmdletBinding()]
param(
    [ValidateSet('auto', 'exe', 'web')]
    [string]$Mode = 'auto',
    [string]$Exe,
    [string]$WebBuild,
    [int]$Port = 8000,
    [string]$Browser
)

$ErrorActionPreference = 'Stop'
$ProjectRoot = Split-Path -Parent $PSScriptRoot
if (-not $Exe) { $Exe = Join-Path $ProjectRoot 'Builds\Windows\AimlessMech.exe' }
if (-not $WebBuild) { $WebBuild = Join-Path $ProjectRoot 'Builds\Web' }

Add-Type -AssemblyName System.Windows.Forms
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class AimlessMechWindow
{
    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
}
'@

# The two halves of the main screen, leaving the taskbar alone.
$Area = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
$HalfWidth = [int][Math]::Floor($Area.Width / 2)
$Halves = @(
    @{ X = $Area.X; Y = $Area.Y; Name = 'HOST' },
    @{ X = $Area.X + $HalfWidth; Y = $Area.Y; Name = 'GUEST' }
)

function Write-Steps {
    Write-Host ''
    Write-Host 'In the left window:  START GAME > TEAMS > MAKE ROOM, and note the six letter code.'
    Write-Host 'In the right window: START GAME > TEAMS, type the code, JOIN.'
    Write-Host 'Back in the left window, set up the room and LAUNCH, then answer the fortune slip in both windows.'
    Write-Host 'The mouse is captured in battle: press Esc to free it before clicking the other window.'
    Write-Host ''
}

# ---- Two copies of the Windows build ----

function Start-Exe {
    if (-not (Test-Path $Exe)) {
        throw "There is no Windows build at $Exe. Make one with Mech > Build Windows Player, or use -Mode web."
    }

    # The picture inside each window: half the screen wide, 16:9, leaving room for the window frame.
    $width = $HalfWidth - 16
    $height = [int][Math]::Floor($width * 9 / 16)
    $maxHeight = $Area.Height - 40
    if ($height -gt $maxHeight) {
        $height = $maxHeight
        $width = [int][Math]::Floor($height * 16 / 9)
    }

    $logs = Join-Path $env:TEMP 'AimlessMechTest'
    New-Item -ItemType Directory -Force -Path $logs | Out-Null

    $games = @()
    foreach ($half in $Halves) {
        $log = Join-Path $logs ("{0}.log" -f $half.Name.ToLower())
        $arguments = @(
            '-screen-fullscreen', '0', '-screen-width', $width, '-screen-height', $height,
            '-pilot', $half.Name, '-logFile', ('"{0}"' -f $log)
        )
        $game = Start-Process -FilePath $Exe -ArgumentList $arguments -PassThru
        $games += @{ Process = $game; Half = $half; Log = $log }
        # The second copy waits a moment, so the two do not fight over the same files as they start.
        Start-Sleep -Seconds 2
    }

    # Each window is moved into its half once it is up. The size stays as the game set it.
    foreach ($entry in $games) {
        $game = $entry.Process
        $deadline = (Get-Date).AddSeconds(30)
        while ($game.MainWindowHandle -eq [IntPtr]::Zero -and -not $game.HasExited -and (Get-Date) -lt $deadline) {
            Start-Sleep -Milliseconds 250
            $game.Refresh()
        }

        if ($game.HasExited) { throw "The $($entry.Half.Name) copy closed at once. See $($entry.Log)." }
        if ($game.MainWindowHandle -eq [IntPtr]::Zero) {
            Write-Warning "The $($entry.Half.Name) window did not show up within 30 seconds, so it was not moved."
            continue
        }

        # SWP_NOSIZE | SWP_NOZORDER
        [AimlessMechWindow]::SetWindowPos($game.MainWindowHandle, [IntPtr]::Zero,
            $entry.Half.X, $entry.Half.Y, 0, 0, 0x0001 -bor 0x0004) | Out-Null
    }

    Write-Host "Two copies of the game are open: HOST on the left, GUEST on the right."
    Write-Steps
    Write-Host "Their logs are in $logs."
}

# ---- Two browser windows on the Web build ----

function Find-Browser {
    if ($Browser) {
        if (Test-Path $Browser) { return $Browser }
        throw "There is no browser at $Browser."
    }

    $candidates = @(
        (Join-Path $env:ProgramFiles 'Google\Chrome\Application\chrome.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Google\Chrome\Application\chrome.exe'),
        (Join-Path $env:LOCALAPPDATA 'Google\Chrome\Application\chrome.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Microsoft\Edge\Application\msedge.exe'),
        (Join-Path $env:ProgramFiles 'Microsoft\Edge\Application\msedge.exe')
    )
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path $candidate)) { return $candidate }
    }

    throw 'Neither Chrome nor Edge was found. Give the browser with -Browser.'
}

$ContentTypes = @{
    '.html' = 'text/html; charset=utf-8'
    '.js'   = 'application/javascript'
    '.css'  = 'text/css'
    '.json' = 'application/json'
    '.png'  = 'image/png'
    '.jpg'  = 'image/jpeg'
    '.ico'  = 'image/x-icon'
    '.svg'  = 'image/svg+xml'
    '.wasm' = 'application/wasm'
}

# Answers one request with a file from the build, or 404. Files never come from outside the build folder.
function Send-File($context, $root) {
    $response = $context.Response
    try {
        $relative = [Uri]::UnescapeDataString($context.Request.Url.AbsolutePath).TrimStart('/')
        if ($relative -eq '') { $relative = 'index.html' }
        $path = [System.IO.Path]::GetFullPath((Join-Path $root $relative))
        if (-not $path.StartsWith($root, [StringComparison]::OrdinalIgnoreCase) -or -not (Test-Path $path -PathType Leaf)) {
            $response.StatusCode = 404
            return
        }

        # The build's .unityweb files are compressed, and the game unpacks them itself.
        $type = $ContentTypes[[System.IO.Path]::GetExtension($path).ToLower()]
        if (-not $type) { $type = 'application/octet-stream' }
        $response.ContentType = $type
        $response.Headers.Add('Cache-Control', 'no-store')
        $file = [System.IO.File]::OpenRead($path)
        try {
            $response.ContentLength64 = $file.Length
            $file.CopyTo($response.OutputStream)
        }
        finally {
            $file.Dispose()
        }
    }
    catch {
        # A browser that closes a connection half way through is no reason to stop.
    }
    finally {
        try { $response.Close() } catch { }
    }
}

function Start-Web {
    $root = [System.IO.Path]::GetFullPath($WebBuild).TrimEnd('\') + '\'
    if (-not (Test-Path (Join-Path $root 'index.html'))) {
        throw "There is no Web build at $WebBuild. Make one with Mech > Build Web Player, or use -Mode exe."
    }

    $browserPath = Find-Browser

    # Two addresses, one per window: a browser keeps the game's settings and pilot name per address.
    $urls = @("http://localhost:$Port/", "http://localhost:$($Port + 1)/")
    $listener = New-Object System.Net.HttpListener
    foreach ($url in $urls) { $listener.Prefixes.Add($url) }
    try {
        $listener.Start()
    }
    catch {
        throw "Could not listen on ports $Port and $($Port + 1): $($_.Exception.Message) Try another -Port."
    }

    $height = $Area.Height
    $browsers = @()
    for ($i = 0; $i -lt 2; $i++) {
        $half = $Halves[$i]
        # A profile of its own: a separate browser, placed where it is asked, which does not slow the game
        # down while another window is in front.
        $profileDir = Join-Path $env:TEMP ("AimlessMechTest\browser-{0}" -f $half.Name.ToLower())
        $arguments = @(
            ('--user-data-dir="{0}"' -f $profileDir),
            '--no-first-run', '--no-default-browser-check', '--new-window',
            ('--window-position={0},{1}' -f $half.X, $half.Y),
            ('--window-size={0},{1}' -f $HalfWidth, $height),
            '--disable-background-timer-throttling', '--disable-renderer-backgrounding',
            '--disable-backgrounding-occluded-windows',
            $urls[$i]
        )
        $browsers += Start-Process -FilePath $browserPath -ArgumentList $arguments -PassThru
    }

    $startedAt = Get-Date
    Write-Host "Serving $WebBuild at $($urls -join ' and ')."
    Write-Host 'Two browser windows are open, one per address.'
    Write-Steps
    Write-Host 'Close both windows, or press Ctrl+C here, to stop.'

    try {
        $pending = $listener.GetContextAsync()
        while ($listener.IsListening) {
            # Short waits, so Ctrl+C gets through between requests.
            if ($pending.Wait(250)) {
                $context = $pending.Result
                $pending = $listener.GetContextAsync()
                Send-File $context $root
                continue
            }

            # Both windows closed. A browser can hand its window over to another process and quit at once,
            # so only windows that stayed up a while count.
            $closed = @($browsers | Where-Object { $_.HasExited }).Count -eq $browsers.Count
            if ($closed -and ((Get-Date) - $startedAt).TotalSeconds -gt 15) { break }
        }
    }
    finally {
        $listener.Stop()
        $listener.Close()
        Write-Host 'The web server has stopped.'
    }
}

if ($Mode -eq 'auto') {
    if (Test-Path $Exe) { $Mode = 'exe' }
    elseif (Test-Path (Join-Path $WebBuild 'index.html')) { $Mode = 'web' }
    else {
        throw "There is no build to run. Make one in the editor with Mech > Build Windows Player or Mech > Build Web Player."
    }
}

if ($Mode -eq 'exe') { Start-Exe } else { Start-Web }

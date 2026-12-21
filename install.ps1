# Installs Windows Minimal Radio for the current user (no admin needed):
#   - Radio.exe goes to %LOCALAPPDATA%\Programs\Windows Minimal Radio
#   - Start menu and desktop shortcuts named "Windows Minimal Radio"
# Uses -From <path to Radio.exe> if given, otherwise downloads the latest release from GitHub.
param([string]$From)
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$dest = Join-Path $env:LOCALAPPDATA "Programs\Windows Minimal Radio"
$exe  = Join-Path $dest "Radio.exe"
New-Item -ItemType Directory -Force $dest | Out-Null

# close a running copy so the file can be replaced
Get-Process Radio -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null }
Start-Sleep -Milliseconds 800
Get-Process Radio -ErrorAction SilentlyContinue | Stop-Process -Force

if ($From) { Copy-Item $From $exe -Force }
else {
    Write-Host "Downloading the latest Radio.exe from GitHub..."
    Invoke-WebRequest "https://github.com/mrbeki-f/windows-minimal-radio/releases/latest/download/Radio.exe" -OutFile $exe -UseBasicParsing
}

$shell = New-Object -ComObject WScript.Shell
$places = @(
    (Join-Path ([Environment]::GetFolderPath('Programs')) "Windows Minimal Radio.lnk"),
    (Join-Path ([Environment]::GetFolderPath('Desktop'))  "Windows Minimal Radio.lnk")
)
foreach ($lnk in $places) {
    $s = $shell.CreateShortcut($lnk)
    $s.TargetPath = $exe
    $s.WorkingDirectory = $dest
    $s.IconLocation = "$exe,0"
    $s.Description = "Windows Minimal Radio"
    $s.Save()
}

Write-Host "Installed: $exe"
Write-Host "Shortcuts: Start menu and desktop ('Windows Minimal Radio')"
Start-Process $exe

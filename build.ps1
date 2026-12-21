# Builds a single, standalone Radio.exe into .\dist using the C# compiler that ships with Windows (.NET Framework 4.8).
# No Visual Studio or .NET SDK needed. First run downloads Microsoft's WebView2 SDK package from nuget.org.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$fw   = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wm   = "$env:WINDIR\System32\WinMetadata"
$pkgVersion = '1.0.4402.50'
$pkg  = Join-Path $root ".build\webview2"
$dist = Join-Path $root "dist"

if (-not (Test-Path "$pkg\lib\net462\Microsoft.Web.WebView2.Core.dll")) {
    New-Item -ItemType Directory -Force $pkg | Out-Null
    $zip = Join-Path $root ".build\webview2.zip"
    Write-Host "Downloading Microsoft.Web.WebView2 $pkgVersion from nuget.org..."
    Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$pkgVersion/microsoft.web.webview2.$pkgVersion.nupkg" -OutFile $zip -UseBasicParsing
    Expand-Archive $zip $pkg -Force
}

New-Item -ItemType Directory -Force $dist | Out-Null
Remove-Item "$dist\Microsoft.Web.WebView2.Core.dll", "$dist\WebView2Loader.dll" -ErrorAction SilentlyContinue   # now embedded in the exe
$core   = "$pkg\lib\net462\Microsoft.Web.WebView2.Core.dll"
$loader = "$pkg\runtimes\win-x64\native\WebView2Loader.dll"

$refs = @(
    $core,
    "$fw\WPF\PresentationCore.dll", "$fw\WPF\PresentationFramework.dll", "$fw\WPF\WindowsBase.dll",
    "$fw\System.Xaml.dll", "$fw\System.Core.dll", "$fw\System.Web.Extensions.dll",
    "$fw\System.Windows.Forms.dll", "$fw\System.Drawing.dll",
    "$wm\Windows.Media.winmd", "$wm\Windows.Foundation.winmd", "$wm\Windows.Devices.winmd",
    "$fw\System.Runtime.dll", "$fw\System.Threading.Tasks.dll",
    "$fw\System.Runtime.WindowsRuntime.dll", "$fw\System.Runtime.InteropServices.WindowsRuntime.dll"
) | ForEach-Object { "/r:$_" }

& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ "/out:$dist\Radio.exe" "/win32icon:$root\src\radio.ico" "/resource:$core,wv2core" "/resource:$loader,wv2loader" @refs "$root\src\Radio.cs"
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
Write-Host "Built $dist\Radio.exe (standalone: Microsoft's WebView2 files are embedded)"

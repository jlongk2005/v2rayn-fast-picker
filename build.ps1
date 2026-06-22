$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpf = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\WPF"

if (-not (Test-Path $csc)) {
    throw "Cannot find csc.exe: $csc"
}

New-Item -ItemType Directory -Force (Join-Path $root "release") | Out-Null

$icon = Join-Path $root "assets\V2rayNFastPicker.ico"
$out = Join-Path $root "release\V2rayNFastPicker.exe"
$src = Join-Path $root "src\V2rayNFastPicker.cs"
$windowsBase = Join-Path $wpf "WindowsBase.dll"
$automationClient = Join-Path $wpf "UIAutomationClient.dll"
$automationTypes = Join-Path $wpf "UIAutomationTypes.dll"

& $csc `
    /nologo `
    /target:winexe `
    "/win32icon:$icon" `
    "/out:$out" `
    /r:System.Windows.Forms.dll `
    /r:System.Drawing.dll `
    "/r:$windowsBase" `
    "/r:$automationClient" `
    "/r:$automationTypes" `
    "$src"

Write-Host "Built release\V2rayNFastPicker.exe"

@echo off
chcp 65001 >nul
cd /d "%~dp0"

echo ============================================================
echo   Building Standalone Single-File Native LongshiPet EXE
echo ============================================================

powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$ErrorActionPreference = 'Stop';" ^
  "$root = (Get-Location).Path.TrimEnd('\');" ^
  "$cnName = -join [char[]]@(0x9F99,0x77F3,0x684C,0x9762,0x5BA0,0x7269);" ^
  "Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -in @('LongshiPet', $cnName) } | Stop-Process -Force;" ^
  "Start-Sleep -Milliseconds 300;" ^
  "$net = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319';" ^
  "if (-not (Test-Path (Join-Path $net 'csc.exe'))) { $net = Join-Path $env:SystemRoot 'Microsoft.NET\Framework\v4.0.30319'; }" ^
  "$csc = Join-Path $net 'csc.exe';" ^
  "if (-not (Test-Path $csc)) { throw 'Windows built-in .NET 4.x csc.exe not found.'; }" ^
  "$rootExe = Join-Path $root ($cnName + '.exe');" ^
  "$distDir = Join-Path $root 'dist_standalone';" ^
  "New-Item -ItemType Directory -Force -Path $distDir | Out-Null;" ^
  "$rspPath = Join-Path $root 'build_standalone.rsp';" ^
  "$wpf = Join-Path $net 'WPF';" ^
  "$lines = [System.Collections.Generic.List[string]]::new();" ^
  "$lines.Add('/nologo');" ^
  "$lines.Add('/target:winexe');" ^
  "$lines.Add('/optimize+');" ^
  "$lines.Add('/codepage:65001');" ^
  "$lines.Add('/out:\"' + $rootExe + '\"');" ^
  "$lines.Add('/win32icon:\"' + (Join-Path $root 'assets\icon.ico') + '\"');" ^
  "$lines.Add('/r:System.dll');" ^
  "$lines.Add('/r:System.Core.dll');" ^
  "$lines.Add('/r:System.Drawing.dll');" ^
  "$lines.Add('/r:System.Windows.Forms.dll');" ^
  "$lines.Add('/r:System.Xaml.dll');" ^
  "$lines.Add('/r:\"' + (Join-Path $wpf 'WindowsBase.dll') + '\"');" ^
  "$lines.Add('/r:\"' + (Join-Path $wpf 'PresentationCore.dll') + '\"');" ^
  "$lines.Add('/r:\"' + (Join-Path $wpf 'PresentationFramework.dll') + '\"');" ^
  "$assets = [System.Collections.Generic.List[System.IO.FileInfo]]::new();" ^
  "foreach ($core in @('hat_santa.png','icon.png','icon.ico')) { $p = Join-Path $root ('assets\' + $core); if (Test-Path $p) { $assets.Add((Get-Item -LiteralPath $p)) } }" ^
  "foreach ($f in (Get-ChildItem -Path (Join-Path $root 'assets\sprites') -Recurse -File -Filter '*.png' | Sort-Object FullName)) { $assets.Add($f) }" ^
  "foreach ($f in $assets) {" ^
  "  $rel = $f.FullName.Substring($root.Length + 1).Replace('\', '/');" ^
  "  $lines.Add('/resource:\"' + $f.FullName + '\",' + $rel);" ^
  "}" ^
  "$lines.Add('\"' + (Join-Path $root 'LongshiPet.cs') + '\"');" ^
  "[System.IO.File]::WriteAllLines($rspPath, $lines, (New-Object System.Text.UTF8Encoding($false)));" ^
  "try {" ^
  "  Write-Host ('[INFO] Embedding ' + $assets.Count + ' asset files into standalone EXE...');" ^
  "  & $csc ('@' + $rspPath);" ^
  "  if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }" ^
  "  $readme = Join-Path $distDir ((-join [char[]]@(0x4F7F,0x7528,0x8BF4,0x660E)) + '.txt');" ^
  "  $zipShare = Join-Path $distDir ($cnName + '_' + (-join [char[]]@(0x5355,0x6587,0x4EF6,0x5206,0x4EAB,0x7248)) + '.zip');" ^
  "  if (Test-Path $zipShare) { Remove-Item -LiteralPath $zipShare -Force };" ^
  "  if (Test-Path $readme) { Compress-Archive -Path @($rootExe, $readme) -DestinationPath $zipShare -Force; }" ^
  "  else { Compress-Archive -Path @($rootExe) -DestinationPath $zipShare -Force; }" ^
  "  $sizeMB = [Math]::Round((Get-Item -LiteralPath $rootExe).Length / 1MB, 2);" ^
  "  Write-Host ('[OK] Built: ' + $rootExe + ' (' + $sizeMB + ' MB)');" ^
  "  Write-Host ('[OK] Updated share zip: ' + $zipShare);" ^
  "} finally {" ^
  "  if (Test-Path $rspPath) { Remove-Item -Force $rspPath }" ^
  "}"

if errorlevel 1 (
    echo [FAILED] Build failed.
    if /i not "%~1"=="--nopause" pause
    exit /b 1
)

if /i not "%~1"=="--nopause" pause
exit /b 0

# Compila las dos apps y deja los ejecutables en dist\
# Uso: powershell -ExecutionPolicy Bypass -File compilar.ps1 [-SoloWindows] [-SoloAndroid]
param([switch]$SoloWindows, [switch]$SoloAndroid)
$ErrorActionPreference = "Stop"
$raiz = $PSScriptRoot
$dist = Join-Path $raiz "dist"
New-Item -ItemType Directory -Force $dist | Out-Null

if (-not $SoloAndroid) {
    $fx = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
    $w = Join-Path $raiz "windows"
    $h = Join-Path $raiz "horario"
    & "$fx\csc.exe" /nologo /codepage:65001 /optimize+ /target:winexe `
        "/out:$dist\HorarioWidget.exe" `
        "/win32icon:$w\icono.ico" "/win32manifest:$w\app.manifest" `
        "/resource:$h\horario.json,horario.json" "/resource:$h\temas.json,temas.json" `
        "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\WPF\WindowsBase.dll" `
        "/r:$fx\System.Xaml.dll" "/r:$fx\System.Web.Extensions.dll" `
        "/r:$fx\System.Windows.Forms.dll" "/r:$fx\System.Drawing.dll" `
        "$w\HorarioWidget.cs"
    if ($LASTEXITCODE -ne 0) { throw "Falló la compilación de Windows" }
    Write-Host "Listo: dist\HorarioWidget.exe"
}

if (-not $SoloWindows) {
    $env:JAVA_HOME = "C:\Program Files\Android\Android Studio\jbr"
    Push-Location (Join-Path $raiz "android")
    try {
        & .\gradlew.bat assembleDebug --console=plain
        if ($LASTEXITCODE -ne 0) { throw "Falló la compilación de Android" }
    } finally { Pop-Location }
    Copy-Item (Join-Path $raiz "android\app\build\outputs\apk\debug\app-debug.apk") "$dist\HorarioWidget.apk" -Force
    Write-Host "Listo: dist\HorarioWidget.apk"
}

$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$f="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$f\csc.exe" /codepage:65001 /nologo /optimize+ /win32icon:VoiceControl.ico /platform:x64 /target:winexe /out:VoiceControl.exe /r:System.Web.Extensions.dll /r:System.Net.Http.dll /r:System.Security.dll "/r:$f\WPF\UIAutomationClient.dll" "/r:$f\WPF\UIAutomationTypes.dll" "/r:$f\WPF\WindowsBase.dll" *.cs
if($LASTEXITCODE -ne 0){throw 'Compile failed'}
if((Get-Item VoiceControl.exe).Length -gt 8000000){throw 'Size budget exceeded'}



# Check the actual icon Windows extracts from the downloaded executable.
Add-Type -AssemblyName System.Drawing
$icon = [System.Drawing.Icon]::ExtractAssociatedIcon((Resolve-Path .\VoiceControl.exe).Path)
if (!$icon) {throw 'Missing Windows application icon'}
$bitmap = $icon.ToBitmap()
try {
    $light = 0
    $clear = 0
    for ($x=0; $x -lt $bitmap.Width; $x++) {
        for ($y=0; $y -lt $bitmap.Height; $y++) {
            $pixel = $bitmap.GetPixel($x,$y)
            if ($pixel.A -eq 0) {$clear++}
            if ($pixel.A -lt 200) {continue}
            if ($pixel.GetBrightness() -gt 0.7) {$light++}
        }
    }
    $area = $bitmap.Width * $bitmap.Height
    if ($clear -lt $area*0.45 -or $light -lt $area*0.03) {throw 'Icon lacks transparent background or white waveform'}
    Write-Host "Windows icon verified at $($bitmap.Width) px ($clear transparent, $light bright)"
} finally {
    $bitmap.Dispose()
    $icon.Dispose()
}

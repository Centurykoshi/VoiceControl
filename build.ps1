$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$f="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$f\csc.exe" /codepage:65001 /nologo /optimize+ /win32icon:VoiceControl.ico /platform:x64 /target:winexe /out:VoiceControl.exe /r:System.Web.Extensions.dll /r:System.Net.Http.dll /r:System.Security.dll "/r:$f\WPF\UIAutomationClient.dll" "/r:$f\WPF\UIAutomationTypes.dll" "/r:$f\WPF\WindowsBase.dll" *.cs
if($LASTEXITCODE -ne 0){throw 'Compile failed'}
if((Get-Item VoiceControl.exe).Length -gt 8000000){throw 'Size budget exceeded'}




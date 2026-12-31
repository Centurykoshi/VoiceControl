# Voice Control

Hold a key to dictate into a Windows text field. With live typing enabled, words appear as you speak.

**[Download VoiceControl.exe for Windows x64](https://github.com/Centurykoshi/VoiceControl/releases/download/v0.5.2/VoiceControl.exe)** · [v0.5.2 release and checksum](https://github.com/Centurykoshi/VoiceControl/releases/tag/v0.5.2) · Portable, unsigned · Windows 10 or 11 with .NET Framework 4.8

![Voice Control settings](docs/voice-control.png)

## Get started

1. Quit any earlier copy of Voice Control or Murmur from the system tray.
2. Run `VoiceControl.exe`. Enter your Gemini API key and choose **Save & hide**. Existing Murmur settings carry over automatically.
3. Click an editable field in Notepad. Hold **Caps Lock** while you speak, then release to finish. Wait for the indicator to disappear before starting again.
4. Click the waveform tray icon to reopen settings. Right-click it to quit.

Tap Caps Lock briefly to toggle capitalization. You can bind F1 through F24 instead, which replaces the selected key's normal action. Press **Esc** to stop dictation. Already inserted words remain in the field. Each recording is limited to two minutes.

## How it works

Voice Control uses the Windows default microphone and Gemini Transcribe Live 1. Turn off live typing to use Gemini 3.1 Flash-Lite after release. If streaming fails, Voice Control may send the recording to Flash-Lite again.

Windows UI Automation identifies editable fields. If you type, change focus, or the editor cannot verify a correction, insertion may pause. Check the settings window for a recovery transcript before starting another recording. Some editors and elevated windows may ignore simulated typing. Avoid dictating sensitive information. Password fields identified by Windows are excluded.

## Privacy and cost

Audio goes directly to Google under your API key. Gemini usage may incur charges. Cancellation cannot recall audio already sent. Voice Control has no sign-up or application server. It does not save audio or transcript files.

Windows DPAPI encrypts the key and preferences for the current Windows user in `%LOCALAPPDATA%\Murmur\settings.bin`. This legacy location keeps upgrades compatible. Other software running under your Windows account may be able to decrypt it. Choose **Forget key** to remove the file. Never commit your API key.

## Build and test

Run these commands in PowerShell from the repository root. Quit the running executable before rebuilding.

```powershell
.\build.ps1
$test = Start-Process .\VoiceControl.exe -ArgumentList '--test' -Wait -PassThru
$test.ExitCode
```

Exit code 0 means the offline tests passed. They simulate Gemini responses, transcript revisions, and window transitions. They do not test microphone hardware, a live Google connection, or typing in an external app.

## Verify the included executable

Run `Get-FileHash .\VoiceControl.exe -Algorithm SHA256` before rebuilding. The included v0.5.2 binary has this SHA-256 digest.

```
A8911FF0B8C09B946D8DF190413D3CA40CC05C41DD420704669C59204055922A
```



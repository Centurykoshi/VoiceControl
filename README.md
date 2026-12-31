# Voice Control

Hold a shortcut and speak. With Voice Control focused, your words appear in the center of the right side of the canvas. In another app, they go into its focused text field. When dictating in another app, a 100 × 28 pixel glass indicator appears in the center of the active screen. It shows Listening in quiet moments and a waveform when you speak.

**[Download the Windows x64 preview](https://github.com/Centurykoshi/VoiceControl/raw/refs/heads/preview/space-orb/VoiceControl.exe)** · v0.6.3 preview · Portable, unsigned · Windows 10 or 11 with .NET Framework 4.8

![Voice Control settings](docs/voice-control.png)

![Live dictation preview](docs/dictation.png)

![Listening](docs/listening.png) ![Speaking](docs/indicator.png)

## Get started

1. Quit any earlier copy of Voice Control or Murmur from the system tray.
2. Run `VoiceControl.exe`. If you already have a saved key, click the tray icon to open settings. Otherwise, paste your Gemini API key. Hold the eye icon to check it.
3. With Voice Control in focus, hold **Caps Lock** while you speak. Release to finish. You can test your key and keyboard shortcut here before saving. Scroll over long transcripts to review earlier lines. Right-click the transcript to copy or clear it.
4. Choose **Save & hide** to apply your settings. Click an editable field in another app and hold your shortcut. Wait for the indicator to disappear before starting again.
5. Click the waveform tray icon to reopen settings. Right-click it to quit.

Tap Caps Lock briefly to toggle capitalization. You can bind F1 through F24 instead, which replaces the selected key's normal action. You can also assign Mouse 4 or Mouse 5 as a secondary shortcut. The selected side button replaces its usual action during dictation. Press **Esc** to stop dictation. Already inserted words remain in the field. Each recording is limited to two minutes.

## How it works

Voice Control uses the Windows default microphone and Gemini Transcribe Live 1. Turn off **Live typing** to transcribe after release with Gemini 3.1 Flash-Lite. If streaming fails, Voice Control may send the recording to Gemini 3.1 Flash-Lite after release.

When another app has focus, Windows UI Automation identifies editable fields. If Voice Control was visible when you started, the panel also displays the transcript. While hidden, successful external dictation leaves the panel unchanged. If you type, change focus, or the editor cannot verify a correction, insertion may pause. Check the settings window for a recovery transcript before starting another recording. Some editors and elevated windows may ignore simulated typing. Avoid dictating sensitive information. Password fields identified by Windows are excluded.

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

Run `Get-FileHash .\VoiceControl.exe -Algorithm SHA256` before rebuilding and compare the result with [the preview checksum](docs/preview-sha256.txt).

# Voice Control

Hold a shortcut and speak. Words appear automatically in the focused Windows text field. A small microphone-responsive waveform appears at the bottom center of the screen. There is no separate dictation box.

**[Download the Windows x64 preview](https://github.com/Centurykoshi/VoiceControl/raw/refs/heads/preview/space-orb/VoiceControl.exe)** · v0.6.0 preview · Portable, unsigned · Windows 10 or 11 with .NET Framework 4.8

![Voice Control settings](docs/voice-control.png)

![Bottom-center recording indicator](docs/indicator.png)

## Get started

1. Quit any earlier copy of Voice Control or Murmur from the system tray.
2. Run `VoiceControl.exe`. Enter your Gemini API key and choose **Save & hide**. Hold the eye icon to check the key. Existing Murmur keys and keyboard shortcuts carry over automatically. Live typing is always on in this preview.
3. Click an editable field in Notepad. Hold **Caps Lock** while you speak, then release to finish. Wait for the indicator to disappear before starting again.
4. Click the waveform tray icon to reopen settings. Right-click it to quit.

Tap Caps Lock briefly to toggle capitalization. You can bind F1 through F24 instead, which replaces the selected key's normal action. You can also assign Mouse 4 or Mouse 5 as a secondary shortcut. The selected side button replaces its usual action during dictation. Press **Esc** to stop dictation. Already inserted words remain in the field. Each recording is limited to two minutes.

## How it works

Voice Control uses the Windows default microphone and Gemini Transcribe Live 1. If streaming fails, Voice Control may send the recording to Gemini 3.1 Flash-Lite after release.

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

Run `Get-FileHash .\VoiceControl.exe -Algorithm SHA256` before rebuilding and compare the result with [the preview checksum](docs/preview-sha256.txt).

## Design

The animated orb and starfield are drawn in native Windows code. Motion references include [Agent Orb Button](https://www.framer.com/marketplace/components/agent-orb-button/) and [Gravity Particles](https://www.framer.com/marketplace/components/gravity-particles/). The app requires no browser or Framer runtime.

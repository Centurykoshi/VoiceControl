# Voice Control

Hold a shortcut and speak. With Voice Control focused, your words appear in the center of the right side of the canvas. In another app, they go into its focused text field. When dictating in another app, a 100 × 28 pixel glass indicator appears at the bottom center of the active screen, above the taskbar. It shows Listening in quiet moments and a waveform when you speak.

**[Download the Windows x64 preview](https://github.com/Centurykoshi/VoiceControl/raw/refs/heads/preview/space-orb/VoiceControl.exe)** · v0.9.0 preview · Portable, unsigned · Windows 10 or 11 with .NET Framework 4.8

![Voice Control settings](docs/voice-control.png)
 
The glass waveform gives way to live text when you speak. The shortcut label follows your selection.

![Live dictation preview](docs/dictation.png)

![Listening](docs/listening.png) ![Speaking](docs/indicator.png)

Status messages appear silently at the lower right and disappear automatically. Identical messages are suppressed for 12 seconds.

## Get started

1. Quit any earlier copy of Voice Control or Murmur from the system tray.
2. Run `VoiceControl.exe`. If you already have a saved key, click the tray icon to open settings. Otherwise, paste your Gemini API key. Hold the eye icon to check it.
3. With Voice Control in focus, hold **Caps Lock** while you speak. Release to finish. You can test your key and keyboard shortcut here before saving. Scroll over long transcripts to review earlier lines. Right-click the transcript to copy or clear it.
4. Choose **Save & hide** to apply your settings. Click an editable field in another app and hold your shortcut. You can start the next hold while the previous phrase is finishing. Capture begins as the microphone becomes free and results are inserted in order. A new hold within 1.8 seconds of completion continues the canvas transcript or adds spacing in the same external field. The microphone is only active during holds.
5. Click the waveform tray icon to reopen settings. Right-click it to quit.

Tap Caps Lock briefly to toggle capitalization. You can bind F1 through F24 instead, which replaces the selected key's normal action. You can also assign Mouse 4 or Mouse 5 as a secondary shortcut. The selected side button replaces its usual action during dictation. Press **Esc** to stop dictation. Already inserted words remain in the field. Each recording is limited to two minutes.

## How it works

Voice Control uses the Windows default microphone and Gemini Transcribe Live 1. Quiet frames receive bounded gain inside the app. The app never changes Windows volume. A brief silent tail helps mark the end of speech. If the waveform stays flat, check the default input, mute switch and desktop microphone permissions in Windows. Try the Voice Control canvas first to separate recognition from editor issues. Turn off **Live typing** to transcribe after release with Gemini 3.1 Flash-Lite. If streaming fails, Voice Control may send the recording to Gemini 3.1 Flash-Lite after release.

When another app has focus, Windows UI Automation identifies editable fields. In Chromium editors such as the ChatGPT composer, live typing waits for words to repeat across successive recognition updates. This can put typing a word or two behind your speech. Releasing the shortcut flushes the final text. Line breaks become spaces to avoid submitting a message. If an editor has trouble with corrections, turn off **Live typing** and choose **Save & hide** for a single insertion on release. If Voice Control was visible when you started, the panel also displays the transcript. While hidden, successful external dictation leaves the panel unchanged. If you type, change focus, or the editor cannot verify a correction, insertion may pause. Check the settings window for a recovery transcript before starting another recording. Some editors and elevated windows may ignore simulated typing. Avoid dictating sensitive information.

## Privacy and cost

Except for recognized password fields, audio goes directly to Google under your API key. Gemini usage may incur charges. Cancellation cannot recall audio already sent. Voice Control has no sign-up or application server. It does not save audio or transcript files.

Windows DPAPI encrypts the key and preferences for the current Windows user in `%LOCALAPPDATA%\Murmur\settings.bin`. This legacy location keeps upgrades compatible. Other software running under your Windows account may be able to decrypt it. Choose **Forget key** to remove the file. Never commit your API key.

## Build and test

Run these commands in PowerShell from the repository root. Quit the running executable before rebuilding.

```powershell
.\build.ps1
$test = Start-Process .\VoiceControl.exe -ArgumentList '--test' -Wait -PassThru
$test.ExitCode
```

Exit code 0 means the offline tests passed. They simulate Gemini responses across pauses, overlapping holds that finish out of order, transcript revisions, and window transitions. They do not test microphone hardware, a live Google connection, or typing in an external app.

## Verify the included executable

Run `Get-FileHash .\VoiceControl.exe -Algorithm SHA256` before rebuilding and compare the result with [the preview checksum](docs/preview-sha256.txt).

## Voice pipeline in 0.8.1

Capture uses 20 ms frames with 640 ms of microphone buffer capacity. Editor updates run separately from recognition. If the editor is busy, only the newest pending draft is kept. After release, a confirmed transcript gets a short settling window (480 ms after a turn boundary, otherwise 950 ms) for late updates. Unconfirmed speech still uses the existing timeout and fallback. This is a timing heuristic and cannot guarantee that every delayed word arrives.

During connection setup or network delays, up to five already captured frames travel together. Live frames are sent immediately. When another phrase is finishing, the next hold retains its two most recent drafts so the browser can type stable words as soon as the previous insertion finishes.

## Text layers and password fields in 0.9.0

In Photoshop or Clip Studio Paint, activate the Text tool and click into the text layer until you see a blinking caret. Hold your shortcut, speak, then release. Voice Control sends the completed phrase as Unicode input to the focused control. These apps can expose an entire canvas as one control, so keep the same text layer active until insertion finishes. Windows cannot confirm whether a custom canvas accepted the text. This mode does not use the clipboard.

For a password field identified by Windows, Voice Control sends a single insertion on release. It skips live edits, automatic spacing between holds, the transcript preview and recovery text. For these fields only, the installed Windows desktop speech recognizer processes the recording locally. If unavailable, insertion stops without a cloud fallback. Other fields, including unmarked custom fields, still send audio to Google. Recognition may change capitalization or punctuation. Use a password manager for secrets. Secure desktop prompts are outside the scope of this feature.

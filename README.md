# Voice Control

A small, portable Windows dictation tool. Hold a shortcut, speak, then release. Voice Control can place words into the focused text field as you speak, or insert the completed phrase after you finish.

**[Download VoiceControl.exe for Windows x64](https://github.com/Centurykoshi/VoiceControl/releases/download/v0.9.6/VoiceControl.exe)** · **v0.9.6** · 257,024 bytes (251 KiB) · [Release notes and checksum](https://github.com/Centurykoshi/VoiceControl/releases/tag/v0.9.6)

[Verified immutable build mirror](https://github.com/Centurykoshi/VoiceControl/raw/c1eaad876bb6a7bcb97d16dc3dd4bdc08b5d8a23/VoiceControl.exe)

Portable, unsigned executable for Windows 10 or 11 (64-bit), with .NET Framework 4.8. No installer, account or application server is required. Regular cloud dictation needs your own Gemini API key and an internet connection.

![Voice Control settings](docs/voice-control.png)

## What's new in v0.9.6

- **Custom shortcuts.** Click the current key beside **Keyboard**, press your combination, and release. Press **Esc** to cancel. Right-click the button for the Caps Lock and function key presets.
- **Autosave.** Settings save locally without closing the window. The API key and keyboard recorder wait half a second after the last change. Look for **Saved** in the footer. Use the top-right close button to hide the panel.
- **Smaller listening graphic.** A narrower animated wave and a compact recording meter leave more room for your transcript.
- **Live recovery.** If an established stream disconnects during a hold, Voice Control keeps recording and tries to reconnect once. A full recording transcription after release covers potential gaps. Reconnection and recovery may use additional Gemini quota.
- **Updated settings.** Keyboard and mouse shortcuts are grouped together. Live typing and launch at sign-in have animated switches. The window adapts to the available desktop space. [View the compact layout](docs/compact.png).
- **Recording feedback.** A smaller floating waveform responds to your voice. Three moving dots mean Voice Control is finishing the phrase.
- **Transcript scrolling.** Scroll up to review earlier words while you speak. Scroll back to the bottom to follow new words again.

### Set a custom shortcut

![Recording a shortcut](docs/record.png)

Try **Ctrl + Shift + D**. Press the combination, then release Ctrl and Shift while holding D to allow live typing. Release D to finish. The same applies to a combination like **Win + R**. Release Win while continuing to hold R. If the modifier keys stay down, typing can wait until you release them. Keep your text field focused.

![Custom shortcut example](docs/custom.png)

The selected combination takes over its normal action while Voice Control is handling it. For example, Win + R normally opens Run. Some system shortcuts are reserved or may take priority. Pick an unused combination. Letters and numbers require a modifier to avoid intercepting normal typing. Caps Lock, function keys, Pause, Scroll Lock, Insert and the Menu key can be used alone.

### Live dictation

- **Live typing after pauses.** Keep holding the shortcut while you take a breath. Confirmed phrases can appear immediately, and a correction to earlier punctuation or wording no longer blocks every later draft.
- **Transcript controls.** Check elapsed time, scroll long passages, and copy the visible transcript. Clear becomes available when recording finishes.
- **Recording status.** Listening means the app is waiting for words. Live typing means it has received live text. On release means the app expects to finish typing after you let go, including when streaming is unavailable. Recording means live insertion has been interrupted. Keep the same field focused and check the tray recovery option if needed.

### Launch at sign-in

**Launch with Windows** starts Voice Control quietly in the system tray when you sign in. It's off by default.

1. Put `VoiceControl.exe` in the folder where you plan to keep it.
2. Open **Settings** and turn on **Launch with Windows** below **Live typing**. The switch takes effect immediately for your Windows account.
3. Turn it off in the same place to stop automatic launch. **Quit** closes the current session and keeps your startup preference.

If you move or rename the executable, switch startup off before moving it and back on from the new location. Windows startup policies can also prevent launch. Starting the app does not start recording.

### Dictation improvements from v0.9.2

- **Longer dictation.** Hold the shortcut through pauses and release after your last word. The two-minute cutoff is gone.
- **Fewer interruptions.** Pressing a modifier or volume key alone no longer marks the text as manually edited. Notices from earlier holds wait until recording finishes.
- **Mixed-language corrections.** Voice Control checks the exact text before replacing it, including when an editor groups Hindi characters into a single caret movement.
- **Transcript recovery.** If typing fails, right-click the tray icon and select **Review last missed dictation**. This opens the most recent missed ordinary transcript in the app. Right-click the canvas to copy or clear it.

## What it can do

- **Hold-to-talk:** Caps Lock by default, custom keyboard combinations, and an optional Mouse 4 or Mouse 5 shortcut.
- **Live typing:** Gemini Transcribe Live 1 displays words during a recording. Turn live typing off for a completed-phrase transcription on release using Gemini 3.1 Flash-Lite.
- **Practice in Settings.** Enter your key, click the transcript pane, and test your shortcut. The key field itself is excluded from dictation.
- **Keep speaking:** Begin the next hold while the previous phrase is finishing. The next capture starts when the microphone is available; text is inserted in order.
- **Quiet feedback:** A compact 84 × 26 glass indicator shows listening and speech activity above the taskbar when another app is focused. Status notices appear briefly at the lower right; identical notices are suppressed for 12 seconds.
- **Recovery:** If an editor rejects a safe correction or focus changes, review the recovered transcript in the app, then copy it if appropriate.
- **Local masked-field recognition:** For password fields Windows can identify, use the installed Windows desktop speech recognizer rather than sending their audio to Gemini. This mode is final-only, with no automatic cloud fallback.
- **Custom art-editor mode:** Photoshop and Clip Studio Paint text layers have a final-on-release compatibility path that rechecks the foreground window and native focus.

![Live dictation preview](docs/dictation.png)

![Listening indicator](docs/listening.png) ![Speech activity indicator](docs/indicator.png)

## Get started

1. Quit any earlier copy of Voice Control or Murmur from the system tray before running this version.
2. Download and run `VoiceControl.exe`. It is portable and unsigned; a Windows SmartScreen warning is possible. Verify the checksum below before using it.
3. Open settings from the tray waveform icon, enter your Gemini API key, and select your preferred hold shortcut. Hold the eye icon only if you need to check the key.
4. Click the app's dictation canvas, hold the shortcut, speak, and release. Scroll through longer passages. Use **Copy** during or after dictation, or **Clear** once it finishes.
5. Wait for **Saved**, then close the panel to keep Voice Control running in the tray. Click an editable field in another application and use the same shortcut.
6. Click the waveform tray icon to reopen settings, or right-click it to quit.

Tap Caps Lock briefly to toggle capitalization. Assigning an F-key or mouse side button replaces that input's normal action during dictation. Press **Esc** to cancel; previously inserted words remain. Long recordings use about 1.92 MB of raw audio per minute in memory, plus buffer overhead. The microphone is active only around a held dictation session, not continuously listening in the background.

![Mouse shortcut settings](docs/mouse.png)

## How dictation works

### Regular text fields

Voice Control captures the default Windows microphone and uses Gemini Transcribe Live 1 for live recognition. It can use Gemini 3.1 Flash-Lite after release when live typing is disabled, or as a fallback if regular cloud streaming fails.

Windows UI Automation identifies editable controls. In regular live editors, confirmed phrases can appear immediately. Interim words must be stable across updates, so they may trail speech. Releasing the shortcut applies any remaining changes. An unchanged final transcript requires no additional typing. It verifies a previously inserted draft before replacing it rather than guessing backspaces; line breaks become spaces to avoid accidentally submitting a message. A new hold within 1.8 seconds of completing a phrase can continue the canvas transcript or add spacing in the same external field.

If Voice Control is open while external dictation starts, the panel can mirror the ordinary transcript. If hidden, successful external dictation leaves the panel unchanged. If editing starts manually, focus changes, or a correction cannot be verified, insertion may pause. Some editors and elevated windows can reject simulated typing. Use **Review last missed dictation** in the tray menu to recover ordinary text. For a single insertion on release, turn off live typing.

### Photoshop and Clip Studio Paint

1. Activate the Text tool in your art application and click into a text layer until you see its blinking caret.
2. Hold the dictation shortcut, speak, then release.
3. Keep that text layer active until the completed phrase is inserted.

These applications can expose an entire editing canvas as one native control rather than an ordinary UI Automation text field. Voice Control's compatibility path sends **a single completed Unicode phrase**, rechecking the captured foreground window and native focus. It does not use the clipboard or live draft corrections for these art targets.

Windows cannot certify that a custom canvas is still accepting text or that it accepted an insertion. This mode has been implemented and native focus behavior tested with a synthetic editor fixture, but **physical Photoshop and Clip Studio Paint testing is still pending**. Explicitly activate a text layer and keep focus there; do not use it on a drawing surface.

### Password fields and credentials

For a password field identified by Windows UI Automation, Voice Control uses the installed **Windows desktop speech recognizer locally** on the captured audio. The complete phrase is inserted once on release. This path does not send audio to Gemini, add automatic spacing, expose a live transcript, or retain a recovery transcript. If the local recognizer or required speech language pack is unavailable, it stops rather than falls back to the cloud.

The app also blocks a new own-panel recording while its Gemini API key is focused or revealed, and cancels an active own-panel recording if you enter or reveal that credential. This is not a universal secure-field detector: unmarked custom inputs may be treated as ordinary cloud dictation. Local recognition can change capitalization or punctuation, and secure desktop prompts are outside scope. Prefer a password manager for actual secrets rather than dictating them.

## Privacy and usage

Regular dictation audio goes directly to Google under your Gemini API key. Gemini usage may incur charges or be subject to free-tier limits and provider data-use terms. Canceling cannot recall audio that has already been sent. Avoid using cloud dictation for sensitive or confidential information.

Voice Control has no sign-up, application server, or saved audio/transcript files. Current practice and recovery text are held in memory while the app runs. Windows DPAPI encrypts the API key and preferences for the current Windows user at:

`%LOCALAPPDATA%\Murmur\settings.bin`

The former Murmur name is retained in this path for upgrades. Other software running under the same Windows account may be able to decrypt it. Choose **Forget key** to remove the saved API key while keeping the shortcut preferences. Never commit an API key.

## Voice pipeline and troubleshooting

- The microphone uses 20 ms frames, with 640 ms of capture buffer capacity. Quiet frames receive bounded gain within the app; Windows volume is not changed.
- During connection setup or network delays, up to five already captured frames may travel together. Live frames are normally sent immediately.
- Editor updates run separately from speech recognition; when busy, the newest pending draft is retained. Overlapping holds retain recent drafts for stable-word checks.
- After release, Voice Control normally waits 1.6 to 2.1 seconds for late words after a confirmed transcript. If more audio activity follows the last confirmation, it can wait longer and retry using the recording. Background noise can trigger this extra Gemini usage.
- Long fallback requests are split near quiet points at up to three minutes each. Words near a split may be imperfect.
- If the waveform stays flat, check your default input, mute switch, sound level and Windows desktop microphone permissions. Try the app's own canvas first to distinguish recognition problems from an editor's insertion behavior.

## Build and test

From the repository root in PowerShell on Windows, quit the running executable before rebuilding:

```powershell
.\build.ps1
$test = Start-Process .\VoiceControl.exe -ArgumentList '--test' -Wait -PassThru
$test.ExitCode
```

The build uses the Windows .NET Framework C# compiler and system libraries. It verifies the executable's icon and enforces an 8 MB executable-size limit. The optional installed System.Speech component is loaded only for the local masked-field path.

The [v0.9.6 Windows checks](https://github.com/Centurykoshi/VoiceControl/actions/runs/53011070721) run the offline suite on the release executable and compile the source. They also test registration and removal in an isolated registry key and check that startup mode runs without a visible main window. An Edge test exercises resumed typing and verified corrections in a local editable field. Tests check shortcut recording, old settings migration, encrypted autosave, simulated stream interruption and both shortcut pickers and cover a simulated 182-second hold, pauses, delayed results, mixed Hindi and English transcripts, overlapping holds, cancellation, credential focus and local audio cleanup. These tests do not measure recognition accuracy with a physical microphone or a live Gemini key.

## Verify the download

Before running or rebuilding the v0.9.6 executable:

```powershell
Get-FileHash .\VoiceControl.exe -Algorithm SHA256
```

Expected SHA-256:

```
52E55FEC160279130DC6D05E2C7CF3E5DA56838349ABFA651CB0B73A7A405341
```

See the [checked-in checksum](docs/preview-sha256.txt). The verified Windows build is [pinned to commit c1eaad8](https://github.com/Centurykoshi/VoiceControl/commit/c1eaad876bb6a7bcb97d16dc3dd4bdc08b5d8a23), with the Windows icon checked in the actual executable.

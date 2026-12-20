# Nari USB

Control a **Razer Nari Ultimate** from Windows without the original wireless dongle. Plug in Micro-USB to change the earcup lights and HyperSense settings. Use a separate 3.5 mm AUX cable for sound.

This is an unofficial Windows x64 project. It cannot create a wireless link, add the headset to Synapse or activate THX.

## What works with each cable

| Feature | With Micro-USB data | With AUX alone |
| --- | --- | --- |
| Static color and Off | Save to the headset and wait for confirmation | The headset can keep the saved color. Queue the next choice on the PC. |
| Spectrum and Breathe | Run live with the app open | The headset uses the saved static fallback. |
| HyperSense | Toggle the motors and set hardware intensity | With the headset powered on, adjust the bass driving the motors through Nari 7.1. |
| Audio | Use AUX for playback | Stereo or optional Nari 7.1 with the app running |
| Microphone | Use an appropriate analog headset cable | Requires a four-contact cable and a compatible headset jack recognized by Windows |

## Build

Use Windows x64 with .NET Framework 4.8 and Windows PowerShell. Clone this repository and run the following from its root. No driver, package download or headset is needed to compile.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1 -Test
.\out\NariUSB.exe
```

The execution policy applies to that PowerShell process only. Omit `-Test` to build just the app. Run Nari USB as a standard Windows user. Keep `LICENSE` and `THIRD_PARTY.md` with any distributed build.

## First use

1. Power on the Nari Ultimate and connect a Micro-USB **data** cable. Close other apps that control headset lighting. Look for **Lighting ready**.
2. Choose **Static**, a color and brightness. Wait for **Saved** before removing USB. The app verifies the stored setting. Check both logos to confirm the visible result.
3. For offline changes, use **Save for USB** and reconnect with the app running. A saved lighting preference can be applied on subsequent launches. A fresh install makes no automatic lighting or haptic setting changes.
4. For audio, connect AUX and start at low volume. Standard stereo requires no extra software. For virtual surround, follow the [Nari 7.1 setup](docs/audio.md#setup-on-another-computer) before selecting **Nari 7.1**. This switches the Windows playback default to a virtual device. If playback goes silent, select the Realtek output in Windows Sound.

## Optional THX setup

**Use your own Razer ID and your own THX Spatial Audio license or eligible trial.** No account, key or subscription is included. The independent **Nari 7.1** mode works without a THX account.

1. Install [THX Spatial Audio from Razer](https://www.razer.com/thx-spatial-audio) separately.
2. Select **Open THX**. Sign in and complete any activation in Razer's app. On a shared PC, make sure the account shown there is yours.
3. Return to Nari USB and select **THX 7.1**. Choose **Yes** if setup is complete, **No** to open Razer's app or **Cancel** to leave playback unchanged.

Nari USB switches the Windows audio output. It cannot check your subscription. It never requests, reads or stores your Razer password, activation code or session tokens. A routed output alone does not confirm that THX processing is active.

## Compatibility and limitations

- USB settings target the Nari Ultimate cable interface `1532:051B` with client firmware `0106`. Other firmware stays in preview mode if verification fails. The optional **Use receiver** control for an original `1532:051A` receiver is experimental.
- HyperSense intensity readback confirms the value stored by the headset. Vibration strength over AUX can feel the same at different hardware settings. **Bass linked** and **AUX Bass** also change audible bass.
- Audio routing targets English Windows endpoint names and a single supported Realtek output. A two-ring stereo cable has no microphone conductor.
- Nari 7.1 uses a separate installation of [VB-CABLE](https://vb-audio.com/Cable/). The [audio guide](docs/audio.md) explains eight-channel setup, tuning, EQ sources and recovery. The renderer processes playback locally in memory. It does not record the microphone or send audio to a server.
- The Windows Sonic switch optionally uses the [NirSoft helper](THIRD_PARTY.md) in `out\Spatial\svcl.exe`. The build accepts only the exact x64 file identified in `Source/Spatial.cs`. You can also change spatial sound through Windows.

## Development

No API keys or account credentials are required to build this project. Keep secrets, account exports and activation codes out of commits, screenshots and issue reports.

The test suite checks input validation, channel isolation, binaural rendering, bass response and EQ. It also tests lighting and haptics with a simulated headset. `Tests/CheckBridge.cs` is a separate manual integration test for a configured playback device. The build script never runs it.

Lighting preferences are stored in `%LOCALAPPDATA%\NariUSB\preview.txt`. Audio settings use `HKCU\Software\NariUSB`. Please exclude serial numbers, device instance paths, raw USB captures, private settings and third-party software from issues and pull requests.

## License

The original code is available under the [MIT License](LICENSE). The embedded filters use KEMAR measurements by Bill Gardner and Keith Martin at the MIT Media Laboratory. See [third-party notices](THIRD_PARTY.md) for the separate attribution and dependencies.

This project is independent of Razer, THX, VB-Audio and NirSoft.

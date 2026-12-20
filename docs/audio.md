# Audio setup

For **THX 7.1**, [set up your own Razer ID in the official THX app](../README.md#optional-thx-setup). Nari USB includes no shared account. The instructions below cover the independent Nari 7.1 mode.

## Nari 7.1 for games and media

1. Connect the 3.5 mm plug to the Realtek jack. Begin with both the virtual output and Realtek at low volume. Micro-USB is only needed for headset controls.
2. Choose **Nari 7.1**. Use the Windows default output in the game. Select 7.1 speakers if offered and turn off in-game headphone virtualization to avoid applying it twice. Restart playback if an app keeps using its old output.
3. Use **Tune 7.1** to compare the four THX EQ curves and three original Nari profiles. Front, side and rear angles set symmetric speaker pairs in five-degree steps. Surround changes side and rear levels. Dialogue changes the center channel. Bass adjusts a low shelf and Room controls short reflections. **Save** keeps the values for this Windows user. **Cancel** restores the previous tuning.
4. **Test 7.1** sends a quiet directional sequence. The stereo jack carries the result for two ears. A stereo source only drives the front pair unless the source application creates additional channels.

Keep Nari USB running or minimized for live processing. Closing the window returns game and media playback to Realtek. Opening the app again can restore the last Nari mode on this laptop. Selecting another mode stops the renderer. If the app closes unexpectedly and audio goes silent, select Speakers / Headphones (Realtek) in Windows or reopen Nari USB. The normal Windows communications default stays separate.

### Using the headset with just AUX

Power on the headset, select **Nari 7.1**, and keep the app running. If a game ignores the default output, select CABLE Input in the game. Keep HyperSense enabled on the headset. If the hardware switch is off, you will need a data connection to turn it on again.

- Drag **AUX Bass** to adjust the low frequencies feeding the motors in real time. This also changes audible bass. **Low rumble** selects 1%. **Full bass** selects 100% and leaves the rendered signal unchanged. Neither changes Windows volume or the actual headset power switch. Results depend on the source audio and the headset's hardware settings.
- Nari USB saves the level on this PC separately from the USB intensity and Bass Link controls. Reconnecting Micro-USB brings back hardware controls. Removing it again restores your separate AUX level. With no saved AUX preference, the first disconnect uses the current linked bass setting, or full bass if the link is off.
- The 3.5 mm cable carries audio. The app cannot send lighting or motor commands through it. Use **Save for USB** to store a lighting choice on the PC. Reconnect Micro-USB with Nari USB open to apply it. The app also saves the most recent selection when closed. Static color and Off can stay on the headset after USB is removed. Spectrum and Breathe show a preview while disconnected and require a control connection for live changes.

### EQ presets and speaker trims

Open **Tune 7.1** and choose a preset. The THX EQ row reproduces numeric targets from the Windows THX Spatial Audio 2.0.1.21 factory settings. The Nari row retains the earlier Gaming, Cinema and Music configurations. Choosing any preset loads its speaker settings and resets trims. Use **Save** to remember the result or **Cancel** to undo a preview.

| Preset | 31 Hz | 63 Hz | 125 Hz | 250 Hz | 500 Hz | 1 kHz | 2 kHz | 4 kHz | 8 kHz | 16 kHz |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Default | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| Game | +3 | +4 | +5 | 0 | 0 | 0 | +4 | +3 | +4 | +2 |
| Movie | +3 | +3 | +3 | +1 | +4 | +3 | +3 | +1 | +3 | +3 |
| Music | +4 | +4 | +4 | 0 | 0 | +1 | +2 | +3 | +4 | 0 |

All values are dB. The EQ runs on both ears after spatial rendering and before peak limiting. Ten independent peak filters are fitted together to account for overlap. Frequency response between band centers, virtualization, loudness processing and the effect of the limiter can differ from THX. The bass, voice and normalization effects in the source presets were switched off. Nari's original bass compensation is disabled for these four curves. The optional **Bass linked** control still affects low frequencies separately.

The factory calibration uses front speakers at +/-30 degrees, sides at +/-90 degrees, rears at +/-150 degrees and center at 0 degrees. It sets all seven directional gains to 0 dB. The calibration uses one shared distance value of 53 in its own units. Nari keeps the speakers equidistant and makes no conversion of that value to meters or reverb. There is no separate LFE trim in that calibration. Nari starts its LFE trim at 0 dB relative to the renderer's existing low-pass bass mix.

Use **Channel trim** to change one input from -6 to +12 dB. **Zero trims** clears the eight individual adjustments. Surround and Dialogue remain separate group controls. Nari uses Windows channel order FL, FR, FC, LFE, rear L, rear R, side L, side R. Speaker names determine the mapping. Raising gains can cause the limiter to reduce peaks.

The app saves the EQ choice, angles and trims for the current user under `HKCU\Software\NariUSB\RoomEQ`. On first launch previous Gaming, Cinema and Music selections map to Game, Movie and Music. Custom settings are retained. The original Nari profiles remain available. The imported settings require no THX driver or service. No THX program code or audio assets are included.

### Direct HyperSense control with Micro-USB

Power on the headset, connect its Micro-USB data cable and select **Haptics on**. With **Nari 7.1** active, **Bass linked** is enabled by default. This links the intensity slider to the bass sent through AUX. Lower settings make the bass quieter and can reduce vibration. At 100% the link leaves the rendered audio unchanged. Select **Bass linked** to disconnect the link and use only the hardware control. The button then reads **Link bass**. Windows remembers the choice for your user account.

The hardware switch controls the motors directly. Each slider change sends the regular intensity setting after you release the control. The app verifies the saved value and retries missed USB reads. A successful readback verifies the setting alone. AUX playback on this headset can feel unchanged across hardware levels. The bass link is an audio workaround. It does not adjust the motors independently or increase vibration beyond the original signal. It only applies to sound passing through the running Nari 7.1 renderer. Other playback modes use the hardware setting alone.

The software filter follows the slider immediately. Wait for the headset save before disconnecting USB. The AUX Bass slider becomes available for Nari 7.1 when Micro-USB is unplugged. At a low listening volume, hold the earcups in your hands and compare **Test haptics** at 1% and 100% using the same volume. The app cannot measure motor movement.

### Signal path

The application reads the eight-channel mix from CABLE Input using WASAPI loopback. Processing stays in memory. No microphone capture, file recording or network transport is needed. Seven full-range speakers use measured left and right impulse responses. The bass channel is low-passed and mixed into both ears. The final stage adds short room reflections, linked peak limiting and the cable's master volume and mute before stereo playback to Realtek. This renderer does not reproduce the THX algorithms or provide THX activation.

### Setup on another computer

Install [VB-CABLE](https://vb-audio.com/Cable/) separately and follow the vendor's restart instructions. In Windows Sound, set **CABLE Input (VB-Audio Virtual Cable)** to 7.1 Surround, eight channels, 48 kHz. Leave CABLE In 16ch and CABLE Output alone. Turn spatial sound off on the cable and Realtek. Use stereo at 48 kHz for Realtek. Leave Windows "Listen to this device" off for CABLE Output. This build targets the English endpoint names on the tested Realtek laptop.

See [the source notices](../THIRD_PARTY.md) for filter attribution and [the build instructions](../README.md#build) for a driver-free build.

# Third-party notices

## Binaural filter data

Kemar48.bin is a numeric data file derived from the diffuse-field equalized KEMAR recordings by Bill Gardner and Keith Martin, MIT Media Laboratory. Copyright 1994 MIT Media Laboratory. The authors permit free use with attribution for research or commercial applications. Preserve this credit with the data and derived builds.

- [HRTF Measurements of a KEMAR Dummy-Head Microphone](https://sound.media.mit.edu/resources/KEMAR.html)
- [Original diffuse.zip archive](https://sound.media.mit.edu/resources/KEMAR/diffuse.zip)

The preparation script selects 37 horizontal positions, converts 44.1 kHz to 48 kHz with a windowed sinc filter, and scales the set by its root mean square impulse energy. Each direction has 144 little-endian float32 samples per ear. The engine mirrors directions for the left side.

To regenerate the data, place the original `diffuse.zip` in `Source` and run `python Source/make_filters.py` with Python 3 and NumPy. The script verifies the archive SHA-256 before use. The included `Source/Kemar48.bin` has SHA-256 `e74ecc293a4d74acdc2d3ff3b0a0724e35b4604f4a818ac88d6c7a3968210add`. The normal build uses the included file and needs no Python installation.

## Dependencies installed separately

- [VB-Audio VB-CABLE](https://vb-audio.com/Cable/) is donationware. The Nari 7.1 mode uses a local Windows playback endpoint. Install the driver separately under the publisher's terms. No VB-Audio components belong in a public source release.
- [NirSoft SoundVolumeCommandLine](https://www.nirsoft.net/utils/sound_volume_command_line.html) is a separate freeware utility used by the existing Windows Sonic switch. It is optional for Nari 7.1 when other spatial formats are already off. Do not bundle it with the source.
- THX Spatial Audio, Razer Synapse, their installers and their assets are separate products. The four EQ curves and seven default speaker settings are numeric parameters transcribed from THX Spatial Audio 2.0.1.21. The filters and renderer are independently implemented. No vendor processing code, UI assets, keys or installers are included.

Nari USB is an independent project. Product names identify compatible software and hardware. The MIT license in LICENSE covers the original application code.

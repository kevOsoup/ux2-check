# UX2 Check for Windows

[**Download UX2 Check v1.0 for Windows (.zip, 32 KB)**](https://github.com/kevOsoup/ux2-check/releases/download/v1.0.0/UX2-Check-Windows.zip)

UX2 Check creates a text report for troubleshooting a Line 6 TonePort UX2 or POD Studio UX2. It reads local device settings without playing or recording audio. It requires no installation or administrator access.

## How to run it

1. Turn down the **Phones** knob, unplug your headphones and switch off any connected speakers. Close your music apps. Leave the UX2 connected by USB.
2. Download **UX2-Check-Windows.zip** above. Right-click it, select **Extract All**, and open the extracted folder.
3. Double-click **UX2Check.exe**. The check runs automatically and can take up to 20 seconds. The app is unsigned. If Windows shows a security warning, stop and leave your protections in place.
4. Select the connection and the symptom you remember. There’s no need to reproduce the noise.
5. Choose **Save report** and review the text. Send the saved file privately to the person helping you. Avoid posting reports publicly.

If you have a second Windows computer that previously worked, use the same UX2 and cable to collect a comparison report there. To compare a dock and a direct connection, switch the cable, select **Check again**, and update the two choices before saving.

## What the report covers

- Windows build, computer model, processor, BIOS and power source
- USB devices between the UX2 and its controller, with driver versions and Windows device status
- Windows playback and input endpoints, shared audio formats and Line 6 ASIO registration
- Relevant software versions and a summary of recent matching Windows events

The app saves a report only when you ask. It has no network functions and makes no changes to drivers or settings. It omits full USB instance IDs and raw event messages. Some information may be unavailable. A normal status does not establish audio quality or rule out a hardware fault.

## Compatibility and verification

Designed for Windows 10 and 11 with .NET Framework 4.7.2 or later. Version 1.0 was cross-compiled and tested with simulated hardware data. It has not been validated on a physical UX2 or a Windows PC.

[Source code](Source/UX2Check.cs) · [Build notes](Source/Build%20notes.txt) · [Release page](https://github.com/kevOsoup/ux2-check/releases/tag/v1.0.0)

SHA-256 for `UX2-Check-Windows.zip`

```
83c43d2c67d4ef93f0ba1ef19077f4505bdfc50f7b35a0ca6a596ec506411c95
```

Independent diagnostic utility. No affiliation with Line 6 or Dell.

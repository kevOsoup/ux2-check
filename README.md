# UX2 Check for Windows

[**Download UX2 Check v1.0 for Windows (.zip, 32 KB)**](https://github.com/kevOsoup/ux2-check/releases/download/v1.0.0/UX2-Check-Windows.zip)

[**Open PowerShell Quick Check 1.1 (.txt, 12 KB)**](https://raw.githubusercontent.com/kevOsoup/ux2-check/main/UX2-Quick-Check.txt) · [Read the commands](UX2-Quick-Check.txt)

UX2 Check creates a text report for troubleshooting a Line 6 TonePort UX2 or POD Studio UX2. It reads local device settings without playing or recording audio. It requires no installation or administrator access.

## Windows app

1. Turn down the **Phones** knob, unplug your headphones and switch off any connected speakers. Close your music apps. Leave the UX2 connected by USB.
2. Download **UX2-Check-Windows.zip** above. Right-click it, select **Extract All**, and open the extracted folder.
3. Double-click **UX2Check.exe**. The check runs automatically and can take up to 20 seconds. The app is unsigned. If Windows shows a security warning, stop and leave your protections in place.
4. Select the connection and the symptom you remember. There’s no need to reproduce the noise.
5. Choose **Save report** and review the text. Send the saved file privately to the person helping you. Avoid posting reports publicly.

If you have a second Windows computer that previously worked, use the same UX2 and cable to collect a comparison report there. To compare a dock and a direct connection, switch the cable, select **Check again**, and update the two choices before saving.

## PowerShell Quick Check

If you prefer built-in Windows tools or Windows blocks the unsigned app, leave your security settings in place. The PowerShell version checks the computer, USB route, driver versions and Windows audio endpoints. Version 1.1 also checks recent Windows events for UX2 driver problems such as Code 52. The Windows app adds audio formats and ASIO registration.

1. Turn down the UX2, unplug headphones, switch off speakers and close music apps. To check a driver error, reconnect the USB cable once and wait about 15 seconds. Leave it connected. No sound test is needed.
2. [Open UX2-Quick-Check.txt](https://raw.githubusercontent.com/kevOsoup/ux2-check/main/UX2-Quick-Check.txt) in your browser or Notepad. Check that the first line ends in 1.1. Read the instructions and commands first.
3. If you’re comfortable with the commands, copy the entire file and paste it into a regular **Windows PowerShell** window. Press Enter. No administrator access is needed. If blocked, stop and leave security settings unchanged.
4. Review the new `UX2-Quick-*.txt` report on the Desktop and send it privately to the person helping you. Mention whether you used a dock or adapter.

The PowerShell check saves one report locally. It does not play audio, change settings or send data. Version 1.1 has been tested with simulated Windows events and devices. The original v1.0.0 release still contains the older text file.

### Reading the event summary

The check looks back 72 hours at up to 600 entries each in Code Integrity, Kernel PnP Configuration and System. For System, it reads only warnings, errors and critical events. It shows up to eight recent UX2 matches per log. It reports local times, event IDs, known UX2 driver filenames and selected numeric fields. It omits full paths, raw event text, computer names from events and full device IDs.

- A Code Integrity event **3077** records a policy block. **3076** is an audit and does not establish a block. The check labels the [Windows Driver Policy](https://support.microsoft.com/en-us/windows/hardware/drivers/the-windows-driver-policy) only when the matching policy identifier appears.
- Where available, up to four [3089 signature records](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/app-control-for-business/operations/event-id-explanations) appear beneath the event with the same activity ID. Compare times with the USB reconnection. Older events can refer to another driver version.
- If a log is inaccessible, empty or reaches the scan limit, the report says so. Missing entries do not rule out a driver problem. Leave security settings in place and share the partial report.

[Simulated event tests](Tests/QuickCheck.ps1)

## What the full app reports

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

SHA-256 for `UX2-Quick-Check.txt`

```
2ef30a4946655b316bbd2c167fe3222d643f0ff7b52f684fd72a1bfebf61cea5
```

Independent diagnostic utility. No affiliation with Line 6 or Dell.

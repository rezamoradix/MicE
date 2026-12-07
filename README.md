# MicE

A minimal Windows microphone cleaner with live audio graphs. MicE captures your default microphone, reduces background noise with RNNoise, and sends the result to VB-CABLE for use in calls, recordings, and streams.

## Features

- **Noise reduction:** Enhanced by default, with Standard and Off modes for comparison.
- **Live graphs:** Five seconds of microphone and processed-output peaks, refreshed at roughly 30 FPS, with dBFS level readouts.
- **Output gain:** A logarithmic slider from 1× to 100×, with a reset button and output limiting.
- **Diagnostics:** Peak frame processing time, queued audio, and clock drift corrections.
- **Dark UI:** Compact controls and Lucide icons.

## Requirements

- Windows x64. The bundled RNNoise library is x64, and the audio backend uses NAudio / WinMM. Live audio processing is Windows-only, even though the project also declares a Mac Catalyst target.
- A working microphone set as the Windows default input.
- [VB-CABLE](https://vb-audio.com/Cable/) installed. Restart Windows if its audio devices do not appear after installation.
- For building: the [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) and the MAUI Windows workload.

## Build and run

Run these commands in PowerShell:

```powershell
git clone https://github.com/rezamoradix/MicE.git
cd MicE

dotnet workload install maui-windows
dotnet build .\MicE\MicE.csproj -p:TargetFrameworks=net10.0-windows10.0.19041.0

.\MicE\bin\Debug\net10.0-windows10.0.19041.0\win-x64\MicE.exe
```

The framework override builds only the Windows target. The build restores NuGet packages and copies the bundled native RNNoise library alongside the app. Keep the output files together when running it.

Alternatively, open [MicE.slnx](./MicE.slnx) in Visual Studio with .NET MAUI support, select the Windows target, and run the MicE project.

## Use

1. Select your physical microphone as the default Windows input device.
2. Open MicE and click **Start**. **Enhanced** noise reduction is selected automatically.
3. In your calling, recording, or streaming app, select **CABLE Output** as the microphone.
4. Adjust **Gain** and **Noise** as needed. Click **Stop** to end the session.

Audio flows through the cable in this direction:

```text
Default microphone → MicE → CABLE Input → CABLE Output → Your app
```

MicE writes to **CABLE Input**, the cable's playback device. Other apps read **CABLE Output**, its recording device. Keep your physical microphone as the Windows default input so MicE captures the intended source.

### Controls

| Control | Behavior |
| --- | --- |
| Start / Stop | Starts or stops microphone capture and cable output. |
| Gain | Adjusts output level after noise reduction; reset returns to 1×. |
| Enhanced | Adds rumble filtering and extra attenuation between words to RNNoise suppression. |
| Standard | Uses standard RNNoise suppression. |
| Off | Bypasses noise reduction; gain and output limiting still apply. |

The upper graph shows microphone peaks; the lower graph shows output peaks after gain. Both use the same amplitude scale. The dBFS readouts show recent peaks, with 0 dBFS representing full scale. Graph history clears when the session stops.

## Troubleshooting

- **CABLE Input not found:** Install VB-CABLE, restart Windows if needed, and confirm its playback device is enabled. MicE looks for an output device whose name contains `CABLE Input`.
- **No sound in another app:** Start MicE and select `CABLE Output` as that app's microphone. Check microphone permissions in Windows settings and confirm the physical microphone is the default input.
- **Output is too loud:** Reset gain to 1×, then increase it gradually. Higher gain also raises any remaining background noise.
- **Build reports locked files:** Stop the running MicE instance before rebuilding.

## Development

- [MicE](./MicE/) contains the .NET MAUI interface and waveform renderer.
- [MicE.Lib](./MicE.Lib/) contains capture, noise reduction, gain, buffering, and waveform history.
- [MicCleanerOptions](./MicE.Lib/MicCleanerOptions.cs) configures input device selection, output device matching, and buffer settings. These settings are currently configured in code.

Audio is processed as 48 kHz, 16-bit mono in 10 ms frames. Device names and buffer defaults can be adjusted when constructing [MicCleaner](./MicE.Lib/MicCleaner.cs).

## Credits and license

Built with [.NET MAUI](https://github.com/dotnet/maui), [NAudio](https://github.com/naudio/NAudio), and [RNNoise](https://github.com/xiph/rnnoise). Icons are from [Lucide](https://lucide.dev/); their license is included in [LucideLicense.txt](./MicE/Resources/Raw/LucideLicense.txt).

MicE is licensed under the [MIT License](./LICENSE.txt). Third-party components retain their respective licenses.

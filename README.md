# CoreTune

A free, open source tweaker for Windows 10 and 11. Faster games, less bloat, and an undo for every tweak. No paid tier, no account, no telemetry.

## What it does

- **Quick tune:** pick the recommended or max performance preset, adjust it, and apply it in one click.
- **Graphics card:** a one-click pack for NVIDIA, AMD or Intel. The NVIDIA pack changes the same settings as the NVIDIA Control Panel, through NVIDIA's own interface.
- **Network:** fewer lag spikes and drops on Wi-Fi and Ethernet. Drivers only get values they say they support.
- **Processes:** fewer background processes and services, with a live count.
- **Gaming, Privacy, Background, Look and feel:** switches for single tweaks. Each one says what you give up, if anything.
- **Before and after:** measures processes, memory and background CPU use, so you can see what changed on your PC.
- **Setups:** save your tweaks to a file and load them on another PC. A setup only ticks tweaks, and you still check and apply them yourself.
- **Startup apps:** turn off programs that open at sign-in, the same way Task Manager does.
- **Remove apps:** uninstall preinstalled Store apps for your account.
- **Clean up:** delete temporary files, update downloads, crash dumps and the thumbnail cache.

CoreTune records your old settings before it changes them. Turn a switch off, or choose **Undo all tweaks**, to get them back. Removed apps and cleaned files are not covered by undo; apps can be reinstalled from the Microsoft Store.

## What it leaves out

CoreTune skips tweaks that do nothing or backfire, such as "RAM cleaners", smaller mouse queues, or setting SystemResponsiveness to 0, which Windows reads as the default. If a tweak only helps some PCs, it says so. It never turns off Windows Update, Defender or CPU security mitigations. The max preset does turn off Memory Integrity, a real security trade-off that is marked in the list. Untick it if you want to keep it.

## Install

Download `CoreTune.exe` from Releases and run it. It asks for admin rights because many settings are system-wide. The program is not code-signed, so SmartScreen may warn you the first time.

## Build

Needs the .NET 10 SDK.

```
dotnet test
dotnet publish src/CoreTune -c Release -o dist
```

To add a tweak, add one entry to `src/CoreTune.Core/Catalog.cs`. The tests cover it automatically. Pushing a tag such as `v0.5.1` builds a release on GitHub.

## Website

[coretune.cookielauncher.org](https://coretune.cookielauncher.org) is built from `site/`. A Cloudflare Worker (`site/worker.js`) serves the built copy in `site/live` from the main branch, so pushing it updates the site within about five minutes.

The site describes the version in `site/released.json`. Tweaks that are only in `site/catalog.json` are marked as coming. Publishing a release updates both by itself.

```
cd site
npm install
npm run dev
npm run publish-site
```

After changing a tweak, run `dotnet run --project tools/ExportCatalog` in the root folder. It updates `site/catalog.json`, and a test fails if you forget.

After each release, GitHub scans the app on VirusTotal (`.github/workflows/scan.yml`). If nothing is found, the site says so for that exact file. If something is found, the site stays silent and the job fails, so you get an email. It needs a free VirusTotal key in the repository secret `VIRUSTOTAL_API_KEY`.

## Checks on real Windows

`tools/WindowsCheck` turns every tweak on and off again and compares all settings. GitHub runs it on Windows Server 2022 and 2025, the server versions of Windows 10 and 11. Never run it on a PC you use.

## Undo data

Undo data is stored in `%LocalAppData%\CoreTune\undo.json`.

## License

MIT

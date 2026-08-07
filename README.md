# CompressMemoryDumpToTemp

Standalone Windows utility that compresses `C:\Windows\MEMORY.DMP` into a `.7z` archive, with a progress UI — self-contained, no external 7-Zip installation required.

## Why

`C:\Windows\MEMORY.DMP` is a Windows crash dump that's normally only readable by Administrators. This tool grabs it, compresses it to `.7z` for easy sharing (e.g. with support/engineering), and drops the result somewhere you can find it — all from a single double-clickable `.exe`.

## Features

- **Single-file, self-contained** — bundles the .NET runtime and the real 7-Zip compression codec (`7z.dll`) as embedded resources. Nothing needs to be pre-installed on the target machine.
- **Auto-elevation** — the app manifest requests `requireAdministrator`, so Windows prompts for UAC automatically; no admin pre-check needed.
- **Progress UI** — a small WinForms window shows live compression progress (bytes processed / total).
- **One-click reveal** — an "Open in Explorer" button selects the resulting archive in File Explorer once compression finishes.

## Output location

The archive is written to:

```
C:\Users\Public\Documents\MemoryDumpToTemp\MEMORY_yyyyMMdd_HHmmss.7z
```

This location (rather than the per-user `%TEMP%`) was chosen deliberately: when UAC elevation resolves to a different Windows account than the interactively logged-in user (common in some domain/local-admin setups), `%TEMP%` can point to a profile the elevated process — or a non-elevated Explorer window opened afterward — can't actually access. `C:\Users\Public\Documents` is writable by the elevated process and browsable by Explorer without extra permission prompts, regardless of account.

## Requirements (build time only)

- [.NET SDK 8.0+](https://dotnet.microsoft.com/download) (targets `net8.0-windows`)
- Windows x64

No requirements at runtime beyond Windows itself — the published `.exe` is self-contained.

## Build

```powershell
dotnet publish -c Release -r win-x64 --self-contained true
```

The output executable is at:

```
bin\Release\net8.0-windows\win-x64\publish\CompressMemoryDumpToTemp.exe
```

## Usage

1. Double-click `CompressMemoryDumpToTemp.exe`.
2. Approve the UAC prompt (required to read `C:\Windows\MEMORY.DMP`).
3. Wait for compression to finish — progress is shown in the window.
4. Click **"Open in Explorer"** to jump straight to the archive, or **"Close"** to exit.

## How it works

- Compression is done via [`DuraIT.SevenZipSharper`](https://github.com/Dura-IT/SevenZipSharper), a modern .NET wrapper around the real 7-Zip codec (not a reimplementation), using `CompressionLevel.Fast` — memory dumps are large, so the level favors speed over ratio.
- The native `7z.dll` (from `DuraIT.SevenZipSharper.Native`) ships as a NuGet RID asset and is bundled into the single-file publish output; no system-wide 7-Zip install is touched or required.

## License

This project is licensed under the [MIT License](LICENSE).

It depends on `DuraIT.SevenZipSharper` / `DuraIT.SevenZipSharper.Native`, licensed under LGPL-3.0-or-later. The native `7z.dll` is dynamically loaded at runtime (not statically linked), consistent with the LGPL's dynamic-linking allowance, so this repository's own code remains MIT-licensed.

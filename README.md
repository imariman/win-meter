<div align="center">

<img src="assets/winmeter-logo.jpg" alt="WinMeter logo" width="112" height="112">

# WinMeter

**Live CPU, memory, GPU, disk, network, battery, and temperature readings on the Windows taskbar.**

A tiny, portable system monitor that sits beside the clock. No installer, no admin rights, no telemetry.

[![Latest release](https://img.shields.io/github/v/release/imariman/win-meter?style=flat-square&color=60A5FA)](https://github.com/imariman/win-meter/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/imariman/win-meter/total?style=flat-square&color=4ADE80)](https://github.com/imariman/win-meter/releases)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0F172A?style=flat-square&logo=windows)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=flat-square&logo=dotnet)
[![License: MIT](https://img.shields.io/badge/license-MIT-A78BFA?style=flat-square)](LICENSE)

[**Website**](https://imariman.github.io/win-meter/) ·
[**Download**](https://github.com/imariman/win-meter/releases/latest/download/WinMeter.exe) ·
[Features](#features) ·
[Usage](#usage) ·
[Build from source](#build-from-source) ·
[Contributing](#contributing)

<br>

<img src="docs/preview.png" alt="WinMeter: the labeled strip on the taskbar, the home screen with the network card reading Connected, and the CPU detail screen with per-core load" width="900">

</div>

## Features

- **Labeled taskbar strip.** CPU, RAM, GPU, SSD, NET, and — when the machine has them — battery and temperature. Pick which ones to show.
- **On every display.** With **Show my taskbar on all displays** on, each taskbar gets its own strip, drawn sharp at that display's scale.
- **One click to the details.** Click a reading to open its detail screen, or the logo for the home screen.
- **A shortcut from any app.** <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>Shift</kbd>+<kbd>M</kbd> opens and closes the home screen. Change it or turn it off on the home screen.
- **History you can zoom.** Switch charts between the last minute, 10 minutes, hour, and 24 hours. The 24-hour view shows one-minute averages.
- **Look back at any moment.** Point to the chart on a detail screen to read the time and value there. The CPU and GPU charts also name the program using the most of each at that moment, and the RAM chart the program holding the most memory.
- **Export history as CSV.** Save the last 24 hours minute by minute and the newest hour of samples second by second, in one file for a spreadsheet or a script.
- **Per-core CPU and the busiest processes.** See the load on every logical processor, which core is the busiest, and which processes are using the CPU, the memory or the GPU.
- **Graphics memory, per adapter.** Dedicated memory sits with the GPU load. Each adapter gets its own row.
- **Every fixed drive.** The strip follows the system drive. The detail lists the others.
- **Wi-Fi signal** when the active adapter is wireless.
- **Connection status.** NET reads *off* when no adapter is connected and *local* when Windows reports no internet access, both in amber, the same answer as the taskbar's network icon. The tooltip, the home screen and the detail screen say *Connected*, *No internet* or *Not connected*.
- **At-a-glance warnings.** Readings turn amber at 75% and red at 90%. Temperature uses the same marks at 75° and 90°. Battery turns amber under 30% and red at 15% while it is unplugged. The dashboard labels them *High* or *Critical* so color is never the only signal.
- **Heat alert.** A Windows notification when the temperature stays at 90 °C or above for 2 minutes. It names the hottest sensor, and clicking it opens the temperature details. Turn it off with **Warn when hot**.
- **Light and dark.** The strip follows the taskbar's mode and the dashboard follows the app mode, and both switch as soon as you change Windows. Choose **Light** or **Dark** on the home screen to keep one. Text keeps at least 4.5:1 contrast in both. A high-contrast theme uses that theme's own colors.
- **This PC at a glance.** Model, processor, memory, graphics adapter, and Windows version on the home screen.
- **Portable single file.** One self-contained `WinMeter.exe` with the .NET runtime bundled. Nothing to install.
- **Found like any app.** The first time it runs, WinMeter adds itself to the Start menu, so searching for *WinMeter* in Start opens it. A desktop shortcut is one switch away.
- **No elevation, no telemetry.** Runs as a normal user, makes no network calls, and keeps every reading on your machine.

## Download

| Asset | Platform | Notes |
| --- | --- | --- |
| [`WinMeter.exe`](https://github.com/imariman/win-meter/releases/latest/download/WinMeter.exe) | Windows 10/11, x64 | Self-contained single file, no .NET install required |

> [!NOTE]
> The executable is not code-signed yet, so Windows SmartScreen may warn you on first launch.
> Choose **More info**, then **Run anyway**.

Keep `WinMeter.exe` in a folder of its own, for example `%LOCALAPPDATA%\Programs\WinMeter`, and run it once. It adds itself to the Start menu, so from then on you can type *WinMeter* in Start to open it. If you move the file later, run it once from the new folder: the Start menu and desktop shortcuts, and **Start with Windows**, follow it there.

### winget (pending)

> [!IMPORTANT]
> Pending: WinMeter is not in the winget repository yet, so the command below finds nothing until the package is accepted.
> Use the download above for now. The manifests are in [`packaging/winget`](packaging/winget).

```powershell
winget install imariman.WinMeter
```

## Usage

Start `WinMeter.exe`. A strip appears on the taskbar, just left of the notification area. CPU and RAM are shown by default. Battery and temperature are shown too when Windows reports them.

| On the strip | Shows | Tooltip | Detail screen |
| --- | --- | --- | --- |
| **CPU** | Processor load | Load, frequency, busiest program | Chart, frequency, logical processors, busiest core, per-core load, busiest processes |
| **RAM** | Physical memory in use | Load, used and total, largest program | Chart, used, available, total, committed, busiest processes |
| **GPU** | GPU engine load | Usage, dedicated memory, adapter, busiest program | Chart, adapter, usage, dedicated and shared memory, one row per adapter, busiest processes |
| **SSD** | Space used on the system drive | Used, free space, read and write rates, drive | Read + write chart, volume, used, free, capacity, other fixed drives |
| **NET** | Download rate of the active adapter, or *off* / *local* without internet | Status, download, upload, Wi-Fi signal, adapter | Download chart, status, adapter, download, upload, Wi-Fi signal |
| **BAT** | Battery charge, on laptops | Charge, plugged in or charging, time remaining | Chart, plugged in or charging, time remaining |
| **TMP** | Hottest reported temperature | Temperature and its sensor | Chart and each sensor. Hidden when Windows reports none |

| Action | Result |
| --- | --- |
| Point at a reading | Show its tooltip. It updates every second while it is open. |
| Click a reading | Open its detail screen. Click it again to close. |
| Point to the chart on a detail screen | Show the time and value there. CPU and GPU add the busiest program, RAM the largest |
| Right-click a process on the CPU, RAM or GPU screen | **End task** after you confirm, or **Open file location** in File Explorer |
| Click the logo or right-click the strip | Open the home screen |
| <kbd>Esc</kbd> or click elsewhere | Close the dashboard |
| <kbd>Ctrl</kbd>+<kbd>Alt</kbd>+<kbd>Shift</kbd>+<kbd>M</kbd>, in any app | Open the home screen by the notification area. Press it again to close the dashboard. |

On the home screen you can:

- see the keyboard shortcut, and **Change** it: hold at least two of <kbd>Ctrl</kbd>, <kbd>Alt</kbd>, and <kbd>Shift</kbd> and press a key, or press <kbd>Delete</kbd> to turn it off,
- choose which readings appear on the taskbar,
- choose the **Theme**: **System** follows Windows, **Light** or **Dark** keeps the strip and the dashboard that way,
- switch the chart range between **1 min**, **10 min**, **1 hour**, and **24 hours**,
- turn **Start with Windows** on or off,
- turn **Start menu shortcut** and **Desktop shortcut** on or off,
- turn **Warn when hot** on or off (shown only when Windows reports a temperature),
- **Export history…** to a CSV file (see [Export history](#export-history)),
- **Exit** WinMeter.

<p align="center"><img src="docs/themes.png" alt="The home screen in the dark theme and in the light theme: taskbar readings, keyboard shortcut, theme, This PC, and the switches for Start with Windows, the Start menu and desktop shortcuts, and Warn when hot" width="760"></p>

If another app already uses the shortcut, WinMeter keeps running and the home screen says **Shortcut unavailable**. Choose **Change** and press a different one. WinMeter does not take shortcuts with the <kbd>Win</kbd> key, which Windows keeps for itself, or <kbd>Ctrl</kbd>+<kbd>Alt</kbd> combinations that type a character on one of your keyboard layouts, because <kbd>Ctrl</kbd>+<kbd>Alt</kbd> is <kbd>AltGr</kbd> there.

The strip hides itself while the taskbar is vertical or auto-hidden, and while a fullscreen window such as a video or a game covers its display. Strips on other displays stay.

### Heat alert

When the hottest sensor reads 90 °C or more for 2 minutes in a row, WinMeter shows one Windows notification that names the hottest sensor, for example *The temperature has been at 90 °C or above for 2 minutes. Hottest now: TZ01 at 93 °C.* Click it to open the temperature details.

While the warning is pending, a warning icon sits in the notification area. On Windows 11 it goes in the overflow flyout (the **^** arrow) unless you pin it. Click it to open the temperature details, or right-click it and choose **Dismiss**. It also goes away by itself once the machine has cooled down.

There is no second notification until the temperature has stayed below 80 °C (or had no reading) for a minute. Every reading must be 90 °C or more: a single dip below 90 °C, a missing reading, or a gap in sampling (sleep, for example) starts the 2-minute count over.

**Warn when hot** is on by default. The switch sits on the home screen next to **Start with Windows** and only appears when Windows reports a temperature.

### Command line

Print a single sample and exit. Handy for scripts and bug reports:

```powershell
WinMeter.exe --once
# cpu=12.4 ram=48.1 disk=61.9 read=0 write=40960 down=1024 up=512 iface=Wi-Fi net=Connected volume=C: cores=16 gpu=3.0 gpuReady=True mhz=3600 bat=76 temp=54.0 zones=1 gpus=1 wifi=82 volumes=1 top=chrome topGpu=dwm
```

Rates are in bytes per second. If there is no console to write to, the line goes to `%TEMP%\winmeter-once.txt` instead.

Keep WinMeter light or dark, for example when another tool changes how the taskbar looks:

```powershell
WinMeter.exe --theme light
```

Use `dark` for dark, or `system` to follow Windows again, which is the default. `--theme=light` works too. This is the same choice as **Theme** on the home screen, so it sets both the strip and the dashboard. WinMeter remembers it, also after a restart or with **Start with Windows**. If WinMeter is already running, its strip switches within a second and the dashboard the next time it opens. An unknown value changes nothing and is reported on the console.

### Export history

**Export history…** on the home screen saves the history WinMeter keeps in memory as one CSV file, named like `winmeter-2026-12-07-2001.csv`. The one-minute averages of the last 24 hours come first, then the per-second samples. WinMeter keeps the newest 3,600 of those: the last hour while the PC is awake, reaching further back after a sleep. The `resolution` column tells the rows apart, and the time both cover appears at both resolutions. The last minute row is the minute in progress.

| Column | Value |
| --- | --- |
| `time` | Local time in ISO 8601 with the UTC offset, for example `2026-12-07T20:01:05+03:00`. A minute row shows the start of its minute |
| `time_local` | The same local time as `2026-12-07 20:01:05`, which Excel reads as a date and time. Excel reads `time` as text |
| `resolution` | `minute` or `second` |
| `cpu_percent`, `ram_percent`, `gpu_percent` | Load in percent |
| `disk_read_bytes_per_s`, `disk_write_bytes_per_s` | Disk throughput in bytes per second |
| `download_bytes_per_s`, `upload_bytes_per_s` | Network throughput in bytes per second |
| `battery_percent` | Battery charge |
| `temperature_c` | Hottest reported temperature in °C |
| `top_cpu_process`, `top_cpu_percent` | The program that used the most CPU, and its CPU percent |
| `top_memory_process`, `top_memory_bytes` | The program that held the most memory, and its bytes |
| `top_gpu_process`, `top_gpu_percent` | The program that used the most GPU, and its GPU percent |

The programs are the ones the charts name: CPU and memory add up the processes of a program, and GPU takes its busiest process. In a minute row the readings are averages, and the programs are the ones with the highest average. A minute with no samples, such as while the PC sleeps, has only its time and resolution. A cell is empty when there is no reading: no GPU counters, no battery, no temperature sensor, or no program.

Numbers use a dot for decimals and no thousands separator, whatever the Windows region settings are. The file is UTF-8. A name that holds a comma or a quote is quoted, and a name that starts with `=`, `+`, `-` or `@` gets a leading `'`, so a spreadsheet shows it as text instead of running it as a formula.

Double-clicking the file opens it in Excel where the Windows list separator is a comma. Where it is a semicolon, as with Turkish or German region settings, Excel puts each row in one cell. Use **Data › From Text/CSV** instead, choose **Comma** as the delimiter, and set the number columns' type with **English (United States)** as the locale (**Transform Data › Change Type › Using Locale**).

## How it works

WinMeter samples once per second on a background thread. It keeps the last hour of samples and one-minute averages for the last 24 hours, in memory only, until you export them. Minutes with no samples, such as while the PC sleeps, stay blank on the chart. Each sample keeps the program that used the most CPU and the one that held the most memory, adding up the processes of a program, and the program of the process that used the most GPU. Each minute keeps the programs with the highest average.

| Metric | Source |
| --- | --- |
| CPU | `GetSystemTimes`; per core from `NtQuerySystemInformation`; clock from the Processor Information performance counter |
| Memory | `GlobalMemoryStatusEx` and commit charge |
| Processes | `NtQuerySystemInformation` process list, top five by CPU and by memory |
| GPU | Performance Data Helper (`pdh.dll`) GPU engine counters, per adapter |
| GPU processes | The same GPU engine counters, which Windows keeps per process: top five by load, named from the process list |
| GPU memory | GPU Adapter Memory counters, with adapter names and capacity from the display driver |
| Temperature | ACPI thermal zones, plus NVIDIA GPU temperature through `nvml.dll` when that driver is installed |
| Battery | `GetSystemPowerStatus` |
| Disk space | `DriveInfo` for every ready fixed drive. The strip follows the drive that holds Windows |
| Disk throughput | Performance Data Helper (`pdh.dll`) counters |
| Network | `System.Net.NetworkInformation`, following the adapter with the default route. Internet access from the Network List Manager (`INetworkListManager.GetConnectivity`), the answer behind the taskbar's network icon: WinMeter reads it and sends nothing itself |
| Wi-Fi | `wlanapi.dll` signal of that adapter, when it is wireless |
| This PC | Read-only registry values under `HKLM\HARDWARE` and `HKLM\SOFTWARE\Microsoft\Windows NT` |

Taskbar choices, **Warn when hot**, and the theme (**Theme** on the home screen, or `--theme`) are stored per user under `HKCU\Software\WinMeter`. With the theme on **System**, the strip's colors follow `SystemUsesLightTheme` under `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize`, the same setting the taskbar uses, and the dashboard follows `AppsUseLightTheme` there, the app mode. Both switch on the `WM_SETTINGCHANGE` "ImmersiveColorSet" broadcast. The keyboard shortcut is stored under `HKCU\Software\WinMeter` as well, and registered with `RegisterHotKey` on a message-only window. **Start with Windows** uses the standard `HKCU\...\Run` key.

The Start menu and desktop shortcuts are `WinMeter.lnk` files in `%APPDATA%\Microsoft\Windows\Start Menu\Programs` and on the desktop. `StartMenuAdded` under `HKCU\Software\WinMeter` records that WinMeter has added its Start menu shortcut once, so one you delete or switch off stays gone. At every start WinMeter points both shortcuts, and the Run key when **Start with Windows** is on, at the `WinMeter.exe` that is running, if they open a WinMeter executable somewhere else. Arguments you added, such as `--theme light`, stay, and so do a shortcut key or an icon of your own. A shortcut of the same name that opens another program is never changed or deleted. Only the published single file, under a name that starts with WinMeter, manages the shortcuts; a build run from source leaves them as they are and shows the two switches greyed out, because its exe needs the .NET runtime installed.

## Build from source

**Requirements:** Windows 10 or 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/imariman/win-meter.git
cd win-meter
.\run.ps1
```

`run.ps1` uses a per-user SDK in `%LOCALAPPDATA%\Microsoft\dotnet` when one exists, and falls back to `dotnet` on `PATH`. Arguments after `--` go to the app:

```powershell
.\run.ps1 -- --once
```

Publish the same single-file executable that CI ships:

```powershell
dotnet publish src\WinMeter\WinMeter.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
  -o artifacts\win-meter
.\artifacts\win-meter\WinMeter.exe
```

### Project layout

```text
src/WinMeter/
├── App.xaml(.cs)        Entry point, single-instance guard, --once mode
├── Metrics/             Sampling: CPU, memory, GPU, temperature, battery, disk, network, processes
├── Tray/                Wires the sampler to the strip and the dashboard; the keyboard shortcut
├── Ui/                  Taskbar strip, dashboard window, view model, sparkline
├── AppLinks.cs          Start menu and desktop shortcuts, and keeping them pointed at the exe
├── AutoStart.cs         "Start with Windows" (HKCU Run key)
├── Format.cs            Byte, rate, and percent formatting
├── HistoryExport.cs     "Export history…" CSV writer
├── LinkRules.cs         When a shortcut is made, repointed, or left alone
├── ProcessTarget.cs     End task and Open file location for a process row
└── ShellLink.cs         Reads and writes .lnk files through the shell
tests/WinMeter.Tests/    Unit tests for the history, chart layout, and CSV export
```

### Releasing

Pushing a tag that starts with `v` (for example `v0.2.0`) runs the [release workflow](.github/workflows/release.yml), which builds `WinMeter.exe` on `windows-latest` and attaches it to a GitHub release.

After the release is published, update the winget manifests for the new version. The steps are in [`packaging/winget/README.md`](packaging/winget/README.md#each-release).

## Limitations

- Per-core CPU temperature is not read. Windows does not expose it without a kernel driver, and WinMeter does not install one. A chassis zone or an NVIDIA GPU temperature is shown when the machine reports it, and the reading stays hidden otherwise.
- Disk throughput is the total across physical disks. Free space is listed per fixed drive, and the strip follows the system drive.
- The strip's background is a solid color that matches the default Windows 11 taskbar. It does not copy the taskbar's transparency, or the accent color when **Show accent color on Start and taskbar** is on.
- Network throughput follows one adapter: the one that carries the default route. Wi-Fi signal is added when that adapter is wireless.
- Internet access is Windows' own verdict, read every 5 seconds. Just after you connect, NET can read *local* for a few seconds while Windows checks, as the taskbar's network icon does. A network with IPv6 only reads *off*, since the adapter is found by its IPv4 route.
- The strip is placed for a horizontal taskbar at the bottom of each display.
- On Windows 11, the taskbar on an extra display has no window for its clock. WinMeter asks UI Automation where the clock starts and shows the strip there only after an answer; it asks again every 30 seconds, so a clock that grows wider can touch the strip for a moment.
- Strips on extra displays were tested with simulated taskbars on one display. If a strip lands in the wrong place, open an issue with your display layout and the scale of each display.
- History is kept in memory only. It starts over when WinMeter restarts or the PC restarts. Use **Export history…** to keep a copy.
- Only the CPU, RAM and GPU charts name a program. The other charts show the time and value only. The RAM chart names the largest program, which is not always the one whose memory grew.
- A process's GPU load is its busiest engine type, the way Task Manager counts it, and a program's GPU load is that of its busiest process. A process that starts using the GPU shows up after about 10 seconds: WinMeter refreshes its list of GPU counters every 10 seconds, and a new counter needs a second reading. A shorter burst, such as a brief video encode, may not be named.
- **End task** is greyed out for a process that Windows does not let WinMeter end, such as one that runs as administrator or that Windows protects. It is never offered for System, for a process Windows marks as critical, or for WinMeter itself. A row with neither action, such as System, opens no menu.

## Contributing

Issues and pull requests are welcome.

1. Fork the repository and create a branch from `master`.
2. Keep changes focused, and match the style of the surrounding code.
3. Run the unit tests with `dotnet test`, then run the app with `.\run.ps1` and check the strip and the dashboard on your machine.
4. Open a pull request that explains what changed and why. Screenshots help for UI changes.

When reporting a bug, include your Windows version, display scaling, taskbar position, how many displays you use, and the output of `WinMeter.exe --once`.

## License

WinMeter is released under the [MIT License](LICENSE).

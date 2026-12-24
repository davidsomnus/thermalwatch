# ThermalWatch

**Is your laptop running hotter than it did after you cleaned it?** ThermalWatch
compares CPU and GPU temperatures at similar power and load. It runs in the
Windows notification area and keeps a local history you can inspect in CSV form.

![Synthetic example showing CPU and GPU temperature changes over 60 days](docs/trends.png)

*Simulated data. On the last day the CPU ran 6.3°C warmer and the GPU 3.4°C
warmer than the reference under comparable workloads. These are temperature
differences, not temperatures or a diagnosis of dust buildup.*

## What it does

- Shows NVIDIA GPU temperature in the tray. Hover for CPU and GPU readings.
- Plots temperature, utilization and power over 15 minutes to seven days.
- Records cleaning dates, learns a fixed reference and plots up to 90 days of daily differences.
- Suggests what to check after sustained changes in CPU, GPU or hotspot temperatures.
- Samples more frequently during load transitions and less often during cool battery idle.
- Offers optional temperature and cooling alerts, log archiving and tray-only startup.

**Status:** Experimental, source-only. The original setup was an Intel CPU and
an NVIDIA laptop GPU. This version reads the first CPU and first NVIDIA GPU
reported by the sensor library. AMD and integrated GPU telemetry are outside
the current scope. Missing sensors can prevent trend analysis entirely.

## Build on Windows

Use x64 Windows 10 or 11, .NET Framework 4.8 and PowerShell. No Visual Studio
installation is needed when the Framework compiler is present. Clone the repo
or download and extract the source ZIP. If using the ZIP, start at the build step in the extracted folder.

~~~powershell
git clone https://github.com/davidsomnus/thermalwatch.git
cd thermalwatch
.\Build.ps1
.\Test.ps1
~~~

The build fetches [LibreHardwareMonitor 0.9.6](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/releases/tag/v0.9.6)
from its publisher and verifies the archive SHA-256 before extraction.
For offline builds use the same release asset with
`.\Build.ps1 -Archive C:\Downloads\LibreHardwareMonitor.zip`.
Keep the generated DLLs beside the two executables. Build and test as a
regular user. Review scripts before running them.

## First run

1. Launch `bin\ThermalWatchTray.exe`. Double-click the tray number to open
   **Live**, or right-click for **Settings**, **Open logs** and **Exit**.
   You can also launch `bin\Dashboard.exe` separately. Closing the dashboard
   leaves the logger running.
2. Check for CPU package temperature and power, GPU core temperature and power,
   and both load readings. Some systems need [PawnIO](https://pawnio.eu/)
   and administrator access for CPU sensors. Review the driver before installing.
   If necessary, exit the tray app and restart a trusted build as administrator.
   The build does not install a driver or request elevation.
3. Start with a freshly cleaned machine if possible. The first log begins the
   initial reference. After future cleanings, click **Just cleaned** and confirm.
   This records a timestamp and starts a new reference without erasing old logs.
4. Use the machine normally. Include the workloads you want to compare later.
   Keep the same performance and fan profiles when you can.

### Settings and automatic startup

The default is tray-only with adaptive sampling and double-click to open.
Use the minus and plus controls under **Settings → Logging interval** to
select Adaptive or a fixed 5, 10 or 15 seconds. Existing fixed settings are
preserved on upgrade. Adaptive mode is stored as `Seconds=0`. Notifications and archiving are off initially.
A temperature warning needs three consecutive high samples. The cooling
alert requires the same component to meet the configured increase on three
consecutive calendar days, including today. Windows notification settings apply.

The public build does not register a task automatically. To opt in, open
**Task Scheduler → Create Task**, name the task **ThermalWatch** in the root
folder, select your account and **Run only when user is logged on**. Add an
**At log on** trigger for your account and a **Start a program** action for
the full path to ThermalWatchTray.exe. Set **Start in** to its folder. Review
battery conditions and disable the run time limit for continuous monitoring.

If elevated access is necessary, first copy the trusted executables and
required DLLs into a protected folder under Program Files. Only use **Run with
highest privileges** with administrator-controlled program files and working
directory. Never point an elevated task at a writable checkout or Downloads.
The **Start with Windows** switch enables or disables an existing task named
ThermalWatch. It cannot create one. Leave **Start minimized to tray** on to
avoid opening the dashboard at sign-in.

## Diagnostics

![Example diagnostic panel based on simulated readings](docs/diagnostics.png)

Right-click the tray number and select **Diagnostics**, or use the dashboard
tab. The three cards show the latest qualifying day's median changes against
matched clean windows. The third compares the **hotspot minus GPU core**
difference against its reference. The live gap below it is an absolute
difference. You need at least three valid hotspot peers for a comparison.

The guidance uses three consecutive qualifying calendar days ending today
or yesterday. Each signal must rise by at least 5°C on **all three days**.
This is a screening heuristic. The optional alert threshold in Settings
controls notifications separately.

| Sustained signal, in priority order | First check |
| --- | --- |
| Both CPU and GPU warmer | Room temperature, fan profile, blocked vents and dust |
| Wider GPU hotspot gap | Repeat the same workload with clear vents. Consider a professional contact check if it persists. |
| CPU alone warmer | CPU boost, fan settings and airflow |
| GPU alone warmer | Graphics workload, fan settings and airflow |

No automatic recommendation to repaste is made. Fan failure, dust and thermal
contact cannot be distinguished reliably using temperatures alone. **GPU fan**
reports the first NVIDIA RPM sensor when available. It cannot infer chassis
fan speeds. Unavailable means missing telemetry, never an assumed zero.

**After power drop** shows a recent temperature change in the current Live
history range. It looks for a CPU or GPU power decrease of at least 20 W
and measures from the first lower-power sample to a reading 29–35 seconds
later. Power must stay at least 10 W below its original value with unchanged
supply and gaps of at most 16 seconds. This observation does not determine
the maintenance advice.

Choose **Record service** after cleaning, repasting, replacing pads or fans,
or other maintenance. Confirming starts a new baseline. **Just cleaned** is
a shortcut for a cleaning. Existing CSV files and earlier dates remain on disk.

## Adaptive sampling

| Condition | Target interval |
| --- | ---: |
| Load change or cooldown burst | 1 second |
| Sustained high load, power or temperature | 5 seconds |
| Normal use | 10 seconds |
| Cool, low-load battery idle with valid sensor readings | 30 seconds |

A change of 25 load percentage points, 15 W CPU or 20 W GPU starts a
30-second burst after detection. Burst starts are spaced at least 45 seconds
apart. Short events between samples can be missed. Outside a burst, 60% load
on either chip, 40 W CPU, 55 W GPU, 90°C CPU or 80°C GPU triggers faster
sampling. Battery idle requires both loads below 10%, both powers below 15 W,
CPU below 70°C and GPU below 65°C. These are sampling rules, not safety limits.
Wall-clock times can vary. Three-sample alerts can trigger sooner in bursts.
Daily CSV columns stay unchanged. Current mode and fan status refresh separately.

## How comparisons work

1. Group consecutive readings into non-overlapping windows spanning at least
   290 seconds. AC requires 20 readings and gaps of at most 18 seconds.
   Battery requires 10 readings and gaps of at most 34 seconds. Missing required
   readings, non-increasing timestamps and power-source changes break a window.
   Windows do not cross daily file boundaries. Means and power deviations
   weight readings by elapsed time, so bursts do not dominate the reference.
2. Keep steady windows. CPU and GPU power must each have a mean absolute
   deviation no greater than the larger of 4 W or 25% of that component's mean.
3. Freeze the first 48 qualifying windows as the clean baseline, roughly four
   hours of steady use. This can take several days.
4. For each later window, require the same AC/battery state and all four
   tolerances below. Rank candidates by the sum of squared differences scaled
   by their respective tolerances. Use the closest three to five matches.
5. Subtract the median matched reference temperature from the current window's
   average for each component. Plot the median difference for each day with at
   least three matched windows. A positive value means warmer.

| Five-minute average | Maximum difference |
| --- | ---: |
| CPU package power | 3 W |
| GPU package power | 5 W |
| CPU load | 10 percentage points |
| GPU load | 10 percentage points |

A heavier workload outside the clean reference will have no match. A blank
day means insufficient evidence. Room temperature, fan curves, power limits,
updates, laptop placement and thermal throttling can change the result.
Check repeated changes under similar conditions before making a maintenance
decision. The app does not measure airflow or predict component failure.

## Files and privacy

Open `%LOCALAPPDATA%\ThermalWatch` in Explorer. This public build uses that
folder by default. For compatibility, placing an empty `DesktopData.flag`
beside both executables selects the Desktop ThermalWatch folder instead.
No logs are moved automatically. Keep a backup before moving existing data.

| Path | Contents |
| --- | --- |
| Settings.txt | Sampling, launch preferences, alerts and archive interval |
| Logs/YYYY-MM-DD.csv | Local timestamps with offset, CPU and GPU utilization, temperatures, package watts, GPU hotspot and power-line status |
| Logs/cleanings.txt | Confirmed maintenance timestamps |
| Logs/service.txt | Timestamp and type of each new maintenance event |
| Logs/monitor.txt | Latest sample timestamp, mode, next interval and optional GPU RPM |
| Logs/Archive/ | Older daily files, still included in trend analysis |

Blank CSV fields indicate unavailable readings. The app does not upload logs
or require an account. Build tools download dependencies. Polling a discrete
GPU can keep it awake and increase battery drain. Avoid sharing raw logs if
you want to keep usage times private.

## Troubleshooting

- **CPU line stops** — inspect the newest CSV rows. If CPU fields are blank,
  check driver availability and the logger's privileges. Restart the logger
  after correcting access. Missing samples cannot be recovered.
- **No trend points** — check baseline progress, both power readings and the
  match count. Repeated short sessions or highly variable loads may not qualify.
- **Exclamation mark in the tray** — check log permissions and whether another
  application has locked the CSV file.
- **Check task** — the startup task may be absent or inaccessible. Review it
  in Task Scheduler.
- **Remove** — exit the tray, remove the task you created and delete the app
  folder. Keep or remove local history separately. PawnIO is independently
  managed and may be used by other applications.

## Tests and coverage

Run `.\Test.ps1` after building. Synthetic tests cover matching tolerances,
known changes, invalid samples, power transitions, cleaning markers, archived
files, tray logging without sensors, controls and rendering. They use a temporary
folder. They do not install drivers or register tasks.

To reproduce the coverage check with a .NET SDK and .NET 8 runtime installed:

~~~powershell
dotnet tool install dotnet-coverage --tool-path .tools --version 17.14.2
.\Coverage.ps1 -Tool .\.tools\dotnet-coverage.exe
~~~

[Windows checks](https://github.com/davidsomnus/thermalwatch/actions/workflows/checks.yml)
builds and tests pushes and pull requests. The check requires **100% measured
line coverage of src/Analysis.cs and src/Sampling.cs**. It reports unique source lines for every
production C# file. The diagnostics update passed 71 local checks and covered 1,020 of
1,272 production lines (80.19%). This is a snapshot. Branch coverage, hardware
behavior, driver access, Windows sign-in and notification delivery need
additional testing. Even full line coverage cannot guarantee correct behavior.

## Contributing and license

Please include your Windows version, sensor availability and a minimal
reproduction with synthetic readings when filing an issue. Run the tests
before submitting changes. Keep logs, credentials, binaries and driver files
out of commits.

Original ThermalWatch code is available under the [MIT License](LICENSE).
Read [third-party notices](THIRD-PARTY-NOTICES.md) before redistribution.
No third-party binaries or drivers are distributed in this repository.

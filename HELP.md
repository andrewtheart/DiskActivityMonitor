# Disk Activity Monitor Help Guide

This guide covers installation, everyday use, alerts, drive-health diagnostics, rated-TBW lookup, the command-line interface, maintenance, troubleshooting, and release builds.

In the tray dashboard, select the top **?** button to open this guide in a modal. The build converts this Markdown source into a styled, navigable `HELP.html`; external links open in the default browser, and `Esc` closes the modal.

For architecture and contributor-oriented details, see [README.md](README.md). For installer-specific notes, see [installer/README.md](installer/README.md).

## Contents

- [What Disk Activity Monitor measures](#what-disk-activity-monitor-measures)
- [Install and start](#install-and-start)
- [Dashboard tour](#dashboard-tour)
- [SSD endurance and Drive Life Used](#ssd-endurance-and-drive-life-used)
- [Rated-TBW lookup](#rated-tbw-lookup)
- [Alerts, dismissal, and snoozing](#alerts-dismissal-and-snoozing)
- [Live SMART scan](#live-smart-scan)
- [Top application write requests](#top-application-write-requests)
- [Auto-suspend rules](#auto-suspend-rules)
- [Language](#language)
- [Settings reference](#settings-reference)
- [Command-line guide](#command-line-guide)
- [Files, privacy, and backup](#files-privacy-and-backup)
- [Troubleshooting](#troubleshooting)
- [Uninstall and reset](#uninstall-and-reset)
- [Developer and release workflows](#developer-and-release-workflows)

---

## What Disk Activity Monitor measures

Disk Activity Monitor combines several Windows data sources:

- **Physical-disk performance counters** provide actual read/write traffic reaching each disk.
- **Kernel ETW FileIO events** attribute logical file-I/O requests to processes.
- **Windows storage/WMI data** identifies disks, media type, volume mappings, health, and reliability information.
- **SMART/NVMe telemetry** provides lifetime writes, wear, temperature, spare capacity, media errors, unsafe shutdowns, and related fields when supported.
- **Windows System log Disk event 11** reveals recurring controller-path errors that can indicate cable, port, power, enclosure, or controller instability.

Two numbers that look similar have different meanings:

1. **Per-disk writes** are physical-device traffic and are the authoritative input for SSD endurance tracking.
2. **Per-process writes** are logical file-write requests made by software. Caching, coalescing, overwritten data, and multi-disk activity can make these totals differ from physical disk writes.

The collector aggregates samples into one-minute SQLite buckets. The dashboard then rolls those buckets into hourly, daily, and weekly views.

### Units

Every data size and transfer rate uses decimal SI units, the same convention as drive capacities
and manufacturer TBW ratings: 1 KB = 1,000 bytes, 1 MB = 1,000,000 bytes, 1 GB = 10^9 bytes, and
1 TB = 10^12 bytes. Lifetime writes can therefore be compared directly with a TBW rating. Size
settings such as the write-alert thresholds, the process noise floor, the per-file floor, the
database-size warning, and the maximum installer size use the same units. The only exceptions
are the two live-tail memory limits, which are labelled KiB (1 KiB = 1,024 bytes).

Versions before 1.4.18 displayed binary quantities with decimal labels, so the same lifetime
writes looked about 9% smaller in TB, and a `10` GB threshold actually meant 10.74 decimal GB.
Threshold values in existing settings are kept as entered and now mean the decimal amount shown.

---

## Install and start

### Recommended: self-contained installer

Download the appropriate installer from the [latest GitHub release](https://github.com/andrewtheart/DiskActivityMonitor/releases/latest):

- `DiskActivityMonitor-Setup-<version>-x64.exe` for normal 64-bit Windows PCs.
- `DiskActivityMonitor-Setup-<version>-x86.exe` for 32-bit Windows.

The installer is self-contained; the target computer does not need a separately installed .NET runtime. It installs:

- The `DiskActivityMonitor` Windows service, running as LocalSystem and starting automatically.
- The tray dashboard.
- Start Menu and optional sign-in startup integration.

### Reinstalling or upgrading

Setup stops the running tray, stops and unregisters the existing service, waits until Windows has
really removed the registration, replaces the files, and registers the service again. If the
installation is aborted after the service was unregistered, setup restores the registration from
whatever service binary is still on disk.

You are asked two questions when previous data is present. Both offer the same two buttons:
**Delete existing data** on the left and **Keep existing data** on the right, with keeping
focused as the default.

1. **Settings** - keep your existing thresholds, preferences, and API credentials, or start from
   defaults.
2. **Database** - keep your monitoring history or start a new, empty database. The prompt shows the
   database path, its size, when collection started, and when it was last updated. If you choose to
   delete, the existing `diskactivity.db` and its `-wal`/`-shm` journal files are renamed to
   `diskactivity-replaced-<timestamp>.db` in the same folder, so nothing is actually erased and you
   can remove or re-inspect the archive yourself.

Both prompts are skipped when setup runs with `/SUPPRESSMSGBOXES`, in which case the defaults
(keep settings, keep database) apply.

### Development launch

From the repository root:

```powershell
.\run.ps1
```

Force a build first:

```powershell
.\run.ps1 -Build
```

Or start service and tray development processes separately:

```powershell
.\scripts\run-dev.ps1
```

Running the collector without elevation is supported for development, but ETW process attribution and some SMART/reliability data may be unavailable. The collector then falls back to broader Win32 process I/O counters.

### Scripted service installation

From an elevated PowerShell prompt in the repository root:

```powershell
.\scripts\install.ps1
```

This publishes staging files under the repository's `publish` directory, copies runnable files to the ACL-protected `%ProgramFiles%\Disk Activity Monitor Dev` directory, recreates the service from that protected path, starts it, adds a Startup shortcut, and opens the dashboard.

---

## Dashboard tour

### Header

- **Disk selector:** chooses one physical disk or **All disks**. Drives the collector currently
  sees are listed first, SSDs first among them. On first open the dashboard selects the SSD that
  holds Windows when there is one. All-disk mode sums summary, trend, and throughput
  values; the live graph retains separate read/write series for every disk. SMART wear, TBW
  percentage, and time to TBW stay per-drive because those health values cannot be safely combined.
- **Drives that are replaced or unplugged:** history, lifetime totals, and per-drive TBW and alert
  settings belong to the physical drive, recognized by the identifier Windows reports for it, not
  to its Windows disk number, which can change after a reconnect or restart. A drive that is no
  longer attached keeps its history and is listed as **not connected**; a different drive that
  receives its old disk number starts with its own history and settings.
- **Refresh:** re-reads current data immediately.
- **Settings:** switches between the dashboard and editable configuration.

### Summary cards

The cards show:

- Writes today.
- Writes in the trailing 24 hours.
- Writes in the trailing seven days.
- Projected time to the configured TBW rating at the recent write rate.

### SSD endurance panel

This panel displays:

- Rated TBW or the configured rating range.
- Drive Life Used.
- Lifetime bytes written/read when the drive exposes them.
- Time to the TBW rating.
- Recent average writes per hour, day, and week.

### Trend chart

The **Total written over time** line can show:

- **1h:** the trailing hour.
- **24h:** the trailing day.
- **7d:** the trailing week.
- **30d:** the trailing month.
- **Custom:** start and through dates chosen by you. The through date is inclusive; choosing today
  ends at the current time.

The card reports the absolute increase over the range and an average rate per hour, day, or week.
The chart automatically chooses minute, hour, or day-scale points so long ranges stay readable.
Point at the chart and use a mouse-wheel or touchpad scroll gesture to move through shorter or
longer time windows. The live activity graph supports the same gesture within its configured
retention window. Hover a line vertex to see its exact local timestamp and numeric value. Bars and
donut segments expose the same exact-value tooltip behavior.

When the disk reports lifetime bytes written through SMART/NVMe, the current end of the line is
anchored to that drive value. Earlier values are reconstructed by subtracting physical writes that
the collector recorded. If lifetime writes are unavailable, the line is the cumulative physical
write total recorded since monitoring began. A period when the service or computer was stopped is
unknown; the chart does not invent writes or spread them across that gap.

### Throughput

The throughput card shows average, median, and busiest-minute MB/s for 1 hour, 24 hours, 7 days, or 30 days.

Average and median use only minutes when the collector was actually monitoring and read every
selected disk's counters. A monitored minute with no disk activity counts as zero; a minute missed
because the service or computer was stopped, or because a selected disk's counters could not be
read, does not. The card shows monitoring coverage for the selected period. When coverage reaches the
configured high-coverage threshold, it also shows a calendar-time average. Below that threshold,
the calendar average is withheld rather than treating missing time as idle.

### Chart appearance and collapsible panels

Right-click a dashboard graph and choose **Configure chart** to edit its visible series colors.
The live graph exposes one read and one write color for every selected disk; aggregate metrics expose
their own color. Enter a six-digit hex color or use the Windows color picker. These overrides are
stored for the current Windows user.

Every top-level dashboard and settings card has a small chevron at its top right. Collapsing a card
keeps its title visible and remembers the state for the current Windows user.

### Processes and Alert center

- **Top application write requests** ranks process-level logical writes for the selected time range.
- **Alert center** shows non-dismissed alerts from the last hour.
- **Search alerts** filters visible Alert center rows by title or message; matching is case-insensitive.
- **All alerts** opens complete retained alert history, including dismissed records.

### Tray behavior

Closing the dashboard hides it; collection continues. Use the tray icon to reopen it. The tray menu includes:

- Open dashboard.
- Open data folder.
- Exit.

Exiting the tray does not stop the Windows service.

### Monitored drives

**Settings -> Monitored drives** lists every recorded drive. Only the checked ones are monitored.
Until you choose, the type of a drive decides:

- SSDs, Optane drives included, are monitored.
- Hard disks, virtual disks and drives of unknown media are not. A virtual disk is one that software
  provides: a RAM disk or a mounted VHD. Many USB drives are of unknown media, so check one yourself
  if it is an SSD.
- The drive Windows runs from is monitored, whatever its type.

Finding the type does not read or write data on the drive. Floppy and optical drives are not listed,
because Windows keeps no physical disk counters for them.

Save to apply a change. While a drive is not monitored:

- The collector does not record its reads and writes or read its SMART data, and it raises no drive
  or controller-error alerts. For SMART data, a change takes effect at the next drive scan, within
  five minutes.
- Files on its drive letters are left out of process totals and per-file history. This needs ETW:
  the Win32 fallback counters cannot tell which drive a process writes to.
- **All disks** and the tray tooltip cover the monitored drives only. Select the drive itself to see
  the history recorded before; nothing is deleted.
- The time it is left out counts as not monitored, not as idle, so its write rate stays correct when
  you monitor it again.

Windows is still asked which drives are present, so the drive stays in the lists. **Run live SMART
scan** from one of its earlier alerts still reads it.

---

## SSD endurance and Drive Life Used

### Rated TBW

TBW means **terabytes written**, the manufacturer's write-endurance rating. Configure a rating for each SSD whenever possible. When the rating is unknown, the dashboard uses and labels a conservative **150 to 600 TBW estimate**.

A rating can be:

- A single value, such as `600 TBW`.
- A lower/upper range when the exact model or capacity is uncertain.

Settings provides an explicit **Single TBW** / **TBW Range** choice. Range mode requires a maximum greater than the minimum. Dashboard ranges are always shown from low to high, for example `Drive Life Used: 3% to 10%`.

### Drive Life Used precision

When lifetime-write telemetry and a TBW rating are both available, Drive Life Used is calculated as:

$$
\text{Drive Life Used} = \frac{\text{Lifetime Bytes Written}}{\text{Rated TBW in Bytes}} \times 100
$$

The dashboard shows up to two decimal places. For example, it may show `~10.38%`.

Many drives expose their native SMART wear field only as a whole integer. When this drive's TBW
rating is configured, the precise lifetime-writes/TBW calculation is the headline and the
whole-percent SMART value is shown as supporting context. When the rating is only the assumed
default range, the drive's own SMART wear is the headline instead, and the share of the assumed
range is shown as context, because a generic rating is not evidence about this drive. If lifetime
writes are unavailable, the dashboard uses the drive's SMART whole-percent wear value; if SMART wear
is unavailable, it uses lifetime writes against whatever rating is in effect.

### Projection caveats

The projected years-to-TBW value uses the recent average per monitored time and is shown only when
recent monitoring coverage reaches the configured high-coverage threshold. This prevents a long
service shutdown from making drive life look artificially long. It is not a failure prediction or
warranty calculation. Workload changes can materially change the projection.

Coverage for a drive counts only minutes in which that drive's own performance counters were read.
If Windows stops returning readings for one drive while the collector keeps running, those minutes
are missing for that drive rather than idle: they lower its coverage, and its write rate is
calculated from the minutes it was measured. A drive that is attached but idle still has full
coverage, because its counters return valid zero readings. A drive that is disconnected is not
expected to be read, so its absence does not lower coverage. When a drive goes unmeasured for two
minutes in a row, the service logs a warning naming the drive and the counter error, and another
warning when its readings resume.

Once enough history exists for the configured **Endurance coverage window**, recent coverage is a
rolling value over that many days (7 by default, configurable from 1 to 365). Each new monitored
minute also removes the minute from exactly one coverage window earlier. Coverage can therefore
remain unchanged while monitoring is active when a monitored minute replaces another monitored
minute; it rises when an old missing minute leaves the window. The dashboard shows both the
percentage and monitored/requested minute counts so this behavior is visible.

### Endurance alerts

The default profile applies to every SSD and has three independently enabled conditions:

- **Projected time to the endurance limit** falls below **1 year**.
- **SMART-reported endurance remaining** falls to **20% or less**. This uses only the drive's own
  SMART/NVMe wear value.
- **Lifetime writes reach 80% of the TBW rating** (accepted range 1-1000%). With a configured
  rating range, the percentage is measured against the lower bound. Settings saved by a version
  before 1.4.18, when the remaining-percentage condition also covered TBW consumption, inherit that
  choice: the condition is enabled only if the remaining-percentage condition was, at
  `100 - remaining%` (for example, 5% remaining becomes 95% of TBW).

Each condition uses the most specific evidence available:

| Condition | Source, in order of preference |
|---|---|
| SMART-reported endurance remaining | The drive's SMART wear only. Drives that do not report wear never trigger it. |
| Lifetime writes vs TBW | This drive's configured rating. The assumed default range is used only when the drive reports no SMART wear. |
| Projected time to the endurance limit | This drive's configured rating; otherwise 100% SMART wear, extrapolated from the drive's wear rate; otherwise the assumed default range. |

NVMe drives keep counting wear past 100% once their rated endurance is exceeded (up to 255%), and
those values are kept: a drive reporting 115% used has 0% remaining.

The SMART extrapolation divides lifetime writes by the reported wear. Because drives report whole
percentages, the projection is shown as a range between `w%` and `w+1%` used, and the shorter end is
compared with the threshold.

Every notification names the measurement that triggered it, says whether a TBW rating is
configured or assumed, and includes the drive's SMART wear when it is reported, placed right after
the first reason so it survives when Windows shortens a long notification. Only SMART wear,
the drive's own measurement of its wear, leads to the advice to plan a replacement. A configured
TBW rating is a write budget rather than an end-of-life point, so TBW-based notifications advise
backing up and watching SMART health instead. When the only evidence is an assumed TBW rating, the
notification suggests setting the drive's rated TBW (or using **Look up rated TBW**).

When lifetime writes have already passed a TBW target, the notification and dashboard say so
("Reached", or "Lower bound reached" for a range) instead of predicting a remaining time. A
crossing is a known fact, so it is reported even before there is enough monitoring coverage for a
write-rate projection; likewise, when no per-drive TBW rating is configured, a drive whose SMART
wear is already at or above 100% triggers the projected-time condition without needing a
lifetime-write counter. Reaching a TBW rating is not
end of life; check SMART wear for the drive's own measurement. A fully monitored drive that wrote
nothing recently has no write rate to project, and the dashboard, CLI, and notifications say so
rather than asking for more monitoring coverage. If the effective TBW rating is 0 (for example
`defaultSsdTbw` set to 0 with no per-drive rating), TBW percentages and time-to-TBW are not shown
and only SMART-based conditions can trigger.

The time value accepts **days**, **months**, or **years**. Select **All disks** before
opening Settings to edit the default profile. Select one disk and enable **Override defaults for
this disk** to define different conditions for only that drive. Removing the override immediately
returns it to the global profile.

TBW-based projections subtract lifetime writes when the drive exposes them, otherwise writes observed
since monitoring began. Writes made before monitoring began are then unknown, so the dashboard, the
`dam endurance` command, and the notification all say the projection may be optimistic.
Projections are evaluated only with sufficient monitoring coverage. A crossed
condition creates an Alert center row and a native Windows notification. Both surfaces offer the
same 5-minute, 30-minute, 1-hour, 1-day, and 1-week snooze choices. This snooze is scoped to that
disk's endurance rule; other disks and alert families continue normally.

---

## Rated-TBW lookup

### Guided setup

If no Serper key is configured, normal tray startup offers optional online lookup setup:

- **Configure:** opens the Serper setup step.
- **Not now:** closes the prompt; it returns on the next startup.
- **Don't show this again:** suppresses the startup prompt.

You can reopen guided setup from Settings at any time.

### Choose an analysis method

Settings offers two distinct choices:

- **Foundry Local verification:** uses an on-device model to extract claims, then validates every claim against the source evidence.
- **Serper-only evidence parsing:** degraded mode that never installs or starts Foundry. It deterministically accepts only TBW values explicitly linked to the requested model capacity in Serper titles/snippets.

Both modes require an explicit **Apply single** or **Apply range** action before changing the drive rating. When multiple source-backed values disagree, applying the full range preserves that uncertainty.

### Install Foundry Local in-app

When the lookup modal reports that Foundry Local is missing, select **Install Foundry Local**.
The app then:

1. Uses Windows Package Manager to install the exact official `Microsoft.FoundryLocal` package
  from the `winget` source.
2. Verifies the installation with `foundry --version`.
3. Checks for a compatible on-device model.
4. Offers the separate model download when one is still required, then resumes the lookup.

Installation begins only after you select the button. Package and source agreements are accepted
for that requested installation, and Windows may request approval. If `winget` is unavailable,
install or update **App Installer** from Microsoft Store and try again. Foundry Local's current
Microsoft prerequisites include Windows 11 version 24H2 or later and DirectX 12-capable GPU
hardware; unsupported systems receive the package-manager error in the modal.

### Privacy and data flow

A Foundry lookup uses two stages:

1. **Serper web search:** sends the drive model and search terms to Serper.
2. **Foundry Local verification:** analyzes returned evidence locally on the computer.

The app rejects candidate values that are not explicitly supported by source text or do not match the requested drive capacity.

Serper-only mode performs the same web search but replaces stage 2 with deterministic parsing. It is clearly labeled as degraded and does not claim local-AI verification.

### API-key storage

Google and Serper API keys are stored per Windows user in:

`%LOCALAPPDATA%\DiskActivityMonitor\ai-secrets.json`

Keys are encrypted using Windows DPAPI with `CurrentUser` scope. A key encrypted for one Windows account cannot be decrypted by another account. Legacy plaintext key fields are migrated to protected fields when loaded.

Environment-variable alternatives are also supported:

- `SERPER_API_KEY`
- `GOOGLE_API_KEY`
- `GOOGLE_CSE_ID`

Serper is the default and recommended provider for new users. Google Custom Search remains available only for existing/grandfathered customers.

### Run a lookup

1. Select the SSD.
2. Right-click the **TBW rated/estimated** pill.
3. Choose **Look up rated TBW**.
4. Review the sources, source agreement, and candidate values.
5. Select **Apply single** for one value or **Apply range** to retain conflicting supported values.

Nothing changes until a candidate is explicitly applied.

---

## Alerts, dismissal, and snoozing

### Alert types

The collector can raise alerts for:

- High SSD writes in one hour.
- High or critical SSD writes in 24 hours.
- High process-level writes in one hour.
- High combined process writes.
- SMART-reported endurance remaining, lifetime writes reaching a share of the TBW rating, or
  projected time to the endurance limit falling below the configured thresholds.
- Repeated Windows Disk event 11 controller errors.

The cooldown prevents the same rule and scope from creating alerts continuously.

### Alert center

The main Alert center shows one grouped row per rule for non-dismissed occurrences in the last hour. Repeats are summarized with a count.

### Dismiss an alert

Use either:

- The **x** button on a row.
- Right-click and choose **Dismiss from Alert center**.

Because a row can represent several repeated occurrences, dismissing the row dismisses every occurrence represented by that row. Dismissal persists across restarts.

Dismissal does **not** disable the alert rule. A future occurrence can appear again.

### View or restore dismissed alerts

1. Select **All alerts** at the top-right of the Alert center.
2. Find a record marked **Dismissed**.
3. Select **Restore** to make that occurrence eligible for the main Alert center again (if it is still inside the one-hour window).

Dismissed records remain stored until normal retention pruning removes them.

### Snooze versus dismiss

- **Dismiss** hides recorded alert occurrences.
- **Snooze process** suppresses new alerts for one process until a chosen time. Per-process alerts
  check the three heaviest writers of the last hour that are not snoozed, so a snoozed process never
  hides another process that is over the threshold.
- **Snooze endurance warning** suppresses only that disk's endurance rule until the chosen time.
- **Snooze all** suppresses all new alert evaluation until a chosen time.

Use dismissal when you have reviewed a notification. Use snooze when you expect a known workload and temporarily do not want new alerts.

### Tray icon

The tray icon reflects the worst non-dismissed alert in the recent one-hour window:

- Green: no visible warning/critical alert.
- Amber: warning.
- Red: critical.

Hovering over the icon shows how much was written today to one drive. Choose that drive in
**Settings -> Write activity alerts -> Drive shown in the tray icon tooltip**. **Automatic** picks
the SSD that holds Windows; without one, the first connected SSD; without any SSD, the drive that
holds Windows. A chosen drive that is not connected falls back to Automatic until it returns. A
drive that reports neither a serial number nor a unique identifier cannot be recognized after it
is unplugged, so choose it again after reconnecting it. If the monitoring database is reset and
the drive recorded under your choice turns out to be a different drive, the tooltip goes back to
Automatic.

The SSD/HDD label comes from the media type Windows reports. Older drives often report no media
type; the monitor then uses the drive's rotation rate, then asks the drive whether it has a seek
penalty (only rotating disks do). Without an answer, a drive Windows calls rotating at an unknown
speed is an HDD and an NVMe drive is an SSD. Otherwise the drive is shown as **unknown media**
rather than guessed to be an SSD. A disk that software provides, such as a RAM disk or a mounted
VHD, is shown as **virtual disk**. Like hard disks, virtual disks and drives of unknown media get no
SSD write-volume or endurance alerts, even when an alert setting is saved for them.

---

## Live SMART scan

Controller-error alerts have a context action named **Run live SMART scan**.

The scan is read-only. It combines available evidence from:

- `MSFT_PhysicalDisk` health status, operational status and operational details.
- `MSFT_StorageReliabilityCounter` error counters and the drive's rated maximum operating
  temperature. Windows returns these only to an elevated process, so an unelevated dashboard skips
  them.
- `Win32_DiskDrive` identity/status.
- Direct NVMe SMART/Health log page `0x02` when available.
- The controller-error count represented by the alert.

Windows-reported values and direct SMART telemetry are shown separately, each labelled with its
source, so you can see when they disagree; a measured zero from the drive is shown as zero. A value
that no source reported is shown as **Not reported** rather than assumed healthy, and a disk that no
source can locate is reported as unavailable. Windows health is matched to the disk by its local
disk number, and is shown as **Not reported** if that match is ambiguous. Each Windows query stops
waiting for results after 10 seconds.

An NVMe critical warning is decoded into its flags. A warning that only reports a temperature
outside the drive's threshold (too hot or too cold) is graded attention, because the drive recovers
once its temperature is back within its rated range; any other flag is graded critical. Windows
operational statuses such as failed media, IO error, device hardware error and not usable are graded
critical.

Possible result grades include healthy, attention, critical, limited, and unavailable.

### USB, RAID, and virtual-disk limitations

Many USB bridges, RAID controllers, virtual disks, and some storage drivers do not pass SMART commands through. **Limited** means telemetry could not be read; it does not prove the disk or connection is healthy.

For recurring controller errors:

1. Back up important data.
2. Try a different cable and port.
3. Avoid unpowered hubs.
4. Check enclosure power and cooling.
5. Compare behavior through a direct SATA/NVMe connection when possible.
6. Inspect Windows System events for recurrence.

---

## Top application write requests

The process table answers which software is requesting file writes. It does not assign every physical disk write to a process.

Selectable windows range from the last minute through the past year. `svchost` entries include hosted service names when Windows exposes them.

For accurate ETW-based attribution, run the collector as the installed LocalSystem service or run development collection elevated. If ETW startup fails, the collector logs a warning and uses cumulative Win32 process I/O counters, which also include pipe/device I/O and therefore over-count disk-related activity.

If a running ETW session stops on its own, the collector notices at its next sample, logs an error
in the Windows Application event log (source **DiskActivityMonitor.Service**), keeps the I/O already
counted, and starts a new ETW session. Process I/O from the moment the session stopped until it is
replaced is not recorded; the log and `dam status` give both times, so the gap is identifiable. If
ETW cannot be restarted, or stops again within an hour of a restart, the collector switches to the
Win32 counters until the service restarts and raises a **Process write tracking switched to Win32
counters** alert. `dam status` shows the tracking mode in use and the last interruption.

### Why so much is attributed to "System"

`System` is the Windows kernel itself (PID 4), not an application. Its writes are issued by kernel
components on behalf of the whole machine:

- the **cache manager** flushing pages that other applications dirtied,
- **NTFS metadata and journal** updates (`$Mft`, `$LogFile`, `$Bitmap`, `$UsnJrnl`),
- the **memory manager** writing `pagefile.sys`,
- kernel-mode **drivers** and filter drivers.

So the process name cannot identify the work - the target file can.

### Which files a process wrote

Click the small info icon on a row in **Top application write requests** to open the per-file
breakdown for that process, or move keyboard focus to the icon and press Enter. Hovering over the
icon only shows its tooltip. Each file shows
its size share, a classification (NTFS metadata, paging file, registry
hive, virtual disk, search index, Defender, event log, shadow copy, temporary, log, database,
network path) and one line explaining what causes that kind of write. Opening it for `System`
also shows the kernel explanation above.

The same data is available from the CLI:

```powershell
dam files System --minutes 60 --count 15
```

Per-file attribution requires the ETW collector and is controlled in Settings:

| Setting | Default | Meaning |
|---|---|---|
| Record which files each process writes | on | Master switch for per-file attribution. |
| Files kept per process / minute | 15 | Busiest files stored for each process each minute. |
| Minimum per file (KB/min) | 64 | Files below this in a minute are folded into the aggregate other-files row. |
| File history (days) | 30 | Per-file rows are far more numerous, so they expire sooner than the process rollup. Configurable from 1 to 365 days. |
| Files tracked in memory | 20000 | Upper bound on distinct files tracked between samples. |
| Rows loaded per page | 100 | Process/file rows appended at a time in the all-disk view. Configurable from 25 to 1000. |

Because of the size floor, the listed files usually account for most - not all - of a process's
logical writes; the modal states the exact share.

### File activity across disks

Select **All files** beside **Top application write requests** to open the same file-analysis view
across every monitored disk. All disks are selected each time the view opens. Use the disk
checkboxes to keep any one disk or any combination of disks, and use **Select all** to restore the
complete view. File paths are recorded by drive letter, so each letter is offered under the drive
that holds it now; a drive that is no longer connected appears only when no connected drive uses
its letters.

The file rows, process-share donut, write timeline, file-type summary, totals, and coverage text all
refresh from the same disk selection. Aggregate rows include the process name and disk volume so
the writer and destination remain visible. Disk membership comes from normalized drive-letter
paths; network paths, unmounted paths, and aggregate records that cannot be assigned to a physical
disk are not included in this view.

The view initially queries and renders only the configured **Rows loaded per page**. Select
**Show more** to append the next ranked page without rebuilding the rows already on screen. The
footer reports how many rows are loaded and whether more are available. Changing the disk filter
or time range resets the list to its first page. Process totals and the timeline remain aggregated
over the complete selected window; the file-type summary describes the rows loaded so far.

### Analytics in the per-file breakdown

The **Analytics** button in the breakdown header toggles a chart band above the file list:

- **Share of writes by process** - a donut showing every process that wrote during the selected
  window, with the process you opened pulled out and highlighted. The centre shows the total, so
  you can see immediately whether this process is the main writer or a minor one.
- **Write volume over time** - the process's own writes bucketed across the window (at most 48
  intervals). A single tall bar is a burst; an even row is sustained background writing. The
  busiest interval is highlighted.
- **Bytes written by file type** - the tracked files grouped by extension. This answers "is this
  logs, databases, or temporary files?" without reading every path.

### Row actions

Each file row carries four actions on the right and the same copy command on its right-click menu:

| Icon | Action | Notes |
|---|---|---|
| Copy | Copy full path | Copies the exact path to the clipboard. Also available as **Copy full path** on right-click. |
| Eye | Live tail | Streams new lines as they are written. Disabled for binary extensions. |
| Folder | Open containing folder | Opens File Explorer with the file selected. Disabled for paths Explorer cannot address. |
| Lock | Find open handles | Lists which processes currently hold that file open. |
| Bin | Delete | Asks for confirmation, then reports exactly why a delete failed. |

**Live tail** opens the file with shared read/write/delete access, so it never blocks the process
that is writing. It seeds the view with the last lines, then polls once a second. *Follow* keeps
the newest line in view and *Pause* freezes the display without stopping the writer. If the file
is truncated or rotated, the view restarts and says so. Files whose extension is on the binary
list are not opened as text; the viewer explains why instead.

Tail safety is based on bounded work, not total file size. The reader seeks directly to the end and
decodes only the configured trailing window, so a multi-gigabyte log does not require reading the
whole file. Controlled sparse-file tests from 1 MiB through 8 GiB showed effectively constant read
time at a 512 KiB window (about 1-5 ms after warm-up, roughly 3 MiB temporary managed allocation).
A 4 MiB window allocated about 24 MiB per read, so 512 KiB remains the conservative default. The
display has a separate 1 MiB decoded-text ceiling for minified files with extremely long lines.

**Delete** never uses the Recycle Bin. When it fails, the reason is classified rather than shown
as a raw error:

| Result | Meaning |
|---|---|
| Read-only | The file carries the read-only attribute. Clear it and retry. |
| Access denied | Permission, ownership, or elevation problem. |
| In use by another process | Another process holds a conflicting handle. |

For the last two, a **Find what is locking it** button runs Sysinternals Handle and names the
holding processes with their PIDs. Without administrator rights, handles owned by other accounts
are invisible, and the app says so rather than reporting a misleading "nothing found".

### Sysinternals Handle

**Trace open handles** in the breakdown footer lists every file, key, and object the process
currently has open. Both this and the per-file lock lookup need `handle.exe`, which the app finds
in this order:

1. Beside the monitoring database in `%ProgramData%\DiskActivityMonitor`.
2. Any directory on `PATH`.

If it is not present, the app explains what it is and offers to download it. The download comes
only from the official Sysinternals HTTPS endpoint
(`https://download.sysinternals.com/files/Handle.zip`); redirects to any other host are rejected,
only the Handle executables and EULA are extracted, and the result is stored next to the database.
Nothing is installed system-wide and no elevation is required.

Handle enumerates handles owned by other users only when Disk Activity Monitor itself runs
elevated. Every trace states whether it ran elevated so an empty result is never misread.

### Live tail settings

| Setting | Default | Meaning |
|---|---|---|
| Binary file extensions | Yagu's binary, media, archive, and database defaults | Extensions never opened as text by the eye icon. Semicolon-separated. |
| Lines shown on open | 200 | Trailing lines seeded when the tail opens. |
| Maximum lines buffered | 5000 | Ceiling on retained lines, so a busy log cannot grow without bound. |
| Maximum decoded per poll (KiB) | 512 | Bounds each read regardless of total file size or append burst size. |
| Maximum displayed text (KiB) | 1024 | Bounds retained decoded text even when lines are extremely long. |

**Restore default extensions** puts the shipped list back. Clearing the box entirely keeps the
previous list rather than making every file tailable.

### Database size and compaction

Disk Activity Monitor watches its own database and warns when it grows past a threshold.

| Setting | Default | Meaning |
|---|---|---|
| Warn above (GB) | 1 | Total of the database, its write-ahead log, and index. Set to 0 to disable. |
| Repeat warning after (hours) | 12 | Minimum gap between repeat warnings. |

The warning offers **Compact now**, which checkpoints the write-ahead log and runs a SQLite
`VACUUM`. Deleting expired history only marks pages reusable, so a database that has pruned a lot
of data stays large on disk until it is rebuilt; compaction returns that space. No history is
lost, but the rebuild briefly blocks the collector and can take minutes on a large file.

If the dashboard is minimised, in the tray, or not focused when the threshold is crossed, the
warning also arrives as a Windows notification with a **Compact now** button. Compaction always
runs in the dashboard rather than in the short-lived notification process. You can also compact at
any time from **Settings -> Database size -> Compact database now**.

---

## Auto-suspend rules

Auto-suspend freezes all threads in matching processes after their rolling-hour logical write requests cross a threshold.

### Create a rule

1. Open Settings.
2. Pick a process already seen by the collector for a name-wide rule, or browse to an
  executable to bind the rule to that exact path.
3. Set the GB/hour threshold.
4. Choose behavior:
   - **Confirm:** ask through a toast before suspending.
  - **Auto:** suspend an exact-path rule immediately and notify afterward. Name-wide rules are
    confirmation-only.
5. Save rules.

### Suspend from an alert

An alert about a single heavy-writing process offers a **Suspend `<process>`** button and a
**Suspend for** picker: 5 minutes, 15 minutes, 30 minutes, 1 hour, or until you resume it.
The pre-selected value comes from **Suspend for (minutes)** in Settings and defaults to 30
minutes; set it to `0` to make suspensions last until you resume them. The confirmation toast
raised by an auto-suspend rule offers the same picker.

When the chosen interval elapses, the app resumes the process automatically and posts a
notification. Suspensions chosen as "until I resume it" are never released automatically. If an
instance cannot be resumed (for example access is denied), it stays listed, the notification
says so, and the app tries again every 5 minutes; instances that were resumed or have exited
leave the list.

Suspending a process that is already suspended, for example from an older notification, does
not suspend it a second time: Windows counts nested suspensions, and a single Resume would leave
the process frozen. New instances of the same program are added to the existing entry, and the
entry keeps the later of its current and the newly chosen resume time ("until I resume it" is the
latest). An auto-suspend rule never changes an entry that already exists. A process suspended by
another tool is left as it is and is not listed, so the app never resumes a suspension it did not
make.

### Resume a process

The dashboard's **Suspended processes** card lists every process this app suspended, whether an
auto-suspend rule or you suspended it. Each row shows the origin, when it was suspended, and
whether it resumes on a schedule or waits for you, with a **Resume** button; **Resume all**
releases them together. The same list appears under Currently suspended in Settings, and
suspension toasts carry a **Resume** action.

### Safety notes

- Rules created from the seen-process list match the executable image name and can affect
  multiple processes with that name. Browsed rules match only the selected executable path.
- Resume actions validate the recorded process ID, creation time, and executable path so a
  recycled process ID or same-name executable is not resumed accidentally. A recorded process
  leaves the list only once it was resumed or has verifiably exited; one that cannot be checked
  or resumed stays listed.
- If an older or damaged suspended record lacks exact identities, resume fails closed and keeps
  the record instead of selecting a process by name.
- If the app suspends a process but cannot save that to its database, it resumes the process
  again and says so in a notification. An auto-suspend rule whose attempt failed this way, or was
  refused (for example access denied), waits 5 minutes before trying that process again. If it
  cannot resume it either, the notification gives the process ID; resume it in Resource Monitor
  (right-click > Resume Process) or restart it.
- Suspending system, security, storage, or shell processes can destabilize Windows or interrupt data operations.
- The tray can control ordinary processes owned by the current user. Elevated or other-user processes may require an elevated tray instance.
- Prefer Confirm mode until a rule has been validated.

---

## Language

Disk Activity Monitor is available in English, Chinese (Simplified), Hindi, Spanish, Arabic, French, Bengali, Portuguese, Russian, and Indonesian - the ten most spoken languages by total speakers. The dashboard, tray menu, notifications, alerts, the `dam` command line, the installer, and this guide are all translated. The translations were produced with machine assistance; report wording problems as GitHub issues.

- **Default:** the app follows your Windows display language. If Windows uses a language that is not in the list, the app uses English. Regional variants map to their language, so French (Canada) uses French and Portuguese (Portugal) uses Portuguese.
- **Choose a language:** open **Settings -> Language** and pick one. The change applies immediately to the open dashboard, the tray menu, and later notifications, and it is saved for your Windows account. Pick **Windows display language** to follow Windows again.
- **Right-to-left:** in Arabic the dashboard layout is mirrored. Charts keep a left-to-right time axis, and file paths stay left-to-right.
- **Alerts:** the collector service writes each alert's text when it raises the alert. Alerts raised after you change the language use the new language; alerts already recorded keep the language they were written in. With several Windows users, the service uses the language of whichever user's dashboard most recently started or switched language.
- **Command line:** `dam` uses your saved choice, or Windows' language when you have not chosen one. Set the `DAM_LANGUAGE` environment variable to a language code (`en`, `zh-Hans`, `hi`, `es`, `ar`, `fr`, `bn`, `pt`, `ru`, `id`) to override it for one shell, for example `$env:DAM_LANGUAGE = 'en'`. Command names, options, and JSON output are never translated.
- **Installer:** setup picks the Windows display language automatically and asks only when it cannot match it.
- **Numbers and dates** follow your Windows region settings in every language.

---

## Settings reference

Machine-wide collector settings are stored in `%ProgramData%\DiskActivityMonitor\config.json`. The service watches this file and reloads valid changes. Malformed files and files larger than 1 MiB are ignored, preserving the last known-good settings.

| Setting | Default | Meaning |
|---|---:|---|
| `sampleIntervalSeconds` | `5` | Physical-disk sampling interval. |
| `dashboardRefreshSeconds` | `15` | Dashboard refresh interval. |
| `retentionDays` | `365` | Age at which minute samples and alert history are pruned. |
| `processMinMbPerMinute` | `0.5` | Process noise floor, in decimal MB per minute. |
| `ssdWarnGbPerHour` | `10` | SSD one-hour warning threshold, in decimal GB. |
| `ssdWarnGbPerDay` | `100` | SSD 24-hour warning threshold, in decimal GB. |
| `ssdCriticalGbPerDay` | `250` | SSD 24-hour critical threshold, in decimal GB. |
| `processWarnGbPerHour` | `5` | Single-process logical-write threshold, in decimal GB. |
| `allProcessesWarnGbPerHour` | `20` | Combined logical-write threshold, in decimal GB. |
| `alertCooldownMinutes` | `5` | Minimum repeat interval for one rule/scope. |
| `enableControllerErrorAlerts` | `true` | Monitor System log provider `disk`, event 11. |
| `controllerErrorWindowDays` | `14` | Event 11 aggregation window. |
| `controllerErrorWarnCount` | `3` | Controller warning count. |
| `controllerErrorCriticalCount` | `10` | Controller critical count. |
| `defaultSsdTbw` | `150` | Lower bound of the estimate used when TBW is unknown. |
| `defaultSsdTbwUpper` | `600` | Upper bound of the estimate used when TBW is unknown. |
| `diskTbwRatings` | empty | Per-disk lower/exact TBW values. |
| `diskTbwRatingsUpper` | empty | Per-disk upper TBW values. |
| `defaultEnduranceAlert` | 1 year / 20% / 80% | Global profile: projected time to the endurance limit, SMART-reported endurance remaining, and lifetime writes as a share of the TBW rating (`enableTbwConsumed`, `tbwConsumedPercent`). |
| `diskEnduranceAlertOverrides` | empty | Full per-disk profiles that replace the global endurance conditions. |
| `diskMonitoring` | empty | Which drives are monitored: `true` or `false` by drive ID. For any other drive, its type decides. See [Monitored drives](#monitored-drives). |
| `diskIdentities` | empty | Written when a per-drive setting or the tray tooltip drive is saved: which physical drive each disk ID belongs to, so a new monitoring database gives that drive the same ID. Fields a later save lacks are kept from the earlier record. |
| `highCoveragePercent` | `90` | Minimum monitoring coverage required for calendar-rate and endurance projection claims. |
| `enduranceCoverageWindowDays` | `7` | Rolling history window used to validate endurance projections (1-365 days). |
| `trackFileTargets` | `true` | Master switch for per-file attribution. |
| `fileTargetsPerProcessPerMinute` | `15` | Busiest files stored per process per minute. |
| `fileTargetMinKbPerMinute` | `64` | Per-file size floor, in decimal KB, for a minute to be stored. |
| `fileTargetRetentionDays` | `30` | Age at which per-file rows are pruned (1-365). |
| `fileTargetTrackingLimit` | `20000` | Distinct files tracked in memory between samples. |
| `fileTargetPageSize` | `100` | Rows appended per page in all-disk file activity (25-1000). |
| `databaseSizeWarnGb` | `1` | Warn when the database, WAL, and index together exceed this many decimal GB. `0` disables. |
| `databaseSizeAlertCooldownHours` | `12` | Minimum gap between repeat database-size warnings. |
| `alertLanguage` | Windows | Language code the collector writes new alert text in. The dashboard sets it to the language its user chose; empty means the service account's Windows display language. |
| `binaryExtensions` | see below | Extensions never opened as text by the live tail. |
| `tailInitialLines` | `200` | Trailing lines seeded when a live tail opens. |
| `tailMaxLines` | `5000` | Maximum lines the live tail retains. |
| `tailMaxReadKb` | `512` | Maximum KiB decoded by one initial or incremental tail read. |
| `tailMaxBufferKb` | `1024` | Approximate maximum KiB of decoded UTF-16 text retained in the viewer. |
| `liveGraphRetentionMinutes` | `15` | Granular physical-disk samples retained for the live graph (1-120). |

`binaryExtensions` is a semicolon-separated list seeded from Yagu's binary, skip, and archive
extension defaults, so executables, media, fonts, documents, databases, dumps, and archives are all
excluded from live tailing. Edit it in **Settings -> Live file tail**, where **Restore default
extensions** returns the shipped list.

Prefer the dashboard or CLI over hand-editing. If hand-editing JSON, keep valid JSON syntax and preserve numeric/boolean types.

Session behavior and network-use preferences are stored per Windows user in `%LOCALAPPDATA%\DiskActivityMonitor\user-settings.json`.

| Setting | Default | Meaning |
|---|---:|---|
| `enableNotifications` | `true` | Show alert desktop notifications for this user. |
| `enableTbwWebLookup` | `true` | Enable rated-TBW web lookup for this user. |
| `suppressTbwOnlineSetupPrompt` | `false` | Suppress this user's guided lookup startup prompt. |
| `webSearchProvider` | `serper` | This user's `serper` or `google` backend. |
| `tbwLookupMethod` | `FoundryLocal` | `FoundryLocal` verification or degraded `SerperOnly` parsing. |
| `tbwLookupModel` | automatic | Optional per-user Foundry Local model override. |
| `autoSuspendRules` | empty | Rules allowed to suspend processes in this user's session. |
| `chartColors` | empty | Per-chart, per-disk/metric color overrides as `#RRGGBB`. |
| `collapsedPanels` | empty | IDs of dashboard/settings panels this user collapsed. |
| `trayDiskId` | automatic | Drive whose writes today the tray tooltip shows; empty means the SSD that holds Windows. |
| `trayDiskIdentity` | empty | Serial, unique id, size and model of that drive when it was chosen; the choice is ignored if the drive now recorded under `trayDiskId` contradicts it. |
| `language` | Windows | This user's dashboard and CLI language code (`en`, `zh-Hans`, `hi`, `es`, `ar`, `fr`, `bn`, `pt`, `ru`, `id`); empty follows the Windows display language. |

On the first launch after upgrading from a machine-wide settings version, notification and online-lookup preferences are copied to the current user's file. Legacy auto-suspend rules are not imported; recreate them deliberately in each user's dashboard.

---

## Command-line guide

Use the repository helper during development:

```powershell
.\dam.ps1 <command> [options]
```

Installed or published builds can call `dam.exe` directly.

### Status and inventory

```powershell
.\dam.ps1 status
.\dam.ps1 disks
.\dam.ps1 summary --all
.\dam.ps1 summary --disk 0
.\dam.ps1 disks exclude 1
.\dam.ps1 disks include 1
```

`--disk` takes the **ID** column from `dam disks`. That ID stays with the physical drive, so after
drives are added, removed, or renumbered it can differ from the drive's current Windows disk
number. Drives that are no longer attached are listed as **not connected**.

`dam disks include` [monitors](#monitored-drives) the drives with the given IDs, for example a hard
disk, and `dam disks exclude` stops monitoring them. A drive that is left out is listed as **not
monitored**.

`dam status` also shows **Process tracking**: whether the collector attributes I/O to processes with
ETW or with the Win32 fallback counters, and since when. After the ETW session stopped on its own,
**Last interruption** says why and whether ETW was restarted or the collector switched to the
fallback.

### Process activity

```powershell
.\dam.ps1 top --minutes 60 --count 15
.\dam.ps1 process Code
.\dam.ps1 trends --range hour --count 24 --disk 0
```

Quote process names containing spaces.

### Endurance

```powershell
.\dam.ps1 endurance --all
.\dam.ps1 endurance --disk 0
```

### Alerts

```powershell
# Outstanding/non-dismissed alerts
.\dam.ps1 alerts

# Include acknowledged/dismissed alerts
.\dam.ps1 alerts --all --count 100 --full

# Acknowledge/dismiss selected records
.\dam.ps1 ack 120 121

# Acknowledge all records
.\dam.ps1 ack --all
```

The CLI retains the historical term **acknowledge** for the database state used by dashboard dismissal.

### Snooze

```powershell
.\dam.ps1 snooze list
.\dam.ps1 snooze process Code 1h
.\dam.ps1 snooze all 30m
.\dam.ps1 snooze clear Code
.\dam.ps1 snooze clear --global
.\dam.ps1 snooze clear --all
```

Duration examples: `30m`, `1h`, `1d`, `1w`.

### Configuration

```powershell
.\dam.ps1 config get
.\dam.ps1 config get ssdWarnGbPerHour
.\dam.ps1 config set ssdWarnGbPerHour 20
```

Change notification, online lookup, and auto-suspend preferences in the dashboard; they are not machine-wide CLI settings.

### Live terminal dashboard

```powershell
.\dam.ps1 watch --interval 5
```

Press `Ctrl+C` to stop watching.

---

## Files, privacy, and backup

### Machine-wide files

`%ProgramData%\DiskActivityMonitor\`

| File | Purpose |
|---|---|
| `diskactivity.db` | SQLite database containing disks, minute aggregates, alerts, snoozes, and suspended-process state. |
| `diskactivity.db-wal` / `diskactivity.db-shm` | SQLite WAL support files that may exist while processes are active. |
| `config.json` | Machine-wide configuration. |
| `toast-error.log` | Best-effort tray/toast errors, created only when needed. |
| `logs\` | Reserved application log directory. |

### Per-user files

| File | Purpose |
|---|---|
| `%LOCALAPPDATA%\DiskActivityMonitor\user-settings.json` | Per-user notification, lookup, and auto-suspend preferences. |
| `%LOCALAPPDATA%\DiskActivityMonitor\ai-secrets.json` | DPAPI-protected API key values and the non-secret Google CSE identifier. |

The installer pins service binaries to its expected Program Files directory. It opens directories with no-follow handles, rejects reparse points from handle metadata, holds the directory identity while applying protected ownership and ACLs, and grants standard users read/execute access only to service code. Install and uninstall stop only the tray executable at that exact path. Foundry Local requests accept loopback endpoints only and do not follow HTTP redirects or use a system proxy. Credentialed search requests also reject redirects so API-key headers cannot cross origins. The shared `%ProgramData%` database and machine configuration still support tray/CLI writes and are not a tamper-evident boundary between mutually untrusted local accounts: another local user can alter telemetry or deny service, but cannot modify protected service code or read another user's DPAPI secrets. Security-sensitive process-control and network-use preferences therefore live only in the per-user file.

### Backup

For a consistent database copy:

1. Stop the `DiskActivityMonitor` service.
2. Exit the tray app.
3. Copy the entire `%ProgramData%\DiskActivityMonitor` directory.
4. Start the service and tray again.

Also back up the per-user settings and secrets files if those preferences should move with the same Windows account. DPAPI-protected keys generally cannot be moved to a different Windows account; re-enter keys there instead.

---

## Troubleshooting

### Dashboard says no disks are detected

- Confirm the service is running:

  ```powershell
  Get-Service DiskActivityMonitor
  ```

- Open `%ProgramData%\DiskActivityMonitor` and confirm `diskactivity.db` exists.
- Wait through at least one sampling interval.
- Restart the service if storage hardware was added or removed and does not appear after rescanning.

### Charts are empty

One-minute buckets need time to accumulate. Wait several minutes, select the expected disk, and use Refresh. Verify service state with `dam status`.

### One drive's coverage is low while the service is running

The service could not read that drive's `PhysicalDisk` performance counters for part of the
period, so those minutes are left out of the drive's coverage and write rate. Look in the Windows
Application event log for a warning from the **DiskActivityMonitor.Service** source that names the
drive and the counter error. If the counters stay broken, rebuilding them (`lodctr /R` from an
elevated prompt) and restarting the service can restore readings.

### Process totals are absent or unexpectedly high

- Install/run the collector as the Windows service for elevated ETW access.
- When ETW is unavailable, fallback counters include non-file handles such as pipes and devices.
- Run `dam status` and check **Process tracking**: if it names Win32 counters after a
  **Process write tracking switched to Win32 counters** alert, restart the service to return to ETW.
- Process totals are logical requests, not physical disk writes.

### SMART data is unavailable

- Ensure the service runs elevated/LocalSystem.
- USB, RAID, Storage Spaces, and virtual-disk layers may hide SMART data.
- Try a direct storage connection if practical.
- Treat Limited/Unavailable as missing evidence, not a healthy result.

### Controller-error alert names the wrong volume

Windows event 11 records identify `HarddiskN`. Removable/USB disk numbers can change after reconnection. The alert preserves the original event device path but shows the **current** volume mapping, and **Run live SMART scan** scans the drive attached at that number now. Verify the disk number and event timestamps before acting.

### Online TBW lookup cannot run

Check:

1. **Enable rated-TBW web lookup** is selected in this user's dashboard settings.
2. The selected provider is **serper** for new setups.
3. A Serper key is saved in guided setup or `SERPER_API_KEY` is set.
4. For **Foundry Local verification**, Foundry Local and a suitable model are installed. If Foundry
  is missing, use **Install Foundry Local** in the lookup modal; this requires Windows Package Manager (`winget`).
5. For **Serper-only evidence parsing**, the backend is locked to Serper; Foundry and a local model are not required.
6. Internet access permits the selected search API.

If no verified result is found, do not assume the nearest model's rating. Enter the manufacturer's rating manually when known.

### Notifications do not appear

- Confirm notifications are enabled in this user's dashboard settings.
- Check Windows notification settings and Focus Assist/Do Not Disturb.
- Confirm the tray app is running.
- Inspect `%ProgramData%\DiskActivityMonitor\toast-error.log` if it exists.

### Auto-suspend reports access denied

The target likely runs elevated or under another account. Run the tray elevated only if process control is required and the security impact is understood.

### Database is busy or WAL is large

SQLite WAL mode permits the service and tray to share data. The collector checkpoints periodically and on shutdown. Close readers and restart the service to allow a clean checkpoint. Do not delete only the WAL while processes are using the database.

### Service diagnostics

Useful checks:

```powershell
Get-Service DiskActivityMonitor
sc.exe query DiskActivityMonitor
.\dam.ps1 status
Get-WinEvent -LogName System -MaxEvents 100 |
  Where-Object ProviderName -eq 'disk'
```

When run interactively, the collector writes structured logs to its console. As a Windows Service, hosting/lifecycle messages can also be inspected through Windows Event Viewer where available.

---

## Uninstall and reset

### Packaged uninstaller

The packaged uninstaller asks whether to keep settings for a future reinstall. Choosing not to
keep them removes machine `config.json` and the invoking Windows account's `user-settings.json`;
monitoring history and DPAPI-protected API keys remain. A later installer detects retained
machine or current-account settings and asks whether to reuse them. Existing values are
preserved, while settings introduced by the newer version receive their current defaults.

### Scripted uninstall

Run elevated:

```powershell
.\scripts\uninstall.ps1
```

The script removes the service and Startup shortcut and stops the tray. It intentionally leaves monitoring history and settings.

### Remove all data

After uninstalling and confirming service/tray processes are stopped, delete:

- `%ProgramData%\DiskActivityMonitor`
- `%LOCALAPPDATA%\DiskActivityMonitor` for each user whose lookup secrets should be removed

Deleting the data directory permanently removes history, alerts, snoozes, configuration, and stored suspension state.

---

## Developer and release workflows

### Build and test

```powershell
dotnet build .\DiskActivityMonitor.slnx -c Release
dotnet test .\tests\DiskActivityMonitor.Tests\DiskActivityMonitor.Tests.csproj -c Release
```

### Build installers

Build x64 and x86 with one version and a consolidated summary:

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0
```

Every non-preview run first builds the complete solution and then runs the complete test suite.
The workflow stops before Git planning, publishing, or installer compilation if either step fails.

Preview without changing files:

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0 -WhatIf
```

Build selected architecture:

```powershell
.\scripts\build-all-installers.ps1 -Variant x64 -Version 1.5.0
```

### Commit, push, and release

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0 -Commit
.\scripts\build-all-installers.ps1 -Push
```

`-Commit` and `-Push` attempt focused commits by functional area. The script preserves any
already-staged changes as the first commit, then groups remaining changes by whole file. It never
creates partial-file hunks automatically. Possible renames or other ambiguous path expansion are
kept together in one residual release commit.

With `-Push`, omitting `-Version` increments the patch number of the latest stable local tag,
origin tag, or GitHub release, including drafts (for example, `v1.5.0` becomes `v1.5.1`). Pass
`-Version` to override that selection. The script then asks whether the GitHub release should be:

- **Draft:** upload for review without official publication.
- **Published:** publish officially and mark latest.

For unattended operation:

```powershell
.\scripts\build-all-installers.ps1 -Push -ReleaseMode Draft
.\scripts\build-all-installers.ps1 -Push -ReleaseMode Published
.\scripts\build-all-installers.ps1 -Push -SkipRelease
```

The lower-level builder remains available at `installer\build-installer.ps1` for direct x64/x86 packaging.

### Publish the authenticated download site

The Azure publication workflow is separate from GitHub Releases:

```powershell
.\scripts\publish-to-azure.ps1 -Version 1.5.0
```

It builds x64/x86 installers, creates an x64 portable ZIP, uploads artifacts, and surgically updates only the Disk Activity Monitor card on the existing static site.

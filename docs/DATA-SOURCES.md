# Disk Activity Data Sources

This document maps every graph and disk-activity card in the tray dashboard to the data it
uses, the calculation applied to that data, and the important limits on its interpretation.
It describes the implementation in `MainWindow.xaml` and `MainWindow.xaml.cs`, including the
graphs in the per-process file drill-down.

## The four kinds of data

The application deliberately keeps these sources separate:

| Kind | Primary Windows source | What it means |
|---|---|---|
| Physical disk activity | `PhysicalDisk\Disk Read Bytes/sec` and `PhysicalDisk\Disk Write Bytes/sec` performance counters | Bytes observed at each physical disk. These values drive disk totals, throughput, trends, and write-rate endurance projections. |
| Process activity | Kernel ETW `FileIO` read/write events | Logical file-I/O bytes requested by processes. Windows can cache, merge, defer, or eliminate requests before they reach a physical disk. |
| Drive lifetime and wear | NVMe SMART/Health log page `0x02`, ATA SMART attributes 241/242, and `MSFT_StorageReliabilityCounter.Wear` | Device-reported lifetime host bytes and wear. These values survive application installs and are not reconstructed from monitoring history. |
| Controller errors | Windows System log, provider `disk`, event ID 11 | Storage-path errors involving a device, cable, port, enclosure, power, or controller. This is evidence about reliability, not a byte count. |

Physical-disk and process values are not expected to match. Process values identify software
requesting I/O; physical-disk values are the authority for actual disk traffic and SSD write
pressure.

## Collection and storage pipeline

### Physical disk samples

1. `DiskPerformanceSampler` enumerates `PhysicalDisk` performance-counter instances, excluding
   `_Total`.
2. On each configured sample interval, it reads `Disk Read Bytes/sec` and
   `Disk Write Bytes/sec` for each instance.
3. It converts each rate to an interval byte count:

   `interval bytes = counter bytes/second * actual elapsed seconds`

4. `CollectorWorker` stores each interval in `disk_live` for the rolling live graph and
   accumulates the intervals into one-minute rows in `disk_minute`. An idle disk whose counters
   were read gets a row with zero bytes.
5. A row in `collector_minute` records each completed minute so the UI can distinguish missing
   monitoring time from an idle monitored minute.
6. An expected disk that returns no reading in any interval of a minute (its counters failed or
   are not bound, or a failed disk scan left it unmatched to a disk number) gets a
   `disk_gap_minute` row for that minute. Expected disks are the latest scan's attached drives,
   plus drives that a failed scan, or a scan that could not identify every disk number, has not
   accounted for. After a service restart they start as the drives last recorded as attached plus
   those with a reading or a gap in the latest recorded minute. Per-disk coverage and write rates
   leave gap minutes out, so missing readings are not treated as an idle disk; a disk's recent-rate
   window starts at its first reading or its first gap minute, whichever is earlier. After two such
   minutes in a row the collector logs a warning naming the disk and the counter error, and logs
   another warning when readings resume.

The configured sample interval is clamped to 1 through 60 seconds. Live samples are retained for
the configured live-graph window, clamped to 1 through 120 minutes. Minute history is retained for
the configured general retention period.

### Process samples

The preferred process source is a real-time kernel ETW session named
`DiskActivityMonitorKernel`. It enables `FileIO` and `FileIOInit`, listens to read and write
events, and sums each event's `IoSize` by process name. Unnamed objects, named pipes, and mailslots
are excluded. `svchost` is decorated with its hosted Windows service name when that mapping is
available.

Starting the kernel ETW session normally requires elevation. The installed LocalSystem service
has that access. If ETW cannot start, the collector falls back to Win32
`GetProcessIoCounters`. Its transfer counts combine files, pipes, and device I/O, so fallback
values are an upper-bound proxy and per-file attribution is unavailable.

The ETW session's event-processing thread records why and when it ended when the collector did not
stop it (an exception, or `Process()` returning). The collector checks at the start of every sample,
before its database writes, so a failing write cannot keep a stopped session in place.
On a failure it adds the events the session had already counted, logs an error, and starts a new
session, turning on its file tracking and taking its first sample before recording anything. If the session cannot be started, or stops again within an hour of a restart, the
collector switches to `GetProcessIoCounters` for the rest of the service's run and raises the
`process-attribution` warning alert. The active mode, the time it started, and the last
interruption (when the session stopped, when it was replaced, and why) are kept in
`collector_state` and shown by `dam status`; a write that fails is retried on the next sample.

Process deltas are accumulated into one-minute `proc_minute` rows. Rows below the configurable
per-process minimum are omitted. When per-file tracking is enabled, ETW targets are normalized to
drive-letter or UNC paths and written to `proc_file_minute`. The busiest configured number of
targets per process and minute are stored individually; the rest are folded into
`(all other files)` so their bytes are not silently discarded.

### Disk identity, lifetime, and wear

`DiskDetector` correlates the numeric `PhysicalDisk` counter instance with `MSFT_PhysicalDisk` in
`root\Microsoft\Windows\Storage`. `MSFT_PhysicalDisk.DeviceId` only names a disk within its storage
subsystem, so the disk number comes from the `MSFT_StorageNodeToPhysicalDisk.DiskNumber`
associations of this computer's storage node. A number gets metadata only when, across every local
association, it names exactly one disk and that disk holds no other number. It reads the friendly
name, volume letters, media type, size, serial number, bus type, and `UniqueId`.

A disk that software provides is Virtual, whatever media type it reports (`DiskDetector.IsVirtual`).
A mounted VHD says so in its `BusType` (15, file backed virtual; 14 is virtual). RAM disk drivers
report 0 (unknown) or 1 (SCSI), as some hardware does, so for those `DiskDeviceTree` looks the disk up
in the Plug and Play tree: every bus of a real or virtual machine hangs below an ACPI device, so a disk
without one above it has no hardware behind it. The tree and the disk's number in it
(`IOCTL_STORAGE_GET_DEVICE_NUMBER`) are data Windows holds in memory; nothing is sent to the drive.
Disks on any other bus, including iSCSI and Storage Spaces, are not Virtual.

The media type of the others (`DiskDetector.ClassifyMedia`) is taken from `MSFT_PhysicalDisk.MediaType`
when it is HDD (3), SSD (4) or SCM (5). Windows reports 0 (unspecified) for many older drives, and the
`SpindleSpeed` that comes with it is not reliable (the issue #6 hard disk reported 0, which the
specification reserves for solid state), so:

1. A stated rotation rate (`SpindleSpeed` 1 to 0xFFFFFFFE RPM) means HDD.
2. Otherwise the drive is asked directly with `IOCTL_STORAGE_QUERY_PROPERTY`
   (`StorageDeviceSeekPenaltyProperty`) on a zero-access handle to `\\.\PhysicalDriveN`, which does
   not need administrator rights: a seek penalty means HDD, none means SSD.
3. Without an answer, `SpindleSpeed` 0xFFFFFFFF ("rotating, speed unknown") means HDD and an NVMe
   bus (`BusType` 17) means SSD.
4. Otherwise the type is Unknown. Earlier versions treated unspecified with spindle speed 0 as SSD,
   which labelled old hard disks as SSDs (issue #6). Like hard disks, virtual disks and drives of
   unknown media get no SSD write-volume or endurance alerts.

The dashboard's initial drive and the tray tooltip use `DiskInfo.PickPrimary`: a drive the user
chose (`trayDiskId`, tray only) while it is attached; else, among attached drives, the SSD that
holds `%SystemDrive%`, the first SSD, the drive that holds `%SystemDrive%`, then the first drive.
The tray choice is per user, but disk ids belong to the machine-wide database, so the user's
settings also keep the chosen drive's identity (`trayDiskIdentity`), and saving records it in
`diskIdentities` like other per-drive settings. If the drive recorded under `trayDiskId`
contradicts that identity (`DiskIdentity.Contradicts`: a different unique id or serial, or without
a matching serial a different size or model), the choice is ignored and the tooltip is automatic.

The Windows disk number is not a stable identity: Windows can renumber disks after a reconnect or
restart and give a released number to a different drive. Each scan therefore binds the drives it
finds to persistent `disks.disk_id` values (`DiskIdentityResolver`), and `disk_minute`,
`disk_live`, the lifetime totals, and the per-drive TBW and endurance-alert settings are all keyed
by that id. The current number is stored separately in `disks.device_number` (null when the latest
scan did not find the drive) and is the only value used to open `\\.\PhysicalDriveN`.

- A drive keeps the row that holds its `UniqueId`, whatever number it now has.
- A `UniqueId` does not identify a drive, and is removed from every row, when two attached drives
  report it, when two rows hold it, or when the row holding it has a different serial, or a
  different capacity or model without a matching serial. Such an id belongs to a bridge or
  enclosure. A capacity change alone is accepted when the `UniqueId` and serial both match; a
  virtual disk without a serial that is expanded in place gets a new id.
- Otherwise a row with the drive's serial number, size, and model is used: the one at the drive's
  current number first, and one at another number only when no other drive in the scan reports
  that serial. When several rows match and they recorded unique ids (so they are different
  drives), none is taken. Rows recorded before unique ids were stored can share a serial; the most
  recently seen one is used.
- Otherwise the row last seen at the drive's number is used, but only when the counter instance
  (number and volume letters) is unchanged and nothing about the row contradicts the drive: no
  different `UniqueId`, serial, or size, and, when the serials cannot decide, no different model.
  Upgraded databases first treat each existing row as attached at its numeric id.
- Anything else Windows described gets a new id, so a replacement does not inherit the previous
  drive's history, lifetime totals, or settings. A drive that reports neither a usable serial nor a
  unique id cannot be told apart from another drive of the same model and size at the same number
  and letters.
- A blank or placeholder serial is never used to match, and a field Windows leaves blank in one scan
  (no serial, zero size, no name) does not erase the stored value.
- When the storage query fails for a drive, it keeps the row last seen at its number only while its
  counter instance is unchanged, and nothing the scan read from the device (wear and lifetime
  totals) is written to that row. A drive with no such row is left unresolved: it is not recorded,
  sampled, or shown as attached, and the scan is retried on the next minute.

Per-drive settings live in `config.json` while the ids live in the database. When a per-drive
setting is saved, the dashboard also records the drive's identity under `diskIdentities`. A new
database, for example after setup starts a fresh one while keeping settings, gives each recorded
drive its old id again and never gives that id to another drive.

The collector rescans every five minutes, whenever the set of `PhysicalDisk` instances changes, and
after a disk's counter fails. Counter samples for a disk number that no successful scan has bound
to a drive are dropped rather than recorded against whichever drive last had that number, and a
scan that finds no disks at all counts as failed rather than as every drive leaving. Two windows
remain: a drive swapped for another so quickly that its counter never fails and its instance name
does not change can still be attributed to the old drive until the next scan (at most five
minutes), and a drive swapped in the seconds between a scan's storage query and its direct SMART
read can have its lifetime total recorded against the drive that left, until that drive is read
again.

Lifetime telemetry is read directly from `\\.\PhysicalDriveN`:

- NVMe uses `IOCTL_STORAGE_QUERY_PROPERTY` to read SMART/Health log page `0x02`.
  `Data Units Written` and `Data Units Read` are multiplied by 512,000 bytes. The same log can
  provide `Percentage Used`.
- Internal ATA/SATA disks can use `IOCTL_ATA_PASS_THROUGH` SMART READ DATA. Attribute 241 is
  interpreted as total LBAs written and 242 as total LBAs read, at 512 bytes per LBA. The request
  uses the Windows SDK `ATA_PASS_THROUGH_EX` layout for the process's architecture (48 bytes in a
  64-bit process, 40 in a 32-bit one, because `DataBufferOffset` is pointer-sized), and a reply
  whose status register reports an error is treated as unavailable. Attribute units are
  vendor-specific: some drives count 241/242 in 32 MiB or GiB units, which read as LBAs gives a
  total far too small. A drive's lifetime total cannot be less than what the collector recorded
  for it, so an ATA total below half of the bytes recorded for that drive in `disk_minute` is
  discarded and any stored ATA total is cleared; the drive then falls back to observed writes.
  Right after installation, before enough writes have been recorded, such a total can still be
  shown until the check catches it.
- If direct telemetry does not provide wear, the collector tries the related
  `MSFT_StorageReliabilityCounter.Wear` value.

ATA pass-through is attempted only for internal ATAPI, ATA, or SATA buses. USB, SD, virtual, and
other unsupported paths degrade to unavailable data instead of being treated as zero. The
repository preserves the last known lifetime byte totals of the same drive when a later scan
cannot read them.

`AppConfig.IsDiskMonitored` decides which drives are monitored: the user's choice (`diskMonitoring`,
by persistent id) or, without one, the type (`DiskInfo.MonitoredByDefault`). SSDs, storage-class memory
included, and the drive that holds `%SystemDrive%` are monitored; every other drive is left out. A drive
the latest scan could not identify keeps the type recorded for it earlier. Floppy and optical
drives never get that far, because the partition manager, the source of the `PhysicalDisk` counters,
does not attach to them. Nor does a letter made with `subst`, which is no disk: what is written through
it counts for the drive that really holds the folder. The drives left out are still identified, because
only that tells which attached drive an id means, but they are not asked for SMART data:

- `DiskDetector.BuildDiskMap` describes every drive first. The collector then looks up their ids
  without recording anything (`MonitorRepository.FindDiskIds`), and only the monitored drives are asked
  for `MSFT_StorageReliabilityCounter`, the NVMe log, or the ATA attributes. A drive the scan cannot
  identify goes by its type, and is not asked while the user has left any drive out, since it may be
  that one. A drive that is not asked keeps its stored wear and lifetime totals.
- Its `PhysicalDisk` readings are dropped, so its minutes get `disk_gap_minute` rows: they are
  unmeasured, not idle. This is not logged as an outage.
- ETW events for files on its drive letters are dropped before they reach the process and file
  totals, except for a letter that a monitored drive also holds (a spanned volume). Which disks hold
  each letter is asked of the volume driver (`VolumeDisks`) for every sample, and for the letters shown
  for a drive, because the counter names can miss a letter that was assigned after the drive arrived.
  The Win32 fallback does not see file names, so its process totals still include them.

## Dashboard source map

The disk selector determines the scope of physical-disk cards. A single selection queries one
`disk_id`; **All disks** sums the selected interval across every monitored drive, including drives
that are no longer attached. The live graph is the exception: All disks keeps separate read and
write series per disk, and leaves out a drive that is not attached and has no samples in the
window. Per-drive SMART wear, rated TBW, and time to TBW are never combined into a synthetic
all-disk percentage.

### Written today

| Display | Source and calculation |
|---|---|
| Main value | Sum of `disk_minute.write_bytes` from local midnight, converted to UTC, through the current time. |
| `read` subtitle | Sum of `disk_minute.read_bytes` over the same interval. |

This is physical disk traffic recorded by the application. It is not a drive-lifetime SMART
total, and unmonitored time is not estimated.

### Last 24 hours

| Display | Source and calculation |
|---|---|
| Main value | Sum of `disk_minute.write_bytes` over the trailing 24 hours. |
| `read` subtitle | Sum of `disk_minute.read_bytes` over the trailing 24 hours. |

This is a rolling interval, unlike Written today's local calendar-day boundary.

### Last 7 days

| Display | Source and calculation |
|---|---|
| Main value | Sum of physical `disk_minute.write_bytes` over the trailing seven days. |
| Average subtitle | The displayed seven-day write total divided by 7. |

The subtitle is a calendar-day average of the recorded total. It does not fill missing monitoring
time and is therefore lower when the collector was stopped.

### SSD endurance summary

For one selected disk, the headline is the same projected time to the TBW rating calculated by the
detailed SSD endurance card. Its inputs are the effective rated TBW, the direct lifetime-written
total when available (otherwise writes recorded since monitoring began), and the recent physical
write rate from `disk_minute`.

For All disks, the card shows the number of disks and their combined recent physical writes per
day, counted over the minutes in which every selected disk was measured. It intentionally says that
time to TBW remains drive-specific.

### SSD endurance detail

| Display | Source and calculation |
|---|---|
| Rated TBW badge | Per-disk TBW or TBW range in configuration. If none is confirmed, the configured default SSD rating is used and labeled estimated. A web lookup changes this input only after the user applies a candidate. |
| Drive Life Used | With a configured TBW rating: direct lifetime bytes written divided by that rating. With only the assumed default rating: the drive's SMART wear percentage when reported, with the assumed-range share as context. Otherwise: lifetime bytes against the effective rating, or the SMART wear percentage. |
| Wear bar | The same percentage as Drive Life Used, clamped visually to 0 through 100 percent. For a TBW range, the lower rating determines the conservative fill. |
| SMART context | `Percentage Used` from NVMe log page `0x02`, or `MSFT_StorageReliabilityCounter.Wear`, when available. |
| Lifetime written/read | Direct NVMe Data Units Written/Read or ATA SMART 241/242. These are whole-drive lifetime values, not sums from SQLite. |
| Time to TBW rating | Remaining rated bytes (rating minus lifetime writes, or minus recorded writes when the drive exposes no lifetime counter) divided by the recent physical write rate. Shows **Reached** when writes already exceed the rating, or **Lower bound reached** for a range, even when the projection itself is withheld; notes the upper-bound time once a range's lower bound has been passed, and says the value may be optimistic when it relies on recorded writes. The time is withheld when the write rate is zero or monitoring coverage is below the configured high-coverage threshold. A TBW rating is a write budget, not an end-of-life prediction. |
| Average per hour/day/week | Physical writes from the most recent seven days, or all history when less than seven days exists, divided by the minutes in which this disk was measured. Writes recorded in the disk's `disk_gap_minute` minutes are left out with those minutes. Day and week values are scaled from the monitored-hour rate. |
| Recorded-by-this-app footnote | Sum of `disk_minute.write_bytes` from the disk's earliest retained sample through now. |
| Monitoring coverage | Distinct completed minutes in `collector_minute` or `disk_minute`, minus the disk's `disk_gap_minute` minutes, divided by requested calendar minutes. |

For a configured TBW range, the consumed percentage and time to TBW are displayed as
ranges. The lower TBW rating gives the higher consumed percentage and shorter time.
The card uses decimal bytes for manufacturer TBW ratings: `1 TBW = 1,000,000,000,000 bytes`.
Every displayed size uses the same decimal units (1 TB = 10^12 bytes), so lifetime writes compare
directly with the rating.

In All disks mode, lifetime written/read totals are summed only across drives that expose each
value. SMART wear, TBW percentages, and projections remain labeled per drive.

### Live disk activity graph

| Display | Source and calculation |
|---|---|
| Read line | `disk_live.read_bytes / elapsed_seconds / 1,000,000` for each physical disk. |
| Write line | `disk_live.write_bytes / elapsed_seconds / 1,000,000` for each physical disk. |
| `Now` values | The last plotted read and write point for each disk. |

The unit is decimal MB/s. The graph reads granular samples from the selected rolling window and
downsamples them to at most 120 plotted points. Downsampling sums bytes and elapsed time inside
each plotted bucket, so it preserves average throughput rather than averaging averages.

All disks mode shows a distinct read and write line for every disk. It does not use ETW process
events, SMART lifetime totals, or the performance-counter `_Total` instance.

### Total written over time graph

The graph uses physical `disk_minute.write_bytes` rows. It groups them into fixed buckets based on
the selected duration and builds a cumulative line:

| Selected duration | Bucket size |
|---|---|
| Up to 2 hours | 1 minute |
| Up to 2 days | 15 minutes |
| Up to 14 days | 2 hours |
| Up to 62 days | 12 hours |
| Longer custom ranges | At least 1 day, targeting about 96 buckets |

When a direct lifetime-written value exists, the line is anchored by subtracting physical writes
recorded after the range start from the current drive lifetime total. This gives the line a
device-lifetime baseline while its changes still come only from recorded physical samples.

Without a lifetime value, the baseline is the physical write total recorded before the selected
range, so the cumulative series starts with writes observed since monitoring began. Missing
monitoring time is never spread across the graph. The **Increase** and average-rate text use the
recorded change between the first and last plotted cumulative points.

All disks mode sums bucket values and baselines across disks. Lifetime anchoring is applied only
to disks that expose it, which the graph caption states.

### Disk throughput graph and metrics

This card queries `disk_minute` and first sums `read_bytes + write_bytes` for each UTC minute
across the selected disks. It therefore reports total physical I/O, not writes alone. A minute in
which any selected disk has a `disk_gap_minute` row is left out of every value and of coverage.

| Display | Calculation |
|---|---|
| Average | Total read-plus-write bytes divided by the number of monitored minutes, then divided by 60 and 1,000,000 to produce decimal MB/s. |
| Median | Median per-minute read-plus-write byte total, converted to decimal MB/s. Monitored minutes with no activity contribute zero. |
| Peak | The busiest one-minute read-plus-write total, divided by 60 and 1,000,000. |
| Bar graph | The same Average, Median, and Peak values shown above it. |
| Coverage caption | Completed monitored minutes versus requested calendar minutes. A calendar-time average is shown only at or above the configured high-coverage threshold. |

The 1-hour, 24-hour, 7-day, and 30-day controls change only the query interval. They do not change
the physical counter source.

### Top application write requests card

This card ranks the eight largest `SUM(proc_minute.write_bytes)` values in the selected completed
minute window. Bars are scaled relative to the largest process in that result. Although read bytes
are stored and queried, the visible rank and value are based on writes.

Under normal installed-service operation, these are logical file-write request bytes from kernel
ETW, grouped by process or resolved service name. They are not physical disk writes and cannot be
assigned exactly to one physical disk. Under the non-elevated fallback, they are Win32 process I/O
transfer deltas that can also include pipe and device traffic.

The current partial minute is excluded because `proc_minute` is persisted when a minute closes.
Very small process rows can be absent because collection applies the configured minimum bytes per
minute.

### Alert center card

The card reads persisted rows from `alerts`; it does not sample a new data source itself. It shows
non-dismissed alerts from the trailing hour, grouped by stable rule key. Repeated occurrences show
the newest message and an occurrence count. **All alerts** reads the complete retained alert table,
including dismissed rows.

Alert inputs are:

| Alert family | Underlying source |
|---|---|
| SSD 1-hour and 24-hour write alerts | Physical `disk_minute.write_bytes`. |
| Endurance alerts | SMART-reported endurance remaining uses only the drive's SMART wear. Lifetime writes vs TBW uses the configured rating, or the assumed default only when the drive reports no SMART wear. Projections use the configured rating, else the SMART wear rate extrapolated from lifetime writes, else the assumed default, with the recent physical `disk_minute` write rate and monitoring coverage. |
| Per-process and all-process write alerts | Logical `proc_minute.write_bytes`, or fallback Win32 process I/O counters. Messages also include separate per-drive physical writes for comparison. |
| Controller-error alerts | Windows System log, provider `disk`, event ID 11, counted over the configured trailing-day window and correlated to the current physical-disk map. |

Thresholds, cooldowns, snoozes, and dismissal state affect whether an alert row appears; they do
not change the underlying byte measurements.

### Suspended processes card

This is a state card, not an activity measurement. It reads `suspended_processes` and shows the
process name, suspension timestamp, source, and optional automatic-resume time for processes that
Disk Activity Monitor suspended.

An auto-suspend decision is based on the process's logical writes from `proc_minute` over the last
completed hour and the configured rule threshold. A user-triggered suspension can originate from
a process alert. The card does not imply that the process is currently producing physical disk
traffic.

## Per-process file drill-down graphs

Clicking the info icon on a process row opens a drill-down based on the same completed process window.

### Writes by process donut

The donut reads `proc_minute`, using the top seven processes plus **Other processes**. The focused
process is added explicitly when it is outside the top seven. Its center total is the sum of
logical writes for all recorded processes in the window.

This is a share of recorded process-attributed logical write requests, not a share of physical
disk writes. Process rows omitted by the per-minute collection floor are not represented.

### Process write timeline

The timeline reads the focused process's per-minute `proc_minute.write_bytes`. It creates at most
48 equal-width time buckets, sums writes inside each bucket, and treats minutes without a row as
zero. The tallest bucket or buckets are highlighted as bursts.

### File-type bars and file rows

These displays use `proc_file_minute`, which exists only when ETW per-file tracking is enabled.

- The file list shows the top 20 paths by logical write bytes.
- The file-type bars query up to 200 paths, group them by extension, show the eight largest groups,
  and combine the rest as **Other**.
- The coverage footer compares all stored per-file logical writes with the process total from
  `proc_minute`.

The collector's per-minute target limit, minimum target size, in-memory tracking limit, and
per-file retention period are configurable. Bytes beyond the per-minute top-target list are
normally preserved in `(all other files)`, while new paths encountered after the in-memory limit
is reached cannot be attributed until the next sample snapshot.

## Other data-bearing surfaces

The disk selector uses the `disks` table populated from performance-counter instance names and
`MSFT_PhysicalDisk`. The live SMART scan is separate from dashboard activity collection: it reads
current `MSFT_PhysicalDisk` health status, operational status and operational details (matched to
the disk through `MSFT_StorageNodeToPhysicalDisk.DiskNumber`), related
`MSFT_StorageReliabilityCounter` fields (only when the dashboard runs elevated), `Win32_DiskDrive`
identity/status, safe direct NVMe SMART data, and the event-11 count carried by the selected
controller alert. Values a source did not report stay "Not reported" instead of defaulting to
healthy.

The rated-TBW lookup modal uses web-search evidence and optional local-model analysis to propose a
manufacturer rating. Search results never become endurance inputs unless the user applies one,
which writes it to configuration. Settings cards are configuration inputs, not telemetry sources.

## Code map

| Responsibility | Implementation |
|---|---|
| Dashboard inventory and bindings | `src/DiskActivityMonitor.Tray/MainWindow.xaml` |
| Dashboard queries and calculations | `src/DiskActivityMonitor.Tray/MainWindow.xaml.cs` |
| File drill-down graphs | `src/DiskActivityMonitor.Tray/MainWindow.FileTools.cs` |
| Physical performance counters | `src/DiskActivityMonitor.Core/Collection/DiskPerformanceSampler.cs` |
| Disk identity and SMART correlation | `src/DiskActivityMonitor.Core/Collection/DiskDetector.cs`, `src/DiskActivityMonitor.Core/Data/DiskIdentityResolver.cs` |
| Direct NVMe/ATA lifetime data | `src/DiskActivityMonitor.Core/Collection/SmartLifetimeReader.cs` |
| ETW process and file attribution | `src/DiskActivityMonitor.Service/EtwProcessIoReader.cs` |
| Process fallback counters | `src/DiskActivityMonitor.Core/Collection/ProcessIoReader.cs` |
| Sampling, minute rollups, and retention | `src/DiskActivityMonitor.Service/CollectorWorker.cs` |
| SQLite tables and aggregate queries | `src/DiskActivityMonitor.Core/Data/MonitorRepository.cs` |
| Alert derivation | `src/DiskActivityMonitor.Core/Alerts/AlertEngine.cs` |
| Controller event source | `src/DiskActivityMonitor.Service/DiskControllerErrorReader.cs` |
| Throughput math | `src/DiskActivityMonitor.Core/ThroughputStats.cs` |
| Monitoring-rate and coverage math | `src/DiskActivityMonitor.Core/MonitoringRateStats.cs` |
| Cumulative trend construction | `src/DiskActivityMonitor.Core/Trends.cs` |
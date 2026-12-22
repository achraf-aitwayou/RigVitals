# RigVitals

A **strictly read-only** Windows hardware monitor. Dark WPF dashboard, ScottPlot live
graphs, borderless click-through mini-HUD overlay, process monitor, and CSV session
logging.

## Safety pledge

RigVitals never writes to hardware or the registry:

- Sensor reads only — no register, clock, voltage, power-limit, or fan writes.
  (LibreHardwareMonitorLib control/writes APIs are never called.)
- No registry access of any kind.
- The only writes to disk are CSV session logs under `logs\` next to the executable.
- No overclocking, undervolting, or fan control — by design, permanently.

## Requirements

- Windows 10/11 (x64 recommended), runs elevated (UAC `requireAdministrator`) because
  some sensors (MSR-based CPU temps, NVMe SMART) need kernel access.
- .NET 10 SDK (built with 10.0.405).
- **PawnIO driver** for full sensor coverage (CPU/motherboard/NVMe temps). Without it,
  those sensors are simply absent — RigVitals detects this and shows an install banner.
  Install with:

  ```
  winget install -e --id namazso.PawnIO
  ```

## Build & run

```
dotnet build -c Release
dotnet run --project RigVitals -c Release
dotnet test
```

## Features

- **Dashboard** — every sensor grouped by hardware type with current / min / max / average.
- **Graphs** — live strip charts (CPU temp, GPU temp, CPU load, network throughput).
- **Processes** — per-process CPU % (normalized across all cores) and working set.
- **Overlay HUD** — borderless, click-through mini window (Ctrl+Shift+O to toggle).
- **Tray icon** — tooltip shows `CPU 45°C | GPU 52°C`; right-click menu: Show, Toggle
  overlay, Exit.
- **CSV logging** — opt-in, invariant-culture, one row per sensor per poll under `logs\`.

## Known limitations

- NVMe temperatures appear only if LibreHardwareMonitor exposes SMART attributes.
- Network throughput depends on what the network driver exposes to LHM.
- Tray tooltip is limited by Windows to ~64 visible characters.
- Settings are session-only (in-memory) to honor the "no writes outside `logs\`" pledge.
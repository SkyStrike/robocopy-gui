# RoboCopy GUI

A modern, fast, and resilient Windows desktop GUI for Microsoft Robocopy, engineered in **.NET 10** and **WPF**. Designed as a modern, high-performance successor to the classic RoboMirror tool.

![App Icon](Resources/app-icon.png)

---

## ✨ Highlights & Features

- **🚀 Native Robocopy Performance**: Uses clean native logging (`/UNILOG`) without stdout bottlenecks or `/TEE` penalties, unlocking full Gigabit / 10GbE network and NVMe throughput.
- **🔍 Full Simulation & Dry-Run Preview**: Preview exact additions, replacements, and deletions before modifying a single byte on disk without corrupting historical task run statistics.
- **📦 Sequential Multi-Task Queueing**: Execute multiple backup jobs in sequential order (1-by-1) to avoid mechanical drive head thrashing and bandwidth starvation on NAS / SMB shares. Choose between direct execution, bulk dry run, or interactive review before each job.
- **🛡️ Pre-flight Network & Path Validation**: Automatically verifies source directories and target network shares / mapped drives before starting to prevent silent failures.
- **⚡ Hotkeys & Productivity**: Double-click any task row to edit; multi-select tasks with `Shift`/`Ctrl` and delete them together with the `Delete` key; press `Esc` to dismiss dialogs without saving.
- **🌙 Immersive Windows Dark Theme**: Fully styled dark UI with native Windows 10/11 DWM immersive dark title bars, custom dark scrollbars, and high-contrast row selections.
- **🔎 Dynamic UI Font Scaling**: Adjustable zoom scaling from 85% up to 200%, with automatic dialog bounds scaling and persistent window dimensions.
- **📝 Non-Locking Live Log Tail & Run History**: Monitor copy progress in real time without locking log files. Keeps a configurable history of the last `N` backup runs per task (default 10, excluding dry runs) with an in-app **History** viewer and one-click external editor opening.
- **⚡ Built-in Presets**: Quick configurations for General Documents, Large Media (`/J` unbuffered I/O with `/MT:4`), and Code Repositories (`/MT:12` with automatic exclusions for `node_modules`, `.git`, `bin`, `obj`).
- **🔄 RoboMirror Migration**: Easily import legacy `tasks.xml` files from RoboMirror with automatic deduplication.
- **🏷️ Automated Git-Driven Versioning**: Powered by [MinVer](https://github.com/adamralph/minver) and GitHub Actions—releases and binaries are stamped directly from Git tags with zero manual version maintenance.

---

## 🛠️ Requirements

- **OS**: Windows 10 (Build 1809+) or Windows 11
- **Runtime**: [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (Windows x64)
- **Engine**: Microsoft Robocopy (included natively with Windows)

---

## 🚀 Building & Running from Source

Clone the repository and build using the .NET CLI:

```powershell
# Clone the repo
git clone https://github.com/SkyStrike/robocopy-gui.git
cd robocopy-gui

# Restore & Build
dotnet build -c Release

# Run the app
dotnet run -c Release
```

---

## ⚙️ Configuration & Storage

- **Task Definitions**: Saved in JSON format (`tasks.json`). You can customize this location in **Settings** to point to OneDrive, Dropbox, or a network share to sync jobs across workstations.
- **Application Settings**: Stored in `%APPDATA%\RoboCopyGui\settings.json`.
- **Logs & Run History**: Written in genuine UTF-16 Unicode to the centralized log directory (`%APPDATA%\RoboCopyGui\logs` by default, configurable in **Settings**) using space-free, lowercase Linux-friendly filenames (`<task-slug>.log`, `<task-slug>_dry-run.log`, and `history/<task-slug>/` for archived runs).

---

## 📄 License

MIT License. See [LICENSE](LICENSE) for details.

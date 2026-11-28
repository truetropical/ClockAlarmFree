# Developer Guide (v1.3.0)

Welcome to the source code for **Clock Alarm Widget (Free)**. This document provides an overview of the project architecture, dependencies, and build instructions for developers looking to fork, build, or contribute to the project.

## 🛠️ Tech Stack

*   **Platform:** Windows Desktop (Windows 10 1809+ / Windows 11)
*   **Framework:** .NET 8.0 (LTS)
*   **UI Technology:** WPF (Windows Presentation Foundation) / XAML
*   **Language:** C# 12.0
*   **IDE:** Visual Studio 2022 (v17.10+)

## 📦 Dependencies

To keep the application lightweight and highly responsive on low-end hardware, third-party libraries are kept to an absolute minimum. 

1.  **[NAudio (v2.2.1)](https://github.com/naudio/NAudio):** Used for robust audio playback. We utilize `WasapiOut` in `AudioClientShareMode.Shared` along with a custom `LoopStream` implementation to play and loop `.wav` files safely without locking the OS audio endpoint.
2.  **[Extended.Wpf.Toolkit (v5.0.0)](https://github.com/xceedsoftware/wpftoolkit):** Used strictly for specific advanced UI components in the builder dialogs (e.g., `ColorPicker`, `TimePicker`, and numerical spinner logic). Default WPF styles have been globally overridden in `App.xaml` to strip out the legacy gradient styling of the toolkit and force it to match our flat, modern Windows 11-style UI.

## 🏗️ Architecture Overview

### UI Pattern: Pragmatic Code-Behind
While WPF is traditionally associated with strict MVVM (Model-View-ViewModel), this project leans towards a pragmatic, structured Code-Behind approach for the main UI. 
*   **Why?** The widget relies heavily on rapid UI-thread updates, window-resizing hooks (Win32 Interop), and strict memory management. Abstracting simple timers and dispatcher updates behind deep data-binding layers added unnecessary overhead. 
*   **MVVM Usage:** MVVM *is* used selectively where it makes sense—specifically in the ListViews of the `AlarmManagerDialog` and `CountdownManagerDialog` where rendering dynamic collections of user data benefits from data templating.

### Custom Context Menu (New in v1.2.1)
The application completely overrides the default WPF `ContextMenu` and `MenuItem` ControlTemplates to achieve a pixel-perfect, native Windows 11 Win32 appearance (matching the SysBar layout). 
*   It enforces strict 24px row heights, flat highlight borders, and exact column spacing.

### Data Storage
All user settings, alarms, and events are stored locally as serialized JSON files in the user's Roaming AppData directory. No databases are required.
*   **Path:** `%AppData%\ClockAlarmWidget.Free\`
*   **Files:** `settings.json`, `alarms.json`, `countdowns.json`

### Threading & Timers
*   `DispatcherTimer` is used exclusively for all UI updates (clock ticks, auto-cycling) to ensure thread safety without needing to invoke back to the main thread.

## Changelog

### [1.3.0] - 2026-11-28

- Renamed executable output to `ClockAlarm.exe` and added a system tray `NotifyIcon` (`ShowInTaskbar="False"`).
- Added a single-instance named `Mutex` guard and a 350ms visual checkmark delay before closing checkable context menu items.
- Switched context menu icons to `Segoe Fluent Icons` / `Segoe MDL2 Assets` font glyphs and isolated Free data to `%AppData%\ClockAlarmWidget.Free\`.
- Updated About dialog version dynamically from assembly metadata and fixed `truetropical.github.io` links.

### [1.2.2] - 2026-11-21

- Removed online forecast integration and Store upgrade screens.
- Removed bundled Store assets; the tray uses the Windows application icon.
- Updated guide links and self-contained portable release instructions.


### [1.2.1] - 2026-04-06

### Added
- Implemented a completely redesigned, beautiful dark-themed Context Menu that perfectly matches the native Windows 11 Win32 UI (SysBar style).
- Added a custom dark-themed scrollbar for submenus that exceed screen height, replacing the jarring white default OS scrollbar.
- Added "Explore More Apps" link within the Help menu to discover more desktop tools.

### Changed
- Replaced all `.ico` menu resources with high-quality, dynamically scaled `.png` assets to ensure razor-sharp rendering and fix transparency issues.
- Enforced strict 24px row heights and flat highlight borders on menu items to match native OS metrics.

### Fixed
- Fixed an issue where the "Explore More Apps" and other external links would not properly launch the default web browser under .NET 8.
- Fixed layout alignment where icon-less menu items did not perfectly align with icon-equipped items.

## 🚀 Building the Project

1. Ensure you have **Visual Studio 2022** installed with the **.NET desktop development** workload.
2. Clone the repository.
3. Open `ClockAlarmFree.sln` in Visual Studio.
4. Set the build configuration to `Release` and `x64`.
5. Restore NuGet packages (usually happens automatically on build).
6. Press `Ctrl + Shift + B` to build the solution.
Publish a self-contained portable folder (no installed runtime required):

```powershell
dotnet build ClockAlarmFree.sln -c Release
dotnet publish ClockAlarmWidget.App\ClockAlarmWidget.App.csproj -c Release -r win-x64 --self-contained true -o publish
```

Package the output as `ClockAlarm-Free.zip` (excluding symbols/archives if desired).
Core features run entirely locally. Help links open the browser only when selected.
Guide: https://truetropical.github.io/clockalarm/clockalarm-guide.html



<p align="center">
  <img src="docs/logo.svg" width="112" alt="Taskunja logo">
</p>

<h1 align="center">Taskunja</h1>

<p align="center">
  <b>Fast, beautiful, offline-first apps for your <a href="https://vikunja.io">Vikunja</a> tasks – on Android, Windows and Linux.</b><br>
  Android: Kotlin · Jetpack Compose · Material You · widgets &nbsp;|&nbsp; Windows: WinUI 3 · Mica · tray · global hotkey &nbsp;|&nbsp; Linux: Avalonia · AppImage, deb, rpm
</p>

<p align="center">
  <a href="https://github.com/marvinramm/taskunja/releases/latest"><img src="https://img.shields.io/github/v/release/marvinramm/taskunja?label=download&color=7c3aed" alt="Latest release"></a>
  <a href="https://github.com/marvinramm/taskunja/actions/workflows/build.yml"><img src="https://github.com/marvinramm/taskunja/actions/workflows/build.yml/badge.svg" alt="Build"></a>
  <img src="https://img.shields.io/badge/Android-8.0%2B-3ddc84?logo=android&logoColor=white" alt="Android 8.0+">
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4?logo=windows&logoColor=white" alt="Windows 10 | 11">
  <img src="https://img.shields.io/badge/Linux-x64%20%7C%20ARM64-fcc624?logo=linux&logoColor=black" alt="Linux x64 | ARM64">
  <img src="https://img.shields.io/badge/Vikunja-0.24%2B-4f46e5" alt="Vikunja 0.24+">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-Apache%202.0-blue" alt="Apache 2.0"></a>
</p>

<p align="center">
  <img src="docs/platforms.png" alt="Taskunja on Windows and Android" width="100%">
</p>

---

## 💻 Supported platforms

| Platform | Version | Architectures | Download |
|---|---|---|---|
| <img src="https://img.shields.io/badge/-Android-3ddc84?logo=android&logoColor=white" alt="Android"> **Android** | 8.0 (API 26) or newer – phones & tablets | arm64, armv7, x86_64 | `Taskunja-vX.Y.Z.apk` |
| <img src="https://img.shields.io/badge/-Windows-0078d4?logo=windows&logoColor=white" alt="Windows"> **Windows** | Windows 11 and Windows 10 (version 2004 / build 19041 or newer) | x64, ARM64 | `Taskunja-Setup-x64-vX.Y.Z.exe` / `…-arm64-…exe` |
| <img src="https://img.shields.io/badge/-Linux-fcc624?logo=linux&logoColor=black" alt="Linux"> **Linux** | Fedora, Debian 12+, Ubuntu 22.04+ and other distributions with glibc 2.27 or newer – X11 and Wayland (through XWayland) | x64, ARM64 | `Taskunja-vX.Y.Z-….AppImage` / `.deb` / `.rpm` |
| iOS / iPadOS · macOS | not available (yet) – use the Vikunja web app | – | – |

**Server:** any [Vikunja](https://vikunja.io) instance, version **0.24 or newer** (self-hosted or hosted).

## ✨ Highlights

| | |
|---|---|
| 📱🖥️ **Android + Windows + Linux** | An app for each platform – same features, same Quick Add Magic, same 8 languages. |
| ⚡ **Offline first** | Every change is saved instantly on your device and synced in the background, field by field, so edits made on two devices do not overwrite each other. No spinner, no waiting. |
| 🧩 **Real widgets** | Check off tasks right from your home screen. Pick any list, project or label, show tasks without a due date, sort, filter by priority, go compact or translucent. |
| 🪄 **Quick Add Magic** | Type `Call Anna tomorrow 6pm *errands +Home !3` and Taskunja sets date, time, labels, project and priority for you – with a live preview. |
| 🎨 **Material You** | Dynamic colors from your wallpaper, light/dark/system theme and a pure-black AMOLED mode. |
| 🔔 **Smart reminders** | Notifications with **Done** and **Snooze** buttons, relative reminders ("1 hour before") and due-date alerts. |
| 🌍 **8 languages** | English, Deutsch, Español, Français, Italiano, Nederlands, Português (Brasil), Polski – your system language by default. |

## 📱 Android screenshots

<p align="center"><img src="docs/hero.png" alt="Taskunja for Android" width="100%"></p>


| Today | Upcoming | Task details | Quick add |
|:---:|:---:|:---:|:---:|
| <img src="docs/screenshots/today.png" width="200"> | <img src="docs/screenshots/upcoming.png" width="200"> | <img src="docs/screenshots/task_detail.png" width="200"> | <img src="docs/screenshots/quick_add.png" width="200"> |

| Projects | Dark mode | Settings | Widgets |
|:---:|:---:|:---:|:---:|
| <img src="docs/screenshots/projects.png" width="200"> | <img src="docs/screenshots/today_dark.png" width="200"> | <img src="docs/screenshots/settings_dark.png" width="200"> | <img src="docs/screenshots/widgets.png" width="200"> |

<sub>Rendered from the real app UI with demo data (see <a href="#regenerating-the-screenshots">regenerating the screenshots</a>).</sub>

## 🚀 Features

**Plan your day**
- **Today** dashboard with greeting, summary, an *Overdue* section with "move all to today" and your favorites
- **Upcoming**: 14-day week strip, tasks grouped by day, plus *Later* and *No due date*
- **Projects** as a tree with sub-projects, favorites, open-task counters and colors
- **List and Kanban** per project – move cards between columns, add new columns
- **Saved filters** from your Vikunja server
- Instant local **search** across titles, descriptions, labels and identifiers

**Get things done**
- **Swipe right** to complete, **swipe left** to move to tomorrow – always with **undo**
- Due, start and end dates · reminders (relative or absolute) · repeating tasks (daily, weekly, every *n* days, monthly, yearly, *from completion date*)
- Priorities, labels (create them on the fly), progress, colors, favorites
- Description, **comments** and **attachments** (upload, open, delete)

**Feels at home on Android**
- **Widgets**: task list with checkboxes, task counter and a *New task* button
- **Quick settings tile**, **app shortcuts** and **share target** (share any text or link to Taskunja to create a task)
- Per-app language (Android 13+), edge-to-edge UI

**Sign-in that just works**
- Username + password (with 2FA). Taskunja can create a **dedicated API token** for your device so you stay signed in – it is revoked when you sign out
- Or paste an existing **API token** (recommended for SSO / OpenID Connect users)

## 🧩 Widgets

<img src="docs/screenshots/widget_list.png" width="280" align="right" alt="Task list widget">

Long-press your home screen → **Widgets** → **Taskunja**.

The **task list widget** is fully configurable (long-press it → *Reconfigure*):

- **List:** Today · Next 7 days · All tasks · Favorites · Without date · any **project** · any **label**
- **Show tasks without due date** in date-based lists
- **Minimum priority** (all, medium+, high+, urgent only)
- **Sort** by due date, priority or title
- Show/hide due date, project and labels
- **Compact** mode (one line per task) and **background opacity** (100 % → fully transparent)
- Custom title

There is also a **counter widget** (tasks due today + overdue) and a one-tap **New task** button.

<br clear="right">

## 🪄 Quick Add Magic

| You type | Taskunja understands |
|---|---|
| `today`, `tomorrow`, `monday`, `next week`, `in 3 days` | due date |
| `24.12.`, `24.12.2026`, `2026-12-24` | exact date |
| `at 6pm`, `18:30`, `um 18 Uhr` | time |
| `daily`, `every week`, `every 3 days`, `monthly`, `yearly` | repeat |
| `*errands`, `*"two words"` | labels (created if missing) |
| `+Home` | project |
| `!1` … `!5` | priority |

German keywords (`heute`, `morgen`, `übermorgen`, `jede Woche`, …) work too, plus *today / tomorrow* in every supported language.

## 🖥️ Windows app

| Today | Upcoming + task details |
|:---:|:---:|
| <img src="docs/screenshots/windows-today-dark.png" alt="Windows – Today (dark)"> | <img src="docs/screenshots/windows-detail-dark.png" alt="Windows – Upcoming with task details"> |
| **Project + details (light)** | **Settings** |
| <img src="docs/screenshots/windows-project-light.png" alt="Windows – project view, light theme"> | <img src="docs/screenshots/windows-settings.png" alt="Windows – settings"> |

<sub>Real renderings of the Windows app (`Taskunja.exe --demo`).</sub>


A native **WinUI 3** app that feels at home on Windows 11 (and runs on Windows 10):

- **Mica / Acrylic** window material, light/dark/system theme, Fluent design
- Navigation with **Today, Upcoming, Calendar, All, Favorites**, your **project tree**, **saved filters** and **labels**
- **Today** greeting card with your day at a glance and **Upcoming** with a 14-day week strip – just like on Android
- **Calendar** (month and week) for all tasks or a single project: drag tasks to another day, double-click a day to add one – works offline
- **Detail pane** next to the list: dates, reminders, repeat, priority, labels, progress, color, description, comments and attachments
- Every project as **List, Kanban or Calendar** – Taskunja remembers your choice per project
- **Kanban board** with real **drag & drop**, a *Move to* menu, counters and WIP limits; boards are cached so switching projects is instant
- **Quick Add Magic** with live preview – plus a **global shortcut `Ctrl+Alt+N`** that opens a small quick-add window from any app
- **Notification area icon**: closing the window keeps Taskunja running so reminders arrive on time; it then switches to **efficiency mode** (EcoQoS)
- **Windows notifications** with *Done* and *Snooze 15 min / 1 h* buttons
- Keyboard first: `Ctrl+N` new task · `Ctrl+F` search · `F5` sync · `Ctrl+1…5` views · `Space` done · `Del` delete
- Real **setup with uninstaller**, start with Windows, single instance, **portable mode** (an empty file named `portable` next to `Taskunja.exe` keeps all data in a `data` folder beside it)
- Your session token is encrypted for your Windows account (DPAPI)

**Built to be light.** Offline cache in SQLite (WAL), all data in memory for instant lists, compiled XAML bindings,
source-generated JSON and regex, fully trimmed and ReadyToRun-compiled. Measured on a typical laptop:
window visible after **~0.5 s**, **~100 MB** RAM with the window open, **~80 MB and ~0 % CPU** while waiting in the tray.

## 🐧 Linux app

| Today | Upcoming + task details |
|:---:|:---:|
| <img src="docs/screenshots/linux-today-dark.png" alt="Linux – Today (dark)"> | <img src="docs/screenshots/linux-detail-dark.png" alt="Linux – Upcoming with task details"> |
| **Kanban (light)** | **Calendar (light)** |
| <img src="docs/screenshots/linux-kanban-light.png" alt="Linux – Kanban board, light theme"> | <img src="docs/screenshots/linux-calendar-light.png" alt="Linux – calendar, light theme"> |

<sub>Real screenshots of the Linux app (`taskunja --demo`).</sub>

The Linux app shares its core (sync, offline store, Quick Add Magic) with the Windows app and has the same views and features:

- **Today, Upcoming, Calendar, All, Favorites**, project tree, saved filters, labels, **List / Kanban / Calendar** per project with drag & drop, detail pane
- **Desktop notifications** with *Done* and *Snooze 15 min / 1 h* buttons
- Keeps running in the **background** so reminders arrive on time. Start Taskunja again to bring the window back, `Ctrl+Q` quits. Desktops with a system tray also show an icon (GNOME needs the *AppIndicator* extension for that)
- **Global shortcut `Ctrl+Alt+N`** for a small quick-add window: directly on X11, through the *GlobalShortcuts* portal on Wayland (GNOME 48+, KDE Plasma – the desktop asks once). Anywhere else, bind the command `taskunja --quick-add` in your system settings
- The session token is encrypted, the key is stored in your **desktop keyring** (GNOME Keyring, KWallet, …). Without a keyring the key is a file only your user can read
- Light, dark and system theme, start at login, the same keyboard shortcuts as on Windows, **portable mode** (an empty file named `portable` next to the AppImage keeps all data in a `data` folder beside it)
- The **AppImage updates itself** from the GitHub releases after you confirm. For deb and rpm Taskunja tells you about a new version and opens the download page

Data is stored in `~/.local/share/taskunja`.

## 📦 Installation

**Android**
1. Download the latest APK from **[Releases](https://github.com/marvinramm/taskunja/releases/latest)**
2. Open it on your phone and allow installing from this source
3. Enter your Vikunja server (e.g. `tasks.example.com`) and sign in

**Windows**
1. Download **`Taskunja-Setup-x64-….exe`** (or `…-arm64-…exe` for ARM devices such as Snapdragon laptops) from **[Releases](https://github.com/marvinramm/taskunja/releases/latest)**
2. Run the setup – it installs for your user account **without admin rights** (Start menu entry, optional desktop icon and autostart, uninstaller in *Settings → Apps*). No .NET installation needed.
3. The setup is not code-signed yet, so Windows SmartScreen may ask once: *More info → Run anyway*

**Linux** – download the file for your system from **[Releases](https://github.com/marvinramm/taskunja/releases/latest)** (`x86_64` / `amd64` for normal PCs, `aarch64` / `arm64` for ARM)

```bash
sudo dnf install ./Taskunja-v*-x86_64.rpm      # Fedora
sudo apt install ./Taskunja-v*-amd64.deb       # Debian, Ubuntu, Mint
chmod +x Taskunja-v*-x86_64.AppImage && ./Taskunja-v*-x86_64.AppImage   # any distribution, no installation
```

Want to look around first? `Taskunja.exe --demo` (Windows) or `taskunja --demo` (Linux) starts with sample data and never touches the network.
Silent install for admins: `Taskunja-Setup-x64-….exe /VERYSILENT /CURRENTUSER`.

See [supported platforms](#-supported-platforms) for the exact requirements.

## 🛠️ Building from source

```bash
git clone https://github.com/marvinramm/taskunja.git
cd taskunja
./gradlew assembleDebug        # → app/build/outputs/apk/debug/app-debug.apk
./gradlew testDebugUnitTest    # unit tests
```

Requires JDK 17 and the Android SDK (platform 35).

**Windows app** (requires the .NET 10 SDK):

```bash
dotnet test windows/Taskunja.Core.Tests                       # core tests (parser, filters, SQLite, sync)
dotnet publish windows/Taskunja.App -c Release -r win-x64 -p:Platform=x64 -o publish
iscc /DAppVersion=1.0.0 /DArch=x64 windows/installer/Taskunja.iss   # setup .exe → dist/ (Inno Setup 6)
```

**Linux app** (requires the .NET 10 SDK, for the packages also `squashfs-tools`, `dpkg-deb`, `rpmbuild` and `curl`):

```bash
dotnet run --project linux/Taskunja.Linux -- --demo           # run from source
dotnet test linux/Taskunja.Linux.Tests                        # user interface and service tests
linux/packaging/build.sh x64 1.0.0                            # AppImage, deb and rpm → dist/
```

The platform-independent core (`windows/Taskunja.Core`: API client, SQLite store, sync engine, Quick Add parser)
is AOT-compatible and covered by tests against a simulated Vikunja server.

### Regenerating the screenshots

The README images are rendered on the JVM from the real Compose UI and widgets with demo data (Robolectric + Roborazzi):

```bash
./gradlew testDebugUnitTest -Pscreenshots --tests "*ScreenshotTest*"
```

### Translations

All texts of the apps live in [`tools/strings.py`](tools/strings.py). Add or fix a translation there and run `python tools/strings.py` to regenerate every Android `strings.xml`, Windows `Resources.resw` and Linux `Strings/*.json`. New languages are very welcome!

### Signed releases

Pushing a tag like `v1.0.0` builds the Android APK and the Windows setups (x64 + ARM64, smoke-tested by installing, starting and uninstalling) as well as the Linux packages (x64 + ARM64, started on Ubuntu and Fedora) and publishes them as a GitHub release. To sign the APK with your own key, add these repository secrets:

| Secret | Content |
|---|---|
| `TASKUNJA_KEYSTORE_BASE64` | `base64 -w0 your.jks` |
| `TASKUNJA_KEYSTORE_PASSWORD` | keystore password |
| `TASKUNJA_KEY_ALIAS` | key alias |
| `TASKUNJA_KEY_PASSWORD` | key password |

Without them the release APK is signed with the debug key.

## 🏗️ Architecture

| Layer | Tech |
|---|---|
| **Android** | |
| UI | Jetpack Compose, Material 3, Navigation Compose |
| Widgets | Jetpack Glance |
| Local data | Room (offline cache + pending changes), DataStore |
| Network | Retrofit, OkHttp, kotlinx.serialization |
| Background | WorkManager (sync), AlarmManager (reminders) |
| **Windows** | |
| UI | WinUI 3 (Windows App SDK 1.8), compiled x:Bind, Mica |
| Local data | SQLite (Microsoft.Data.Sqlite, WAL), in-memory repository |
| Network | HttpClient (pooled, compressed), System.Text.Json source generators |
| Platform | Windows notifications, tray icon, global hotkey, EcoQoS (Win32 via source-generated interop) |
| **Linux** | |
| UI | Avalonia 12, built in C# |
| Data, network | the same core as on Windows |
| Platform | D-Bus: notifications, Secret Service, tray, GlobalShortcuts portal · XDG folders and autostart |

Updates are sent as the last known server JSON merged with your local changes, so fields Taskunja doesn't know about are never lost.

## 🗺️ Roadmap

- Drag & drop on the Kanban board
- Native OpenID Connect sign-in
- Assignees and task relations
- Gantt and table views

Ideas and bug reports are welcome in the [issues](https://github.com/marvinramm/taskunja/issues).

## 📄 License

Taskunja is **free and open source** software under the [Apache License 2.0](LICENSE).

| | |
|---|---|
| ✅ Private use | free |
| ✅ Modifying and distributing it | free, as long as you keep the copyright notice and the [NOTICE](NOTICE) file crediting the original author |
| ✅ **Commercial use** | **allowed**, under the same conditions |

Copyright © 2026 Marvin Ramm

Taskunja is an independent project and is not affiliated with or endorsed by the Vikunja project.
Thanks to the Vikunja team for building such a great self-hosted task manager.

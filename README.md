# VTA – Vikunja Task Application

A modern, native Android client for the self-hosted task manager [Vikunja](https://vikunja.io).
Built with Kotlin, Jetpack Compose and Material 3 (Material You), works offline and brings
home screen widgets, a quick settings tile and a share target.

> 🇩🇪 **Kurz auf Deutsch:** VTA ist eine native Android-App für deinen Vikunja-Server – mit
> Offline-Modus, Widgets zum Abhaken, Schnelleingabe („morgen 18 Uhr *label !3“),
> Kanban, Erinnerungen mit Schlummern und Material-You-Design. Open Source unter Apache 2.0.

[![Build](https://github.com/marvinramm/VTA-Vikunja-Task-Application/actions/workflows/build.yml/badge.svg)](https://github.com/marvinramm/VTA-Vikunja-Task-Application/actions/workflows/build.yml)
![License](https://img.shields.io/badge/license-Apache%202.0-blue)
![minSdk](https://img.shields.io/badge/Android-8.0%2B-green)

## Features

**Tasks & views**
- **Today** dashboard with greeting, overdue section ("move all to today") and favorites
- **Upcoming**: 14-day week strip, grouped by day, plus "later" and "no due date"
- **Projects** as a tree (sub-projects), favorites, open-task counters, create projects with color
- **List and Kanban view** per project: move cards between columns, add columns
- **Saved filters** from Vikunja
- Sort by due date, priority, title or creation date; show/hide done tasks
- Instant local **search** (title, description, labels, identifiers)

**Editing**
- **Quick Add Magic** in German and English with a live preview:
  `Call Anna tomorrow 6pm *work +Office !3`, `Pflanzen gießen jede Woche`, `Steuer 15.03.`
- Due / start / end date, **reminders** (relative or absolute), **repeat** (daily, weekly, every n days,
  monthly, yearly, "from completion date"), priority, labels (create on the fly), progress, color, favorite
- Description, **comments**, **attachments** (upload, open, delete)
- **Swipe** right = done, swipe left = tomorrow, with **undo**

**Android integration**
- **Widgets**: task list with checkboxes (today / next 7 days / all / favorites / no date / any project),
  counter widget, "New task" button – all following your wallpaper colors
- **Notifications** for reminders and due dates with *Done* and *Snooze 15 min / 1 h* actions
- **Quick settings tile** and **app shortcuts** for a new task
- **Share target**: share text or links from any app to create a task
- Offline first: every change is stored locally and synced in the background (WorkManager)
- Material You dynamic colors, light/dark/system theme, optional pure black (AMOLED)

**Sign-in**
- Username + password (with 2FA) – VTA can create its **own API token** for the device so you stay
  signed in permanently (revoked on sign-out)
- Or paste an existing **API token** (recommended for SSO/OIDC users)

## Requirements

- Android 8.0 (API 26) or newer
- Vikunja server **0.24 or newer** (project views). Tested against the current API (v2.x).

## Install

Download the APK from the [Releases](https://github.com/marvinramm/VTA-Vikunja-Task-Application/releases)
page, or grab the latest debug build from the *Actions* tab.

## Build

```bash
./gradlew assembleDebug          # app/build/outputs/apk/debug/app-debug.apk
./gradlew testDebugUnitTest      # unit tests (Quick Add parser)
```

Requires JDK 17 and the Android SDK (platform 35).

### Signed releases

Pushing a tag like `v0.1.0` builds a release APK and attaches it to a GitHub release.
To sign it with your own key, add these repository secrets:

| Secret | Content |
|---|---|
| `VTA_KEYSTORE_BASE64` | `base64 -w0 your.jks` |
| `VTA_KEYSTORE_PASSWORD` | keystore password |
| `VTA_KEY_ALIAS` | key alias |
| `VTA_KEY_PASSWORD` | key password |

Without them the release APK is signed with the debug key. Locally you can use a
`keystore.properties` file (`storeFile`, `storePassword`, `keyAlias`, `keyPassword`), which is git-ignored.

## Architecture

| Layer | Tech |
|---|---|
| UI | Jetpack Compose, Material 3, Navigation Compose |
| Widgets | Jetpack Glance |
| Local data | Room (offline cache + pending changes), DataStore |
| Network | Retrofit, OkHttp, kotlinx.serialization |
| Background | WorkManager (sync), AlarmManager (reminders) |

Updates are sent as the last known server JSON merged with the local changes, so fields VTA does not
know about are never lost.

## Roadmap

- Drag & drop on the Kanban board
- Native OIDC sign-in
- Assignees and task relations
- Gantt / table views, team sharing

## License

Copyright 2026 **Marvin Ramm**

Licensed under the [Apache License 2.0](LICENSE). You may use, modify and distribute this software,
including commercially, as long as you keep the copyright notice and the [NOTICE](NOTICE) file with
attribution to the original author.

VTA is an independent project and is not affiliated with the Vikunja project. The official
[Vikunja app](https://github.com/go-vikunja/app) (MIT) served as a feature reference; no code was copied.

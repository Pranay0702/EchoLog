# EchoLog

A private journal for one entry a day, with moods, photos and statistics. Everything stays on your device: there is no account and no server.

Built with .NET MAUI Blazor Hybrid and SQLite.

![Home](docs/home.png)

| Calendar | Analytics | Writing |
|---|---|---|
| ![Calendar](docs/calendar.png) | ![Analytics](docs/analytics.png) | ![Writing](docs/dialog.png) |

## Features

- **Writing:** Markdown with preview, templates, autosave, up to 4 photos, tags, a category, one main mood and two others
- **Looking back:** calendar, search with filters, favourites, and "On this day"
- **Analytics:** streaks, a six-month mood map, mood distribution, tags, words per day, and what goes with your good days
- **Privacy:** a PIN or password encrypts your entries and photos. EchoLog can lock itself when idle, slows down wrong guesses, and gives you a recovery code in case you forget the PIN
- **Your data:** PDF export with photos, and backups that can have a password
- **Settings:** light, dark and ocean themes, weekly goal, default mood, daily reminder

## Rules

- There is one entry per day.
- Only today can be written or edited. Yesterday stays open until 3 am.
- Past entries are read-only, but can still be marked as a favourite, exported or deleted.
- A missed day can't be filled in later, and future days can't be written.
- Restoring a backup adds missing days and never changes a day that already has an entry.

The rules are in [`EntryRules.cs`](Journal/Models/EntryRules.cs), and the database code checks them on every save.

## Platforms

| Platform | Status |
|---|---|
| macOS | Tested |
| Android | Tested on an Android 14 emulator |
| Windows | Built by GitHub Actions. Not tried by hand, and has no daily reminder |
| iPhone and iPad | Shares its code with the Mac version. Not tested |

## Run it on a Mac

You need the .NET 10 SDK, Xcode 26 and the MAUI workload (`dotnet workload install maui`).

```sh
dotnet build Journal/Journal.csproj -t:"Build;Run" -f net10.0-maccatalyst26.0
```

## Run it on Android

You need the .NET 10 SDK, the MAUI workload and the Android SDK, with a phone connected or an emulator running (Android 7 or newer):

```sh
dotnet build Journal/Journal.csproj -t:"Build;Run" -f net10.0-android
```

## Run it on Windows

You need Windows 10 (version 1809) or newer, the .NET 10 SDK and the MAUI workload for Windows. In PowerShell:

```powershell
dotnet workload install maui-windows
dotnet build Journal/Journal.csproj -t:"Build;Run" -f net10.0-windows10.0.19041.0 -p:TargetFrameworks=net10.0-windows10.0.19041.0
```

If Windows says the Windows App Runtime is missing, install it from the link it offers and run the last command again.

## Run the tests

These work the same on macOS and Windows and only need the .NET 10 SDK:

```sh
dotnet test Journal.Tests
```

GitHub also runs the tests and builds the Windows app on every push to `main` ([`windows.yml`](.github/workflows/windows.yml)).

## Project layout

| Folder | Contents |
|---|---|
| `Journal/Components` | Pages and shared parts of the interface |
| `Journal/Data` | Database, PIN, backup and analytics |
| `Journal/Models` | Entries, settings and the writing rules |
| `Journal/Services` | App state, streaks, reminders, PDF export |
| `Journal.Tests` | Automated tests |

## How your journal is protected

- With a PIN set, entries and photos are encrypted with AES-256-GCM using a random key. The key is stored only in encrypted form, locked with your PIN (PBKDF2, 600,000 rounds) and with your recovery code.
- Dates and settings stay readable, because reminders and the lock screen need them. Without a PIN, nothing is encrypted.
- A long password protects better than four digits.
- If you lose both the PIN and the recovery code, the journal can't be opened. That's what makes the encryption real.

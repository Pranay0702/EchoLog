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
- **Privacy:** a PIN lock that can lock itself when idle and slows down repeated wrong PINs
- **Your data:** PDF export, backup and restore
- **Settings:** light, dark and ocean themes, weekly goal, default mood, daily reminder

## Rules

- There is one entry per day.
- Only today can be written or edited. Yesterday stays open until 3 am.
- Past entries are read-only, but can still be marked as a favourite, exported or deleted.
- A missed day can't be filled in later, and future days can't be written.
- Restoring a backup adds missing days and never changes a day that already has an entry.

The rules are in [`EntryRules.cs`](Journal/Models/EntryRules.cs), and the database code checks them on every save.

## Run it on a Mac

You need the .NET 10 SDK, Xcode 26 and the MAUI workload (`dotnet workload install maui`).

```sh
dotnet build Journal/Journal.csproj -t:"Build;Run" -f net10.0-maccatalyst26.0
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

## Limits

- The PIN hides the app. It doesn't encrypt the database.
- Backup files aren't encrypted, so keep them somewhere private.
- Reminders work on Apple devices only.
- PDFs don't include photos.
- The app has been run on macOS. The other platforms haven't been tested on a device.

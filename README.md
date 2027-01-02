# Ideas Board

A visual workspace for Windows 11. Your notes, tasks, calendar, files, music and the apps you use sit together on one zoomable board, where every note can be a board of its own.

## What it does

- **Plan and write**: notes, checklists, roadmaps and project templates, with drawings and arrows between them.
- **Keep track of dates**: due dates, reminders, and a calendar by day, week, month or year that also shows your events from Google, Outlook or Apple.
- **Work with your files**: pictures, PDFs, links and real folders of your PC, including OneDrive and Google Drive folders. Text, Office files, zip files, code and 3D models open right in the app.
- **Find and sort**: one search for everything, tags, albums that fill themselves, and a drawer for things that get their place later.
- **Bring in your apps**: Todoist, Notion, GitHub and Figma for work; Spotify, YouTube, Steam, Letterboxd, Trakt and Goodreads for the rest. Each one is an add-in: turn on only what you use, and the rest stays out of sight.
- **See things at a glance**: live cards with a countdown, the progress of a project or the song that is playing.
- **Play while you work**: a music panel with a queue, and videos in windows you can put anywhere.
- **Make it yours**: three looks, light or dark, your own background and the size you like.

It is made for one person on one PC and needs no account of its own. Some add-ins need an account or a free key from that service.

Keep a backup of anything important. The app makes one of its own every day.

## Install

1. Download `IdeasBoard-Setup.exe` from the [newest version](https://github.com/sadafer11/ideas-board/releases/latest).
2. Open it. Windows may show "Windows protected your PC" because the app is not signed: choose More info, then Run anyway.

The app looks here for newer versions and offers to install them. You can turn that off in Settings.

## Your notes

Boards, settings and keys stay on your PC, in `%APPDATA%\IdeasBoard`. Removing the app does not remove them.

## Other apps and names

Ideas Board can show things from other services. It is not made, endorsed or certified by any of them, and their names and logos belong to their owners.
This product uses the TMDB API but is not endorsed or certified by TMDB.

## The code

The app is written in C# with .NET 10 and Avalonia. The code is in `src`, the tests in `tests`.

- `build/test.sh` runs the tests, on Linux with xvfb.
- `build/pack.sh` builds the Windows installer into `out/release`, also on Linux.

To publish a new version: raise `Version` in `src/IdeasBoard.csproj` and on the first line of `package/Read me first.txt`, and write what is new in `notes/<version>.md`. Once that is on `main`, GitHub tests it, builds it, tries the update on Windows and publishes it.

## License

[MIT](LICENSE): use, change and share it as you like, as long as the copyright notice stays with it.
The licenses of the free software and fonts it is built with come with the app, in `Other licenses.txt` and `Font licenses.txt`.

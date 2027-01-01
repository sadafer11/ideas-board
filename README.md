# Ideas Board

A zoomable board for Windows 11 where every note can be a board of its own.

**This is an early test version.** Things can break, so keep a backup of anything important.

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

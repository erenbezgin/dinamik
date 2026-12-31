<h1 align="center">Dinamik</h1>
<p align="center">A dynamic island for Windows that moves the way it should.</p>
<p align="center"><img src="docs/demo.gif" width="480" alt="The island showing a song, opening on hover, skipping a track and showing a notification"></p>
<p align="center"><a href="README.tr.md">Türkçe</a></p>

## What it does

- **Rests as a small clock** at the top centre of your screen, and opens when you point at it.
- **Music:** cover, title, seek bar, previous, play/pause and next, for any player that shows up in Windows' own media controls.
- **Notifications** appear in the island. Click one to open its app.
- **No double notifications:** can hide Windows' own banners. The installer asks, settings can change it, and your previous settings come back when you turn it off, quit or uninstall.
- **Favourite songs:** press the heart while something plays, in any player. Clicking a favourite looks it up in Spotify or on YouTube.
- **Shortcuts:** programs, folders and files one click away. Drag them there from the desktop.
- **File tray:** drag files onto the island and drag them out again later, one by one or all together. Copy and share work too. Files stay where they are; only things that would vanish, such as a picture from a web page, are copied.
- **Clipboard:** the text, images and files you copied while Dinamik runs. Click one to copy it again. It is kept in memory only, and copies that password managers mark as private are skipped.
- **Timer:** pick a length, and the countdown stays visible in the resting island until it rings.
- **Calendar:** this month, what is coming up, and a notice 10 minutes before an event starts. Paste your calendar's private iCal link (Google, Outlook, iCloud) in settings.
- **Downloads:** how much has arrived and how fast, and a notice when a file is done. Works with Chrome, Edge, Firefox, Opera and other browsers built on Chromium.
- **Camera and microphone:** names the app that starts using one, and keeps a green or orange dot in the island while it does.
- **Volume and brightness:** shows the level when it changes, whether by key, mouse or another program.
- **System:** volume slider, processor, graphics, memory and network, plus the charge of the computer and its Bluetooth devices. Tells you when the battery gets low, the charger goes in or out, or a device connects.
- **Weather:** now, the next hours and the next five days for the city you pick. Your location is never read, and nothing is asked before you pick one. Data by [Open-Meteo.com](https://open-meteo.com/).
- **Themes:** eight colours, the Windows accent colour or any colour of your own, with adjustable transparency. Let it float as an island or hang from the top edge as a notch.
- **Extensions:** write your own card in any language. [How it works](docs/extensions.md)
- **Updates itself:** looks for a newer version once a day, checks the download against the published SHA-256 and installs it when you say so.
- **Stays out of the way:** never takes focus, never shows in the taskbar or Alt+Tab, lets clicks through while it is closed, and hides in full screen games and videos.
- **Settings:** start with Windows, choice of screen, top gap, sound bars, English and Turkish. Right-click the island or use the tray icon.

## Install

Run `Dinamik-Setup-x.y.z.exe`. It installs for your user only and needs no administrator rights. The installer is not code-signed yet, so Windows may show a SmartScreen warning.

Requires Windows 10 version 2004 or later, 64-bit. Developed and tested on Windows 11.

## Build

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and, for the installer, [Inno Setup 6](https://jrsoftware.org/isinfo.php). Visual Studio is not required.

```powershell
dotnet run --project src/Dinamik   # run it
./build.ps1                        # build the app and installer into dist\
```

## How it works

- C#, .NET 10 and WinUI 3. The window is a fixed transparent canvas that never resizes. Springs on the compositor thread animate a single rounded rectangle that clips it, so motion stays smooth while the app is busy.
- Measured on a Ryzen laptop at 144 Hz: about 0.04% CPU at rest, 0.5% while music plays, and 110 MB of private memory.
- Windows only offers its notification event to packaged apps, and listing notifications takes seconds. Dinamik watches Windows' notification store for new ids and then reads the content through the official listener API. The store is undocumented; if its format changes, Dinamik falls back to the slower listing.

There is no account and no tracking. Dinamik itself goes online for three things only: downloading the calendar link, if you add one (stored encrypted for your Windows user); asking Open-Meteo for the weather, if you pick a city (only the rounded position of that city is sent); and asking GitHub once a day for a newer version, which you can turn off. Extensions you turn on are programs of their own and may do more.

## Known limits

- With Windows' banners hidden, buttons on them, such as answering a call, are only in the notification centre or the app itself. An app's very first notification may still show a banner.
- A password copied from a program that does not mark it as private does appear in the clipboard page. Remove it there, or turn the page off in settings. Text comes back without its formatting.
- Downloads show an amount and speed, not a percentage, because browsers do not reveal the total size while downloading. Only the Windows Downloads folder is watched.
- Not yet tested on multi-monitor or mixed-DPI setups. Reports are welcome.

## License

[MIT](LICENSE)

# Klik včas

[Česky](README.md) | **English**

A mouse click scheduler for Windows. You pick a spot on the screen, a time and the days, and the app clicks there at the right moment. The name is Czech for "a click in time".

The app itself is in Czech only. This page gives the Czech button names next to their meaning.

![Calendar with scheduled clicks](docs/kalendar.png)

## Features

- **Calendar scheduling:** one day, several selected days, every day, Monday to Friday, or chosen days of the week.
- **Precise time:** from `15:00` down to `15:00:05.250`.
- **Multiple clicks:** any number of schedules, each with its own click count and interval.
- **Picking the spot:** click directly on the screen, press F8, or type the coordinates. Works with multiple monitors.
- **Holidays and days off:** Czech public holidays are built in, and you can mark your own days off in the calendar.
- **Quick actions:** the Odchod (leaving) and Příchod (arriving) buttons with a preset time and place.
- **Random offset:** a click can happen at random up to a set number of seconds later or earlier. It is off for new clicks and set to 20 s for quick actions.
- **History:** shows whether each click went through and how far off it was.
- **Runs in the background:** the window hides next to the clock, and a small timer can show the countdown.
- **Light and dark theme**.

<details>
<summary>More screenshots</summary>

![List of schedules](docs/plany.png)

![Overview in the dark theme](docs/prehled-tmavy.png)

</details>

## Getting the app

You need Windows 10 or 11. There is nothing else to install, because the compiler and .NET Framework 4 are part of Windows.

1. At the top of this page, choose **Code → Download ZIP** and extract the archive.
2. Run `build.bat`. It creates `KlikVcas.exe` in the same folder.
3. Run `KlikVcas.exe`.

## Your first click

1. Choose **Nový klik** (New click, Ctrl+N), enter the time and select the days.
2. Choose **Vybrat na obrazovce** (Pick on screen) and click the spot where the app should click.
3. Choose **Uložit a zapnout** (Save and turn on). You can then minimize the window.

Try it first on a harmless spot, set to one minute from now.

## When a click will not go through

- **Locked screen:** Windows does not let the click through.
- **Computer off or asleep:** the click is skipped. A late click happens only within 5 seconds of its time.
- **Scheduler turned off or app closed:** nothing is clicked.
- **Program running as administrator:** Windows does not let a regular app click into it.

The app clicks screen coordinates, not a particular button. If the window moves, the click will miss.

## Data and privacy

Settings, schedules and history are stored in `%AppData%\KlikVcas`. The app sends nothing to the internet.

## Source code

The whole app is a single file, `KlikVcas.cs` (C# 5, Windows Forms), and uses no additional libraries. Changes are listed in [CHANGELOG.md](CHANGELOG.md) (in Czech).

## License

[MIT](LICENSE)

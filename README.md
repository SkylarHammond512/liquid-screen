# Liquid Screen

A small Windows tray app that lets you keep using a monitor with a cracked or dead area. You draw a box around the part that still works, and maximized and fullscreen windows stay inside it.

![A cracked monitor with a fullscreen video fitted into the part that still works](docs/screenshot.jpg)

*My cracked monitor, playing a fullscreen video. The video stops where the good part of the screen does.*

## Why I made it

My second monitor cracked during a move, and about a third of it is unusable. Every time I maximized a window or played a video fullscreen, part of it ended up under the crack, so I was resizing everything by hand. I wanted to change what "fullscreen" means on that one monitor, for good.

## What it does

- **Maximize and snap** stop at the edge of your box.
- **True fullscreen** (F11, web video, borderless games) gets shrunk to fit the box.
- **New windows** that open in the dead area get moved into the good part.
- **The mouse skips the dead area.** With a second monitor next to the broken one, the mouse jumps straight from one to the other instead of getting lost under the crack.
- **The dead area** is covered in black, so nothing distracting shows behind the crack.
- **It remembers.** Your box is saved, and the app starts with Windows.

## Install

You need Windows 10 or 11. There is nothing else to download, because the app is built on your PC with the C# compiler that comes with Windows.

1. Click **Code**, then **Download ZIP**, and extract the whole zip.
2. Double-click `install.bat`. Windows may warn you about an unknown file, because it isn't signed. You can open it in Notepad and read it first.
3. Your screens go dark. On the broken one, drag a box over the part that still works.
4. Press **Enter** to save.

To update, run the new `install.bat`. It replaces the old version and keeps your box.

## Use

Right-click the tray icon to redraw the box, pull stray windows out of the dead area, turn off the fullscreen or mouse part, stop it starting with Windows, or quit. **Ctrl+Alt+B** turns it off and on.

## Uninstall

1. Right-click the tray icon and untick **Start with Windows**.
2. Right-click it again and choose **Quit**.
3. Delete the folder `%LOCALAPPDATA%\LiquidScreen`. You can paste that into the File Explorer address bar to find it.

## How it works

It is written in C# with Windows Forms and calls the Windows API directly. It uses no outside packages.

- **Maximized windows:** black strips cover the dead area. Each one is registered with Windows as an app bar, the same way the taskbar reserves its space, so Windows keeps maximized windows out by itself.
- **Fullscreen windows:** these ignore reserved space, so the app listens for windows that open, move or come to the front, and also checks every half second. When one covers the whole broken monitor, it gets resized to fit the box.
- **Browsers:** a browser playing fullscreen video can override another program's resize. The app uses a flag (`SWP_NOSENDCHANGING`) that skips asking the window first.
- **The mouse:** a low-level mouse hook sees each move before it happens. If the move would land in the dead area, the app puts the mouse on the other side instead. The hook runs on its own thread, so the mouse stays smooth when the rest of the app is busy.
- **Knowing when to stop:** if a window keeps forcing itself back to full size, the app leaves it alone for a few seconds instead of fighting it.
- **Finding the right monitor:** the box is saved as fractions of the screen along with the monitor's hardware ID, because names like `DISPLAY2` can swap after a restart.

| File | What's in it |
| --- | --- |
| `install.bat` | Builds the app, replaces any old version and starts it |
| `src/App.cs` | The tray icon, and the code that keeps windows inside the box |
| `src/Mouse.cs` | Makes the mouse jump over the dead area |
| `src/Bar.cs` | The black strips over the dead area |
| `src/Picker.cs` | The setup screen where you draw the box |
| `src/Monitor.cs` | Finds the connected monitors |
| `src/Config.cs` | Loads and saves your settings |
| `src/Native.cs` | Windows API declarations |

## Known limits

- It handles one broken monitor at a time.
- Games in *exclusive* fullscreen ignore it. Set them to borderless or windowed.
- Programs running as administrator may not shrink in fullscreen, and the mouse may not skip while one is in front.
- A fullscreen window can fill the whole screen for a moment before it shrinks.
- The taskbar on the broken monitor still runs under the crack. You can turn it off for that screen in the Windows taskbar settings.
- If you plug the monitor into a different port, you may need to draw the box again.

## Privacy

Nothing is sent anywhere. Settings stay in a text file on your PC. The troubleshooting log lists program names and window sizes, never window titles, and is only copied when you click it.

## How it was built

I came up with the idea, decided how it should work, and tested it on my own broken monitor. The code was written with AI coding tools (Claude). One example of how that went: the first version didn't hold YouTube fullscreen in Opera GX. I found and reported the problem, and the browser fix above came out of it.

## License

[MIT](LICENSE)

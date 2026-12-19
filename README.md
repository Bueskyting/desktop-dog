# Desktop Dog

A small dog that lives on your Windows desktop. Choose a corgi, a Labrador, a Rottweiler or Hachiko, a cream Akita.

![A corgi, a Labrador, a Rottweiler and an Akita, each standing, running, sitting, facing you, sleeping, celebrating and being carried, in different outfits](docs/dog.png)

## What it does

- **Wanders** along the bottom of your screen and across monitors, sits, naps and looks around.
- **Climbs** onto rows of desktop icons and the top edges of open windows, and rides along when you drag a window gently.
- **Plays:** pat it, pick it up, throw it, or throw a ball for it to fetch.
- **Reacts to your PC:** pants when the CPU is busy and names the app responsible, warns when memory is nearly full, and gets sleepy when the battery is low.
- **Reminds you** to take a break.
- **Takes out the trash:** right-click a file or folder and choose *Remove with ...*, and the dog carries it to the Recycle Bin.
- **Comes in four breeds:** switch any time under *Breed*; the name, bond and outfits stay.
- **Remembers you:** give it a name, and your bond unlocks outfits and a backflip.

Right-click the dog or its tray icon for all the options.

## Install

Download the installer from this repository's Releases page, if there is one, or build it yourself (see below).
It installs for the current user only and includes .NET. It needs 64-bit Windows 10 (1809 or later) or Windows 11.

The installer isn't signed, so Windows may show a "Windows protected your PC" warning.

## Build

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run -c Release
```

To make the installer you also need [Inno Setup 6](https://jrsoftware.org/isinfo.php):

```powershell
powershell -ExecutionPolicy Bypass -File build-installer.ps1 -Version 1.0.1
```

## What it touches on your PC

The app has no network code; nothing it sees leaves your computer.

- It reads the positions of desktop icons and open windows. It doesn't read window titles or contents, and only looks at icon names when you ask it to remove a file.
- It reads CPU, memory and battery levels, how long you've been idle, and process names to find the busiest app.
- It adds *Remove with ...* to the right-click menu of files and folders, under `HKCU\Software\Classes`. Turn it off with *Offer to remove files* in the dog's menu.
- It starts with Windows only if you choose that.
- Settings and the dog's memory are stored in `%APPDATA%\DesktopDog`.

Files are sent to the Recycle Bin only when the dog reaches it, so picking the dog up on the way cancels the job. It refuses drives, Windows files and important folders.

## Finding your way around the code

| File | What's in it |
|---|---|
| `DogBrain.cs` | What the dog decides to do, and its physics |
| `Pose.cs`, `DogArt.cs` | Animation, and the drawing, which is all code |
| `Coat.cs` | What makes each breed look different; add new ones here |
| `DogWindow.cs`, `DogView.cs` | Putting the dog on screen |
| `DogApp.cs` | PC reactions, reminders and the menu |
| `Memory.cs` | Name, bond and unlocks |
| `DesktopIcons.cs`, `OpenWindows.cs` | Finding things to climb on |
| `TrashErrands.cs`, `Recycler.cs`, `FileMenu.cs` | Removing files |

`DesktopDog.exe --preview poses.png` saves a picture of every pose, which is handy when changing the drawing.

## License

[MIT](LICENSE)

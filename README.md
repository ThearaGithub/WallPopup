# WallPopup

A tiny frosted popup that shows every image in `Pictures\Wallpapers` and sets the one you pick.

One 20 KB exe, no installer, no runtime to install. It borrows .NET Framework 4.8, which ships with
Windows.

![WallPopup's frosted strip of wallpaper thumbnails](Preview.png)

## What it does

- Opens centred on screen as a single horizontal strip, one thumbnail per image in the folder.
  It shows five at a time on a 1080p screen, fewer if the screen is narrow, and scrolls sideways to
  reach the rest.
- Background is the screen behind it, blurred and tinted, so it reads as a frosted panel.
- Click a thumbnail, or move the selection and press Enter, to apply it as a filled wallpaper.
- Esc or clicking outside closes it with no change.
- Thumbnails are cached, so the second open is instant.

## Motion

- Opens with a short fade and a 12 px rise, eased out, 150 ms.
- The strip slides sideways when the selection leaves the visible tiles, 130 ms, clipped to the
  strip area.
- Closes with a 110 ms fade and a slight fall.
- Applying a wallpaper zooms the chosen thumbnail up to fill the screen (330 ms), then fades the
  overlay away (210 ms) to reveal the new wallpaper. The popup steps aside as the zoom starts, and
  the animation window sits at the bottom of the z-order: above the wallpaper, below your apps. It
  never takes focus, so you can keep using whatever window is open while it plays.
- The selected tile carries a soft accent glow.

There is no timer running while the panel is open. Animation stops as soon as it lands, so idle cost
is zero.

## Keys

| Key | Action |
| --- | --- |
| Left / Right or Up / Down | Move selection along the strip |
| Enter | Apply wallpaper and close |
| Esc | Close, no change |
| Two-finger horizontal swipe, Shift + wheel, wheel | Scroll the strip |
| PageUp / PageDown | Skip six items |
| Letters, digits, space, `-`, `_` | Filter by filename |
| Backspace | Delete one filter character |

Clicking a thumbnail applies it. Clicking outside the panel closes it.

## Files

```
src/WallPopup.cs        the whole app, one file
build.ps1               compiles it with the .NET Framework compiler
WallPopup.exe           built output (not tracked, see Releases)
```

## Build

```powershell
.\build.ps1
```

Uses `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`. No Visual Studio, MSBuild or NuGet.

## Hotkey

Windows only assigns a shortcut hotkey to shortcuts that live on the Desktop or in the Start Menu,
so keep the `.lnk` on the Desktop and point it at the exe:

```powershell
$sh = New-Object -ComObject WScript.Shell
$s = $sh.CreateShortcut("$env:USERPROFILE\Desktop\Wallpapers.lnk")
$s.TargetPath = "C:\path\to\WallPopup.exe"
$s.Hotkey = "Ctrl+Alt+W"
$s.Save()
```

A shortcut inside a subfolder of the Desktop does not register the hotkey.

## Wallpaper folder

Hardcoded to `%USERPROFILE%\Pictures\Wallpapers`, searched recursively. Supported: `.jpg`, `.jpeg`,
`.png`, `.bmp`, `.gif`.

## Uninstall

Delete the exe, the shortcut, and `%LOCALAPPDATA%\WallPopup` (thumbnail cache, regenerated at will).

## Performance

Measured on a 1920x1080 desktop, .NET Framework 4.8, warm start:

```
window visible        about 200 ms after launch
fully drawn           immediately after, text and thumbnails are in the first paint
frosted background    about 40 ms later, grabbed on a worker thread
memory                about 25 MB private while open, most of it the .NET runtime, 0 when closed
```

Text is drawn with GDI rather than GDI+. That is deliberate: creating a GDI+ `Font` costs over a
second on a machine with a large font library, because it enumerates every installed font once per
process. GDI has no such cost, so the first paint is immediate.

The first launch after a rebuild takes longer, usually under a second, because the antivirus scans
the fresh binary once.

## Antivirus

Small unsigned .NET exes get flagged by heuristic engines. Expect a handful of hits on VirusTotal
while Microsoft Defender, and every engine that actually runs the file, report it clean.

Why it happens:

- no code signing certificate (an OV certificate costs a few hundred a year)
- the program touches three things heuristics dislike: it reads the screen (`CopyFromScreen` for
  the frosted background), it writes the wallpaper registry values, and it is tiny and unpadded
- engines that flag by reputation have never seen the file before

What can be checked instead of trusting a score:

```powershell
Get-FileHash .\WallPopup.exe -Algorithm SHA256
```

The hash of every release asset is published in the release notes. If yours matches, the file is
the one built from `src/WallPopup.cs` in this repository.

False positives can be reported to Microsoft at
<https://www.microsoft.com/en-us/wdsi/filesubmission>, and to individual vendors from the
VirusTotal report page ("Submit to vendor" under each detection).

## Notes

- Applying sets the wallpaper style to fill (`WallpaperStyle = 10`) because that is the only style
  the picker offers.
- The frosted background is a screenshot of the desktop taken when the popup opens, blurred and
  tinted. It is frozen, not live.
- Right-to-left layouts and vertical taskbars are not handled.

## License

MIT. See [LICENSE](LICENSE).

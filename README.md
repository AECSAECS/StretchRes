# StretchRes

Create custom resolutions and set GPU scaling (full screen / aspect / centered / integer) on
AMD and NVIDIA GPUs. It's meant for stretched resolutions in games, for example 1440x1080 on a 1080p panel.

- `bin\StretchRes.exe`: GUI. The top card shows the desktop's current resolution, with a **Native** button to go back.
  Below it, **Resolutions** lists native plus every custom resolution you added: click one to switch the desktop to it
  instantly (stretched, for games that run borderless), or use the bin icon to delete it. **Add** creates a new one from
  width x height, and **Scaling** picks Stretched / Black bars / Centered / Integer. Click the footer to pick another display.
  Desktop switches are not saved, so a restart or sign-out also returns to native.
- `bin\StretchResCli.exe`: command line, good for per-game shortcuts

## How it works

| | AMD (Adrenalin) | NVIDIA (GeForce) | Other / fallback |
|---|---|---|---|
| Custom resolution | ADLX `IADLXDisplayCustomResolution` (CVT-RB timings) | NVAPI `TryCustomDisplay` + `SaveCustomDisplay` (driver-computed CVT-RB) | none |
| Full / aspect / centered | ADLX GPU scaling + scaling mode | NVAPI `SetDisplayConfig` ("Force GPU" modes) | Windows CCD `SetDisplayConfig` scaling |
| Integer scaling | ADLX integer scaling | NVAPI `NV_SCALING_GPU_INTEGER_ASPECT_SCALING` (Turing and newer) | none |
| Desktop mode switch | `ChangeDisplaySettingsEx` | same | same |

The app icon is `assets\StretchRes.ico` (regenerate it with `.\tools\make-icon.ps1`).
It needs no SDK or install. The driver DLLs (`amdadlx64.dll`, `nvapi64.dll`) are loaded at runtime.
Rebuild with `.\build.ps1`, which uses the C# compiler that ships with Windows.

## CLI examples

```
StretchResCli list
StretchResCli stretch 1440 1080          # add custom res (if needed) + full-screen scaling + switch
StretchResCli scale integer
StretchResCli set 1920 1080 240          # back to native
StretchResCli remove 1440 1080 240
StretchResCli --display 1 scale full
```

## Notes

- In-game, choose the custom resolution with **exclusive fullscreen**. Borderless windowed uses the desktop resolution,
  so for borderless-only games click the resolution in the app's **Resolutions** list (or run `StretchResCli set 1440 1080 240`) before starting the game.
- AMD: the driver refuses high-refresh custom timings (tested: 240 Hz rejected on an RX 7800 XT). The tool falls back to a
  60 Hz custom mode. With GPU scaling on, the driver then offers that resolution at every refresh rate the panel supports.
  The panel still receives native 1080p@240.
- AMD: integer scaling and scaling mode only work while GPU scaling is on. The tool turns it on for you.
- Picking a resolution in the GUI menu switches instantly. Pick native from the same menu to go back.

<p align="center">
  <img src="assets/onyxaim.png" width="128" alt="OnyxAim logo">
</p>

<h1 align="center">OnyxAim</h1>

Free and open source precision macro for games. Clean dark interface with no license key, no activation, and no tracking.

![OnyxAim](docs/screenshots/os_main.png)

## Features

- 10 pages: Configuration, Profiles, Macro, Mouse, Crosshair, Hotkey, Optimizer, Device, Settings, and Info.
- Every macro feature is unlocked: category, weapon, action delay, mouse sensitivity/drag, scope delay, profiles, hotkeys, crosshair, optimizer, and device mode.
- Settings are saved to `onyxaim.json` and the `Profiles` folder next to the app.
- No key, no device binding, no license data.
- No connection to the old servers: the update check is disabled.

| Info | Macro |
| --- | --- |
| ![Info](docs/screenshots/os_info.png) | ![Macro](docs/screenshots/skin_macro.png) |

## Download & usage

1. Download `OnyxAim-v1.0.0.zip` from the **Releases** page.
2. Extract it to a permanent folder, then run `OnyxAim.exe` as Administrator (UAC).
3. The app opens straight away. There is no key to enter.

## Open source status

This version is a rebrand and restyle of a third-party binary. Its macro engine is untouched; what changed is the identity, the look, and the removal of the license/HWID system:

- Startup no longer calls the license gate. `ct(bool)` now only sets the status to "OPEN SOURCE" and starts the visual customisation.
- The License / Hardware ID / Copy HWID card on the Info page is removed at runtime; the Help and About cards move up to fill the space.
- The "Report bug / miss" button in the Help card is also removed, leaving only the hotkey guide button.
- The old offline license project (`OnyxAim.License.Core`, activation form, keygen) is no longer used and is not part of this repository.
- UI text mentioning license/HWID was replaced; the "Info & license" string became "Info & Open Source".
- Internal field names `hwid` / `expectedHwid` still exist in the DLL metadata because the diagnostics code uses them, but they are not shown as menus.

## Repository layout

```
src/Patcher/            dnlib tool that patches the main DLL and runtime string table
src/OnyxAim.License/    Runtime helper: startup, top command deck, control skin
assets/                 Icon, logo, and BACA-SAYA.txt
tools/build.py          Build + patch + assemble from the base files
tools/make_icon.py      Icon/logo generator (requires Pillow)
docs/screenshots/       Screenshots
```

## Build from source

Requirements: Windows, .NET SDK 9, Python 3, and your own copy of the third-party base files (not included in this repository). The required file names are listed in `REQUIRED` in `tools/build.py`; put those files together with the runtime and language folders into `vendor/`.

Then run:

```powershell
py -3 tools\build.py
```

The result is written to `dist/OnyxAim`. Add `--test` to skip the Administrator check while testing the UI, or `--vendor <folder>` to use a different base folder.

## How it works

- **Patcher** (`src/Patcher/Program.cs`) uses dnlib to replace assembly metadata, the logo resource, the `Color.FromArgb` colour map, the body of `ct(bool)`, the update check `Y()`, the `OnPaint` methods of `FlatButton`/`Dropdown`/`CardPanel`, and the encrypted string table in `GSafeObfuscate.Runtime.dll`.
- **OnyxAim.License** is called from the patched methods:
  - `Gate.Boot()` starts the timer that applies the dark title bar and layout.
  - `LayoutCustomizer` turns the left sidebar into a 5 x 2 top command deck.
  - `Skin` repaints buttons, dropdowns, and cards; `ControlSkin` adds summary tiles, input frames, and removes the License card on the Info page.
- The original animation state (hover/press/open) is read via reflection, so the existing timers and behaviour keep working.

## Limitations

- `OnyxAim.exe` is not code-signed yet, so SmartScreen may warn on first launch.
- Launching the release build without the Administrator bypass has not been tested automatically because it needs UAC approval; the tested build is `--test`, which is identical except for the admin check.
- The macro features have not been tested interactively in-game in this repository.
- The official release build also runs `rcedit` for the exe/DLL icon and version info; `build.py` does not do that step yet.

## License

- The source code in this repository (patcher, runtime helper, tools, original assets) is [MIT](LICENSE).
- The third-party base binaries bundled in the release package remain the property of their respective owners and are not relicensed here; building from source therefore requires base files that you provide yourself in `vendor/`.
- Make sure you have the right to use and redistribute those base files before distributing builds.

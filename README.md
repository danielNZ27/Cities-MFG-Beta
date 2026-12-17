# Cities MFG

**Experimental NVIDIA DLSS Frame Generation support for *Cities: Skylines II***

Cities MFG adds NVIDIA frame generation to improve camera smoothness while exploring a city. It does not speed up the simulation or improve underlying game performance.

![Cities MFG thumbnail](Properties/Thumbnail.png)

> [!WARNING]
> This is an experimental community-created mod. It is not affiliated with, endorsed by, or supported by NVIDIA or Paradox Interactive.

## Features

- NVIDIA DLSS Frame Generation with fixed or automatic pacing
- NVIDIA Reflex Low Latency support
- RTX 40-series 2x frame generation
- RTX 50-series fixed multipliers and driver-supported automatic mode
- Configurable road-name visibility while the camera moves
- Optional steady-motion pacing for fixed multipliers
- In-game diagnostics for FPS, frame time, hitches, bridge status, and road-name capture
- Confirmed installation and removal of native components
- Safe handling of conflicting or modified files

## Requirements

- Windows
- *Cities: Skylines II* version 1.7 or later
- Compatible NVIDIA graphics hardware
- NVIDIA driver support for DLSS Frame Generation
- DirectX 11
- Borderless or windowed mode
- HDR disabled

| Graphics hardware | Available mode |
| --- | --- |
| RTX 40 series | Fixed 2x |
| RTX 50 series | Automatic, where supported, or fixed 2x through the maximum supported multiplier |
| Other NVIDIA GPUs | Only if NVIDIA reports frame-generation support |
| AMD or Intel GPUs | Not supported |

## Installation

### Paradox Mods

1. Subscribe to and enable **Cities MFG** in a single playset.
2. Launch the game.
3. If prompted, select **Set up Cities MFG** from the main menu and confirm.
4. The game closes to install the native components.
5. Reopen the game manually if it does not relaunch automatically.
6. Open **Options > Cities MFG > General** and confirm that **Component status** says **Installed**.

### Manual installation

1. Download `CitiesMFG.zip` or build the project.
2. Copy the complete `CitiesMFG` folder from the archive's `Mods` directory into the game's local `Mods` folder.
3. Keep `CitiesMFG.mjs` and the `Components` directory together.
4. Launch the game and complete setup through **Set up Cities MFG** or **Options > Cities MFG > Advanced**.

> [!IMPORTANT]
> Disable NVIDIA Smooth Motion for `Cities2.exe` before launching the game. Running another frame generator and Cities MFG at the same time can cause choppy movement.

## Quick setup

1. Disable HDR and use DirectX 11 with borderless or windowed mode.
2. Turn off NVIDIA Smooth Motion for the game.
3. Open **Options > Cities MFG**.
4. In **General**, enable **DLSS Frame Generation**.
5. Choose a fixed multiplier, or enable **Automatically adjust frame generation** on a supported RTX 50-series GPU.
6. Load a city and allow the frame-rate reading a few seconds to settle.

### Recommended starting points

- RTX 40 series: fixed 2x
- RTX 50 series: 120 FPS automatic target, or fixed 2x
- Displays below 120 Hz: choose a target at or below the refresh rate
- **Prefer steadier motion:** try it only with fixed mode
- Road names: **Always visible**, **Fade while moving**, or **Hide**

## Settings

| Setting | Description |
| --- | --- |
| Frame multiplier | Fixed number of frames presented for each rendered frame. 2x is the quickest; higher values may introduce artifacts. |
| Automatically adjust frame generation | Lets NVIDIA vary the multiplier to approach a target FPS. The target includes generated frames. |
| Target frame rate | Automatic-mode target from 30 to 500 FPS. |
| Base FPS limit | Optional fixed-mode render limit. 0 matches the display; 60 FPS base with 2x targets 120 FPS. |
| Prefer steadier motion | Adjusts the fixed-mode base limit for more consistent timing. Peak FPS may decrease. |
| Road names | Keeps names visible, fades them during camera motion, or hides them during frame generation. |
| NVIDIA Reflex Boost | Keeps the GPU clocked higher for Reflex low-latency operation. It may increase heat and power use. |

## Diagnostics

The **Diagnostics** page shows:

- Graphics device and supported frame-generation modes
- Render and output resolution
- Base and presented FPS
- Frame-time median, P95, and peak
- 1% low before DLSS
- Slow-frame count
- Road-name capture status
- NVIDIA status and measured present count

A measured multiplier near 1x can mean that few or no generated frames are being presented, even if the NVIDIA status code is reported as successful.

## Removal

1. Save your city.
2. Open **Options > Cities MFG > Advanced**.
3. Select **Remove components** and confirm.
4. Reopen the game if it does not relaunch automatically.
5. Confirm that **Component status** no longer reports the components as installed.
6. Disable or unsubscribe from the mod normally.

The remover preserves logs and settings and does not delete unrelated or modified files.

## Troubleshooting

### Frame-generation control is missing

- Update the NVIDIA driver.
- Confirm that the GPU and display are supported.
- Enable hardware-accelerated GPU scheduling in Windows.
- Restart the game and recheck component status.

### The game does not start

- Close the game completely.
- Remove only the unchanged Cities MFG `dxgi.dll` and unchanged `CitiesMFG` folder beside `Cities2.exe`.
- Do not remove a different graphics mod's DXGI proxy.
- Reopen the game and use **Install or repair components**.

### Setup does not finish

- Close the game and reopen it manually.
- Check **Component status** under **Options > Cities MFG > General**.
- Resolve any permissions or conflicting-file message, then retry installation or removal.
- Save your city before changing components.

### Motion is uneven or artifacts appear

- Start with fixed 2x.
- Disable NVIDIA Smooth Motion.
- Leave HDR and forced DX12 off.
- Try **Prefer steadier motion** with fixed mode.
- Reduce the fixed multiplier or return to the original renderer.

## How it works

Cities MFG connects the Cities: Skylines II HDRP player loop to NVIDIA Streamline:

- A custom HDRP pass captures the rendered scene after world-space road labels are drawn.
- A DXGI bridge presents the Unity composition buffer.
- NVIDIA Streamline and DLSS Frame Generation run in a separate D3D12 flip chain.
- Reflex Low Latency and pacing keep game-frame timing connected to presentation.
- A managed C# mod exposes settings, diagnostics, installation, and removal controls.

The native bridge is installed beside `Cities2.exe` as `dxgi.dll` and a `CitiesMFG` runtime folder. Use only one DXGI proxy at a time.

## Building

From the repository root, the project requires:

- CS II code-mod toolchain
- .NET Framework 4.8 targeting pack
- .NET SDK
- Visual Studio MSVC x64 tools
- Windows SDK
- FXC shader compiler

Set the `CSII_TOOLPATH` user environment variable, then run:

```powershell
.\scripts\BuildNative.ps1
dotnet build Mod\CitiesMFG.csproj -c Release
.\scripts\TestSettings.ps1
.\scripts\TestComponents.ps1
node Test\Menu.test.js
```

Synthetic tests:

```powershell
.\out\CitiesMFGTest.exe --limit-2x
.\out\CitiesMFGTest.exe
.\out\CitiesMFGTest.exe visible
```

The visible test requires actual interpolation and a focused D3D11 window. It cannot validate the game's motion vectors or visual quality by itself.

## References

- [NVIDIA DLSS Frame Generation programming guide](https://github.com/NVIDIA-RTX/Streamline/blob/v2.14.16/docs/ProgrammingGuideDLSS_G.md)
- [NVIDIA Reflex programming guide](https://github.com/NVIDIA-RTX/Streamline/blob/v2.14.16/docs/ProgrammingGuideReflex.md)

## Disclaimer

This is an independent experimental mod. NVIDIA and Paradox Interactive do not certify or support it. DLSS Frame Generation can introduce visual artifacts, latency, stutter, or instability depending on hardware, settings, city size, and gameplay state.

This mod was created with the assistance of AI.

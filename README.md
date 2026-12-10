# YALCY Stage Tour Link

A [MelonLoader](https://github.com/LavaGang/MelonLoader) mod for **Stage Tour**. It sends the venue lighting of the song you are playing to [YALCY](https://github.com/YARC-Official/YALCY), so your real lights follow the show: Stage Kits, DMX, Govee, LIFX, Windows Dynamic Lighting and anything else YALCY drives.

It speaks YARG's lighting protocol, so YALCY needs no changes. Point it at YALCY's YARG input (UDP port 36107).

> **Offline modes only.** Using mods in online modes may break Stage Tour's terms. The mod only reads the game. It changes nothing, and it does not decrypt or copy any game content.

## Install

1. Download `YALCYStageTourLink-vX.Y.Z.zip` from [Releases](https://github.com/swiiftex/YALCYStageTourLink/releases).
2. Open the Stage Tour game folder: in Steam, right-click **Stage Tour > Manage > Browse local files**.
3. Extract the zip into that folder, so that `Install-YALCYStageTour.bat` sits next to `StageTour.exe`.
4. Run `Install-YALCYStageTour.bat`.
   - It installs MelonLoader v0.7.3 if you don't have it. It downloads it from MelonLoader's GitHub releases and checks the file's SHA-256 before extracting it.
   - It then moves the mod into `Mods\`.
5. Open YALCY, then start Stage Tour. The first start with MelonLoader takes a minute or two while it prepares the game.

You can also drop just the `.bat` into the game folder. It then downloads the latest mod from this repository's releases.

Run the `.bat` again to update the mod, remove it, or remove it together with MelonLoader. MelonLoader is kept if other mods still use it.

## What it sends

| Stage Tour | YALCY |
|---|---|
| Lighting events (`pop_verse`, `metal_chorus`, `harmonious_1`, `off`, …) | Lighting cue (table below) |
| Chart beat lines and bar lines | Beats and measures |
| Tempo | BPM |
| Smoke machine / lasers | Bonus effect (smoke also turns fog on for 8 s) |
| Song intro, pause, results, menus | Intro cue, pause, score and menu scenes |

Preset names are a style and a song section. The built-in choices are:

| Preset | Cue |
|---|---|
| `neutral`, `neutral_verse`, `pop_verse` | Warm Automatic |
| `pop_chorus`, `rock_chorus` | Frenzy |
| `metal_chorus` | Dischord |
| `harmonious_*` | Harmony |
| `off` | Blackout Slow |
| `*_intro` / `*_outro` / `*_ending` | Intro / Flare Slow / Big Rock Ending |
| `*_bridge`, `*_solo` | Sweep, Searchlights, … by style |

Stage Tour's venue lights have no strobes, so the mod only sends a strobe for a preset whose name contains `strobe`.

## Settings

- **`UserData\MelonPreferences.cfg`**, section `[YALCYStageTour]`:
  - `Host` and `Port`: where YALCY is. The default is `127.0.0.1:36107`.
  - `LogBeats`: log the first beats of each song.
- **`UserData\YALCYStageTour\cues.txt`**: choose your own cue for any preset, one per line, such as `metal_chorus = Stomp`.
- **`UserData\YALCYStageTour\seen.txt`**: lists every preset and venue trigger the mod has met, with the cue it chose.
- **The MelonLoader log** (`MelonLoader\Latest.log`) records, for each song:
  - the lighting events found,
  - a tempo check,
  - and, at the end, how many beats and effects were sent.

## Building

You need the .NET SDK (8 or later, with the .NET 6 targeting pack restored from NuGet). You also need Stage Tour with MelonLoader installed and started once, so that `MelonLoader\Il2CppAssemblies` exists. Those generated game assemblies are not in this repository.

```powershell
.\build.ps1            # tests, builds and packages dist\YALCYStageTourLink-vX.Y.Z.zip
.\build.ps1 -Install   # also copies the mod into the game's Mods folder
```

Pass `-Game "<path>"` if Stage Tour is not in the default Steam library.

After a Stage Tour update, start the game once so that MelonLoader regenerates its assemblies, then rebuild.

The tests (`tests\`) cover the cue choices and the packets. They need neither the game nor MelonLoader.

## How it works

- A Harmony postfix on the venue controller's per-frame update finds the running venue.
- The song chart's lighting and venue-trigger lists are copied straight from IL2CPP memory, and only read.
- From then on, every frame does the following:
  - The chart time picks the current lighting event.
  - The chart's beat map gives beats, bars and tempo.
  - A YARG datagram (version 5, 51 bytes) goes to YALCY whenever something changes, and four times a second regardless.

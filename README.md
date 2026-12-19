# SHVLCHCK_VSYNTHEDTR

A desktop editor for speech-synthesis voices, built with MonoGame (DesktopGL), .NET 11 and C# 15. Create and tweak **babble** voices (one short sound per letter) and **formant** voices (robotic but understandable speech), hear them as you drag the sliders, and export a versioned `voices.json` that a game engine loads.

Style, layout and tooling follow [SHVLCHCK_SNDTRKEDTR](../SHVLCHCK_SNDTRKEDTR). The synthesizers are a standalone copy of the babble and formant work from Dungine; this repository does not depend on it.

## Layout

| Project | What it does |
|---|---|
| `SHVLCHCK.Voice.Core` | Voice profile, voice bank, the `voices.json` format. BCL only. |
| `SHVLCHCK.Voice.Synth` | Babble and formant synthesizers, letter-to-sound rules, pronunciation dictionary. BCL only. |
| `SHVLCHCK.Voice.Export` | Renders lines, writes WAV, `voices.json` and `.vsyn` packs. |
| `SHVLCHCK.Voice.Editor` | The MonoGame and Dear ImGui editor. |

## Build and run

```sh
dotnet build SHVLCHCK.Voice.slnx -c Release
dotnet run --project src/SHVLCHCK.Voice.Editor
dotnet test --solution SHVLCHCK.Voice.slnx
```

## Using it

- **VOICE**: pick a voice, change any setting, press Speak (F5). Releasing a slider speaks the preview line again if "Speak on change" is on. Randomize and New seed explore new characters; Undo and Redo (Cmd/Ctrl+Z, Y) step through every change.
- **WORDS**: hand-written pronunciations for formant voices.
- **FILES**: save and open projects (`.SHVLCHCK_VSYN_project`), set the bank's sample rate and volume, export `voices.json`, a `.vsyn` pack (zip with `voices.json`, a WAV per voice and a README) or a WAV of the preview line. Unsaved work is autosaved to `autosave/` and offered back after a crash.

See [docs/man/05-game-integration.md](docs/man/05-game-integration.md) for the file format.

Licensed under Apache 2.0. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

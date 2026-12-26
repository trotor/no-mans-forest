# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

No Man's Forest is a real-time WW2 squad tactics game: a deterministic C# simulation with a Godot 4 (.NET) front end.
`README.md` has the controls, the launch options, and the formats for missions, campaigns, weapons, maps, art and sound.

## Commands

Needs the .NET 10 SDK and Godot 4.7 .NET (`godot-mono` on the PATH, or set `GODOT` to the executable).

```bash
dotnet build NoMansForest.slnx
tools/test.sh                                              # only the tests the changes can affect, side by side; also: main, --all, --list
dotnet test NoMansForest.slnx                                                     # about 1,600 tests, about 20 s
dotnet test src/Nmf.Sim.Tests --filter "FullyQualifiedName~PathfinderTests"       # one class (or a method name)

# Python tools, from the repo root (pip install pillow numpy scipy soundfile pyyaml)
python3 -m unittest discover -s tools/mapgen/tests -t .    # also tools/art/tests, tools/audio/tests

tools/run_game.sh                                          # builds, then opens the start page
tools/run_game.sh -- --mission=iskuosasto --lang=fi        # straight into a mission

# A picture without a window (Mac): never takes the focus from the user. Build first; devices: iphone-se, iphone, iphone-max, ipad, ipad-pro
tools/picture.py /tmp/a.png --device iphone -- --mission=iskuosasto --touch-do=wait:1/shot
tools/picture.py /tmp/b.png --window 1280x800 -- --mission=iskuosasto --demo=attack --screenshot-at=30

# Headless: map check and balance probes
dotnet run --project src/Nmf.Cli -- map-info content/core/maps/karhumaki.tmx
dotnet run --project src/Nmf.Cli -- probe-attack --mission iskuosasto --seeds 8   # --vary, --trace <seed>, --tactic <id>
dotnet run --project src/Nmf.Cli -- probe-rescue --mission hylky --seeds 8
```

Tests with wall-clock limits use `TimingCollection.Budget`; `NMF_TIMING_FACTOR=4` stretches the limits on a slow machine
(CI does this). Mark such a test `[Trait("Category", "Timing")]`: `tools/test.sh` leaves it out when the computer is busy. Pushing a `v*` tag builds the Windows, macOS and Linux releases.

How much to test: finish a batch of changes, then run `tools/test.sh` once, with a picture or two of what changed on the
screen, taken with `tools/picture.py` (`run_game.sh` opens a window and takes the focus: only for playing). The balance
probes only when a mission or the combat rules changed. CI runs everything for a pull request.

## Architecture

Dependencies go one way: `Nmf.Sim` ← `Nmf.Content` ← `Nmf.Client` ← `Nmf.Game`. `Nmf.Cli` uses Content and Sim only.

- **Nmf.Sim**: all rules, no engine and no file access.
- **Nmf.Content**: loads TMX maps and YAML into Sim types. Loaders validate everything and name the file and field at fault.
- **Nmf.Client**: engine-free presentation logic (clicks, selection, order queue, fog, HUD texts, effects, audio
  choices, campaign, saves). Decisions belong here, where they are unit tested.
- **Nmf.Game**: a thin Godot layer for drawing and input, without tests. `GameRoot` is the scene root and also handles
  the menu, launching, saving and command-line options. The battle has two views on one base (`BattleHud`): `Hud` for the
  mouse and `TouchHud` for iPhone and iPad; the other screens are shared and built on `Sheet`. Touch mode is measured in
  points; try it with `--touch-points=844x390 --safe=47,0,47,21` and script it with `--touch-do=` (`TouchScript`).
- iOS is compiled ahead of time (NativeAOT): no reflection. A new YAML list or dictionary type goes into `YamlTypes`, a
  new saved type into `SaveJson.cs`; `tools/aot-check` finds what is missing, and `tools/iphone.sh` runs it first.

The libraries target net8.0, as Godot needs; the tests and the CLI target net10.0. Warnings are errors everywhere
except in `Nmf.Game`.

### Simulation and determinism

The same seed and orders must give the same game. Replays, saves and the balance probes all depend on it.

- `Simulation.Submit(side, order)` is the only input and the events returned by `Step()` the only output. `Step()` runs
  its systems in a fixed order; vision, planned attacks and `SoldierBrain` run only every `VisionRules.IntervalTicks`.
- Simulation state and rules use integers only: positions in centimetres (`Vec2`), 1 m cells, 20 ticks a second.
  All randomness comes from `sim.Rng`. Iterate in a fixed order, with ties broken by unit id.
- **New simulation state must be added to `StateHash`.**
- The enemy commander, patrols, search parties and mission events also act through orders. `Scenario.Tick()` runs the
  scripted behaviours before each `Sim.Step()`.
- `GameSession.StepOnce` is the full game step: `Scenario.Tick` → `Sim.Step` → `MissionTracker.Update` →
  `MissionEvents.Tick`. Code that runs a mission without `GameSession` has to do the same.
- `MissionVariation.Roll` draws a mission's variation from the seed before the simulation starts, giving an ordinary
  `MissionSpec`.

### Saves

A save (`SavedGame`) holds the seed and the player's own orders, not the state. Loading replays the mission from the
start and compares `StateHash`. So:

- Changing rules or mission content makes old saves unusable; the game says so instead of opening them.
- Only the player's orders are stored. Scripted orders are given again during the replay.
- `OrderQueue` (Shift queues) is client-side and unknown to the simulation. A new `OrderGroup` field must also go into
  `SavedQueue`.

### What the player may know

Drawing, sounds and texts must not reveal more than the player's men see or hear. Go through
`GameSession.IsShownToPlayer`, `Knowledge` and the fog instead of reading enemy units directly.

## Conventions

- Each feature has a design document in `docs/superpowers/specs/` (in Finnish), and code comments refer to it as
  `spec 2026-10-10-tactics-design §4`. The backlog is the "Työlista" section of `2026-10-09-roadmap-epics.md`.
- New behaviour starts with a failing test. Tunable combat numbers are in `src/Nmf.Sim/Combat/CombatRules.cs`.
- Player-facing text is always written in both English and Finnish. The README has an English and a Finnish part;
  update both, and `ControlsHelp` when controls change.
- Everything in `content/` must load: `CoreContentTests` and the mission tests read the shipped files.
- Godot creates a `.cs.uid` file for each new script in `src/Nmf.Game`; commit it with the script.
- Missions with `debug: true` are test scenes, listed in the menu only with `--debug`. `testikentta` is the quickest one
  for trying things at close range.
- Everything on the battlefield is modelled in `tools/art/solid.py` (lit from the north-west), the faces and the start page are SVG
  rendered by Chrome. The interface's plates, paper and signs are drawn in `Look.cs` and `Glyphs.cs`, not pictures.
- `content/core/art` and the real-terrain maps are generated by `tools/art` and `tools/mapgen`: change the generator
  rather than its output. Sounds come in through `tools/audio`, which records their licences in `SOURCES.md`.

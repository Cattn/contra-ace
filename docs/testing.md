# Testing

| Emulator | Result |
|---|---|
| BizHawk 2.11.1 (NesHawk and SubNESHawk) | reaches the ending on frame 9,016 and plays through the credits |
| Mesen 2.1.1 | the same run goes out of sync in Stage 1. A second run made for Mesen reaches the ending on frame 4,565 and plays through the credits |
| FCEUX | goes out of sync in Stage 1 |

It hasn't been tested on a console.

## Settings

- Contra (USA). SHA-1 of the ROM without its header: `979494E7869AC7AB4815FDBD1DC99F893F713FBF`.
- Two normal controllers. The run is a two-player game and uses the 30-life code.
- Work RAM at power-on is BizHawk's default: `00 00 00 00 FF FF FF FF`, repeating. Mesen has no setting for that, so `verify/mesen_run.lua` writes it before the first instruction.
- In Mesen, random power-on state and random CPU/PPU alignment were off.

## Power-on memory

It makes no difference. In BizHawk the run ends the same way with the default pattern, with all `$00` and with all `$FF`.

## Power-on timing

On a console, the CPU and the picture chip don't start with the same offset every time. Out of 24 offsets tried in the emulator in `emu/`, the run in `movie/stage1_ending.txt` reaches the ending on **0**. It only works with BizHawk's own start. At the other offsets it is already out of sync before the boss.

The run for Mesen works on 1 of 24, and that one is Mesen's own start.

So neither file should be expected to work on a real console. The glitch isn't tied to one offset, since it works from both emulators' starts, but each start needs its own inputs.

## Why one file doesn't work everywhere

- **The random number.** The game adds to it in a loop while it waits for the next frame, 12 cycles per turn. If one frame has a turn more or less, the number is different from then on, and enemies and shots change with it.
- **The controllers.** The game reads them until two reads agree. The drum samples can disturb a read, and then the game uses the buttons of the frame before.

Emulators differ by a few cycles in both, because they start the CPU at another point and handle the drum samples in slightly different ways.

The run for Mesen also stays in sync in BizHawk and gets to the ending mode on frame 4,565. But its code then returns through the picture chip's registers, where the two emulators read different bytes, and BizHawk freezes.

## Running the checks

Run these from the main folder. Put the ROM at `rom/contra.nes`, or set `CONTRA_ROM` to where it is.

```
cargo run --release --manifest-path emu/Cargo.toml --bin offsets -- movie/stage1_ending.txt 89312 24
cargo run --release --manifest-path emu/Cargo.toml --bin offsets -- movie/stage1_ending_mesen.txt 89312 24 mesen
```

This plays a run with the emulator's own start and at 24 offsets, and prints how each one went. `mesen` at the end uses Mesen's timing.

For BizHawk without a window (Windows, PowerShell 7), set `CONTRA_THIRD_PARTY` to a folder that has BizHawk's `dll` and `gamedb` folders in a folder called `bizhawk`:

```
pwsh -File verify/build.ps1
work/bizharness.exe movie/stage1_ending.bk2 --extra 15600 --every 1000 --out work/out
```

It reads the core and the settings from the movie file. `--ram 00` or `--ram FF` changes the power-on memory, and `--trace 9016` writes every instruction of that frame to `trace.txt`. `CONTRA_CSC` picks a different C# compiler.

For Mesen without a window, scripts need file access in its settings, and both controller ports a normal pad. The results go to `work/mesen.txt`, with a screenshot every 500 frames:

```
mkdir work -Force
$env:CONTRA_DIR = "$PWD"
Mesen.exe --testrunner --timeout=600 rom/contra.nes verify/mesen_run.lua
```

To make the movie files from `movie/stage1_ending.txt`:

```
cargo run --release --manifest-path emu/Cargo.toml --bin bizlog -- movie/stage1_ending.txt work/log.txt
python verify/mkmovies.py movie/stage1_ending.txt work/log.txt movie/stage1_ending
```

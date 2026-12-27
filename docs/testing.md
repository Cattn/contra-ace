# Testing

| Emulator | Result |
|---|---|
| BizHawk 2.11.1 (NesHawk and SubNESHawk) | reaches the ending on frame 4,322 and plays through the credits |
| Mesen 2.1.1 | same, with the same inputs |
| TriCNES | reaches the ending with [its own inputs](#tricnes) |
| FCEUX | goes out of sync at the start |

It hasn't been tested on a console.

## Settings

- Contra (USA). SHA-1 of the ROM without its header: `979494E7869AC7AB4815FDBD1DC99F893F713FBF`.
- Two normal controllers. The run is a two-player game and uses the 30-life code.
- Work RAM at power-on is BizHawk's default: `00 00 00 00 FF FF FF FF`, repeating. Mesen has no setting for that, so `verify/mesen_run.lua` writes it before the first instruction.
- In Mesen, random power-on state and random CPU/PPU alignment were off.

## Power-on memory

It makes no difference. In BizHawk the run ends the same way with the default pattern, with all `$00` and with all `$FF`.

## Power-on timing

On a console, the CPU and the picture chip don't start with the same offset every time. The run was tried at 24 offsets in the emulator in `emu/`, once with BizHawk's timing and once with Mesen's:

| Timing | Reaches the ending |
|---|---|
| BizHawk's own start | yes |
| 24 offsets with BizHawk's timing | **0** |
| Mesen's own start | yes |
| 24 offsets with Mesen's timing | **1**, which is Mesen's own start |

At the other offsets it goes out of sync. With BizHawk's timing it never reaches the boss there, with Mesen's it does at 10 of them, but the glitch doesn't happen. So it shouldn't be expected to work on a real console. The glitch isn't tied to one offset, since it works from both emulators' starts, but the inputs have to fit.

## Why it can go out of sync

- **The random number.** The game adds to it in a loop while it waits for the next frame, 12 cycles per turn. If one frame has a turn more or less, the number is different from then on, and enemies and shots change with it.
- **The controllers.** The game reads them until two reads agree. The drum samples can disturb a read, and then the game uses the buttons of the frame before.

BizHawk and Mesen differ by a few cycles in both, because they start the CPU at another point and handle the drum samples in slightly different ways. The random number is different in the two on nearly every frame. These inputs were chosen so that both get through anyway. On the frame of the glitch the number is `$90` in BizHawk and `$D0` in Mesen, and both work.

## Bus conflicts

When the game writes to the cartridge to change the bank, the ROM puts its own byte on the bus at the same time. Mesen combines the two with AND for this game. BizHawk and TriCNES take the written value as it is. I checked BizHawk and Mesen with 64 writes each, every value from 0 to 7 on a ROM byte from 0 to 7.

Normally that makes no difference, because the game always writes a value to a place that already holds it. In the glitch it does, see [how it works](how-it-works.md#6-the-two-jumps). The run ends the same way in both.

## TriCNES

`movie/stage1_ending_tricnes.txt` is a separate run with the same glitch, 4,606 frames long. The ending starts on frame 4,605. It is made for CPU power-on offsets 0 to 5 of TriCNES's 12. I played it there at offsets 0, 2 and 5, and it goes through the full credits at all three. 1, 3 and 4 I only ran in my own emulator.

## Running the checks

Run these from the main folder. Put the ROM at `rom/contra.nes`, or set `CONTRA_ROM` to where it is.

```
cargo run --release --manifest-path emu/Cargo.toml --bin offsets -- movie/stage1_ending.txt 89312 24
cargo run --release --manifest-path emu/Cargo.toml --bin offsets -- movie/stage1_ending.txt 89312 24 mesen
```

This plays the run with the emulator's own start and at 24 offsets, and prints how each one went. `mesen` at the end uses Mesen's timing.

For BizHawk without a window (Windows, PowerShell 7), set `CONTRA_THIRD_PARTY` to a folder that has BizHawk's `dll` and `gamedb` folders in a folder called `bizhawk`:

```
pwsh -File verify/build.ps1
work/bizharness.exe movie/stage1_ending.bk2 --extra 11000 --every 1000 --out work/out
```

It reads the core and the settings from the movie file. `--ram 00` or `--ram FF` changes the power-on memory, and `--trace 4322` writes every instruction of that frame to `trace.txt`. `CONTRA_CSC` picks a different C# compiler.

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

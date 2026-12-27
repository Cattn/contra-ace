# contra-ace

A TAS of Contra (USA) that jumps from the first boss straight to the ending. It gets there 1:11 after power-on, with only controller input. The current published two-player TAS is [8:37](https://tasvideos.org/4746M), on the Japanese version.

- [How it works](docs/how-it-works.md)
- [Testing](docs/testing.md)
- [Credits](docs/credits.md)

## Watch it

Use a Contra (USA) ROM and one of these:

- **BizHawk:** `movie/stage1_ending.bk2`, or `movie/stage1_ending_subneshawk.bk2` with the SubNESHawk core.
- **Mesen:** `verify/mesen_run.lua` plays the same inputs from `movie/stage1_ending.txt` and saves screenshots, see [testing](docs/testing.md#running-the-checks).

TriCNES needs its own inputs, they are in `movie/stage1_ending_tricnes.txt`, see [testing](docs/testing.md#tricnes).

There is no fm2, because the run goes out of sync in FCEUX.

At 1:11 the picture jumps from the boss to the ending. A few sprites from the fight stay on screen. The credits play in full, and then the game carries on with Stage 2.

Made by Cattn.

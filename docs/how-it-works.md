# How it works

## Simple version

1. The game does all its work once per frame, and that normally fits. With enough shots and enemies on screen it doesn't, and the next frame's interrupt cuts in while the game is still working.
2. When a boss dies, the game silences the sound. For that it switches to the part of the cartridge with the sound code, and then back. If the interrupt cuts in right there while the music starts a drum, it switches back to the wrong part.
3. For the rest of that frame it looks up enemy code in the sound data. For the gun turret left of the boss door, the address it finds there is in memory, not in the game's code.
4. The CPU runs through memory as if it were code. It passes player 2's lives and a random number, and ends up at the buttons being pressed.
5. The buttons held by both players are the instruction "add 1 to the game mode". 5 is playing, 6 is the ending.

## Technical version

Addresses are for the USA version. `F:` is the fixed bank at `$C000`, `B0:` and `B1:` are banks 0 and 1 at `$8000`. Frame numbers count from 0 at power-on. Everything here is from `movie/stage1_ending.bk2`.

### 1. The way to the boss (frames 0 to 4,216)

Two players, with the 30-life code. Three things have to be right on arrival:

- **Both players have the spread gun** (frames 2,123 and 3,242). One shot is five bullets, and each bullet starts its own sound.
- **Player 2 has 26 lives.** That takes three deaths, on frames 1,022, 2,536 and 3,084. The number is run as code later.
- **The boss door is in a low enemy slot.** There are 16 slots, and the game runs them from 15 down to 0. The door is in slot 7, so everything in slots 8 to 15 runs before it.

### 2. The long frame (frame 4,321)

The door's last health goes on frame 4,320, and its death code runs one frame later. A frame is about 29,780 CPU cycles. On frame 4,321 both players shoot, and with six enemies in front of the door, the death code comes 29,701 cycles after the interrupt (29,714 in Mesen):

| Cycles after the interrupt | What runs |
|---|---|
| 4,009 to 17,719 | the ten bullets, each starting sound `$12` |
| 23,385 to 29,690 | the enemies in slots 15 to 8 |
| 29,690 | the door |
| 29,701 | the call that silences the sound |

### 3. The wrong bank

The door's death code starts like this:

```
F:E740  JSR $C183      ; silence the sound
        LDA #$57
        JSR $EAEA      ; play the "boss beaten" sound
        JSR $E9E5      ; destroy all other enemies
```

The sound code is in bank 1 and the enemy code in bank 0, so the bank has to change and change back:

```
F:C183  STY $F7
        LDY #$01
        JSR $C14C
        JSR $8712      ; clear the six sound slots
        JSR $C15E
        LDY $F7
        RTS

F:C14C  PHA
        TYA
        PHA
        LDA $8000      ; the first byte of a bank is its number
        STA $07ED      ; remember it
        LDY #$01
        JSR $C13F      ; go to bank 1
        ...
F:C161  LDY $07ED      ; go back to the remembered bank
        JSR $C13F
```

The interrupt checks `$1B` to see if the game is still busy. If it is, only the music runs:

```
F:C0C1  LDA $8000
        PHA
        LDA $1B
        BMI $C0D1      ; bit 7 set: no music either
        LDY #$01
        JSR $C13F
        JSR $80D5      ; music
F:C0D1  PLA
        TAY
        JSR $C13F      ; back to the bank from before
```

That part is safe, because it keeps the bank on the stack. But when the music starts a drum, it calls the same routine that plays every other sound. That one uses `$07ED` too, and at that moment the bank is 1. So `$07ED` changes from 0 to 1.

The routine for playing a sound protects itself by setting bit 7 of `$1B` first. `$C183` doesn't.

In BizHawk the interrupt lands at `B1:8712`, right before the sound slots are cleared, and in Mesen at `F:C15D`, two instructions earlier. The drums are in slot 3, which is still playing in both. Its note counter `$0103` reaches 0, and the music starts sounds `$5A` and `$02`. Then the clearing goes on, `$C161` reads 1 from `$07ED`, and bank 1 stays.

The window is 98 cycles wide. It starts when the bank has been stored and ends when slot 3 is cleared.

### 4. The turret

The door's code goes on in the fixed bank and marks all other enemies as destroyed. Then the loop moves on to the next slots. Every enemy has a type and a routine number, and the address comes from a table:

```
F:E66D  LDY $04        ; routine number, doubled
        LDA ($02),Y
        STA $04
        INY
        LDA ($02),Y
        STA $05
        JMP ($0004)
```

The tables are in bank 0, but bank 1 is there now:

| Slot | Enemy | Routine | Table entry | In bank 0 | In bank 1 |
|---|---|---|---|---|---|
| 6 | sniper, type `$06` | 5 | `$894E` | `$8AF1` | `$E301` |
| 4 | gun turret, type `$10` | 3 | `$8B4D` | `$8BBF` | **`$000B`** |

`$E301` is the middle of an instruction in the fixed bank. It returns without harm. Slot 5 is empty. A bullet between the door and the turret would go to `$0124` instead, which usually freezes the game.

### 5. The slide (frame 4,322)

The CPU now runs memory from `$000B`. The interrupt vector for `BRK` points to an `RTI`, so a zero does nothing except skip the byte after it.

| Address | Bytes | Instruction | |
|---|---|---|---|
| `$000B` | `16 04` | `ASL $04,X` | leftovers up to `$0017`. Doubles `$0008` from `$E3` to **`$C6`** |
| `$000D` | `23 E2` | `RLA ($E2,X)` | |
| `$000F` | `E5 07` | `SBC $07` | `$10` holds the door's slot, 7 |
| `$0011` | `08` | `PHP` | leaves a byte on the stack |
| `$0012` | `84 22` | `STY $22` | |
| `$0014` | `00` | `BRK` | |
| `$0016` | `31 84` | `AND ($84),Y` | |
| `$0018` | `05 00` | `ORA $00` | `$18` is the game mode |
| `$001A` | `BF 01 00` | `LAX $0001,Y` | frame counter. Y is 7, so A and X = `$0008` = **`$C6`** |
| `$001D` | `07 01` | `SLO $01` | |
| `$001F` | `00` | `BRK` | |
| `$0021` | `21 07` | `AND ($07,X)` | |
| `$0023` | `FF 01 00` | `ISC $0001,X` | adds 1 to `$00C7`, player 2's vertical speed |
| `$0026`, `$0028` | `00` | `BRK` | |
| `$002A` | `FF 00 04` | `ISC $0400,X` | adds 1 to `$04C6` |
| `$002D` | `00` | `BRK` | |
| `$002F` | `03 00` | `SLO ($00,X)` | **writes to the cartridge** at `$FFFC` |
| `$0031` | `00` | `BRK` | |
| `$0033` | `1A` | `NOP` | player 2's lives, 26 |
| `$0034` | `90 70` or `D0 70` | `BCC $00A6` or `BNE $00A6` | random number (BizHawk or Mesen), sprite list position |
| `$00A6` | `01 00` | `ORA ($00,X)` | the players' variables up to `$00DF` |
| `$00A8` | `00` | `BRK` | |
| `$00AA` | `03 03` | `SLO ($03,X)` | |
| `$00AC` | `07 07` | `SLO $07` | |
| `$00AE` | `00` | `BRK` | |
| `$00B0` | `E3 00` | `ISC ($00,X)` | **writes to the cartridge** at `$FFFC` |
| `$00B2` to `$00BA` | `00` | `BRK` | |
| `$00BC` | `03 03` | `SLO ($03,X)` | |
| `$00BE` | `00` | `BRK` | |
| `$00C0`, `$00C2` | `06 07` | `ASL $07` | |
| `$00C4` | `59 F2 FC` | `EOR $FCF2,Y` | |
| `$00C7` | `FF 00 00` | `ISC $0000,X` | adds 1 to `$00C6`, player 1's vertical speed |
| `$00CA`, `$00CC` | `00` | `BRK` | |
| `$00CE` | `0E 0E 00` | `ASL $000E` | |
| `$00D1` | `00` | `BRK` | |
| `$00D3` | `03 00` | `SLO ($00,X)` | **writes to the cartridge** at `$FFFD`, which switches back to bank 0 |
| `$00D5` | `00` | `BRK` | |
| `$00D7` | `08` | `PHP` | leaves another byte on the stack |
| `$00D8` to `$00DE` | `00` | `BRK` | |
| `$00E0` | `27 8C` | `RLA $8C` | leftovers of the music code up to `$00EE` |
| `$00E2`, `$00E4` | `00` | `BRK` | |
| `$00E6` | `54 16` | `NOP $16,X` | |
| `$00E8` | `DC 90 FF` | `NOP $FF90,X` | |
| `$00EB` | `03 ED` | `SLO ($ED,X)` | |
| `$00ED` | `89 0E` | `NOP #$0E` | |
| `$00EF` | `00` | `BRK` | |
| `$00F1` | `F6 52` | `INC $52,X` | controllers 1 and 2 |
| `$00F3` | `24 00` | `BIT $00` | |
| `$00F5` | `60` | `RTS` | new presses on controller 1 |

`NOP` with an operand, `LAX`, `SLO`, `RLA` and `ISC` are unofficial instructions.

- **The lives.** 26 is `$1A`, an unofficial one-byte `NOP`. The other counts below 30 that work here are 10 and 24.
- **The frame counter.** `$BF` loads X from `$0008`. Only `$AA`, `$BE` and `$BF` get to the ending here.
- **The sprite list position, `$0035`.** It says where the branch goes. It is always a multiple of 4, and `$64` to `$7C` work in both emulators.
- **The random number, `$0034`.** It has to be a branch that is taken. `$10`, `$50`, `$90` and `$D0` work in both emulators.

### 6. The two jumps

X is `$C6`, so `($00,X)` takes its address from `$00C6` and `$00C7`. Those are the vertical speeds of the two players. That makes three writes to the cartridge, and each one sets the bank:

| Instruction | Writes | ROM byte there | Bank in BizHawk | Bank in Mesen |
|---|---|---|---|---|
| `$002F` | `02` to `$FFFC` | `01` | 2 | 0 |
| `$00B0` | `02` to `$FFFC` | `01` | 2 | 0 |
| `$00D3` | `80` to `$FFFD` | `C0` | 0 | 0 |

Mesen has [bus conflicts](testing.md#bus-conflicts), so it combines the value with the ROM byte. BizHawk doesn't. The last write has to give bank 0 in both, or the game hangs in one of them.

That depends on how fast both players are moving up or down on that frame. Here both are in the air: player 1 rises with speed `$FC` and player 2 with `$FE`. With both jumps at the same height, an almost identical fight reached the ending in Mesen and froze in BizHawk.

### 7. The random number

While the game waits for the next frame, it runs this loop:

```
F:C057  LDA $1A
        ADC $34
        STA $34
        JMP $C057
```

So the random number depends on how many turns of 12 cycles were left over in every frame so far.

The players pause six times during the fight, from frames 4,236, 4,244, 4,257, 4,265, 4,281 and 4,289, for 29 frames together. A pause stops the fight and the music, but the frame counter goes up by 1 and the sprite list position by `$4C` in every paused frame, and the random number keeps changing. The total length sets the counter to `$BF` and the position to `$70`. How it is split up changes the random number.

### 8. The buttons as code

The game stores each controller as one byte: A, B, Select, Start, Up, Down, Left, Right, from the highest bit to the lowest.

| Address | Value | What it is |
|---|---|---|
| `$00F1` | `F6` | controller 1: A, B, Select, Start, Down, Left |
| `$00F2` | `52` | controller 2: B, Start, Left |
| `$00F5` | `60` | newly pressed on controller 1: B and Select |

`F6 52` is `INC $52,X`. X is `$C6`, and `$52 + $C6` wraps around to **`$18`**, the game mode. It goes from 5 to 6.

Then `$60` is `RTS`. The two `PHP`s have left two bytes on the stack, so it doesn't return to the enemy loop. It goes to `B0:B4B6`, the middle of an instruction in another enemy's code. That code queues some background tiles and returns to the enemy loop, and the frame ends normally.

The two B presses are also the shots that make the frame long enough.

This is arbitrary code execution in the plain sense: the buttons decide which instruction runs. It is a small one, a single instruction. No bigger program has been loaded through it.

## Why the ending and the credits are normal

The slide has switched back to bank 0 before it ends. And every frame the game looks up what to do by its mode, and loads the bank for it first. For mode 6 that is:

```
F:C223  LDY #$04
        JSR $C139      ; bank 4
        JMP $B8B9      ; ending
```

Adding 1 to `$18` is also how the game itself gets to the ending, at `F:C305`. The step counter of the ending, `$19`, is already 0, so it starts at the beginning and sets up its own screen.

I compared it with a test state where only `$18` is changed. The background in memory is the same, checked 1,000 frames into the ending. Only the leftover sprites are drawn in another order.

What the ending doesn't do is clear the game's list of sprites at `$0300`, which is empty when the game gets there normally. So the players and some shots stay on screen in the ending's colors. Clearing it in a test state gives a clean scene.

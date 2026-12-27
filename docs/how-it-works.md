# How it works

## Simple version

1. The game does all its work once per frame, and that normally fits. With enough shots and enemies on screen it doesn't, and the next frame's interrupt cuts in while the game is still working.
2. When a boss dies, the game silences the sound. For that it switches to the part of the cartridge with the sound code, and then back. If the interrupt cuts in right there while the music starts a drum, it switches back to the wrong part.
3. For the rest of that frame it looks up enemy code in the sound data. For the gun turret left of the boss door, the address it finds there is in memory, not in the game's code.
4. The CPU runs through memory as if it were code. It passes player 2's lives and a random number, and ends up at the buttons being pressed.
5. The buttons held by both players are the instruction "add 1 to the game mode". 5 is playing, 6 is the ending.

## Technical version

Addresses are for the USA version. `F:` is the fixed bank at `$C000`, `B0:` and `B1:` are banks 0 and 1 at `$8000`. Frame numbers count from 0 at power-on. Everything here is from `movie/stage1_ending.bk2`.

### 1. The way to the boss (frames 0 to 4,137)

Two players, with the 30-life code. Three things have to be right on arrival:

- **Both players have the spread gun** (frames 2,123 and 3,242). One shot is five bullets, and each bullet starts its own sound.
- **Player 2 has 26 lives.** That takes three deaths, on frames 1,022, 2,536 and 3,084. The number is run as code later.
- **The boss door is in a low enemy slot.** There are 16 slots, and the game runs them from 15 down to 0. The door is in slot 7, so everything in slots 8 to 15 runs before it.

### 2. The long frame (frame 4,272)

The door's last health goes on frame 4,271, and its death code runs one frame later. A frame is about 29,780 CPU cycles. On frame 4,272 both players shoot, and with all eight slots in front of the door taken, the call that silences the sound comes 29,673 cycles after the interrupt, in BizHawk and in Mesen:

| Cycles after the interrupt | What runs |
|---|---|
| 4,521 to 18,112 | the ten bullets, each starting sound `$12` |
| 23,910 to 29,662 | the enemies in slots 15 to 8 |
| 29,662 | the door |
| 29,673 | the call that silences the sound |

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

In both emulators the interrupt lands at `B1:8719`, after two of the six sound slots are cleared. The drums are in slot 3, which is still playing. Its note counter `$0103` reaches 0, and the music starts sound `$02`. Then the clearing goes on, `$C161` reads 1 from `$07ED`, and bank 1 stays.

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

### 5. The slide (frame 4,273)

The CPU now runs memory from `$000B`. The interrupt vector for `BRK` points to an `RTI`, so a zero does nothing except skip the byte after it.

| Address | Bytes | Instruction | |
|---|---|---|---|
| `$000B` | `16 19` | `ASL $19,X` | leftovers up to `$0017`. Doubles `$001D` from `$07` to `$0E`, which is run later |
| `$000D` | `33 E2` | `RLA ($E2),Y` | |
| `$000F` | `E5 07` | `SBC $07` | `$10` holds the door's slot, 7 |
| `$0011` | `08` | `PHP` | leaves a byte on the stack |
| `$0012` | `01 0C` | `ORA ($0C,X)` | |
| `$0014` | `00` | `BRK` | |
| `$0016` | `29 00` | `AND #$00` | |
| `$0018` | `05 00` | `ORA $00` | `$18` is the game mode |
| `$001A` | `8D 01 00` | `STA $0001` | frame counter |
| `$001D` | `0E 01 00` | `ASL $0001` | |
| `$0020` | `00` | `BRK` | |
| `$0022` | `01 FF` | `ORA ($FF,X)` | |
| `$0024` | `01 00` | `ORA ($00,X)` | |
| `$0026`, `$0028` | `00` | `BRK` | |
| `$002A` | `FF 00 04` | `ISC $0400,X` | adds 1 to `$0404` |
| `$002D` | `00` | `BRK` | |
| `$002F` | `03 00` | `SLO ($00,X)` | |
| `$0031` | `00` | `BRK` | |
| `$0033` | `1A` | `NOP` | player 2's lives, 26 |
| `$0034` | `4C 98 00` | `JMP $0098` | random number, sprite list position |
| `$0098` | `FF FF 00` | `ISC $00FF,X` | the players' variables up to `$00DF`. Adds 1 to `$0103` |
| `$009B` to `$009F` | `00` | `BRK` | |
| `$00A1` | `D1 00` | `CMP ($00),Y` | |
| `$00A3` to `$00A9` | `00` | `BRK` | |
| `$00AB` | `13 07` | `SLO ($07),Y` | player 2's weapon. **Writes to the cartridge** at `$E379`, which switches back to bank 0 |
| `$00AD` | `07 00` | `SLO $00` | |
| `$00AF` to `$00BB` | `00` | `BRK` | |
| `$00BD` | `03 00` | `SLO ($00,X)` | |
| `$00BF` | `00` | `BRK` | |
| `$00C1` | `05 06` | `ORA $06` | |
| `$00C3` | `05 36` | `ORA $36` | |
| `$00C5` | `AE FC 01` | `LDX $01FC` | the vertical speeds of both players. X = **`$B4`** |
| `$00C8` to `$00CC` | `00` | `BRK` | |
| `$00CE` | `0E 0E 00` | `ASL $000E` | |
| `$00D1` | `00` | `BRK` | |
| `$00D3` | `04 00` | `NOP $00` | |
| `$00D5` | `00` | `BRK` | |
| `$00D7` | `08` | `PHP` | leaves another byte on the stack |
| `$00D8` to `$00DE` | `00` | `BRK` | |
| `$00E0` | `27 8C` | `RLA $8C` | leftovers of the music code up to `$00EE` |
| `$00E2`, `$00E4` | `00` | `BRK` | |
| `$00E6` | `54 0F` | `NOP $0F,X` | |
| `$00E8` | `DC 90 FF` | `NOP $FF90,X` | |
| `$00EB` | `03 ED` | `SLO ($ED,X)` | |
| `$00ED` | `89 0E` | `NOP #$0E` | |
| `$00EF` | `00` | `BRK` | |
| `$00F1` | `F6 64` | `INC $64,X` | controllers 1 and 2 |
| `$00F3` | `A5 00` | `LDA $00` | |
| `$00F5` | `60` | `RTS` | new presses on controller 1 |

`NOP` with an operand, `SLO`, `RLA` and `ISC` are unofficial instructions.

- **The lives.** 26 is `$1A`, an unofficial one-byte `NOP`. The other counts below 30 that work here are 10 and 24.
- **The sprite list position, `$0035`.** It says where the jump goes. It is always a multiple of 4, and only `$98` gets to the ending here. It moves by `$4C` every frame, so it is `$98` once in 64 frames.
- **The frame counter.** `$8D` is a harmless instruction here. With the position at `$98`, 225 of the 256 values would work.
- **The random number, `$0034`.** Only `$4C`, the opcode for `JMP`, works.
- **The jumps.** `$00C6` and `$00C7` are the vertical speeds of the two players. Player 1 is rising with speed `$FC` and player 2 is falling with speed `$01`, and together they are the address `$01FC`. That is in the stack, where the interrupt has saved the processor flags at the start of the frame. They are `$B4`.

### 6. The write to the cartridge

`$00AB` is run as `SLO ($07),Y`. It reads the ROM byte at `$E379`, writes it back, then writes it doubled. Any write to the cartridge sets the bank. The last value written is `$70`, which is bank 0, with or without [bus conflicts](testing.md#bus-conflicts). The rest of the frame needs that bank.

### 7. The random number

While the game waits for the next frame, it runs this loop:

```
F:C057  LDA $1A
        ADC $34
        STA $34
        JMP $C057
```

So the random number depends on how many turns of 12 cycles were left over in every frame so far.

The players pause seven times during the fight, from frames 4,064, 4,180, 4,189, 4,198, 4,213, 4,219 and 4,240, for 22 frames together. A pause stops the fight and the music, but the frame counter goes up by 1 and the sprite list position by `$4C` in every paused frame, and the random number keeps changing. The total length sets the counter to `$8D` and the position to `$98`. How it is split up changes the random number.

### 8. The buttons as code

The game stores each controller as one byte: A, B, Select, Start, Up, Down, Left, Right, from the highest bit to the lowest.

| Address | Value | What it is |
|---|---|---|
| `$00F1` | `F6` | controller 1: A, B, Select, Start, Down, Left |
| `$00F2` | `64` | controller 2: B, Select, Down |
| `$00F5` | `60` | newly pressed on controller 1: B and Select |

`F6 64` is `INC $64,X`. X is `$B4`, and `$64 + $B4` wraps around to **`$18`**, the game mode. It goes from 5 to 6.

Then `$60` is `RTS`. The two `PHP`s have left two bytes on the stack, so it doesn't return to the enemy loop. It goes to `B0:B4B6`, the middle of an instruction in another enemy's code. That code queues some background tiles and returns to the enemy loop, and the frame ends normally.

The two B presses are also the shots that make the frame long enough.

So the buttons decide which instruction runs, but it's only this one. No bigger program has been loaded through it.

## Why the ending and the credits are normal

The slide has switched back to bank 0 before it ends. And every frame the game looks up what to do by its mode, and loads the bank for it first. For mode 6 that is:

```
F:C223  LDY #$04
        JSR $C139      ; bank 4
        JMP $B8B9      ; ending
```

Adding 1 to `$18` is also how the game itself gets to the ending, at `F:C305`. The step counter of the ending, `$19`, is already 0, so it starts at the beginning and sets up its own screen.

What the ending doesn't do is clear the game's list of sprites at `$0300`, which is empty when the game gets there normally. So the players and some shots stay on screen in the ending's colors.

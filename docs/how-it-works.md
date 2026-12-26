# How it works

## Simple version

1. The game does all its work once per frame, and that normally fits. With enough shots and enemies on screen it doesn't, and the next frame's interrupt cuts in while the game is still working.
2. When a boss dies, the game silences the sound. For that it switches to the part of the cartridge with the sound code, and then back. If the interrupt cuts in right there while the music starts a drum, it switches back to the wrong part.
3. For the rest of that frame it looks up enemy code in the sound data. For the gun turret left of the boss door, the address it finds there is in memory, not in the game's code.
4. The CPU runs through memory as if it were code. It passes player 2's lives and a random number, and ends up at the buttons being pressed.
5. The buttons held by both players are the instruction "add 1 to the game mode". 5 is playing, 6 is the ending.

## Technical version

Addresses are for the USA version. `F:` is the fixed bank at `$C000`, `B0:` and `B1:` are banks 0 and 1 at `$8000`. Frame numbers count from 0 at power-on. Everything here is from `movie/stage1_ending.bk2`.

### 1. The way to the boss (frames 0 to 4,437)

Two players, with the 30-life code. Three things have to be right on arrival:

- **Both players have the spread gun** (frames 2,140 and 3,264). One shot is five bullets, and each bullet starts its own sound.
- **Player 2 has 26 lives.** That takes three deaths, on frames 1,366, 2,587 and 3,095. The number is run as code later.
- **The boss door is in a low enemy slot.** There are 16 slots, and the game runs them from 15 down to 0. The door is in slot 6, so everything in slots 7 to 15 runs before it.

### 2. The long frame (frame 4,590)

The door's last health goes on frame 4,589, and its death code runs one frame later. A frame is about 29,780 CPU cycles. On frame 4,590 both players shoot, and with nine enemy slots in front of the door, the death code comes 29,667 cycles after the interrupt (29,694 in Mesen):

| Cycles after the interrupt | What runs |
|---|---|
| 1,249 | music |
| 4,250 to 18,271 | the ten bullets, each starting sound `$12` |
| 22,768 to 29,593 | the enemies in slots 15 to 7 |
| 29,593 | the door |
| 29,667 | the call that silences the sound |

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

In BizHawk the interrupt lands at `B1:871F`, after two of the six sound slots are cleared, and in Mesen at `B1:8714`, before the first one. The drums are in slot 3, which is still playing in both. Its note counter `$0103` reaches 0, and the music starts sounds `$5A` and `$02`. Then the clearing goes on, `$C161` reads 1 from `$07ED`, and bank 1 stays.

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
| 5 | sniper, type `$06` | 5 | `$894E` | `$8AF1` | `$E301` |
| 3 | gun turret, type `$10` | 3 | `$8B4D` | `$8BBF` | **`$000B`** |

`$E301` is the middle of an instruction in the fixed bank. It returns without harm. Slot 4 is empty. A bullet between the door and the turret would go to `$0124` instead, which usually freezes the game.

### 5. The slide (frame 4,591)

The CPU now runs memory from `$000B`. The interrupt vector for `BRK` points to an `RTI`, so a zero does nothing except skip the byte after it.

| Address | Bytes | Instruction | |
|---|---|---|---|
| `$000B` | `0E 88 C4` | `ASL $C488` | leftovers. Writes to the cartridge, which switches back to bank 0 |
| `$000E` | `A6 E5` | `LDX $E5` | |
| `$0010` | `06 00` | `ASL $00` | `$10` holds the door's slot, 6 |
| `$0012` | `01 2A` | `ORA ($2A,X)` | leftovers up to `$0017` |
| `$0014` | `80 B9` | `NOP #$B9` | |
| `$0016` | `29 05` | `AND #$05` | |
| `$0018` | `05 00` | `ORA $00` | `$18` is the game mode |
| `$001A` | `AF 01 00` | `LAX $0001` | frame counter. A and X = **`$D7`** |
| `$001D` | `07 01` | `SLO $01` | |
| `$001F`, `$0021` | `00` | `BRK` | |
| `$0023` | `FF 01 00` | `ISC $0001,X` | adds 1 to `$00D8` |
| `$0026`, `$0028` | `00` | `BRK` | |
| `$002A` | `FF 00 04` | `ISC $0400,X` | adds 1 to `$04D7` |
| `$002D` | `00` | `BRK` | |
| `$002F` | `03 00` | `SLO ($00,X)` | goes to `$410D`, where nothing is connected |
| `$0031` | `00` | `BRK` | |
| `$0033` | `1A` | `NOP` | player 2's lives, 26 |
| `$0034` | `4C B0 00` | `JMP $00B0` | random number, sprite list position |
| `$00B0` to `$00BA` | `00` | `BRK` | the players' variables up to `$00DF` |
| `$00BC` | `03 03` | `SLO ($03,X)` | doubles `$0000` |
| `$00BE` | `00` | `BRK` | |
| `$00C0`, `$00C2` | `06 02` | `ASL $02` | |
| `$00C4` to `$00CC` | `00` | `BRK` | |
| `$00CE` | `0E 0E 00` | `ASL $000E` | |
| `$00D1` | `00` | `BRK` | |
| `$00D3` | `04 00` | `NOP $00` | |
| `$00D5` | `00` | `BRK` | |
| `$00D7` | `0D 41 00` | `ORA $0041` | |
| `$00DA` to `$00DE` | `00` | `BRK` | |
| `$00E0` | `27 8C` | `RLA $8C` | leftovers of the music code up to `$00EE` |
| `$00E2`, `$00E4` | `00` | `BRK` | |
| `$00E6` | `54 01` | `NOP $01,X` | |
| `$00E8` | `DC 90 FF` | `NOP $FF90,X` | |
| `$00EB` | `03 ED` | `SLO ($ED,X)` | doubles `$0000` |
| `$00ED` | `89 0E` | `NOP #$0E` | |
| `$00EF` | `00` | `BRK` | |
| `$00F1` | `F6 41` | `INC $41,X` | controllers 1 and 2 |
| `$00F3` | `A5 00` | `LDA $00` | |
| `$00F5` | `60` | `RTS` | new presses on controller 1 |

`NOP` with an operand, `LAX`, `SLO`, `RLA` and `ISC` are unofficial instructions.

- **The lives.** 26 is `$1A`, an unofficial one-byte `NOP`. With 25 or 27 lives it would be a three-byte instruction and swallow the jump after it. The other counts below 30 that work here are 10 and 24.
- **The frame counter.** `$AF` loads X from `$0001`, which still holds `$D7` from earlier in the frame. `$A6`, `$A7` and `$AE` do the same. With any other value it doesn't get to the ending.
- **The sprite list position, `$0035`.** It says where the jump goes. It is always a multiple of 4, and `$9C` to `$EC` work.
- **The random number, `$0034`.** Only `$4C`, the opcode for `JMP`, works.

### 6. The random number

While the game waits for the next frame, it runs this loop:

```
F:C057  LDA $1A
        ADC $34
        STA $34
        JMP $C057
```

So the random number depends on how many turns of 12 cycles were left over in every frame so far.

The players pause five times during the fight, from frames 4,408, 4,454, 4,490, 4,523 and 4,553, for 28 frames together. A pause stops the fight and the music, but the frame counter goes up by 1 and the sprite list position by `$4C` in every paused frame, and the random number keeps changing. The total length sets the counter to `$AF` and the position to `$B0`. How it is split up changes the random number.

The first pause also ends the boss siren. The siren takes one of the sound slots, and the shots can't use it until then.

### 7. The buttons as code

The game stores each controller as one byte: A, B, Select, Start, Up, Down, Left, Right, from the highest bit to the lowest.

| Address | Value | What it is |
|---|---|---|
| `$00F1` | `F6` | controller 1: A, B, Select, Start, Down, Left |
| `$00F2` | `41` | controller 2: B, Right |
| `$00F5` | `60` | newly pressed on controller 1: B and Select |

`F6 41` is `INC $41,X`. X is `$D7`, and `$41 + $D7` wraps around to **`$18`**, the game mode. It goes from 5 to 6. Then `$60` is `RTS`, which returns to the enemy loop, and the frame ends normally.

The two B presses are also the shots that make the frame long enough.

This is arbitrary code execution in the plain sense: the buttons decide which instruction runs. It is a small one, a single instruction. No bigger program has been loaded through it.

## Why the ending and the credits are normal

The first instruction of the slide has already switched back to bank 0. And every frame the game looks up what to do by its mode, and loads the bank for it first. For mode 6 that is:

```
F:C223  LDY #$04
        JSR $C139      ; bank 4
        JMP $B8B9      ; ending
```

Adding 1 to `$18` is also how the game itself gets to the ending, at `F:C305`. The step counter of the ending, `$19`, is already 0, so it starts at the beginning and sets up its own screen.

The slide changes seven other bytes: `$0000`, `$0001`, `$0002`, `$000E`, `$008C`, `$00D8` and `$04D7`. Putting them all back gives exactly the same picture through the whole ending and credits, checked over 5,900 frames.

What the ending doesn't do is clear the game's list of sprites at `$0300`, which is empty when the game gets there normally. So the players and some shots stay on screen in the ending's colors. Clearing it in a test state gives a clean scene.

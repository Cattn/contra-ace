# How it works

## Simple version

1. The game does all its work once per frame, and that normally fits. With enough shots and enemies on screen it doesn't, and the next frame's interrupt cuts in while the game is still working.
2. When a boss dies, the game silences the sound. For that it switches to the part of the cartridge with the sound code, and then back. If the interrupt cuts in right there while the music starts a drum, it switches back to the wrong part.
3. For the rest of that frame it looks up enemy code in the sound data. For the gun turret left of the boss door, the address it finds there is in memory, not in the game's code.
4. The CPU runs through memory as if it were code. It passes player 2's lives and a random number, and ends up at the buttons being pressed.
5. The buttons held by both players are the instruction "add 1 to the game mode". 5 is playing, 6 is the ending.

## Technical version

Addresses are for the USA version. `F:` is the fixed bank at `$C000`, `B0:` and `B1:` are banks 0 and 1 at `$8000`. Frame numbers count from 0 at power-on. Everything here is from `movie/stage1_ending.bk2`.

### 1. The way to the boss (frames 0 to 8,368)

Two players, with the 30-life code. Three things have to be right on arrival:

- **Both players have the spread gun** (frames 5,248 and 6,482). One shot is five bullets, and each bullet starts its own sound.
- **Player 2 has 26 lives.** That takes three deaths, on frames 1,938, 2,356 and 3,994. The number is run as code later.
- **The boss door is in a low enemy slot.** There are 16 slots, and the game runs them from 15 down to 0. The door is in slot 7, so everything in slots 8 to 15 runs before it.

### 2. The long frame (frame 9,015)

The door's last health goes on frame 9,014, and its death code runs one frame later. A frame is about 29,780 CPU cycles. In this fight the game's work usually takes 10,000 to 18,000 of them. On frame 9,015 both players shoot, and the death code comes 29,668 cycles after the interrupt:

| Cycles after the interrupt | What runs |
|---|---|
| 756 | music |
| 3,784 to 18,190 | the ten bullets, each starting sound `$12` |
| 23,765 to 29,594 | the enemies in slots 15 to 8 |
| 29,594 | the door |
| 29,668 | the call that silences the sound |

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

In this run the interrupt lands at `B1:871F`, after two of the six sound slots are cleared. The drums are in slot 3, which is still playing. Its note counter `$0103` reaches 0, and the music starts sounds `$5A` and `$02`. Then the clearing goes on, `$C161` reads 1 from `$07ED`, and bank 1 stays.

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

### 5. The slide (frame 9,016)

The CPU now runs memory from `$000B`. The interrupt vector for `BRK` points to an `RTI`, so a zero does nothing except skip the byte after it.

| Address | Bytes | Instruction | |
|---|---|---|---|
| `$000B` | `0C 75 BC` | `NOP $BC75` | leftovers up to `$0017` |
| `$000E` | `2E E5 07` | `ROL $07E5` | |
| `$0011` | `00 03` | `BRK` | |
| `$0013` | `2D 00 00` | `AND $0000` | |
| `$0016` | `29 00` | `AND #$00` | A = 0 |
| `$0018` | `05 00` | `ORA $00` | `$18` is the game mode |
| `$001A` | `AF 01 00` | `LAX $0001` | frame counter. A and X = **`$B4`** |
| `$001D` | `07 01` | `SLO $01` | |
| `$001F`, `$0021` | `00` | `BRK` | |
| `$0023` | `FF 01 00` | `ISC $0001,X` | `$00B5` goes from 0 to 1 |
| `$0026`, `$0028` | `00` | `BRK` | |
| `$002A` | `FF 00 04` | `ISC $0400,X` | adds 1 to `$04B4` |
| `$002D` | `00` | `BRK` | |
| `$002F` | `03 00` | `SLO ($00,X)` | doubles `$0100` |
| `$0031` | `00` | `BRK` | |
| `$0033` | `1A` | `NOP` | player 2's lives, 26 |
| `$0034` | `4C E8 00` | `JMP $00E8` | random number, sprite list position |
| `$00E8` | `DC 90 FF` | `NOP $FF90,X` | leftovers of the music code up to `$00EE` |
| `$00EB` | `03 ED` | `SLO ($ED,X)` | changes nothing here |
| `$00ED` | `89 0E` | `NOP #$0E` | |
| `$00EF` | `00` | `BRK` | |
| `$00F1` | `F6 64` | `INC $64,X` | controllers 1 and 2 |
| `$00F3` | `A5 00` | `LDA $00` | |
| `$00F5` | `60` | `RTS` | new presses on controller 1 |

`NOP` with an operand, `LAX`, `SLO` and `ISC` are unofficial instructions.

- **The lives.** 26 is `$1A`, an unofficial one-byte `NOP`. With 25 or 27 lives it would be a three-byte instruction and swallow the jump after it. The other counts below 30 that work here are 10 and 24.
- **The frame counter.** `$AF` loads X from `$0001`, which still holds `$B4` from earlier in the frame. `$A6`, `$A7` and `$AE` do the same. With any other value it doesn't get to the ending.
- **The sprite list position, `$0035`.** It says where the jump goes. It is always a multiple of 4, and `$DC` to `$EC` work.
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

The players pause four times during the fight, from frames 8,777, 8,820, 8,878 and 8,911, for 135 frames together. A pause stops the fight and the music, but the frame counter goes up by 1 and the sprite list position by `$4C` in every paused frame, and the random number keeps changing. The total length sets the counter to `$AF` and the position to `$E8`. How it is split up changes the random number.

### 7. The buttons as code

The game stores each controller as one byte: A, B, Select, Start, Up, Down, Left, Right, from the highest bit to the lowest.

| Address | Value | What it is |
|---|---|---|
| `$00F1` | `F6` | controller 1: A, B, Select, Start, Down, Left |
| `$00F2` | `64` | controller 2: B, Select, Down |
| `$00F5` | `60` | newly pressed on controller 1: B and Select |

`F6 64` is `INC $64,X`. X is `$B4`, and `$64 + $B4` wraps around to **`$18`**, the game mode. It goes from 5 to 6. Then `$60` is `RTS`, which returns to the enemy loop, and the frame ends normally.

The two B presses are also the shots that make the frame long enough.

This is arbitrary code execution in the plain sense: the buttons decide which instruction runs. It is a small one, a single instruction. No bigger program has been loaded through it.

## Why the ending and the credits are normal

Every frame the game looks up what to do by its mode, and loads the bank for it first. For mode 6 that is:

```
F:C223  LDY #$04
        JSR $C139      ; bank 4
        JMP $B8B9      ; ending
```

So the wrong bank only lasts until the end of that one frame. Adding 1 to `$18` is also how the game itself gets to the ending, at `F:C305`. The step counter of the ending, `$19`, is already 0, so it starts at the beginning and sets up its own screen.

The slide changes five other bytes: `$0001`, `$00B5`, `$0100`, `$04B4` and `$07E5`. Putting them all back gives exactly the same picture through the whole ending and credits, checked over 5,800 frames.

What the ending doesn't do is clear the game's list of sprites at `$0300`, which is empty when the game gets there normally. So the players and some shots stay on screen in the ending's colors. Clearing it in a test state gives a clean scene.

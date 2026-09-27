# Spikeball Audio Checklist

Tools: BeepBox (music) · jsfxr / sfxr.me (sound effects)
Export: music as `.ogg` (loops cleanly, small), SFX as `.wav` (short, no decode delay)
BeepBox exports MP3 → keep the `.mp3` + `.html` project in `Source/` (Godot ignores it via `.gdignore`), then convert: music → `Music/*.ogg` trimmed to exact bar length, SFX → `SFX/*.wav` with trailing silence cut. MP3s add ~25ms of silence at the start, which breaks seamless loops.

## Tempo cheat sheet

`seconds = bars × beats_per_bar × 60 ÷ BPM`

Timers live in `Scripts/SpikeballManager.cs` (pre-round 3s, round 15s, post-round 2s).
**120 BPM, 6 beats/bar** (or 240 BPM, 12 beats/bar) → 1 bar = 3s countdown, 5 bars = 15s round, 2 beats = 1s.

- Countdown beep is ONE short SFX, triggered by code on each second. Its length doesn't matter.
- In-game track loops freely across rounds (rounds end early). Write it in multiples of 5 bars so phrases land on round boundaries.

## Music (loops)

- [x] **Title & lobby track** — one loop shared by the title menu and player select
- [x] **In-game track** — loops through rounds; should survive restarting every ~15s without getting annoying

> Loop is already enabled in both `.ogg.import` files.

## SFX

### Lobby
- [x] **Selector move** — cursor hops between colors (short blip)
- [x] **Ready up** — rising blip. **Unready** = the same file played in reverse
	  (export a reversed copy from Audacity, or flip it in jsfxr — Godot can't reverse playback natively)

### In-game
- [x] **Countdown beep** — plays on 3, 2, 1 (and optionally a higher-pitched "GO")
- [x] **Boost** — whoosh / zap when the ball dashes
- [x] **Explosion** — ball hits a spike, OR ball scores and the spikeballs pop
	  (one file can cover both; vary pitch in code so it doesn't feel repetitive)
- [x] **End game chime** — winner fanfare

### Nice-to-have (only if the above are done!)
- [x] Goal scored sting — distinct from explosion so scoring feels like a win
- [x] Menu confirm / back — title menu button presses
- [x] Timer tick for the last 3 seconds of a round

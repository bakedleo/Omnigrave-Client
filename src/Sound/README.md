# Sound

`Sound` (Sound.cs) plays everything; `DuelSounds` turns a duel's events into sounds. What a name plays and how loud is data: `data/sound/sound.json`.
All calls are for the main thread and never fail: an unknown name, a muted app or a file still loading is silence.

## Calls

| Call | When |
|---|---|
| `Sound.Start()` | once at the start of the app, so the files are loaded ahead |
| `Sound.Enter("corsair")`, `Sound.Enter("corsair", flat: true)` | the table is on screen or its arena changes: ambience and music come in, the old ones fade. Flat: music only |
| `Sound.Leave()` | the table is gone |
| `Sound.Play("drop", x)` | one sound. `x` is the place on the table in table units (0 the middle), `gain:` louder or softer (1 as meant), `pitch:` 1.1 a little higher, `after:` seconds later |
| `Sound.Drag(x, y)` … `Sound.Release()` | on every move of a card held over the cloth, and when it is let go |
| `Sound.Cue("burst", x)` | a sound of the arena in use, at its ambience's volume; silent in other arenas and with Calm Scene |
| `DuelSounds.Heard(game, events, seat, where, blow)` | the events of a step, when the table shows it |

Buttons need nothing: while an arena is entered, each pressed button answers softly by itself. The menus stay quiet, as in today's app.
Sounds never play twice within a few hundredths of a second, so ten cards that turn at once may each call `Play("rest", x)`.

## Names

| Group | Names (**bold**: played by `DuelSounds`, don't call them for the same event) |
|---|---|
| Menus | `press`, `tick` (a clock running out), `wrong` (not possible), `notice` (message, friend online), `knock` (invitation, a player joins the lobby) |
| Duel | **`your-turn`**, `win`, `lose`. These and `notice`, `knock` are heard with the window in the back |
| Hands | `lift`, `drop`, `rest` (a card turns), `spread` (a pile opens), `stack` (onto a pile), `shuffle` (a few cards), `flip`, `set` (face-down), `reveal`, `return` (to the hand), `mill`; **`draw`**, **`play`**, **`riffle`** (a whole deck), **`shove`**, **`place`**, **`fan`**, **`click`** |
| Chance | `coin` (in the air, .9 s), `coin-land`, `dice` |
| Fights | `lunge` (sets out), `impact` (cards meet), `heavy` (a great blow), `life` (a player is hit), **`hurt`** (life points lost), `destroy`, `block`, `finish` (the last blow, lands at .5 s) |
| Abilities | `chase` (something goes on the chase or chain), `resolve` (320 ms before its card lands), `summon` (lands at .3 s), `awaken` (a ruler turns, at .7 s), `forge` (a key), `spell`, `trap`, `negate`, `heal`, `boost`, `weaken`, `banish`, `counter`, `gem`, `key` (one key of a chord, for choices) |
| Powers | `fire`, `water`, `wind`, `earth`, `light`, `dark`, `void` |

Cues: moonwell `koi chime`; cinder `burst ember`; lanternwick `clink steps cheer`; pearlwater `bubbles whale swim`; corsair `gull wave bell creak`;
astral `beep servo hatch`; candlemere `page wings spark`; badger `mug snap thunder cheer`. An arena may ask for more: a line in `cues` and a file in `places/ID/`.

Who plays what: the table plays what it moves (`lift`, `drop`, `rest`, `impact` or `heavy` at the moment of the touch, `chase`, `resolve`); card effects add
`summon`, `awaken`, `finish`, `spell`, `trap`, `boost`, `weaken` and the powers when they show one; the end of a duel `win` or `lose`.

## Settings

`Volume` (all), `Mute`, `Music`, `Ambience`, `Effects`, `Combat`, `Abilities`, `Interface`, each 0 to 1; `Calm` makes ambience and music much softer and stops single
sounds. Changes are heard after `Settings.Save()`. With the window in the back the table falls silent; on a phone everything stops at once and goes on when the app returns.
iPhone: Godot's audio session is *Ambient* unless `audio/general/ios/session_category` is set, so the silent switch mutes us and the player's own music goes on. Leave it so.

## sound.json

`sounds`: `files` (`cards/lift*4` is lift1 to lift4, picked by chance, never one twice in a row), `as` (which volume; `call` only follows the main one), `gain`, `pitch` (how far each
play may stray), `gap` (ms until it may sound again), `duck` (seconds the music steps back), `wood` (takes for a wooden table), `hit` (for others to read: seconds until it lands).
`arenas`: `bed` (the loop), `music`, `room` (size, damping and strength of the echo on cards), `details` (single sounds, each `every` so many seconds), `cues`.
Loudness: beds are made to -26 LUFS, music to -23, short sounds to a peak of .8. `gain` does the rest.

## Where the files come from

- `cards/{draw,play,shove,place,riffle,fan,click}`, `fight/hurt`, `duel/*`: Kenney (kenney.nl), CC0 1.0, packs Casino Audio and Interface Sounds; made mono, silence at the start cut, renamed.
  draw card-slide-1, play card-place-1, shove card-shove-2, place card-place-3, riffle card-shuffle, fan card-fan-1, click click_001, hurt drop_003, turn confirmation_001, win confirmation_004, lose error_006.
- `menu/press`, `cards/{lift,drop,rest,spread,stack,shuffle}`, `fight/impact`, `magic/{chase,resolve}`: Omnigrave's own, worked out by its synthesizer and written down.
- Everything else, all music included: made by `tools/sound` (`effects.py`, `places.py`, `music.py`; needs numpy, scipy and ffmpeg). No recordings, no samples.

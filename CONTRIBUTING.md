# Working on Omnigrave Next

**This repository is public.** Code, history, logs and builds can be read by anyone. Never put in: card data, texts or pictures, rules engines, card scripts, bots, decks, server setup, keys, tokens, passwords, test accounts, names of people or machines, or code copied from the private Omnigrave repositories. Read those to learn how something works, then write it fresh in C#. No license is added.

## What it should be

- **It must feel like today's app**: the same menus, screens, colours, fonts, words, controls and duel flow. Compare with pictures of today's app, not with memory. New is only what Godot does better: speed, arenas, light, motion.
- **Arenas, motion and card effects may go beyond today's** and look as amazing as they can: living scenery, particles, trails, better light, richer summons, attacks and draws. Cards always stay sharp and readable, numbers are never covered, effects are short enough not to slow a duel, and each quality level must stay clearly lighter than the next.
- Interface: no explanatory texts, short labels, Title Case for titles and buttons, our own icons only (no emoji), square corners, everything aligned and working. Every button does something.
- As much as possible comes from the server or from data files, not from code: layouts, zones, sizes, arenas.
- What isn't finished doesn't show. No fake data.

## Build and try

    dotnet build && godot --headless --path . --import      # once, and after new files in fonts/ brand/ data/stage/
    godot --path .                                          # the app, on the live server
    OMNIGRAVE_SERVER=http://127.0.0.1:5080 godot --path .   # on another one

`-- --go=/ygo/decks --shot=a.png` opens a path, saves a picture and quits; `--script=FILE` plays taps and keys (src/App/Devtools.cs); `--scale=2 --touch` behaves like a phone (then double the window's size). F3 shows speed and memory. Try every screen at 1445x910, 1920x1080, as a phone upright (393x852 points) and sideways (852x393), and as a tablet (744x1133), and look at the pictures.

Code runs ahead of time compiled on iOS: no reflection, no `System.Text.Json` serializer (use `J` and `Body`), no `dynamic`, no runtime code generation. Classes that extend a Godot type are `partial`.

## Folders and owners

| Folder | What | Owner |
|---|---|---|
| `src/App` | start, window, title bar, routes, settings, meter | base |
| `src/Look` | theme, `Ui` parts, icons | base (others may add a part to `Ui`, never change one's look alone) |
| `src/Net` | `Api`, `Session`, `Content`, `Art`, `Play` (live line) | base |
| `src/Table` | layout from the server's skin, cards, hand, camera, card motion | base |
| `src/Duel` | duel screen all games share: plates, side panel, prompts, phases, log | base |
| `src/Games/Ygo` | Yu-Gi-Oh! table, prompts, deck builder, card search | Yu-Gi-Oh! |
| `src/Games/Fow`, `src/Games/KeyForge` | the same for each game | one owner each |
| `src/Arena`, `shaders/` | reads and shows arena data; shared shaders | base |
| `data/arenas/ID/`, `shaders/arenas/ID_*.gdshader`, `src/Arena/Places/ID.cs` | one arena | one owner each |
| `src/Table/Effects`, `shaders/effects/` | card effects | effects |
| `src/Sound` | sound and music | sound |
| `src/Screens/*.cs` | one file for each screen, more files beside it with the same first word | one owner each |

Work only in your own files. When you need something from another's, tell its owner, or add a small piece and say so in the commit. Work on your own branch from the newest base branch, merge that branch in often, commit in small steps that build and run, and don't force-push.

## Parts to use

- **Screen**: extend `Screen`, make children in `Build()` (it runs again after a theme change or a turned phone), read `Game`, `Parts`. Paths are in `src/App/Route.cs`. `Stage` says how the arena shows behind.
- **Layout**: `Ui.Row`, `Ui.Col`, `Ui.Flow`, `Ui.Scroll`, `Ui.Pad`, `.Grow()`, `.Wide()`. `App.Upright` is a phone held upright, `App.Phone` any phone.
- **Parts**: `Ui.Panel(title, body, head...)`, `Ui.Button`, `Ui.IconButton`, `Ui.Input`, `Ui.Search`, `Ui.Field`, `Ui.Choice`, `Ui.Select`, `Ui.Slider`, `Ui.Switch`, `Ui.Chip`, `Ui.Item`, `Ui.Pair`, `Ui.Card(game, key)`; `App.Dialog`, `App.Menu`, `App.Ask`, `App.Say`.
- **Text**: `Ui.Title` (Cinzel, never for names players chose), `Ui.Text`, `Ui.Lines`, `Ui.Muted`, `Ui.Caps`. **Colours**: only `Look.Gold`, `Look.Muted` and so on; there are ten themes and one is light.
- **Server**: `await Api.Get("/decks")`, `Api.Post(path, new Body { ["name"] = name })`; `App.Try(async () => ...)` shows what went wrong. `await Content.Json("ygo", "data/cards.json")` for a file of a game's pack. `Play.Ask("room.create", body)` and `Play.Got` for the live line. Reading is `J`: `j["a"]["b"].Str`, `.Int`, `.Bool`, `foreach (var x in j["list"])`; what is missing reads as empty.
- **Duels on this PC** (Windows, and Linux for tests; never a phone): `LocalDuels` gets a program from the server after sign-in and runs it when it is needed; it isn't in this repository. `Play` has a line for the server, one for this PC and one for a host of the home network; ask with `Play.Ask(type, body)` and the `roomId` finds its line, `Play.Of(room)` names it. `Outage.On` says that the server is away: `Api` then answers from what it kept or from this PC. `HomeNetwork` has the hosts around, `LobbyTwin` keeps a public lobby open on both sides. Without `/content/duels` on the server, or without the file `duels.key` beside the app, all of this stays hidden. `OMNIGRAVE_DUELS_ARGS` gives the program more arguments, to try two of them on one PC.
- **Remembering**: fields of `Settings`, or `Settings.More["decks.size"]`, then `Settings.Save()`.
- After an `await`, check `IsInstanceValid(this)`: the screen may be gone. Long lists (cards, decks) show only the rows in sight.

## Arenas

An arena is data: `data/arenas/ID/arena.json` and `scene.bin.gz` with its pictures beside them, and `mini/` with the same for the miniature. Later the server can send the same files.

**Space.** Table units, x to the right, y away from the player, z up; the table is z 0, the floor about z -6, 8 units are one metre. A card is 1.28 high. Cards lie on 15.6 x 9.6, the mat is 16.4 x 10.8, the frame 18.2 x 12.6, all around 0, 0. The world's root is turned so that everything in it keeps these axes. No scenery may cover the mat from any seat.

**Camera** (`src/Table/Seat.cs`). Tilt goes from 0 (straight above) to 1 (seated); .62 is the usual seat. Angle = tilt x .815 rad, distance = 32 - 13 x tilt, narrow view: it always shows the whole table. *Look Around* sits at 0, -13.5, 6.6 with 52 degrees. An arena has to look good from all of these, wide (16:9, 21:9) and upright (9:19).

**arena.json**

- `ink`: colours of lines, numbers and accents on the table. `background`, `fog` {color, near, far}, `far`.
- `lights`: `sky` (color above, ground below), `sun` (at, to), `lamp` (at, range, decay). `power` counts as in three.js. The cards and the cloth have light of their own (the last `sky` and the last `sun` without shadow), so no scenery light changes a card's colours; at most one sun casts shadows.
- `images`, `materials`, `meshes` (places in scene.bin; positions as 16 bit steps within a box), `parts`.
- `parts`: `kind` one, many (instances), sprite, points, flame, puffs; `material`, `mesh`, `low` (mesh for Low quality, -1 none); `level` 0 to 2 is the lowest quality that shows it, -1 only Low; `track` and `moves` are looping motion (position, turn, size for each frame).
- Material `shader`: `paint` (lit in two tones), `cloth`, `cel` (figures), `bare`, `halo`, `flame`, `puffs`, `sky`. Colours are linear.

**What data can't say** (water, special skies, fish, glass, light that reaches over the table, motes) is code: `src/Arena/Places/ID.cs`, a class `ID : Place` with `Build(ArenaView v)` and `Tick(double time)`, and shaders in `shaders/arenas/`. Add what makes the place alive there.

`src/Arena/Place.cs` says how: `Surfaces` gives a part of the data (by name) colours from a shader while it keeps the shared light, `Leaves` takes a part out so that you draw it yourself, `v.Put(node)` adds nodes in arena axes, `v.Light(material, false)` gives your own shader the lamps when it includes `paint.gdshaderinc`. Water and glass that mirror the sky include `heaven.gdshaderinc`. Moving things go through one mesh or MultiMesh and a shader with `arena_time`, not through a node for each. Merge what never moves. Try it with

    godot --path . -- --go=/arena/ID/room --quality=2 --shot=a.png    # home, seat, over, room, room1.2 (head turned), and /mini at the end

It also prints draws, triangles and memory.

**Quality.** 0 Low: no shadows, few parts, no particles beyond a handful, half the resolution of the table's surroundings. 1 Medium: a phone's usual level, no more than about 150 draws and 300,000 triangles. 2 High: everything. 3 Cinematic: more particles, glow, finer edges. `v.Quality` tells it. *Calm Scene* (`Settings.Calm`) stops all motion.

**Style.** One hand drew all arenas: flat, broad tones, two steps of light, cool shade never black, thin sky light on upper edges, little fine grain, clear shapes. Colours are rich, not grey. Nothing flickers, and nothing bright stands behind the cards.

## Releases

A Mac build never starts by itself: change `.github/build-request` on the base branch, or start it under Actions. The IPA is unsigned.

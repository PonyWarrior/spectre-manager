# Spectre Manager

A [LocalExile](https://github.com/LocalExile/LocalExile) mod that remembers every monster you raise as a spectre, with
no limit, lets you raise any of them again whenever you like, and lets you choose which summoned spectre a new one
replaces.

![The Spectres tab](docs/spectres.png)

| Corpse items | Summoned |
|---|---|
| ![The Corpse items tab](docs/corpse-items.png) | ![The Summoned tab](docs/summoned.png) |

## Features

- **Unlimited library**: every spectre you raise is saved, including corpse-item spectres (Perfect Hydra and the like).
- **Raise any of them**: a spectral corpse is spawned at your feet and raised with your own Raise Spectre gem. The gem's
  level and spectre count still apply.
- **Choose what gets replaced**: at your spectre limit, raising from the window asks which summoned spectre to swap out (or Cancel)
  instead of letting the game drop the oldest one. Rebuild your lineup one spectre at a time.
- **Corpse items keep their cost**: each stored item gives one spectre at a time. It is free again once that spectre
  is gone.
- **Window** (**Alt+L** or the game menu): animated cards, twelve per page, with Spectres, Corpse items and Summoned
  tabs, a filter (words or regex), favorites, Raise, Forget and Unsummon. It opens only in game, and not while the
  game's pause menu is shown. When the mod is turned on in game, the menu entry appears after the next character select.
- **Info window**: each card's info button shows that spectre's Stats (Base: the monster at its level; Summoned: with
  your gem, supports, passives, gear and auras), Skills and Modifiers.
- **Per character or per account**: share one library between the account's characters in the same league, or keep
  one per character.
- **Chat commands**: everything except raising and unsummoning also works without the window.

## Commands

| Command | |
|---|---|
| `/spectres` | List the library, newest first |
| `/spectres <filter>` | List matches; a single match is spawned |
| `/spectres <number>` | Spawn that spectre's corpse at your feet (outside town) |
| `/spectres forget <number>` | Remove it from the library |
| `/spectres fav <number>` | Toggle favorite (listed first) |
| `/spectres scope character\|account` | Choose this character's library or the account's |
| `/spectres panel` | Open the window |

## Settings

| Setting | Default | |
|---|---|---|
| `scope` | `character` | `character` or `account`. A character's own choice (window Settings or `/spectres scope`) overrides it. |

- Switching keeps both libraries. Stored corpse items stay with their character, are shared while it uses the account
  library, and go back with it.
- On first use, the spectres the game already remembers for the character (its last 16) are added.

## Requirements

| | Version |
|---|---|
| LocalExile | newer than v0.7.3-beta (needs [#1937](https://github.com/LocalExile/LocalExile/pull/1937)) |
| Window (optional) | [LocalExile Client Extender](https://github.com/LocalExile/LocalExile-ClientExtender) 1.6.11 or newer, client 3.29.3d |

## Install

The mod lives in [`mods/spectremanager/`](mods/spectremanager/) (its own [README](mods/spectremanager/README.md)), in
the same layout as [LocalExile-Mods](https://github.com/LocalExile/LocalExile-Mods), and this repository has a
`mods.json` index, so Waypoint can install it:

1. Waypoint, **Mods** > **Browse**, add the repository `PonyWarrior/spectre-manager`, then **Refresh**.
2. Install **Spectre Manager**. Waypoint puts the source in `<LocalExile>\Mods\Source\spectremanager\` and builds it
   (the server half needs a LocalExile checkout with the `Server/` mod layout; the client half needs LECE installed).

<!-- mods-table:start -->
| Mod | What it does |
|---|---|
| [spectremanager](mods/spectremanager/) | Remembers every spectre you raise, corpse-item spectres included, and raises, replaces or unsummons them from a window (Alt+L, needs LECE) or with /spectres in chat. |
<!-- mods-table:end -->

By hand, from this folder (`<LocalExile>` is your LocalExile checkout, default `..\LocalExile`):

```
dotnet build mods\spectremanager\Server\SpectreManager.csproj -p:LocalExileRoot=<LocalExile>
dotnet build mods\spectremanager\Client\SpectreManager.Client.csproj -p:LocalExileRoot=<LocalExile>
```

- **Server half** → `<LocalExile>\Mods\Binaries\spectremanager\`. A running Gateway loads it.
- **Client half** → `<LocalExile>\Client\Mods\spectremanager\`. It needs LECE in `<LocalExile>\Client`, or
  `-p:ClientSdkFeed=<folder with the LECE .nupkg>`. Restart the client. The menu icon appears from the second start.

Tests:

```
dotnet run --project tests\SpectreManager.Tests.csproj -p:LocalExileRoot=<LocalExile>
```

## Notes

- Libraries saved by earlier versions (called Spectre Library) move over automatically.
- Also submitted to [LocalExile-Mods](https://github.com/LocalExile/LocalExile-Mods) (LocalExile/LocalExile-Mods#127).
  `mods/spectremanager/` is kept identical to that submission, so its README and file comments speak of LocalExile-Mods
  as "this repository".
- What the client half writes, all in its own folder (`Client\Mods\spectremanager\`, deleted with it):
  - `cache\previews\<hash of the model path>\f_NN.dds` (+ `.dds.header`): the card animations, rendered on your
    machine from your own game files the first time a card shows (a `failed.txt` there marks a model that could not be
    drawn). The animations are read with the game's own decompressor through LECE 1.6.0; on an older client extender new
    cards have no picture and the window says `No new previews`.
  - `files\Art\UIImages1.txt`: the game's own list of UI images, copied from your install with the menu icon's six
    names added, so the menu entry can show its icon from the second start. It is refreshed when the game's list changes.
    LECE serves this file even when the mod is turned off; delete it before you switch to another game client build.
    Another mod that also replaces `Art/UIImages1.txt` would conflict with it (one of the two wins).

## Credits

- [bcdec](https://github.com/iOrange/bcdec) (MIT / Unlicense): BC7 decoding in
  `mods/spectremanager/Client/Preview/Bc7*.cs`.
- [poe_data_tools](https://github.com/adamthedash/poe_data_tools) (Apache 2.0, see `LICENSES/Apache-2.0.txt`): `.smd`
  and `.ast` layouts in `mods/spectremanager/Client/Preview/Formats.cs`.
- [LocalExile-Mods](https://github.com/LocalExile/LocalExile-Mods) (Apache 2.0, see `LICENSES/Apache-2.0.txt`):
  `mods/Directory.Build.props` is its build file, and `mods/spectremanager/Server/NativeBridgeProtocol.cs` and
  `mods/spectremanager/Client/SpectreManager.Client.csproj` are adapted from its deathrecap mod.
- The menu icon is drawn for this mod. Monster previews are rendered on your machine from your own game files; no game
  files are included.

## License

MIT (see `LICENSE`), except the files from or adapted from LocalExile-Mods and poe_data_tools (above), which stay under
Apache 2.0.

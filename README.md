# GrannyCheat by Aglet

A cheat menu for **Granny Forsaken 1.6.5**, a fan game by RavexStoner.
This is an unofficial mod. It is not affiliated with RavexStoner or DVloper, and it contains no game files.

## Install

1. Back up your game folder.
2. Install [MelonLoader](https://github.com/LavaGang/MelonLoader/releases) 0.7.5 on `Granny Forsaken.exe`, then run the game once and close it.
3. Download `GrannyCheat.dll` from this repository's **Releases** page.
4. Put it in the game's `Mods` folder.
5. Start the game and press **Insert**.

## Controls

The menu works with the mouse, or with the arrow keys and Enter.

| Key | Action |
|---|---|
| Insert | Open or close the menu |
| F1 | No enemies |
| F2 | Noclip (WASD, Space, left Ctrl, Shift) |
| F3 | Fullbright |
| F4 | Fast movement |
| F5 | Unlock doors |
| F6 | Enemy ESP |
| F7 | Play as Granny (WASD, mouse, Shift, left click) |
| F8 | Spawn a dummy |

The menu also has God mode, freeze enemies, item ESP, teleport to or bring items,
infinite stamina, no fall damage, no bear traps, speed settings, exit unlock and instant escape.

## Build from source

You need the .NET SDK and a game folder where MelonLoader has run once.

    dotnet build -c Release -p:GameDir="C:\path\to\Granny Forsaken 1.6.5"

The DLL is written to `bin/Release/net6.0/`.

Game: https://gamejolt.com/games/Grannyforsaken/1129444

## License

MIT

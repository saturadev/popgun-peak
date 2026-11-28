# Popgun Peak
**[▶ Play in browser](https://saturaspace.com/play/popgun-peak/)**

A jelly bean with a far-too-strong popgun. Every shot kicks you the other way, so you shoot down to fly up an endless candy-brick tower.

![Gameplay](media/gameplay.gif)

<img src="media/combo.png" width="270"> <img src="media/spikes.png" width="270">

## How to play

- **Tap or click anywhere** to fire the popgun at that point. The kick throws Pip the opposite way: tap below Pip to fly up, to the side to swerve.
- **Keyboard:** Space / W / Up = fly up, A / Left and D / Right = fly up-left / up-right, S / Down = dive.
- You have **4 shells**. Landing on a ledge reloads all of them; popping a balloon goon gives one back.
- Ledges wobble and drop soon after you land, so keep moving. Pink ledges bounce you, blue ones slide.
- Pop goons in the air to build a **combo** (10 points x combo). Avoid the spike urchins.
- The camera only goes up: fall off the bottom of the screen and the run is over. Score = metres climbed + pop points.

## How to open it

1. Unity **6000.5.4f1** (see `ProjectSettings/ProjectVersion.txt`), Universal Render Pipeline, Input System.
2. Open the project, then `Assets/Scenes/Game.unity`.
3. Press Play. The whole game (meshes, materials, UI, sounds) is built from code at start in `Assets/Scripts/Game.cs`.

## Made by SATURA FOUNDRY

Every day [SATURA FOUNDRY](https://saturaspace.com/games) reads what is trending on Poki and itch.io, and an AI agent builds a new original game around one trending mechanic in [Satura Space](https://saturaspace.com) ([GitHub](https://github.com/saturadev/satura-space)). This one was inspired by [Ragdoll Shooter on Poki](https://poki.com/en/g/ragdoll-shooter), whose shoot-to-move recoil mechanic was climbing fast.

The agent compared trend snapshots to find the rising mechanic, designed its own game around it (new hero, enemies, tower, look and sounds), built it in Unity with procedural meshes and shaders, playtested it with an autopilot bot that reads the game state, and filmed the bot's runs for the trailer. More games: https://saturaspace.com/games

## Model and cost

- Model: Claude Opus 5.5, high effort, in Claude Code.
- Active time: 80 minutes.
- Estimated cost at Anthropic API list prices: **$9.52** (216 input, 106,195 output, 23,123,984 cache-read and 346,585 cache-write tokens). This is an estimate, not a bill.

## Credits

- Font: [Lilita One](https://fonts.google.com/specimen/Lilita+One) by Juan Montoreano, SIL Open Font License 1.1 (`Assets/Fonts/OFL-LilitaOne.txt`).
- Music: an instrumental track made for this game with Suno.
- Inspired by Ragdoll Shooter on Poki (https://poki.com/en/g/ragdoll-shooter). No code, art or sound from it is used.
- Code, art and sounds: MIT, see `LICENSE`.

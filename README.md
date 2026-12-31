# Mini Games — Unity 3D Multiplayer Tabletop Hub

**[▶ Play in Browser on itch.io](https://mrbluered.itch.io/mini-games)**

A modular **Unity 6 (`6000.7.0f1`, URP 3D)** tabletop mini-games hub featuring **Carrom** and **Tic-Tac-Toe** with **Solo vs AI**, **2-Player Local**, and **Online Multiplayer** via **Unity Relay + Netcode for GameObjects** — wrapped in a custom hand-crafted carved-wood UI.

---

## Highlights

- **Modular Hub Architecture:** Each game is fully decoupled — `Carrom` and `Tic-Tac-Toe` share only the game-agnostic `GameHub` session and launch handoff services (`Assets/Scripts/Shared/`).
- **Online Multiplayer (Host-Authoritative):**
  - Powered by **Unity Services Authentication** (anonymous sign-in) + **Multiplayer Services / Relay** (`DTLS` on Windows, automatic `WSS` Secure WebSockets on WebGL) + **Netcode for GameObjects**.
  - Room-code flow with a dedicated **Waiting for Opponent** lobby (timers frozen until both players join, *Copy Code* / *Cancel*).
  - Client-side striker drag/aim prediction, `180°` camera perspective flip so every player sees their own side at the bottom and their won-coin tray on the right.
- **Carrom:**
  - Custom Blender FBX board, coins, and striker with Coulomb sliding friction and tuned bounce/mass physics (`striker = 2.4`, `coin = 1.0`).
  - Pull-back tension aiming, Queen cover rules, foul returns, hitstop, sparks, floating callouts, and **diegetic 3D won-coin side trays**.
  - **Force-scaled real hit audio** (`Assets/Audio/piece_hit.mp3`): 4-voice round-robin `AudioSource` pool normalized by physical collision shock (`impulse / mass`) with exponential volume curve, force-mapped pitch, and flat-surface contact filtering.
  - Standalone **`CarromPhysicsLab.unity`** sandbox with live tuning sliders, presets, scenarios, and gravity-driven physical pocket drops.
- **Tic-Tac-Toe:**
  - **Classic 3×3** and **Infinite (3-mark)** twist rules (oldest mark pulses and vanishes on your 4th move — zero draws).
  - Unbeatable / Medium / Easy AI, turn timer, series formats (**Free Play / Best of 3 / Best of 5**), win streaks, hover lift, pop-in cards, and confetti bursts.
- **Custom Carved-Wood UI:**
  - 26 trimmed carved-wood sprites (`Assets/UI/NewUI/`) floating directly on riveted wood plaques (zero text or pill backgrounds behind wordmarks).
  - Smooth animated menu panel centering when entering the **Online** host/join screen.

---

## Tech Stack

- **Engine:** Unity `6000.7.0f1` (URP 3D, `com.unity.ugui`, TextMeshPro, Input System, Cinemachine)
- **Networking:** `com.unity.netcode.gameobjects` `3.3.0`, `com.unity.services.multiplayer` `2.5.1`, `com.unity.services.authentication` `3.9.1`
- **Targets:** Windows Standalone & **WebGL** (`Gzip` + decompression fallback, ready for itch.io / Unity Play)

---

## Project Structure

```text
Assets/
  Audio/                  # Real piece_hit.mp3 SFX
  Editor/                 # WebGlBuilder.cs, NewUiIntegrator.cs, CarromPhysicsLabBuilder.cs
  Models/                 # Imported Blender FBX Carrom board, coins, striker
  Scenes/
    MainMenu.unity        # Modular game hub (Build Index 0)
    Carrom.unity          # Main Carrom game (Build Index 1)
    TicTacToe.unity       # Main Tic-Tac-Toe game (Build Index 2)
    CarromPhysicsLab.unity# Standalone physics tuning sandbox (not in build)
  Scripts/
    Shared/               # Reusable MultiplayerSessionService & LaunchHandoff
    Menu/                 # GameDefinition catalog & LaunchConfig
    Carrom*.cs            # Carrom gameplay, networking, won trays, audio, UI
    TicTacToe/            # Standalone Tic-Tac-Toe gameplay, AI, networking, VFX, UI
    CarromPhysicsLab/     # Live physics sandbox controller
  UI/NewUI/               # 26 custom carved-wood UI sprites
```

---

## Building

- **WebGL (itch.io / Browser):** Run **MiniGames → Build WebGL (Portfolio)** (`Assets/Editor/WebGlBuilder.cs`) to output `Build_WebGL/` with Gzip + decompression fallback. Zip the **contents** of `Build_WebGL/` so `index.html` is at the root of the archive, set Kind to `HTML`, viewport `1280×720`, and leave `SharedArrayBuffer` unchecked.
- **Note on cross-play:** Windows defaults to **DTLS** and WebGL defaults to **WSS** on Unity Relay (`RelayProtocol.Default`), so browser players match browser players and Windows players match Windows players.

---

## Repository

https://github.com/Tejasjadhav-1/mini-games

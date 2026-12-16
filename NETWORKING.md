# Networking Decision Record — Carrom

## Installed Versions
- **Unity Editor:** `6000.7.0f1 (ea2b73bb28cf)` (`ProjectSettings/ProjectVersion.txt`)
- **Netcode for GameObjects:** `com.unity.netcode.gameobjects` `3.3.0` (`Packages/manifest.json`, `Packages/packages-lock.json`)
- **Unity Transport:** `com.unity.transport` `6.7.0` (`Packages/packages-lock.json`)
- **Unity Netcode (transitive dependency of NGO 3.x):** `com.unity.netcode` `7.2.0` (`Packages/packages-lock.json`) — automatic ECS bootstrap disabled so it does not compete with NGO's `NetworkManager`.

## Stack, Topology & Authority
- **Stack:** Netcode for GameObjects (`com.unity.netcode.gameobjects` `3.3.0`)
- **Topology & Authority:** Client-hosted **Listen Server** (Host = authoritative physics & Carrom rules, White player; Client = Black player).
- **Deciding Requirement:** Existing GameObject + `Rigidbody` + uGUI Carrom project, 2-player turn-based tabletop game with no simultaneous twitch prediction or rollback requirement.

## Session & Connectivity
- **Session Layer:** `Unity.Services.Multiplayer` (`MultiplayerService.Instance`) with `WithRelayNetwork()` for Host & Join by Code (plus local Solo vs AI mode when offline/unhosted).
- **Netcode Startup Owner:** Session default network handler starts NGO when a multiplayer session is active; `NetworkManager` is not started manually in parallel.

## Replication Design
- **Host-Authoritative State (`NetworkVariable`):**
  - `NetState` (`GameState`: Title, Playing, Paused, Ended)
  - `NetPhase` (`TurnPhase`: Positioning, Aiming, Simulating)
  - `NetIsHostTurn` (`bool`: true = White/Host, false = Black/Client)
  - `NetWhiteRemaining`, `NetBlackRemaining`, `NetQueenOwner`, `NetPlayerWon`
  - `NetStatusBanner` (`FixedString128Bytes`)
- **Client Input (`ServerRpc`):**
  - `SubmitBaselineRpc(float x)` — validates `IsHostTurn == false`, `Phase == Positioning`, and `IsServer` applies striker position.
  - `SubmitShotRpc(Vector3 direction, float power01)` — validates active player & `Phase == Positioning`, `IsServer` fires striker impulse and runs `WaitForSettleRoutine()`.
- **Piece Sync:** Each of the 19 coins + 1 striker has `NetworkObject` + `NetworkTransform` (Host-authoritative transform sync) + `ClientRpc` for pocket/impact VFX & audio triggers.

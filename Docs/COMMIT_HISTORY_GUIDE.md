# Commit Guide

Phases 1 and 2 are already done and go in as one baseline commit. Everything
after the Progress Report (Nov 9) is split into three blocks of logically
related work. The code is the exact current code, unedited; only the commit
order differs.

## Rules

- Every commit inside a block can be done in parallel with all the others, in
  any order.
- The only prerequisite is that the previous block is fully committed and
  pushed before the next block starts.
- No two commits touch the same file. Pull before you push.
- Intermediate commits may not compile on their own. Only the final state has
  to.

Each person commits from their own git identity (`git config user.name`).

## Roles (from the Proposal and Progress Report)

| Person | Role |
| --- | --- |
| Jinesh Patel | Player movement, camera controls, integration |
| Merit | Maze environment, walls/layout, collision |
| Subom | Collectibles, collection system, counter |
| Vishva | Exit, win condition, UI, win screen |
| Ty | Lighting, materials, textures, polish, testing |

## Baseline: Phases 1 and 2 (already done)

| ID | Author | Message | Files |
| - | - | - | - |
| B | Ty | `Add phase 1 and 2: maze, player, collectibles, exit and win logic` | `.gitignore`, `Assets/InputSystem_Actions.inputactions*`, `Assets/Settings/**`, `Assets/Settings.meta`, `Packages/**`, `ProjectSettings/**`, `Assets/_Game/Scripts/MazeCollector.Runtime.asmdef*`, `Scripts/Core/GameConfig.cs*`, `Core/GameManager.cs*`, `Core/GameSettings.cs*`, `Core/GameProgress.cs*`, `Scripts/Maze/**`, `World/MazeBuilder.cs*`, `World/ProceduralMesh.cs*`, `Player/FirstPersonController.cs*`, `Player/CameraRig.cs*`, `Collectibles/**`, `Exit/**`, and the folder `.meta` files for `Assets/_Game`, `Scripts`, `Core`, `Maze`, `World`, `Player`, `Collectibles`, `Exit` |

Paths below are under `Assets/_Game/` unless noted.

## Block 1: visual and audio building blocks

Standalone pieces with no dependencies on each other (all Ty's).

| ID | Author | Message | Files |
| - | - | - | - |
| 1a | Ty | `Add glow, sky and force field shaders` | `Shaders/**`, `Shaders.meta` |
| 1b | Ty | `Add procedural texture generation` | `Editor/TextureFactory.cs*`, `Editor/MazeCollector.Editor.asmdef*`, `Editor.meta` |
| 1c | Ty | `Add particle effects` | `Scripts/FX/**`, `Scripts/FX.meta` |
| 1d | Ty | `Add procedural audio synthesis` | `Scripts/Audio/ProceduralAudio.cs*`, `Scripts/Audio.meta` |

## Block 2: gameplay and interface

The final-phase features: enemy and shield, plus the lighting, audio and UI
that use them.

| ID | Author | Message | Files |
| - | - | - | - |
| 2a | Merit | `Add lamp fixtures` | `Scripts/World/Lamp.cs*` |
| 2b | Jinesh | `Add hooded enemy AI` | `Scripts/World/Enemy.cs*` |
| 2c | Subom | `Add ability timer` | `Scripts/Core/AbilityTimer.cs*` |
| 2d | Subom | `Add shield ability` | `Scripts/Player/PlayerShield.cs*` |
| 2e | Ty | `Add audio director` | `Scripts/Audio/AudioDirector.cs*` |
| 2f | Vishva | `Add interface screens` | `Scripts/UI/**`, `Scripts/UI.meta` |
| 2g | Jinesh | `Add game director` | `Scripts/World/GameDirector.cs*` |

## Block 3: build, test and document

| ID | Author | Message | Files |
| - | - | - | - |
| 3a | Ty | `Add editor bootstrap for generated assets` | `Editor/ProjectBootstrap.cs*` |
| 3b | Jinesh | `Add generated prefabs, materials, textures and scene` | `Materials/**`, `Prefabs/**`, `Scenes/**`, `Settings/**`, `Textures/**`, and their folder `.meta` files |
| 3c | Merit | `Add edit mode tests` | `Tests/EditMode/**`, `Tests/EditMode.meta`, `Tests.meta` |
| 3d | Subom | `Add play mode game flow tests` | `Tests/PlayMode/GameFlowTests.cs*`, `Tests/PlayMode/MazeCollector.Tests.PlayMode.asmdef*`, `Tests/PlayMode.meta` |
| 3e | Ty | `Add visual capture tests` | `Tests/PlayMode/VisualCaptureTests.cs*` |
| 3f | Ty | `Add README and screenshots` | `README.md`, `Docs/screenshots/**` (repo root) |

## Who commits what

| Person | Commits |
| --- | --- |
| Ty | B, 1a, 1b, 1c, 1d, 2e, 3a, 3e, 3f |
| Jinesh | 2b, 2g, 3b |
| Merit | 2a, 3c |
| Subom | 2c, 2d, 3d |
| Vishva | 2f |

Judgment calls you may want to swap: Lamp (Merit, as level dressing), shield
and ability timer (Subom, as ability logic like the counter), and the edit mode
tests (Merit; they also contain the ability timer and audio tests).

## Notes

- Stage only the listed paths (`git add -- <paths>`), never `git add .`, or
  later commits will pick up files early.
- Every `.meta` file goes in the same commit as its asset, or Unity regenerates
  it with a new GUID and breaks references. A folder's own `.meta` sits next to
  the folder, not inside it, so `Assets/Settings/**` does not match
  `Assets/Settings.meta` and `Tests/EditMode/**` does not match
  `Tests/EditMode.meta`. Stage those explicitly.

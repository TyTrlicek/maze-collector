# Commit Guide

Ty commits Phases 1 and 2 as one baseline commit, which is the initial commit
of the new repo. After that, each of the other four people commits all of
their files in a single commit. Ty finishes with the README and screenshots.
The code is the exact current code, unedited; only who commits it and in what
order differ.

## Order

1. **Ty**: baseline (B), 86 files. This must be first.
2. **Jinesh, Merit, Subom, Vishva**: one commit each, all their files at once.
   These four are independent, so they can go in any order or in parallel.
   Pull before you push.
3. **Ty**: README and screenshots (D), 24 files. Go last.

## Rules

- No file appears in two commits.
- Intermediate states will not compile (the baseline already calls code from
  the later commits). Only the final state has to.
- Each person commits from their own git identity (`git config user.name`).

## Roles (from the Proposal and Progress Report)

| Person | Role |
| --- | --- |
| Jinesh Patel | Player movement, camera controls, integration |
| Merit | Maze environment, walls/layout, collision |
| Subom | Collectibles, collection system, counter |
| Vishva | Exit, win condition, UI, win screen |
| Ty | Lighting, materials, textures, polish, testing |

Paths below are under `Assets/_Game/` unless they start with `Assets/`,
`Packages/`, `ProjectSettings/`, `Docs/` or are at the repo root. `*` after a
file name means the file and its `.meta`.

## Commits

| Order | Author | Message | Files |
| - | - | - | - |
| 1 | Ty | `Add phase 1 and 2: maze, player, collectibles, exit and win logic` | 86 |
| 2 | Jinesh | `Add enemy, game director, prefabs, scene and volume profiles` | 37 |
| 2 | Merit | `Add shaders, texture generation, lamp, and maze materials` | 40 |
| 2 | Subom | `Add particles, shield, ability timer and collectible assets` | 36 |
| 2 | Vishva | `Add audio, interface screens, exit assets and wall materials` | 41 |
| 3 | Ty | `Add README and screenshots` | 24 |

Total 264 files, each in exactly one commit. The tests are left out for now.

## Files per commit

### 1. Ty: baseline (86)

`.gitignore`, `Assets/InputSystem_Actions.inputactions*`,
`Assets/Settings.meta`, `Assets/Settings/**`, `Packages/**`,
`ProjectSettings/**`, `Assets/_Game.meta`, `Scripts.meta`,
`Scripts/MazeCollector.Runtime.asmdef*`, `Scripts/Core.meta`,
`Scripts/Core/GameConfig.cs*`, `GameManager.cs*`, `GameSettings.cs*`,
`GameProgress.cs*`, `Scripts/Maze/**`, `Scripts/Maze.meta`,
`Scripts/World.meta`, `Scripts/World/MazeBuilder.cs*`, `ProceduralMesh.cs*`,
`Scripts/Player.meta`, `Scripts/Player/FirstPersonController.cs*`,
`CameraRig.cs*`, `Scripts/Collectibles/**`, `Scripts/Collectibles.meta`,
`Scripts/Exit/**`, `Scripts/Exit.meta`

### 2a. Jinesh (37)

| Area | Files | # |
| --- | --- | - |
| Enemy and director | `Scripts/World/Enemy.cs*`, `Scripts/World/GameDirector.cs*` | 4 |
| Editor bootstrap | `Editor/ProjectBootstrap.cs*` | 2 |
| Prefabs | `Prefabs.meta`, `Prefabs/**` | 11 |
| Scene | `Scenes.meta`, `Scenes/**` | 3 |
| Volume profiles | `Settings.meta`, `Settings/MainVolume.asset*`, `Settings/DangerVolume.asset*`, `Settings/WinVolume.asset*` | 7 |
| Enemy and lamp materials | `Materials/Enemy*.mat*`, `Materials/Lantern.mat*`, `Materials/LampPost.mat*` | 10 |

### 2b. Merit (40)

| Area | Files | # |
| --- | --- | - |
| Shaders | `Shaders.meta`, `Shaders/**` | 7 |
| Texture generation | `Editor.meta`, `Editor/TextureFactory.cs*`, `Editor/MazeCollector.Editor.asmdef*` | 5 |
| Lamp | `Scripts/World/Lamp.cs*` | 2 |
| Floor, marble, moss and sky materials | `Materials/Floor_Zone*.mat*`, `Materials/Wall_Marble*.mat*`, `Materials/Wall_Moss*.mat*`, `Materials/Sky.mat*` | 18 |
| Floor textures | `Textures/Floor_*` (png and meta) | 8 |

### 2c. Subom (36)

| Area | Files | # |
| --- | --- | - |
| Particles | `Scripts/FX.meta`, `Scripts/FX/**` | 3 |
| Ability timer | `Scripts/Core/AbilityTimer.cs*` | 2 |
| Shield | `Scripts/Player/PlayerShield.cs*` | 2 |
| Shield volume and game config | `Settings/ShieldVolume.asset*`, `Settings/GameConfig.asset*` | 4 |
| Collectible, glow and force field assets | `Materials/Orb.mat*`, `Materials/Glow.mat*`, `Materials/ForceField.mat*`, `Textures/Glow.png*` | 8 |
| Marble and moss wall textures | `Textures.meta`, `Textures/Wall_Marble*`, `Textures/Wall_Moss*` | 17 |

### 2d. Vishva (41)

| Area | Files | # |
| --- | --- | - |
| Audio | `Scripts/Audio.meta`, `Scripts/Audio/ProceduralAudio.cs*`, `Scripts/Audio/AudioDirector.cs*` | 5 |
| Interface | `Scripts/UI.meta`, `Scripts/UI/**` | 5 |
| Exit assets | `Materials.meta`, `Materials/PortalRing.mat*`, `Materials/Beam.mat*`, `Textures/Beam.png*` | 7 |
| Plaster and sandstone materials | `Materials/Wall_Plaster*.mat*`, `Materials/Wall_Sandstone*.mat*` | 8 |
| Plaster and sandstone textures | `Textures/Wall_Plaster*`, `Textures/Wall_Sandstone*` | 16 |

### 3. Ty: README and screenshots (24)

`README.md`, `Docs/screenshots/**` (repo root)

## Totals

| Person | Commits | Files |
| --- | --- | --- |
| Ty | 2 | 110 |
| Vishva | 1 | 41 |
| Merit | 1 | 40 |
| Jinesh | 1 | 37 |
| Subom | 1 | 36 |

## Notes

- Stage only the listed paths (`git add -- <paths>`), never `git add .`.
- Every `.meta` file goes in the same commit as its asset, or Unity regenerates
  it with a new GUID and breaks references. A folder's own `.meta` sits next to
  the folder, not inside it, so `Assets/Settings/**` does not match
  `Assets/Settings.meta`. Stage those explicitly.
- `ProjectSettings/` files have no `.meta` files.

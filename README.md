# Gyroslash

**A first-person sword-fighting game where your phone is the sword.**

[Türkçe](README.tr.md) · [Download](https://github.com/3A-Interactive/Gyroslash/releases/latest) · [Phone app](https://github.com/3A-Interactive/mobile-v2) · [Architecture](docs/ARCHITECTURE.md)

![Unity 6.6](https://img.shields.io/badge/Unity-6000.6.10f1-black?logo=unity)
[![Tests](https://github.com/3A-Interactive/Gyroslash/actions/workflows/unity-testleri.yml/badge.svg?branch=main)](https://github.com/3A-Interactive/Gyroslash/actions/workflows/unity-testleri.yml)

![A perfect parry in the arena](docs/images/perfect-parry.jpg)

Hold an Android phone like a sword hilt and swing it. The phone streams its motion sensors to the PC over your local
network, the sword on screen follows your hand, and the enemy learns which directions you favour and starts blocking them.

The in-game text is in Turkish.

## The game

The Arena Master Brutus has the town of Taşova under his thumb, and your teacher never came back from challenging him.
You inherit the sword. Collect the seals of four champions to earn the right to fight him: five chapters, fifteen story
fights and two endings.

| | |
|---|---|
| ![An incoming attack with its direction arrow](docs/images/incoming-attack.jpg) | ![The enemy's guard is broken](docs/images/guard-break.jpg) |
| **Read the attack.** The arrow shows how to hold the blade to block. | **Break the guard.** Wear it down, then strike while it is open. |
| ![The town map](docs/images/town.jpg) | ![The inn](docs/images/inn.jpg) |
| **Live in the town** between fights. | **Rest, take quests, arm-wrestle** at the inn. |
| ![The forging mini-game](docs/images/forge.jpg) | ![The town at night](docs/images/town-night.jpg) |
| **Forge better gear** with a rhythm mini-game. | **Sleep** to heal and save. Dying sends you back to your last sleep. |

## Technical highlights

- **Phone as a motion controller.** Orientation, angular velocity and acceleration arrive as JSON over UDP at about 100 Hz.
  The phone finds the PC by broadcast, so nobody types an IP address. The PC sends vibration patterns back on hits.
- **Position without positional tracking.** Phones only report rotation reliably. A forearm model derives most of the
  hand's movement from orientation, and short pushes come from integrating acceleration only while the hand is really moving,
  which keeps drift in check. See
  [`HandPositionEstimator`](Assets/Scripts/Motion/HandPositionEstimator.cs).
- **An enemy that adapts.** It predicts your next attack from how often and in what order you use each direction. A correct
  guess shortens its reaction time, and prepared blocks are capped, so changing your habits works. No trained model involved.
- **Engine-free AI core.** The enemy AI is a separate [package](Packages/com.gyroslash.enemydefense) of plain C# with no
  `UnityEngine` reference: a state machine, swappable strategies and an injected clock.
- **500+ automated tests.** Every pull request that touches code is compiled and tested in Unity on GitHub Actions.
- **Procedural world.** The colosseum, its crowd and the town are built from code at runtime.

```mermaid
flowchart LR
    subgraph Phone["Android phone"]
        S[Motion sensors<br/>and thumb joystick]
        V[Vibration]
    end
    subgraph PC["Unity game"]
        R[PhoneReceiver] --> C[SwordController] --> D[AttackDetector]
        D -->|AttackEvent| AI[Enemy AI package]
        C --> T[SwordContact] --> AI
        AI -->|Hit / Blocked / Missed| G[RoundManager]
        G --> H[HUD, audio, effects]
    end
    S -->|UDP 9000, JSON| R
    G -->|vibration pattern| V
```

## Play

1. Download the build for Windows, macOS or Linux from [Releases](https://github.com/3A-Interactive/Gyroslash/releases/latest).
   The builds are not signed by a store: on Windows choose **More info → Run anyway**, on macOS allow it under
   **System Settings → Privacy & Security → Open Anyway**.
2. Install the [phone app](https://github.com/3A-Interactive/mobile-v2/releases/latest) on an Android 8.0+ phone.
3. Put both on the same Wi-Fi or phone hotspot, and allow the game through the firewall if asked.
4. Press **Kalibrasyon** (Calibration) in the game, point the phone forward like a sword, then press **Kalibrasyon** on the phone.

**No phone?** Press `F2` for mouse mode.

| Input | Action |
|---|---|
| Hold right mouse button and move | Turn the sword |
| Left click | Swing towards the cursor |
| `W` `A` `S` `D` | Walk |
| `R` | Re-centre the sword |
| `M` | Switch between one-to-one and assisted swings |
| `Esc` | Pause |

## Build from source

You need Unity **6000.6.10f1** and [Git LFS](https://git-lfs.com). The enemy, shield and sword models and some sounds are
Asset Store packages that cannot be redistributed, so import them yourself by following [docs/SETUP.md](docs/SETUP.md).
The project compiles and its tests run without them.

## Project layout

```text
Assets/
  Scripts/
    Phone/      UDP receiver, axis conversion, sword control, mouse fallback
    Motion/     Hand position, swing tracking, smoothing, haptics
    Combat/     Attack detection, sword contact, link to the enemy AI
    Enemy/      Procedural enemy poses
    Round/      Fight flow, enemy attacks, player movement, impact effects
    Run/        Health, guard, combo, perks and story rules
    Town/       Town map, inn, forge and dialogue
    Arena/      Colosseum, crowd, camera, lighting and music
    UI/         Menus, HUD, tutorial and settings
    UiLogic/    Scene-free UI and mini-game rules
    Editor/     Scene setup and asset generation menus
  Tests/        EditMode tests for the game code
  Sandbox/      Try the enemy AI with only a mouse
Packages/com.gyroslash.enemydefense/   Enemy AI and its tests
docs/           Architecture, protocol, decisions and setup
Tools/          Sound generator and offline compile check
```

## Documentation

- [Architecture](docs/ARCHITECTURE.md): how the systems connect
- [Protocol](docs/PROTOCOL.md): the messages between phone and PC
- [Decisions](docs/DECISIONS.md): what we chose, what we reversed and why
- [Setup](docs/SETUP.md): opening the project in Unity, tests and CI
- [Enemy AI records](docs/enemy-ai/adr/README.md): original design records, in Turkish

## Team

Made by **3A Interactive**.

| | Main area |
|---|---|
| Yiğit Emre ([@yigitemrertn](https://github.com/yigitemrertn)) | System design, phone input, sword and attack detection, integration |
| Atakan ([@atakhanyilmaz](https://github.com/atakhanyilmaz)) | Adaptive enemy AI |
| Latif ([@AbdullatifCengiz](https://github.com/AbdullatifCengiz)) | Arena, rounds, scoring and UI |
| Enes ([@nagodyasene](https://github.com/nagodyasene)) | Phone app: connection and calibration |
| Alkan ([@arukandesu](https://github.com/arukandesu)) | Phone app: sensor streaming |

## License

Our own code and assets are under the [MIT License](LICENSE). Third-party content keeps its own terms:

- The EB Garamond font is under the [SIL Open Font License](Assets/Resources/Hud/Fonts/LICENSE-EBGaramond.txt).
- Asset Store models and sounds, including where they appear in screenshots and builds, remain under their publishers' licenses.

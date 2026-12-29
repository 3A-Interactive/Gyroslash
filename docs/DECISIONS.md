# Decisions

Choices that shaped the project, including the ones we reversed. Code comments refer to them by number. New ones go at the end.

| # | Date | Decision | Why |
|---|---|---|---|
| K1 | 2026-12-10 | Replaced the first, much larger plan with a small set of documents. | The plan had outgrown what a small team could build. |
| K2 | 2026-12-10 | Unity 6.6 (6000.6.x). | The AI package already used it. |
| K3 | 2026-12-10 | Android only. No two-player mode and no trained model. | Scope. |
| K4 | 2026-12-10 | The phone sends raw sensor data and the PC detects attacks. | The logic lives in one place, and tuning needs no app update. |
| K5 | 2026-12-10 | UDP with JSON over Wi-Fi or a hotspot, port 9000. No Bluetooth. | Simple to build and debug. |
| K6 | 2026-12-10 | Attacks are read from angle and speed. No thrusts and no position. Position part changed by K14. | Phones have no positional tracking. |
| K7 | 2026-12-10 | Attack detection belongs to the game, defence and adaptation to the AI package. `AttackEvent` is the contract. | Keeps the AI independent of the input source. |
| K8 | 2026-12-10 | The enemy never blocks everything. It blocks more often as it learns. | The game has to stay winnable. |
| K9 | 2026-12-10 | The phone app is native Kotlin, not Kotlin Multiplatform. | With Android only, multiplatform adds nothing. |
| K10 | 2026-12-10 | Mouse and keyboard work as a fallback. | The game stays playable without a phone. |
| K11 | 2026-12-10 | The AI package decides the result of a contact: guarding blocks, dodging misses, anything else is a hit. | The result depends on the defence state, which only the package knows. |
| K12 | 2026-12-16 | Two repositories, game and phone app. The AI package moved into the game. | Copies in several places had drifted apart. |
| K13 | 2026-12-16 | The enemy attacks back and the player can parry. Parrying replaced by K17. | Attacking a passive target got monotonous. |
| K14 | 2026-12-24 | The sword follows short hand movements using acceleration, with limited range and a pull to the centre. | Rotation alone did not feel like holding a sword. |
| K15 | 2026-12-26 | Endless runs with lives, bosses and upgrades instead of one 60-second match. Replaced by K16. | There was nothing to lose and nothing to build up. |
| K16 | 2026-12-28 | A story with an end: five chapters, fifteen fights, two endings and a town in between. | Endless runs became repetitive. |
| K17 | 2026-12-29 | Enemy attacks are directional prompts instead of block and parry. Prompts never change direction. | Holding the right angle in time did not work well with a phone, and feints looked like a bug. |
| K18 | 2026-12-29 | The player stands still. The phone joystick and walking are gone, and the enemy closes the distance. | One hand on the sword is enough to control. |
| K19 | 2026-12-29 | Five enemy types with their own pace, damage and prompt time. | Every fight felt the same. |
| K20 | 2026-12-29 | One try per prompt, and swinging non-stop only hits the guard. | Random fast swinging won every fight. |

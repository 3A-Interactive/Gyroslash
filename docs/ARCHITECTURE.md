# Architecture

Gyroslash is two programs: an Android app that reads the phone's sensors, and a Unity game that turns them into a sword
fight. They share one contract, the [protocol](PROTOCOL.md). The phone sends raw data only; every game decision is made on the PC.

## From hand to hit

1. **`PhoneReceiver`** listens on UDP port 9000 on its own thread, so waiting for packets never stalls a frame. The latest
   sample drives rotation. All samples since the last frame are kept as well, because integrating acceleration cannot skip any.
2. **`PhoneOrientation`** converts Android's right-handed axes to Unity's left-handed ones.
3. **`SwordController`** poses the sword relative to the last re-centre, smooths it and adds the hand offset from
   `HandPositionEstimator`.
4. **`AttackDetector`** computes blade-tip velocity from the sword's direction and angular velocity, projects it on the
   screen plane and emits an `AttackEvent` through its phases: started, active, then ended or cancelled.
5. **`EnemyDefenseLink`** passes the event to the AI package, which picks a defence.
6. **`SwordContact`** reports when the blade touches the enemy. The AI package answers `Hit`, `Blocked` or `Missed`.
7. **`RoundManager`** applies the result to health, guard and combo. The HUD, sound, effects and phone vibration react to it.

### When the enemy attacks

`EnemyCombatTelegraph` decides when and from where the enemy strikes. Each strike opens a prompt in `QteRunner`: swing the way
the arrow points before time runs out, or take the hit. The rules are in `Scripts/Run/Qte.cs`, without Unity objects. While a
prompt is open only the shown direction counts, and touching the enemy does nothing. The same runner plays the finisher after an
enemy's health runs out and the last stand before the player dies, which revives the player only if no prompt is missed.

`FakePhone` sends mouse input through the same network path as a real phone, so mouse mode exercises the whole chain.

## Enemy AI package

`Packages/com.gyroslash.enemydefense` is plain C# with engine references turned off. Time comes from an injected `IClock`,
so tests can control it.

| Part | Role |
|---|---|
| `SectorClassifier`, `DefenseMapping` | Turn an attack angle into one of eight sectors, then into a guard or dodge |
| `AdaptiveDefenseStrategy` | Predicts the next sector from frequency, order and past hits, and reacts faster when right |
| `EnemyDefenseFsm` | Runs the chosen defence: observing, reacting, guarding or dodging, recovering, knocked out |
| `DefenseCoordinator` | The entry point: takes attacks and contacts, returns results |
| `Combatants` | Enemy types, guard stamina and counter-attack planning |

The prediction changes only *how fast* the enemy reacts. The defence itself always comes from the attack that is happening,
and prepared defences are capped. Repeating one direction too often is the exception: the enemy locks on to it until you change.

## Game flow

`GameFlow` moves between menu, town, fight, result, game over and epilogue. The rules live apart from the scene:

- `Scripts/Run` holds health, prompts, combo and perks. `Scripts/Run/Story` holds chapters, money, gear, quests and saves.
- `Scripts/UiLogic` holds message ordering, tutorial steps and the mini-game rules.
- `Scripts/Motion` holds the motion maths.

These three are separate assemblies, which is what lets the tests in `Assets/Tests` cover them without loading a scene.
`Scripts/Round`, `Town`, `Arena` and `UI` connect the rules to Unity objects.

## Known limits

- Hand position is an estimate. Very slow arm movement cannot be told apart from tremor and is ignored.
- The arena, town and HUD are built at runtime, so they are not visible in the scene view before pressing Play.
- Scene components often find each other at startup instead of being wired in the inspector.

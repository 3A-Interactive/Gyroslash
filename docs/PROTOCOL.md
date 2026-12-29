# Protocol

The messages between the [phone app](https://github.com/3A-Interactive/mobile-v2) and the game. Changing one side means changing the other.

- **Transport:** UDP on the local network (Wi-Fi or phone hotspot). The PC listens on port `9000`.
- **Encoding:** UTF-8 JSON, one message per packet, each with a `type`. Unknown types are ignored.
- **Phone axes:** X points to the right of the screen, Y to the top edge (the blade tip), Z out of the screen.

## Pairing

No IP address is typed. The player presses Kalibrasyon on both sides, in either order.

1. The phone broadcasts `hello` twice a second to the broadcast address of each local network and to `255.255.255.255`.
2. The PC answers the first `hello` that arrives within 60 seconds of the button press with `ack`. Otherwise it stays silent.
   While the game is running it always answers a phone it has already paired with, which covers lost packets and reconnects.
3. The phone learns the PC's address from the `ack` and sends everything else only there. After the first samples it sends
   one `recenter`.

If no packet arrives for 3 seconds, the PC treats the phone as disconnected.

## Phone to PC

### `hello`

```json
{"type":"hello","device":"Pixel 7"}
```

### `s`: sensor sample, 60 to 100 per second

```json
{"type":"s","seq":1234,"t":5678901,"q":[x,y,z,w],"g":[x,y,z],"a":[x,y,z],"j":[x,y]}
```

| Field | Meaning |
|---|---|
| `seq` | Increases by 1 per packet. Used to measure loss and order. |
| `t` | Measurement time on the phone's monotonic clock, ms. |
| `q` | Orientation quaternion in **[x, y, z, w]** order, from `GAME_ROTATION_VECTOR`. Android's `getQuaternionFromVector` returns [w, x, y, z], so reorder it. |
| `g` | Angular velocity, rad/s, from `GYROSCOPE`. |
| `a` | Acceleration without gravity, m/s², from `LINEAR_ACCELERATION`, averaged since the previous packet. Optional: without it the sword only rotates. |
| `j` | Joystick: x to the right of the screen, y to the top edge, length at most 1, `[0,0]` when released. Optional: without it the player does not walk. Dead zone and speed are set on the PC. |

### `recenter`

Makes the current orientation "forward".

```json
{"type":"recenter"}
```

## PC to phone

All messages are sent from port 9000.

### `ack`

```json
{"type":"ack"}
```

### `v`: vibration

```json
{"type":"v","ms":[30,25,30],"amp":[220,0,120]}
```

`ms` lists durations and `amp` the strength of each, 0 to 255, where 0 is a pause. Both have the same length, at most 16.
The phone plays the pattern at once and cuts off the previous one. It is never acknowledged or resent. Patterns are defined in
`Assets/Scripts/Motion/Haptics.cs`, so changing the feel needs no app update.

### `hand`

```json
{"type":"hand","left":false}
```

Tells the phone which thumb the joystick should sit under. Sent on connection, when the setting changes and every 2 seconds.
The phone assumes the right hand until told otherwise.

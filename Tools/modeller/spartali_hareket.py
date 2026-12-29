"""Spartalının klipleri: hazır animasyonlardan kesilip oyunun istediği zamanlamaya oturtulur.

Her fonksiyon saniyeyi poza çevirir. Poz: (kalça kayması, kemik dönüşleri), bkz. spartali.Library.
"""
import math
import os

import numpy as np
from mathutils import Quaternion, Vector

from spartali import ease, face, layer, mix, turn, upright

RAISED, RELEASE, CONTACT, LENGTH = 0.42, 0.80, 0.97, 1.95

# Darbenin geldiği taraf (oyuncunun ekranında): kaynak klip, gövdeye verilen yatış,
# kaynağın gerilme, bırakma, temas, savrulma ve bitiş saniyesi
STRIKES = {
    145: ("Sword_Attack", 0, .25, .31, .455, .54, 1.45),
    180: ("Sword_Attack", -24, .25, .31, .455, .54, 1.45),
    90: ("OverhandThrow", 0, .22, .27, .385, .52, 1.25),
    215: ("Sword_Regular_A", 0, .12, .17, .245, .34, .43),
    270: ("Sword_Regular_A", -34, .12, .17, .245, .34, .43),
    0: ("Sword_Regular_B", -14, .12, .165, .245, .36, .53),
    325: ("Sword_Regular_B", 12, .12, .165, .245, .36, .53),
    35: ("Sword_Regular_B", -38, .12, .165, .245, .36, .53),
}


def clips(lib):
    if "HAM" in os.environ:         # kaynağı olduğu gibi gör
        return [(n, lib.length(n), False, {}, lambda t, n=n: lib.at(n, t)) for n in os.environ["HAM"].split(",")]
    loop = lib.length("Sword_Idle")

    def idle(t):
        """Kaynak fazla çömelik; bacakları yarı yarıya ayakta duruşla karıştır, gövde dik kalsın."""
        low = lib.at("Sword_Idle", t % loop)
        return face(upright(layer(mix(low, lib.at("Idle_Shield_Loop", 0), .6), low), 10), .5)

    def stay(pose, side=.5, ahead=.30):
        """Hazır vuruşlar metrelerce ilerliyor; oyunda düşman yerinde durur, yalnızca bir adım üstüne gelir."""
        hip, rot = pose
        return Vector((hip.x * side, hip.y * ahead, hip.z)), rot

    def strike(side):
        source, roll, coil, go, hit, through, end = STRIKES[side]
        knots = [0, RAISED, RELEASE, CONTACT, CONTACT + .13, LENGTH], [coil * .4, coil, go, hit, through, end]

        def sample(t):
            lean = ease(t / RAISED) * (1 - ease((t - CONTACT - .1) / .5))
            now = stay(lib.at(source, float(np.interp(t, *knots))))
            if source.startswith("Sword_Regular"):      # çok çömeliyor; oyuncunun göz hizasında kalsın
                now = layer(mix(idle(t), now, .25), now)
                pitch = -20
            else:
                pitch = 0
            pose = turn(now, roll=roll * lean, pitch=pitch * lean, legs=.25)
            pose = face(upright(pose, 26), .6)      # iki büklüm olmasın, gözü oyuncuda kalsın
            k = ease(t / (RAISED * .8)) * (1 - ease((t - 1.32) / (LENGTH - 1.32)))
            return mix(idle(t), pose, k)
        return sample

    def lift(pose, degrees):
        """Kalkan kolunu yukarı kaldır."""
        q = Quaternion((1, 0, 0), math.radians(-degrees))
        return pose[0], {n: q @ r if n in ("LeftUpperArm", "LeftLowerArm", "LeftHand") else r for n, r in pose[1].items()}

    def guard(yaw, up=0.0, pitch=0.0):
        def sample(t):
            held = layer(idle(t), lib.at("Idle_Shield_Loop", t))
            held = lift(turn(held, yaw=yaw, pitch=pitch), up)
            return mix(idle(t), held, ease(t / .09))
        return sample

    def dodge(t):
        k = ease(t / .13) * (1 - ease((t - .24) / .31))
        hip, rot = turn(idle(t), pitch=-20, yaw=-10)
        return mix(idle(t), (hip + Vector((0, .10, -.05)), rot), k)

    def stagger(t):
        hurt = stay(lib.at("Idle_Shield_Break", .06 + min(t, 1.0) * .50))
        sway = turn(hurt, pitch=10 * ease((t - .35) / .4), roll=5 * math.sin(t * 5))
        return mix(idle(t), sway, ease(t / .09) * (1 - ease((t - 1.05) / .45)))

    def daze(t):
        a = 2 * math.pi * t / 2.2
        return turn(lib.at("Death01", .56 + .09 * math.sin(a)), roll=4 * math.sin(a + .8), pitch=3 * math.cos(a))

    def fall(t):
        return mix(idle(t), lib.at("Death01", t + .06 * min(t / .5, 1)), ease(t / .15))

    def walk(t):
        return layer(lib.at("Walk_Loop", t), mix(lib.at("Walk_Loop", t), lib.at("Idle_Shield_Loop", 0), .8))

    out = [("Idle", loop, True, {}, idle), ("Walk", lib.length("Walk_Loop"), True, dict(speed=1.0), walk)]
    for side in STRIKES:
        out.append((f"Strike_{side}", LENGTH, False, dict(raised=RAISED, release=RELEASE, contact=CONTACT), strike(side)))
    out += [("GuardLeft", .7, False, {}, guard(26)), ("GuardRight", .7, False, {}, guard(-22)), ("GuardUp", .7, False, {}, guard(4, 38, -6)),
            ("Dodge", .55, False, {}, dodge), ("Stagger", 1.5, False, {}, stagger), ("Daze", 2.2, True, {}, daze),
            ("KnockOut", 1.7, False, dict(knees=.5), fall)]
    return out

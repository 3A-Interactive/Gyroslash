"""Dövüşçülerin klipleri.

Bacaklar, duruş, sendeleme ve düşme Quaternius'un animasyonlarından gelir. Vuruşta ise silahın yolu ekrandaki okun
yönünden çizilir (QteDirections: 0 sağ, 90 üst, 180 sol, 270 alt), gövde ve kollar ona uyar: ok neredeyse silah oradan iner.
Her fonksiyon saniyeyi poza çevirir. Poz: (kalça kayması, kemik dönüşleri), bkz. iskelet.
"""
import math

from mathutils import Quaternion, Vector

from iskelet import ease, face, layer, mix, reflect, turn, upright

SIDES = (0, 45, 135, 180, 225, 270, 315)
RAISED, RELEASE, CONTACT, THROUGH = 0.42, 0.80, 0.97, 1.09


def path(keys, t):
    """keys: (saniye, vektör). Anahtarlardan yumuşak geçer, aralarında taşmaz (Fritsch-Carlson)."""
    ts, vs = [k[0] for k in keys], [Vector(k[1]) for k in keys]
    if t <= ts[0]:
        return vs[0]
    if t >= ts[-1]:
        return vs[-1]
    i = max(j for j in range(len(ts) - 1) if ts[j] <= t)
    h = [ts[j + 1] - ts[j] for j in range(len(ts) - 1)]
    out = []
    for c in range(3):
        d = [(vs[j + 1][c] - vs[j][c]) / h[j] for j in range(len(h))]

        def slope(j):
            if j == 0 or j == len(ts) - 1 or d[j - 1] * d[j] <= 0:
                return 0
            return 2 * d[j - 1] * d[j] / (d[j - 1] + d[j])
        u = (t - ts[i]) / h[i]
        out.append(vs[i][c] * (1 + 2 * u) * (1 - u) ** 2 + slope(i) * h[i] * u * (1 - u) ** 2 +
                   vs[i + 1][c] * u * u * (3 - 2 * u) - slope(i + 1) * h[i] * u * u * (1 - u))
    return Vector(out)


class Style:
    """Bir tipin silahı tutuşu. Yerler göğüs kemiğine göre, metre; -Y ileri, +X oyuncunun ekranında sağ."""
    left = None                             # sol elin saptaki yeri; None: sol el serbest (kalkan, hançer)
    rest = (-.30, -.20, -.22), (-.35, -.65, .55)        # beklerken tutma noktası ve silahın yönü
    lean, twist, lunge = 16, 34, 1.0        # gövdenin eğilmesi, dönmesi, öne adımı
    end = 1.95
    both = False                            # sağdan gelen vuruşu sol el yapar

    def wind(self, u):
        return Vector((-.10, -.16, .02)) + u * .27, u * .9 + Vector((0, .22, .18))

    def cock(self, u):
        """Bırakmadan hemen önce biraz daha gerilir."""
        g, a = self.wind(u)
        return g + u * .03 + Vector((0, .03, 0)), a + Vector((0, .18, 0))

    def hit(self, u):
        return Vector((-.04, -.42, .06)) + u * .05, Vector((0, -1, .24)) + u * .22

    def follow(self, u):
        return Vector((-.06, -.32, .03)) - u * .20, Vector((0, -.55, .22)) - u * .85

    # savunmada silah: sola, sağa, yukarı
    guards = None


class OneHand(Style):
    pass


class Daggers(Style):
    rest = (-.17, -.33, -.10), (.10, -.75, .60)
    lean, twist, lunge, end = 20, 40, .9, 1.55
    both = True

    def wind(self, u):
        return Vector((-.14, -.12, .04)) + u * .24, u * .8 + Vector((0, -.25, .25))


class Spear(Style):
    left = .44
    rest = (-.24, -.10, -.24), (.30, -.86, .42)
    lean, twist, lunge = 20, 22, 1.25

    def wind(self, u):
        return Vector((-.20, .02, -.04)) + u * .12, Vector((.06, -.72, 0)) + u * .72

    def cock(self, u):
        g, a = self.wind(u)
        return g + Vector((0, .05, 0)), a + u * .10

    def hit(self, u):
        return Vector((-.10, -.36, .02)) + u * .03, Vector((.05, -1, .16)) + u * .10

    def follow(self, u):
        return Vector((-.12, -.30, -.02)) - u * .08, Vector((.05, -1, .18)) - u * .52

    guards = ((.10, -.32, -.30), (.15, -.15, 1)), ((-.28, -.26, -.30), (-.05, -.15, 1)), ((-.30, -.26, .22), (1, -.10, .12))


class Hammer(Style):
    left = .34
    rest = (-.06, -.25, -.30), (-.42, -.16, .88)
    lean, twist, lunge, end = 26, 42, 1.3, 2.25

    def wind(self, u):
        side = Vector((-.55, 0, 0)) if u.z < -.9 else Vector()     # aşağıdan gelirken sap bacağa girmesin
        return Vector((0, -.22, -.02)) + u * .16, u * .85 + Vector((0, .30, .22)) + side

    def cock(self, u):
        g, a = self.wind(u)
        return g + u * .03, a + Vector((0, .30, 0))

    def hit(self, u):
        return Vector((-.02, -.38, -.04)) + u * .05, Vector((0, -1, .24)) + u * .18

    def follow(self, u):
        return Vector((0, -.30, -.10)) - u * .14, Vector((0, -.60, .26)) - u * .80

    guards = ((.12, -.32, -.34), (.10, -.12, 1)), ((-.24, -.28, -.34), (-.10, -.12, 1)), ((-.30, -.26, .20), (1, -.10, .10))


def clips(lib, body, style):
    loop = lib.length("Sword_Idle")
    shielded = isinstance(style, OneHand)

    def base(t):
        """Kaynak fazla çömelik; bacakları yarı yarıya ayakta duruşla karıştır, gövde dik kalsın."""
        low = lib.at("Sword_Idle", t % loop)
        legs = mix(low, lib.at("Idle_Shield_Loop", 0), .35 if style.both else .6)
        pose = face(upright(layer(legs, low), 10), .5)
        if style.both:
            pose = turn(pose, yaw=12, pitch=8)
        return pose

    def armed(pose, grip, axis, k=1.0, kl=None):
        if not style.both:
            return body.hold(pose, grip, axis, style.left, k, kl)
        # Hançer: sağ el verilen yolda, sol el bekleme yerinde
        pose = reflect(body.hold(reflect(pose), Vector(style.rest[0]) + Vector((.05, .04, -.04)), style.rest[1], None, k))
        return body.hold(pose, grip, axis, None, k)

    def idle(t):
        breath = Vector((0, 0, .008 * math.sin(2 * math.pi * t / loop)))
        if shielded:                        # kılıç eli klipten gelsin
            return base(t)
        return armed(base(t), Vector(style.rest[0]) + breath, style.rest[1])

    def strike(side):
        flip = style.both and math.cos(math.radians(side)) > .1
        a = math.radians(180 - side if flip else side)
        u = Vector((math.cos(a), 0, math.sin(a)))
        rest = style.rest
        spots = [style.wind(u), style.cock(u), style.hit(u), style.follow(u)]
        times = [RAISED, RELEASE, CONTACT, THROUGH]
        settle = THROUGH + .16
        track = [(0, rest)] + list(zip(times, spots)) + [(settle, spots[-1]), (style.end - .1, rest)]
        grips = [(t, Vector(g)) for t, (g, _) in track]
        axes = [(t, Vector(x).normalized()) for t, (_, x) in track]
        # gövde: silahın gerildiği yana döner, vururken öbür yana savrulur; yukarıdan inerken önce geriye yaslanır
        T, L = style.twist, style.lean
        cross = 6 if shielded else 0
        body_keys = [(0, (0, 0, 0)), (RAISED, (u.x * T - cross, -u.z * L * .7, -u.x * 5)), (RELEASE, (u.x * T * 1.15 - cross, -u.z * L * .85 - 2, -u.x * 7)),
                     (CONTACT, (-u.x * T * .25 + cross, L * (.75 + .25 * u.z), u.x * 4)), (THROUGH, (-u.x * T * .8 + cross, L * (.70 + .5 * u.z), u.x * 7)),
                     (settle, (-u.x * T * .85 + cross, L * (.65 + .5 * u.z), u.x * 6)), (style.end, (0, 0, 0))]
        # adım: önce ağırlığı geriye al, sonra üstüne gel
        feet = [(0, (0, 0, 0)), (RAISED, (0, .07, -.02)), (RELEASE, (0, .09, -.04 - .05 * max(0, -u.z))), (CONTACT, (0, -.20 * style.lunge, -.07)),
                (settle, (0, -.21 * style.lunge, -.08)), (style.end, (0, 0, 0))]

        def sample(t):
            pose = base(t)
            lunge = ease((t - RELEASE + .06) / .2) * (1 - ease((t - settle) / (style.end - settle)))
            step = lib.at("Sword_Attack", .47)
            pose = layer(mix(pose, (pose[0], step[1]), .65 * lunge), pose)
            yaw, pitch, roll = path(body_keys, t)
            pose = turn(pose, yaw=yaw, pitch=pitch, roll=roll, legs=.18)
            pose = face((pose[0] + path(feet, t) / body.height, pose[1]), .55)
            k = 1.0
            if shielded:
                k = ease(t / .25) * (1 - ease((t - settle - .1) / (style.end - settle - .15)))
            pose = armed(pose, path(grips, t), path(axes, t), k)
            return reflect(pose) if flip else pose

        def smooth(t):
            """Aynalı vuruş beklemeden aynalı duruşa sıçramasın."""
            pose = sample(t)
            if flip:
                pose = mix(idle(t), pose, ease(t / .30) * (1 - ease((t - style.end + .4) / .4)))
            return pose
        return smooth

    def lift(pose, degrees):
        """Kalkan kolunu yukarı kaldır."""
        q = Quaternion((1, 0, 0), math.radians(-degrees))
        return pose[0], {n: q @ r if n in ("LeftUpperArm", "LeftLowerArm", "LeftHand") else r for n, r in pose[1].items()}

    def guard(which):
        yaw, up, pitch = ((26, 0, 0), (-22, 0, 0), (4, 38, -6))[which]

        def sample(t):
            k = ease(t / .09)
            if shielded:
                held = layer(idle(t), lib.at("Idle_Shield_Loop", t))
                return mix(idle(t), lift(turn(held, yaw=yaw, pitch=pitch), up), k)
            pose = turn(base(t), yaw=yaw * .6, pitch=pitch - 4)
            if style.guards:
                grip, axis = style.guards[which]
                return mix(idle(t), body.hold(pose, grip, axis, style.left), k)
            # Hançerler çapraz: yukarıda baş üstünde, yanlarda o tarafta
            x, z = ((.12, .02), (-.12, .02), (0, .24))[which]
            held = body.hold(pose, (x - .05, -.36, z - .03), (.62, -.12, .75))
            held = reflect(body.hold(reflect(held), (-x - .05, -.40, z), (.62, -.12, .75)))
            return mix(idle(t), held, k)
        return sample

    def loosen(pose, t, back=None):
        """Darbe yiyince sol el saptan kopar, sağ el silahı sarkıtır."""
        if shielded:
            return pose
        k = 1 - ease(t / .16)
        if back:
            k = max(k, ease((t - back + .35) / .35))
        pose = body.point(pose, (-.35, -.80, -.25), 1 - k)
        return armed(pose, *style.rest, k) if k > 0 else pose

    def stay(pose, side=.5, ahead=.30):
        hip, rot = pose
        return Vector((hip.x * side, hip.y * ahead, hip.z)), rot

    def dodge(t):
        k = ease(t / .13) * (1 - ease((t - .24) / .31))
        hip, rot = turn(idle(t), pitch=-20, yaw=-10)
        return mix(idle(t), (hip + Vector((0, .10, -.05)), rot), k)

    def stagger(t):
        hurt = stay(lib.at("Idle_Shield_Break", .06 + min(t, 1.0) * .50))
        sway = turn(hurt, pitch=10 * ease((t - .35) / .4), roll=5 * math.sin(t * 5))
        return loosen(mix(base(t), sway, ease(t / .09) * (1 - ease((t - 1.05) / .45))), t, 1.5)

    def daze(t):
        a = 2 * math.pi * t / 2.2
        pose = turn(lib.at("Death01", .56 + .09 * math.sin(a)), roll=4 * math.sin(a + .8), pitch=3 * math.cos(a))
        return pose if shielded else body.point(pose, (-.45, -.85, -.12))

    def fall(t):
        pose = mix(base(t), lib.at("Death01", t + .06 * min(t / .5, 1)), ease(t / .15))
        return pose if shielded else loosen(body.point(pose, (-.55, -.80, -.05), ease((t - .16) / .3)), t)

    def walk(t):
        pose = lib.at("Walk_Loop", t)
        if shielded:
            return layer(pose, mix(pose, lib.at("Idle_Shield_Loop", 0), .8))
        return armed(upright(face(pose, .5), 8), *style.rest)

    out = [("Idle", loop, True, {}, idle), ("Walk", lib.length("Walk_Loop"), True, dict(speed=1.0), walk)]
    for side in SIDES:
        out.append((f"Strike_{side}", style.end, False, dict(raised=RAISED, release=RELEASE, contact=CONTACT), strike(side)))
    out += [("GuardLeft", .7, False, {}, guard(0)), ("GuardRight", .7, False, {}, guard(1)), ("GuardUp", .7, False, {}, guard(2)),
            ("Dodge", .55, False, {}, dodge), ("Stagger", 1.5, False, {}, stagger), ("Daze", 2.2, True, {}, daze),
            ("KnockOut", 1.7, False, dict(knees=.5), fall)]
    return out

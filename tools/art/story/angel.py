"""The Angel of Death (story NPC, Big Tentacle Bill's master), after the user's reference: a floating seraph seen
almost from the front, pale grey skin and a bald, gaunt head, a grey robe, six great brown wings fanned out behind
her, two upper arms holding a pale triangle above her head, one hand holding a glowing red heart, a dark book at her
waist, no legs (the robe ends in long trailing tendrils of cloth), and in her right hand a heavy greatsword whose
dark blade glows red-hot along its core and burns with flickering flames.

States: idle (hovering, sword point down), fly (wings beating), raise (sword lifted overhead, wings opening),
strike (the burning blade slammed down).
Visibility groups: fl0..fl5 (six flame shapes, cycled frame by frame so the fire flickers).
Emissive: R = blade core + outer flames (tinted orange-red in game), G = eyes + heart, B = the flames' hot cores (yellow-white).
Run:  blender -b --factory-startup -P angel.py -- --out angel.blend   (then render_char.py + bake_char.py,
      see tools/art/common/make_char.sh; the sheet goes to Resources/Art/Characters/Angel)
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'common'))
import kit  # noqa: E402
from kit import part, cat, box, tube, ellipsoid, shell, extrude2d, S, TAU  # noqa: E402

# Wing outline in its joint's XZ plane, pointing out along +X; ragged primaries along the lower edge.
WING = [(-0.06, 0.04), (0.10, 0.14), (0.40, 0.20), (0.75, 0.17), (1.05, 0.10), (1.30, 0.02), (1.46, -0.06),
        (1.26, -0.08), (1.38, -0.16), (1.14, -0.15), (1.22, -0.25), (0.98, -0.22), (1.02, -0.33),
        (0.80, -0.28), (0.80, -0.38), (0.60, -0.31), (0.56, -0.40), (0.40, -0.30), (0.22, -0.24),
        (0.06, -0.14), (-0.06, -0.06)]
COVERT = [(-0.06, 0.04), (0.10, 0.12), (0.40, 0.16), (0.66, 0.10), (0.52, -0.02), (0.30, -0.08), (0.08, -0.08),
          (-0.05, -0.03)]
# wing: (name suffix, height on the chest, length scale, rest elevation in degrees: negative = raised)
WINGS = [('U', 0.22, 1.05, -58), ('M', 0.14, 1.18, -14), ('D', 0.02, 0.86, 28)]


def flames(k):
    """Flame tongues licking off the blade (blade along +X from 0.2 to 1.6); variant k flickers differently.
    Each tongue is a curved, wavy five-point flame with a hot inner core, plus loose flame bits flicking off the tips.
    Returns (outer, core) geometry: outer burns orange-red (R mask), the core yellow-white (B mask)."""
    rnd = random.Random(31 + k * 7)
    outer, core = [], []
    x = 0.20
    while x < 1.56:
        w = rnd.uniform(0.10, 0.18)
        along = 1.0 - 0.45 * (x / 1.62)
        lean = rnd.uniform(-0.10, 0.03)
        for side in (1, -1):
            h = rnd.uniform(0.26, 0.52) * along * (1.0 if side > 0 else 0.7)
            b = 0.05 * side
            wob = rnd.uniform(-0.03, 0.03)
            pts = [(x - w / 2, b), (x - w * 0.42 + wob, b + side * h * 0.45), (x + lean, b + side * h),
                   (x + w * 0.3 + wob + lean * 0.4, b + side * h * 0.5), (x + w / 2, b)]
            outer.append(extrude2d(pts, 0.0, 0.05))
            ch = h * rnd.uniform(0.3, 0.42)
            cpts = [(x - w * 0.25, b), (x - w * 0.2, b + side * ch * 0.5), (x + lean * 0.6, b + side * ch),
                    (x + w * 0.18, b + side * ch * 0.45), (x + w * 0.25, b)]
            core.append(extrude2d(cpts, -0.03, 0.012))
            if rnd.random() < 0.35:   # a loose flame bit flicking off the tip
                fx, fz = x + lean * 1.4, b + side * (h + rnd.uniform(0.04, 0.10))
                s_ = rnd.uniform(0.025, 0.045)
                outer.append(extrude2d([(fx - s_, fz), (fx, fz - s_ * side), (fx + s_, fz), (fx, fz + s_ * 1.6 * side)], 0.0, 0.04))
        x += w * rnd.uniform(0.6, 0.9)
    # a flame wrapping the point of the blade
    tip = [(1.50, -0.10), (1.66, -0.06), (1.78 + 0.04 * (k % 2), 0.0), (1.66, 0.07), (1.50, 0.12)]
    outer.append(extrude2d(tip, 0.0, 0.05))
    core.append(extrude2d([(1.52, -0.04), (1.66, 0.0), (1.52, 0.05)], -0.03, 0.012))
    o, c = cat(*outer), cat(*core)
    # The same fire turned a quarter around the blade, so it reads from any angle (the blade is seen at a slant).
    rnd2 = random.Random(77 + k)
    def turn(g, sx):
        V, F, closed = g
        return [type(v)((v.x + sx, v.z * 0.8, -v.y)) for v in V], F, closed
    sx = rnd2.uniform(0.03, 0.07)
    return cat(o, turn(o, sx)), cat(c, turn(c, sx))


def tendrils():
    """Long ragged cloth tendrils hanging from the robe, each a wavy chain of tapering tubes."""
    rnd = random.Random(5)
    out = []
    for k in range(11):
        a = TAU * k / 11 + rnd.uniform(-0.2, 0.2)
        x0, y0 = 0.17 * math.cos(a), 0.21 * math.sin(a)
        length = rnd.uniform(0.75, 1.15) * (1.0 if abs(math.sin(a)) < 0.8 else 0.8)
        segs = 6
        r0 = rnd.uniform(0.04, 0.06)
        ph = rnd.uniform(0, TAU)
        pts = []
        for i in range(segs + 1):
            t = i / segs
            pts.append((x0 * (1 - 0.6 * t) + 0.05 * math.sin(ph + t * 5), y0 * (1 - 0.5 * t) + 0.04 * math.cos(ph + t * 4),
                        -length * t))
        for i in range(segs):
            t0, t1 = i / segs, (i + 1) / segs
            out.append(tube(pts[i], pts[i + 1], r0 * (1 - 0.8 * t0), r0 * (1 - 0.8 * t1), 8))
    return cat(*out)


def build():
    rp = kit.humanoid(thigh=0.50, shin=0.48, ankle=0.09, hip_w=0.10, spine=0.15, chest=0.24, neck=0.20, head=0.08,
                      sh_w=0.21, sh_z=0.17, upper=0.32, fore=0.30)
    kit.set_rig(rp)
    kit.weapon('sword', 'R', 'sw')
    kit.arms({'R': ('shroud', 'pale'), 'L': ('shroud', 'pale')}, r=(0.06, 0.045, 0.045, 0.035), hand=(0.07, 0.06, 0.08),
             hand_mat='pale')
    # robe: a short skirt from the hips, then the tendrils (on their own joint so they sway)
    jag = [0.05 * math.sin(k * 2.3) - 0.04 * (k % 2) for k in range(19)]
    part('skirt', 'pelvis_geo', 'pelvis', 'shroud',
         shell((0, 0), -180, 180, [(0.08, 0.16, 0.18), (-0.18, 0.20, 0.23), (-0.36, 0.22, 0.25)], 18, jag))
    kit.joint('tails', 'pelvis_geo', (0, 0, -0.26))
    part('tendrils', 'tails', 'tails', 'shroud', tendrils())
    part('belly', 'spine_geo', 'spine', 'shroud', ellipsoid((0.0, 0, 0.07), (0.14, 0.16, 0.14)))
    part('sash', 'spine_geo', 'spine', 'ash', shell((0, 0), -180, 180, [(-0.02, 0.15, 0.17), (0.05, 0.15, 0.17)], 18))
    part('book', 'spine_geo', 'spine', 'beak', box((0.16, 0, 0.0), (0.07, 0.17, 0.15)), bevel=0.01)
    part('pages', 'spine_geo', 'spine', 'bone', box((0.155, 0, 0.0), (0.06, 0.15, 0.135)))
    part('torso', 'chest_geo', 'chest', 'shroud', ellipsoid((0.01, 0, 0.06), (0.15, 0.19, 0.18)))
    part('collar', 'chest_geo', 'chest', 'ash', shell((0, 0), -180, 180, [(0.12, 0.15, 0.18), (0.24, 0.10, 0.12)], 16))
    part('collarbone', 'chest_geo', 'chest', 'pale', ellipsoid((0.06, 0, 0.20), (0.07, 0.11, 0.05)))
    # head: gaunt, bald, pale; dark sockets with a red glint
    H = 'head_geo'
    part('neck_p', H, 'head', 'pale', tube((0, 0, -0.14), (0.01, 0, 0.0), 0.045, 0.05))
    part('skull', H, 'head', 'pale', ellipsoid((0.0, 0, 0.08), (0.10, 0.09, 0.125)))
    part('jaw', H, 'head', 'pale', ellipsoid((0.04, 0, -0.01), (0.07, 0.065, 0.06)))
    for y in (-0.035, 0.035):
        part('sock%s' % ('R' if y < 0 else 'L'), H, 'head', 'feather', ellipsoid((0.085, y, 0.075), (0.02, 0.026, 0.018)))
        part('eye%s' % ('R' if y < 0 else 'L'), H, 'head', 'red', ellipsoid((0.098, y, 0.075), (0.008, 0.011, 0.008)))
    # the heart, held in the left hand at the chest
    part('heart', 'wr_L', 'wr_L', 'red', cat(ellipsoid((0.04, -0.02, -0.07), (0.045, 0.04, 0.05)),
                                             ellipsoid((0.04, 0.02, -0.07), (0.045, 0.04, 0.05)),
                                             ellipsoid((0.04, 0, -0.11), (0.03, 0.035, 0.04))))
    # upper arms: their joints are turned so they swing in the body's side-to-side plane
    for s, sy in (('R', -1), ('L', 1)):
        kit.joint('ua_' + s, 'chest_geo', (-0.02, 0.17 * sy, 0.17), 'XYZ', 90 * sy)
        kit.joint('ue_' + s, 'ua_' + s, (0, 0, -0.30))
        kit.joint('uw_' + s, 'ue_' + s, (0, 0, -0.28))
        part('uupper_' + s, 'ua_' + s, 'ua_' + s, 'shroud', cat(ellipsoid((0, 0, 0), (0.055,) * 3),
                                                               tube((0, 0, 0), (0, 0, -0.30), 0.05, 0.04)))
        part('ufore_' + s, 'ue_' + s, 'ue_' + s, 'pale', tube((0, 0, 0), (0, 0, -0.28), 0.04, 0.032))
        part('uhand_' + s, 'uw_' + s, 'uw_' + s, 'pale', box((0, 0, -0.04), (0.06, 0.05, 0.08)), bevel=0.01)
    # the triangle held above her head (faces the camera)
    kit.joint('halo', 'chest_geo', (0.0, 0, 0.0), 'XYZ', 90)
    v = [(-0.26, 0.0, 0.76), (0.26, 0.0, 0.76), (0.0, 0.0, 1.20)]
    part('triangle', 'halo', 'halo', 'bone', cat(*[tube(v[i], v[(i + 1) % 3], 0.028, 0.028, 8) for i in range(3)]))
    part('triangle_eye', 'halo', 'halo', 'bone', ellipsoid((0.0, 0.0, 0.90), (0.035, 0.035, 0.035)))
    # six brown wings fanned out behind her, in the body's side-to-side plane
    for s, sy in (('R', -1), ('L', 1)):
        for k, z, sc, _ in WINGS:
            n = 'w%s_%s' % (k, s)
            kit.joint(n, 'chest_geo', (-0.24, 0.08 * sy, z), 'XYZ', 90 * sy)
            part(n, n, n, 'pinion', extrude2d([(x * sc, zz * sc) for x, zz in WING], 0.0, 0.03), smooth=False)
            part(n + '_cov', n, n, 'beak', extrude2d([(x * sc, zz * sc) for x, zz in COVERT], 0.02, 0.02), smooth=False)
            part(n + '_bone', n, n, 'pinion', tube((0.0, 0, 0.04), (0.66 * sc, 0, 0.12 * sc), 0.035, 0.02, 8))
    # the greatsword along +X of the sword joint
    W = 'sword'
    part('grip', W, W, 'boots', tube((-0.16, 0, 0), (0.12, 0, 0), 0.028, 0.028, 10))
    part('pommel', W, W, 'beak', ellipsoid((-0.19, 0, 0), (0.045, 0.045, 0.045)))
    part('guard', W, W, 'beak', box((0.14, 0, 0), (0.06, 0.05, 0.40)), bevel=0.012)
    part('blade', W, W, 'gunmetal',
         extrude2d([(0.17, -0.085), (1.30, -0.075), (1.62, 0.0), (1.30, 0.075), (0.17, 0.085)], 0.0, 0.035), smooth=False)
    part('core', W, W, 'charge',
         extrude2d([(0.20, -0.028), (1.32, -0.022), (1.52, 0.0), (1.32, 0.022), (0.20, 0.028)], -0.022, 0.012), smooth=False)
    for k in range(NFLAME):
        o, i = flames(k)
        part('flame%d' % k, W, W, 'ember', o, smooth=False, group='fl%d' % k)
        part('flame_in%d' % k, W, W, 'talisman', i, smooth=False, group='fl%d' % k)
    return rp


YAW = -40  # turned most of the way toward the camera
BASE = dict(dz=0.3, yaw=YAW, lean=0, spine=0, chest=0, head=4, hipR=0, knR=0, hipL=0, knL=0,
            shR=20, elR=40, sw=-50, shL=40, elL=120)


def wings(lift=0.0, beat=0.0, phase=0.0):
    """Rotations of the six wings: lift raises them all, beat flaps them (the lower ones lag behind)."""
    r = {}
    for s in 'RL':
        for j, (k, _, _, el) in enumerate(WINGS):
            r['w%s_%s' % (k, s)] = el - lift + beat * S(phase - 0.5 * j)
    return r


def upper_arms(lift=0.0):
    """The upper pair holds the triangle above the head; lift raises arms and triangle together."""
    return {'ua_R': -162 - lift, 'ua_L': -162 - lift, 'ue_R': 8, 'ue_L': 8}


def P(rot, **kw):
    d = dict(BASE)
    d.update(kw)
    d['rot'] = rot
    return d


NFLAME = 6


def fire(i):
    return ['fl%d' % (i % NFLAME)]


def idle(i, n):
    b = S(TAU * i / n)
    rot = wings(beat=6, phase=TAU * i / n)
    rot.update(upper_arms(2 * b))
    rot['tails'] = 5 * S(TAU * i / n + 1.0)
    return P(rot, dz=0.3 + 0.04 * b, chest=1 * b, head=4 - 1 * b, show=fire(i))


def fly(i, n):
    f = TAU * i / n
    rot = wings(lift=6, beat=28, phase=f)
    rot.update(upper_arms(4 * S(f)))
    rot['tails'] = 16 + 6 * S(f + 1.0)
    return P(rot, dz=0.36 + 0.07 * S(f), lean=8, head=8, shR=28, elR=36, sw=-64, show=fire(i))


def raise_(i, n):
    t = kit.ease(min(1.0, i / (n - 2)))
    rot = wings(lift=16 * t, beat=4, phase=TAU * i / n)
    rot.update(upper_arms(6 * t))
    rot['tails'] = 4
    return P(rot, dz=0.3 - 0.04 * t, lean=-6 * t, head=4 - 10 * t,
             shR=20 + 150 * t, elR=40 - 30 * t, sw=-50 + 162 * t, show=fire(i))


STRIKE = [(0.0, 112), (0.35, 60), (0.75, -20), (1.0, -52), (1.0, -56), (0.95, -56)]


def strike(i, n):
    k, sw = STRIKE[i]
    rot = wings(lift=16 - 30 * k, beat=0)
    rot.update(upper_arms(6 - 6 * k))
    rot['tails'] = -8 * k
    return P(rot, dz=0.26 - 0.14 * k, lean=-6 + 26 * k, head=-6 + 16 * k,
             shR=170 - 120 * k, elR=10 + 10 * k, sw=sw, show=fire(i))


ANIMS = [
    dict(name='idle', n=6, fps=8, loop=True, pose=idle),
    dict(name='fly', n=6, fps=10, loop=True, pose=fly),
    dict(name='raise', n=6, fps=8, loop=False, pose=raise_),
    dict(name='strike', n=6, fps=14, loop=False, pose=strike),
]

META = dict(cell_w=5.2, cell_h=4.8, pad_bottom=0.6,
            pivot_note='ground below her centre; she hovers about 0.3 above it, faces right and mostly toward the camera',
            emissive_encoding='R = blade core + outer flames, G = eyes + heart, B = flame cores; A = 255 where any mask is set')

if __name__ == '__main__':
    a = kit.args()
    kit.init()
    build()
    kit.animate(ANIMS, META, a['out'])

"""Daughter: the Ronin's young daughter for the story intro (body about 0.8 x 1.05). A dark indigo kimono with a
blood-red obi, a pale face, black hair tied up with a red ribbon. Same rig family, poses and animations as the
grunt (idle, walk, attack, hurt, death); only idle, walk, hurt and death are used (she is slain in the riot).

Run:  blender -b --factory-startup -P daughter.py -- --out daughter.blend   (see tools/art/common/make_char.sh)
"""
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'common'))
import kit  # noqa: E402
from kit import part, cat, box, tube, ellipsoid, ecyl, shell, lathe, extrude2d, S, C, TAU  # noqa: E402


def _ring(cx, cz, r0, r1, n, skip=(), y0=0.0, t=0.012, a_off=0.0, fill=0.8):
    """Flat ring in the XZ plane (faces the camera) built from n arc segments; indices in skip are missing."""
    import math
    seg = []
    for j in range(n):
        if j in skip:
            continue
        a0 = a_off + TAU * j / n
        pts = []
        for t_ in (0, 1):
            a = a0 + t_ * TAU / n * fill
            pts.append((cx + r1 * math.cos(a), cz + r1 * math.sin(a)))
        for t_ in (1, 0):
            a = a0 + t_ * TAU / n * fill
            pts.append((cx + r0 * math.cos(a), cz + r0 * math.sin(a)))
        seg.append(extrude2d(pts, y0, t))
    return cat(*seg)


def _wing(root, span, drop, y0, t=0.02, feathers=6, ragged=0.0):
    """Folded wing seen from the side (XZ plane): a leading edge up and back from root, feathers hanging down."""
    rx, rz = root
    elbow = (rx - span * 0.35, rz + drop * 0.9)
    tip = (rx - span, rz + drop * 0.55)
    pts = [(rx, rz), elbow, tip]
    for k in range(feathers + 1):
        u = k / feathers
        x = tip[0] + (rx - 0.02 - tip[0]) * u
        z = tip[1] - drop * (0.55 + 0.9 * (1 - abs(u - 0.35))) - (ragged * (k % 2))
        pts.append((x, z))
        if k < feathers:
            pts.append((x + (rx - tip[0]) / feathers * 0.5, z + drop * 0.35))
    pts.append((rx, rz - drop * 0.25))
    return extrude2d(pts, y0, t)


def _claws(side, n=3, length=0.09, r=0.012, spread=0.022):
    w = 'wr_' + side
    return [tube((0.02, (k - (n - 1) / 2) * spread, -0.06), (0.06, (k - (n - 1) / 2) * spread * 1.3, -0.06 - length), r, 0.002, 6)
            for k in range(n)]


def build():
    rp = kit.humanoid(thigh=0.21, shin=0.20, ankle=0.05, hip_w=0.06, spine=0.08, chest=0.11, neck=0.10, head=0.05,
                      sh_w=0.11, sh_z=0.08, upper=0.15, fore=0.14)
    kit.set_rig(rp)
    kit.legs(thigh_mat='suit', shin_mat='bone', boot_mat='pinion', r=(0.045, 0.035, 0.03, 0.024), boot=(0.10, 0.045, 0.04))
    kit.arms({'R': ('suit', 'suit'), 'L': ('suit', 'suit')}, r=(0.03, 0.026, 0.028, 0.03), hand=(0.035, 0.03, 0.045), hand_mat='bone')
    for s in 'RL':   # wide kimono sleeves
        part('sleeve_' + s, 'el_' + s, 'el_' + s, 'suit', shell((0, 0), 0, 360, [(0.02, 0.035, 0.035), (-0.15, 0.065, 0.065)], 12))
    part('hips', 'pelvis_geo', 'pelvis', 'suit', ellipsoid((0, 0, -0.02), (0.08, 0.09, 0.07)))
    part('kimono_skirt', 'pelvis_geo', 'pelvis', 'suit', shell((0, 0), -180, 180, [(0.03, 0.09, 0.095), (-0.20, 0.13, 0.13)], 16))
    part('belly', 'spine_geo', 'spine', 'suit', ellipsoid((0.0, 0, 0.04), (0.075, 0.085, 0.07)))
    part('torso', 'chest_geo', 'chest', 'suit', ellipsoid((0.0, 0, 0.03), (0.085, 0.10, 0.10)))
    part('collar', 'chest_geo', 'chest', 'bone', cat(box((0.08, -0.03, 0.06), (0.02, 0.02, 0.10), (0, 0, 0), ), box((0.08, 0.03, 0.06), (0.02, 0.02, 0.10))))
    part('obi', 'spine_geo', 'spine', 'olive', ecyl((0, 0), 0.0, 0.07, 0.085, 0.095, 18))
    part('obi_bow', 'spine_geo', 'spine', 'olive', cat(ellipsoid((-0.10, -0.03, 0.04), (0.03, 0.03, 0.035)), ellipsoid((-0.10, 0.03, 0.04), (0.03, 0.03, 0.035))))
    H = 'head_geo'
    part('neck_m', H, 'head', 'bone', tube((0, 0, -0.08), (0, 0, 0.0), 0.022, 0.022))
    part('face', H, 'head', 'bone', ellipsoid((0.015, 0, 0.04), (0.068, 0.062, 0.072)))
    part('eyes', H, 'head', 'helmet', cat(box((0.078, -0.022, 0.045), (0.01, 0.012, 0.014)), box((0.078, 0.022, 0.045), (0.01, 0.012, 0.014))))
    part('hair', H, 'head', 'feather', cat(ellipsoid((-0.01, 0, 0.07), (0.07, 0.068, 0.06)),
                                           shell((0, 0), 60, 300, [(0.08, 0.072, 0.066), (-0.02, 0.074, 0.068)], 12),
                                           box((0.07, 0, 0.10), (0.03, 0.10, 0.03), (0, -20, 0))))
    part('bun', H, 'head', 'feather', ellipsoid((-0.05, 0, 0.13), (0.035, 0.035, 0.035)))
    part('ribbon', H, 'head', 'olive', cat(box((-0.07, 0, 0.13), (0.015, 0.08, 0.025)), box((-0.09, -0.02, 0.10), (0.01, 0.015, 0.06), (0, -20, 0))))
    return rp


BASE = dict(dz=-0.02, lean=5, spine=2, chest=3, head=4, hipR=14, knR=18, hipL=-12, knL=14,
            shR=6, elR=16, wp=28, shL=-6, elL=26)
FEET = (0.09, -0.08)  # planted ankle x (R front, L back) for the standing poses


def P(**kw):
    d = dict(BASE)
    d.update(kw)
    return d


def stand(dx=0.0, dz=-0.02, lean=5.0, fR=FEET[0], fL=FEET[1], zR=0.0, zL=0.0, **kw):
    """Pose with the feet planted (IK legs): the body moves, the feet stay put."""
    p = P(dx=dx, dz=dz, lean=lean, **kw)
    p.update(kit.plant(kit.HUMANP, dx, dz, fR, fL, lean, zR, zL))
    return p


def idle(i, n):
    # 8-frame breath (in over 0..3, out over 4..7) with a slow weight shift onto the front foot and back
    b = S(TAU * i / n)
    w = S(TAU * i / n - 0.9)
    return stand(dx=0.018 * w, dz=-0.025 + 0.012 * b, lean=5 + 1.5 * w, chest=3 + 3 * b, spine=2 + 1 * b,
                 head=4 - 2 * b, shR=6 + 3 * b, elR=16 - 2 * b, wp=28 + 4 * b - 2 * w, shL=-6 + 4 * b + 3 * w, elL=26 + 4 * b)


# Trot: 10 frames, contact (0/5), down (1/6), passing (2-3/7-8), up/flight (4/9). The fps is solved from
# gruntSpeed 3.5 so the stance foot sweeps back at exactly the run speed (no foot sliding).
WALK_N, SPEED, HALF_STRIDE, DUTY = 10, 2.6, 0.19, 0.38
WALK_FPS, WALK_D = kit.gait_fps(WALK_N, SPEED, HALF_STRIDE, DUTY)


def walk(i, n):
    g = kit.gait(i, n, kit.HUMANP, SPEED, WALK_FPS, duty=DUTY, lift=0.16, bob=0.035, lean=12)
    u = g.pop('u')
    sw = C(TAU * u)                      # +1 at right contact: left arm forward
    bob2 = C(2 * TAU * (u - 0.08))       # +1 at each down pose
    p = P(lean=12, chest=4 - 2 * bob2, spine=2, head=8 + 2 * bob2, pelvis=-3 * sw,
          shL=-2 + 38 * sw, elL=40 - 14 * sw,
          shR=-2 - 34 * sw + 3 * bob2, elR=34 + 6 * bob2, wp=22 - 9 * bob2 - 4 * sw)  # spear dips after each footfall
    p.update(g)
    return p


# Thrust (presentation only: grunts deal contact damage). Anticipation (pull back, coil) -> lunge with the front
# foot stepping in -> full extension with the tip glinting -> overshoot -> recover.

def ATTACK_POSES():
    return [
    stand(dx=-0.04, dz=-0.05, lean=0, chest=-2, head=2, shR=14, elR=84, wp=16, shL=20, elL=60),
    stand(dx=-0.08, dz=-0.07, lean=-6, chest=-5, head=0, shR=-6, elR=100, wp=10, shL=34, elL=56),
    stand(dx=0.08, dz=-0.08, lean=16, chest=6, head=10, fR=0.30, zR=0.05, shR=66, elR=24, wp=3, shL=-10, elL=30),
    stand(dx=0.17, dz=-0.11, lean=24, chest=8, head=14, fR=0.40, shR=88, elR=4, wp=-1, shL=-32, elL=16),
    stand(dx=0.18, dz=-0.12, lean=26, chest=9, head=15, fR=0.40, shR=92, elR=2, wp=-6, shL=-36, elL=14),
    stand(dx=0.11, dz=-0.08, lean=15, chest=6, head=10, fR=0.34, shR=64, elR=30, wp=14, shL=-16, elL=26),
    stand(dx=0.03, dz=-0.04, lean=8, chest=4, head=6, fR=0.20, shR=48, elR=44, wp=24, shL=-8, elL=26),
]


def HURT_POSES():
    return [stand(dx=-0.10, dz=-0.05, lean=-20, spine=-6, chest=-10, head=-26, shR=66, elR=64, wp=66, shL=56, elL=44),
        stand(dx=-0.11, dz=-0.06, lean=-22, spine=-6, chest=-11, head=-22, shR=62, elR=60, wp=58, shL=50, elL=42),
        stand(dx=-0.06, dz=-0.05, lean=-10, spine=-3, chest=-5, head=-10, shR=54, elR=54, wp=44, shL=24, elL=36),
        stand(dx=-0.02, dz=-0.03, lean=1, chest=1, head=0, shR=46, elR=50, wp=33, shL=2, elL=30)]


def DEATH_POSES():
    return [HURT_POSES()[0],
         stand(dx=-0.13, dz=-0.09, lean=-24, chest=-10, head=-24, fL=-0.30, zL=0.0, shR=74, elR=44, wp=96, shL=82, elL=30),
         P(dx=-0.12, dz=-0.24, lean=-26, chest=-8, head=-15, hipR=60, knR=100, anR=10, hipL=50, knL=105, anL=10, shR=92, elR=30, wp=130, shL=96, elL=20),
         P(dx=-0.18, dz=-0.40, lean=-58, chest=-8, head=-34, hipR=85, knR=70, hipL=75, knL=80, shR=124, elR=20, wp=160, shL=132, elL=20),
         P(dx=-0.23, dz=-0.52, lean=-88, spine=-2, chest=-2, head=-94, hipR=104, knR=34, anR=60, hipL=98, knL=44, anL=60,
           shR=176, elR=15, wp=178, shL=172, elL=10),
         P(dx=-0.23, dz=-0.48, lean=-84, spine=-2, chest=-2, head=-84, hipR=92, knR=26, anR=70, hipL=88, knL=36, anL=66,
           shR=170, elR=14, wp=174, shL=166, elL=10),
         P(dx=-0.23, dz=-0.51, lean=-86, spine=-1, chest=-1, head=-90, hipR=96, knR=20, anR=75, hipL=92, knL=30, anL=70,
           shR=178, elR=10, wp=180, shL=172, elL=8)]

ANIMS = [
    dict(name='idle', n=8, fps=8, loop=True, pose=idle),
    dict(name='walk', n=WALK_N, fps=WALK_FPS, loop=True, pose=walk),
    dict(name='attack', n=7, fps=16, loop=False, pose=lambda i, n: ATTACK_POSES()[i]),
    dict(name='hurt', n=4, fps=16, loop=False, pose=lambda i, n: HURT_POSES()[i]),
    dict(name='death', n=7, fps=12, loop=False, pose=lambda i, n: DEATH_POSES()[i]),
]

META = dict(cell_w=3.0, cell_h=2.0, pad_bottom=0.25,
            pivot_note='feet centre = bottom-centre of the 1.0 x 1.3 collision body; sprites face right',
            emissive_encoding='no glows (R, G, B unused)')

if __name__ == '__main__':
    a = kit.args()
    kit.init()
    build()
    kit.animate(ANIMS, META, a['out'])

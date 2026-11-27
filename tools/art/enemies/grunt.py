"""Grunt: hollow thrall (body 1.0 x 1.3), a dead pikeman risen as a horned ghoul: grey flesh over bone, open ribs
with a red ember heart, a bare spine with bone spikes, a long horned skull with red sockets, a serrated bone spear.

Run:  blender -b --factory-startup -P grunt.py -- --out grunt.blend   (see tools/art/common/make_char.sh)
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
    rp = kit.humanoid(thigh=0.28, shin=0.27, ankle=0.07, hip_w=0.085, spine=0.10, chest=0.15, neck=0.15, head=0.06,
                      sh_w=0.17, sh_z=0.12, upper=0.22, fore=0.20)
    kit.set_rig(rp)
    kit.weapon('spear', 'R', 'wp')
    # the hollow thrall: a dead soldier risen as a horned ghoul, grey flesh over bone, a rag of its old tabard
    kit.legs(thigh_mat='pale', shin_mat='bone', boot_mat='ash', r=(0.06, 0.042, 0.036, 0.026), boot=(0.15, 0.06, 0.05))
    kit.arms({'R': ('pale', 'bone'), 'L': ('pale', 'bone')}, r=(0.04, 0.03, 0.032, 0.024), hand=(0.05, 0.045, 0.06), hand_mat='pale')
    for s in 'RL':
        part('claws_' + s, 'wr_' + s, 'wr_' + s, 'bone', cat(*_claws(s, length=0.07)))
    part('hips', 'pelvis_geo', 'pelvis', 'bone', ellipsoid((0, 0, -0.02), (0.09, 0.12, 0.07)))
    part('rag', 'pelvis_geo', 'pelvis', 'olive', shell((0, 0), -110, 110, [(0.01, 0.12, 0.13), (-0.24, 0.15, 0.16)], 12,
         jag=[0.0, -0.06, 0.02, -0.08, 0.0, -0.03, 0.03, -0.07, 0.0, -0.05, 0.02, -0.06, 0.0]))
    # wasted torso: spine bare down the back, an open ribcage with a dark cavity and a red ember of a heart
    part('belly', 'spine_geo', 'spine', 'pale', ellipsoid((-0.01, 0, 0.06), (0.075, 0.10, 0.09)))
    part('cavity', 'chest_geo', 'chest', 'helmet', ellipsoid((0.0, 0, 0.04), (0.12, 0.15, 0.14)))
    part('heart', 'chest_geo', 'chest', 'red', ellipsoid((0.07, 0, 0.03), (0.035, 0.04, 0.04)))
    part('ribs', 'chest_geo', 'chest', 'bone', cat(*[shell((0, 0), -80, 80, [(z, 0.135 - 0.02 * abs(z - 0.04) * 6, 0.16), (z + 0.018, 0.14 - 0.02 * abs(z - 0.04) * 6, 0.165)], 10)
                                                  for z in (-0.06, -0.02, 0.02, 0.06, 0.10)]))
    part('sternum', 'chest_geo', 'chest', 'bone', box((0.14, 0, 0.03), (0.02, 0.03, 0.20)))
    part('shoulders', 'chest_geo', 'chest', 'pale', ellipsoid((-0.02, 0, 0.12), (0.12, 0.19, 0.06)))
    verts = [ellipsoid((-0.13 + 0.01 * k, 0, -0.10 + 0.06 * k), (0.025, 0.03, 0.022)) for k in range(5)]
    part('vertebrae', 'chest_geo', 'chest', 'bone', cat(*verts))
    part('back_spikes', 'chest_geo', 'chest', 'bone', cat(
        tube((-0.12, 0, 0.14), (-0.24, 0, 0.26), 0.022, 0.002, 6),
        tube((-0.14, 0, 0.06), (-0.27, 0, 0.13), 0.020, 0.002, 6),
        tube((-0.14, 0, -0.03), (-0.25, 0, 0.01), 0.016, 0.002, 6)))
    part('pauldron_L', 'sh_L', 'sh_L', 'gunmetal', ellipsoid((0.0, 0.03, 0.0), (0.08, 0.07, 0.06)), bevel=0.004)
    # head: a long horned skull, jaw hanging open on its teeth, red points deep in the sockets
    H = 'head_geo'
    part('neck_m', H, 'head', 'bone', cat(*[ellipsoid((0, 0, -0.09 + 0.03 * k), (0.022, 0.024, 0.016)) for k in range(4)]))
    part('skull', H, 'head', 'bone', cat(ellipsoid((0.0, 0, 0.05), (0.08, 0.07, 0.075)),
                                         ellipsoid((0.07, 0, 0.02), (0.07, 0.045, 0.04), (0, 10, 0))))
    part('brow', H, 'head', 'pale', box((0.07, 0, 0.065), (0.05, 0.10, 0.025), (0, -15, 0)))
    part('jaw', H, 'head', 'bone', box((0.07, 0, -0.045), (0.11, 0.06, 0.025), (0, 22, 0)), bevel=0.006)
    part('teeth', H, 'head', 'pale', cat(*[box((0.06 + 0.022 * k, 0, -0.012), (0.008, 0.07, 0.022)) for k in range(4)]))
    part('eye', H, 'head', 'red', cat(box((0.085, -0.03, 0.05), (0.02, 0.022, 0.02)), box((0.085, 0.03, 0.05), (0.02, 0.022, 0.02))))
    horns = []
    for sy in (-1, 1):
        horns += [tube((0.0, sy * 0.05, 0.10), (-0.07, sy * 0.08, 0.18), 0.026, 0.018, 8),
                  tube((-0.07, sy * 0.08, 0.18), (-0.16, sy * 0.08, 0.20), 0.018, 0.010, 8),
                  tube((-0.16, sy * 0.08, 0.20), (-0.20, sy * 0.07, 0.15), 0.010, 0.001, 8)]
    part('horns', H, 'head', 'beak', cat(*horns))
    # bone spear: a dark ash shaft lashed to a long serrated thighbone blade
    part('shaft', 'spear', 'spear', 'pinion', tube((-0.26, 0, 0), (0.47, 0, 0), 0.016, 0.016, 8))
    part('collar', 'spear', 'spear', 'olive', tube((0.42, 0, 0), (0.50, 0, 0), 0.024, 0.022, 10))
    part('spearhead', 'spear', 'spear', 'bone', extrude2d([(0.48, -0.03), (0.54, -0.04), (0.57, -0.022), (0.61, -0.036), (0.64, -0.016),
                                                          (0.72, 0.0), (0.62, 0.03), (0.55, 0.034), (0.48, 0.03)], 0, 0.016), smooth=False)
    part('glint', 'spear', 'spear', 'glow', extrude2d([(0.52, -0.012), (0.60, -0.010), (0.70, 0.0), (0.60, 0.010), (0.52, 0.012)], -0.012, 0.006), smooth=False, group='glint')
    return rp


BASE = dict(dz=-0.02, lean=5, spine=2, chest=3, head=4, hipR=14, knR=18, hipL=-12, knL=14,
            shR=42, elR=48, wp=28, shL=-6, elL=26)
FEET = (0.13, -0.12)  # planted ankle x (R front, L back) for the standing poses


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
                 head=4 - 2 * b, shR=42 + 3 * b, elR=48 - 2 * b, wp=28 + 4 * b - 2 * w, shL=-6 + 4 * b + 3 * w, elL=26 + 4 * b)


# Trot: 10 frames, contact (0/5), down (1/6), passing (2-3/7-8), up/flight (4/9). The fps is solved from
# gruntSpeed 3.5 so the stance foot sweeps back at exactly the run speed (no foot sliding).
WALK_N, SPEED, HALF_STRIDE, DUTY = 10, 3.5, 0.27, 0.38
WALK_FPS, WALK_D = kit.gait_fps(WALK_N, SPEED, HALF_STRIDE, DUTY)


def walk(i, n):
    g = kit.gait(i, n, kit.HUMANP, SPEED, WALK_FPS, duty=DUTY, lift=0.16, bob=0.035, lean=12)
    u = g.pop('u')
    sw = C(TAU * u)                      # +1 at right contact: left arm forward
    bob2 = C(2 * TAU * (u - 0.08))       # +1 at each down pose
    p = P(lean=12, chest=4 - 2 * bob2, spine=2, head=8 + 2 * bob2, pelvis=-3 * sw,
          shL=-2 + 38 * sw, elL=40 - 14 * sw,
          shR=38 - 7 * sw + 3 * bob2, elR=52 + 4 * bob2, wp=22 - 9 * bob2 - 4 * sw)  # spear dips after each footfall
    p.update(g)
    return p


# Thrust (presentation only: grunts deal contact damage). Anticipation (pull back, coil) -> lunge with the front
# foot stepping in -> full extension with the tip glinting -> overshoot -> recover.

def ATTACK_POSES():
    return [
    stand(dx=-0.04, dz=-0.05, lean=0, chest=-2, head=2, shR=14, elR=84, wp=16, shL=20, elL=60),
    stand(dx=-0.08, dz=-0.07, lean=-6, chest=-5, head=0, shR=-6, elR=100, wp=10, shL=34, elL=56),
    stand(dx=0.08, dz=-0.08, lean=16, chest=6, head=10, fR=0.30, zR=0.05, shR=66, elR=24, wp=3, shL=-10, elL=30, show=['glint']),
    stand(dx=0.17, dz=-0.11, lean=24, chest=8, head=14, fR=0.40, shR=88, elR=4, wp=-1, shL=-32, elL=16, show=['glint']),
    stand(dx=0.18, dz=-0.12, lean=26, chest=9, head=15, fR=0.40, shR=92, elR=2, wp=-6, shL=-36, elL=14, show=['glint']),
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
            emissive_encoding='R = attack glow: pike-blade glint (attack frames 2-4), G = red points in the skull sockets, B = unused (no light strips); A = 255 where any mask is set')

if __name__ == '__main__':
    a = kit.args()
    kit.init()
    build()
    kit.animate(ANIMS, META, a['out'])

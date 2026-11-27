"""Brute: the headsman (body 1.5 x 2.1), a giant undead executioner: grey-dead flesh, a black hood over a grinning
skull with red eyes, a blood-red apron, a chain of meat hooks, bones out of the hump, a huge rusted headsman's axe.

States: idle, walk, windup (head lowers, visor + vents flare), charge, crashed (breastplate split open
on a glowing core, sparks), hurt, death.  Visibility groups: intact (closed plate), flare, crack,
spark0..2.
Run:  blender -b --factory-startup -P brute.py -- --out brute.blend   (see tools/art/common/make_char.sh)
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
    rp = kit.humanoid(thigh=0.45, shin=0.41, ankle=0.11, hip_w=0.18, spine=0.20, chest=0.30, neck=0.17, head=0.04,
                      sh_w=0.36, sh_z=0.06, upper=0.32, fore=0.30)
    kit.set_rig(rp)
    # the headsman: a giant undead executioner, grey-dead flesh, black hood over a skull, a blood-soaked apron,
    # chains with meat hooks, bones breaking out of the hump, a huge rusted axe dragged in the right hand
    kit.legs(thigh_mat='ash', shin_mat='ash', boot_mat='helmet', r=(0.15, 0.12, 0.115, 0.10), boot=(0.30, 0.18, 0.11),
             knee_mat='bone', shin_guard='helmet')
    kit.arms({'R': ('ash', 'ash'), 'L': ('ash', 'ash')}, r=(0.10, 0.09, 0.11, 0.10),
             hand=(0.15, 0.13, 0.13), hand_mat='ash')
    for s in 'RL':
        part('band_' + s, 'el_' + s, 'el_' + s, 'helmet', cat(ecyl((0, 0), -0.18, -0.10, 0.118, 0.118, 16),
                                                            ecyl((0, 0), -0.29, -0.25, 0.108, 0.108, 16)))
    part('claws_L', 'wr_L', 'wr_L', 'bone', cat(*_claws('L', n=4, length=0.12, r=0.02, spread=0.04)))
    # the axe: long haft through the right fist, a broad crescent head low at the end, rust and a bright edge
    part('axe_haft', 'wr_R', 'wr_R', 'pinion', tube((0.0, 0, 0.16), (0.0, 0, -1.02), 0.03, 0.026, 10))
    part('axe_wrap', 'wr_R', 'wr_R', 'olive', cat(ecyl((0, 0), -0.02, 0.10, 0.034, 0.034, 10), ecyl((0, 0), -1.02, -0.96, 0.036, 0.034, 10)))
    part('axe_head', 'wr_R', 'wr_R', 'gunmetal', extrude2d([(0.0, -0.5), (0.174, -0.46), (0.435, -0.38), (0.522, -0.587), (0.507, -0.848), (0.406, -1.051), (0.174, -0.935), (0.0, -0.877)], 0, 0.04), smooth=False)
    part('axe_edge', 'wr_R', 'wr_R', 'steel', extrude2d([(0.435, -0.38), (0.536, -0.36), (0.609, -0.587), (0.58, -0.906), (0.45, -1.109), (0.406, -1.051), (0.507, -0.848), (0.522, -0.587)], 0, 0.03), smooth=False)
    part('axe_blood', 'wr_R', 'wr_R', 'olive', extrude2d([(0.29, -0.674), (0.493, -0.645), (0.478, -0.877), (0.392, -0.993), (0.319, -0.848)], -0.022, 0.006), smooth=False)
    part('axe_spike', 'wr_R', 'wr_R', 'gunmetal', tube((0.0, 0, -0.62), (-0.14, 0, -0.66), 0.03, 0.003, 8))
    # body
    part('hips', 'pelvis_geo', 'pelvis', 'ash', ellipsoid((0.02, 0, 0.0), (0.30, 0.29, 0.18)))
    part('belt', 'pelvis_geo', 'pelvis', 'helmet', ecyl((0.02, 0), -0.03, 0.07, 0.32, 0.31, 22))
    part('buckle', 'pelvis_geo', 'pelvis', 'bone', ellipsoid((0.33, 0, 0.02), (0.03, 0.06, 0.06)))
    part('apron_skirt', 'pelvis_geo', 'pelvis', 'olive', shell((0, 0), -70, 70, [(-0.02, 0.33, 0.32), (-0.62, 0.36, 0.35)], 12,
         jag=[0.0, -0.06, 0.02, -0.08, 0.0, 0.02, -0.06, 0.0, -0.08, 0.02, 0.0, -0.06, 0.0]))
    part('loin', 'pelvis_geo', 'pelvis', 'helmet', shell((0, 0), 110, 250, [(-0.02, 0.31, 0.30), (-0.30, 0.33, 0.32)], 8))
    part('belly', 'spine_geo', 'spine', 'ash', ellipsoid((0.10, 0, 0.08), (0.40, 0.36, 0.30)))
    part('stitches', 'spine_geo', 'spine', 'bone', cat(box((0.49, 0.02, 0.06), (0.02, 0.02, 0.36), (0, -12, 0)),
                                                       *[box((0.50, 0.02, -0.09 + 0.06 * k), (0.02, 0.07, 0.012)) for k in range(6)]))
    part('chest_m', 'chest_geo', 'chest', 'ash', ellipsoid((0.04, 0, 0.0), (0.38, 0.40, 0.28)))
    # apron bib: whole vs torn open on the glowing heart-mass (the armour state)
    part('plate', 'chest_geo', 'chest', 'olive', box((0.36, 0, -0.08), (0.08, 0.36, 0.38), (0, -8, 0)), bevel=0.02, group='intact')
    part('plate_rivets', 'chest_geo', 'chest', 'helmet', cat(box((0.41, -0.12, 0.10), (0.02, 0.04, 0.04), (0, -8, 0)),
                                                         box((0.41, 0.12, 0.10), (0.02, 0.04, 0.04), (0, -8, 0))), group='intact')
    part('plate_top', 'chest_geo', 'chest', 'olive', box((0.40, 0, 0.07), (0.08, 0.36, 0.20), (0, -26, 0)), bevel=0.02, group='crack')
    part('plate_bot', 'chest_geo', 'chest', 'olive', box((0.41, 0, -0.22), (0.08, 0.36, 0.16), (0, 22, 0)), bevel=0.02, group='crack')
    part('core', 'chest_geo', 'chest', 'glow', ellipsoid((0.40, 0, -0.07), (0.07, 0.17, 0.09)), group='crack')
    part('straps', 'chest_geo', 'chest', 'helmet', cat(box((0.30, -0.20, 0.16), (0.04, 0.05, 0.30), (0, -10, 25)),
                                                       box((0.30, 0.20, 0.16), (0.04, 0.05, 0.30), (0, -10, -25))))
    # a chain across the chest with two meat hooks hanging from it
    links = [ellipsoid((0.30 - 0.06 * k, -0.30 + 0.04 * k, 0.20 - 0.07 * k), (0.03, 0.02, 0.02), (0, 0, 0), 8, 6) for k in range(8)]
    part('chain', 'chest_geo', 'chest', 'gunmetal', cat(*links))
    part('hooks', 'chest_geo', 'chest', 'steel', cat(tube((0.12, -0.20, -0.04), (0.12, -0.20, -0.16), 0.012, 0.012, 6),
                                                     tube((0.12, -0.20, -0.16), (0.18, -0.20, -0.20), 0.012, 0.004, 6),
                                                     tube((0.0, -0.14, -0.16), (0.0, -0.14, -0.28), 0.012, 0.012, 6),
                                                     tube((0.0, -0.14, -0.28), (0.06, -0.14, -0.32), 0.012, 0.004, 6)))
    part('hump_bones', 'chest_geo', 'chest', 'bone', cat(
        tube((-0.22, -0.12, 0.18), (-0.40, -0.14, 0.44), 0.05, 0.004, 8),
        tube((-0.28, 0.05, 0.12), (-0.50, 0.06, 0.30), 0.045, 0.004, 8),
        tube((-0.30, 0.16, 0.0), (-0.48, 0.20, 0.06), 0.04, 0.004, 8)))
    for s, sy in (('R', -1), ('L', 1)):
        part('pauldron_' + s, 'sh_' + s, 'sh_' + s, 'helmet', cat(ellipsoid((0.0, sy * 0.06, 0.02), (0.20, 0.16, 0.15)),
                                                                  shell((0.0, sy * 0.06), 0, 360, [(-0.02, 0.21, 0.17), (-0.14, 0.23, 0.19)], 18)))
        part('spikes_' + s, 'sh_' + s, 'sh_' + s, 'gunmetal', cat(
            tube((0.06, sy * 0.06, 0.12), (0.10, sy * 0.07, 0.26), 0.035, 0.004, 8),
            tube((-0.08, sy * 0.06, 0.12), (-0.12, sy * 0.07, 0.24), 0.035, 0.004, 8)))
        part('ventflare_' + s, 'sh_' + s, 'sh_' + s, 'glow', box((0.19, sy * 0.06, 0.11), (0.09, 0.12, 0.08), (0, -30, 0)), group='flare')
    # head: the black executioner's hood, a skull grinning out of the eye-hole cut, red points in the sockets
    H = 'head_geo'
    part('hood_m', H, 'head', 'helmet', ellipsoid((0.0, 0, 0.10), (0.16, 0.17, 0.16)))
    part('hood_point', H, 'head', 'helmet', lathe((-0.02, 0), [(0.0, 0.52), (0.05, 0.44), (0.12, 0.28), (0.16, 0.12)], 16))
    part('hood_drape', H, 'head', 'helmet', shell((0, 0), 50, 310, [(0.06, 0.17, 0.16), (-0.16, 0.30, 0.28)], 16,
         jag=[0.0, -0.03, 0.0, -0.04, 0.0, -0.03, 0.0, -0.04, 0.0, -0.03, 0.0, -0.04, 0.0, -0.03, 0.0, -0.04, 0.0]))
    part('skull', H, 'head', 'bone', cat(ellipsoid((0.17, 0, 0.08), (0.08, 0.12, 0.10)),
                                         box((0.21, 0, -0.03), (0.08, 0.11, 0.06), (0, 15, 0))))
    part('teeth', H, 'head', 'helmet', box((0.255, 0, -0.01), (0.012, 0.09, 0.01)))
    part('sockets', H, 'head', 'helmet', cat(box((0.245, -0.045, 0.10), (0.02, 0.045, 0.04)), box((0.245, 0.045, 0.10), (0.02, 0.045, 0.04))))
    part('visor', H, 'head', 'red', cat(box((0.255, -0.045, 0.10), (0.02, 0.025, 0.022)), box((0.255, 0.045, 0.10), (0.02, 0.025, 0.022))))
    part('visorflare', H, 'head', 'eye', box((0.215, 0, 0.10), (0.05, 0.22, 0.06)), group='flare')
    sp = [[((0.50, -0.1, 0.02), 30), ((0.52, -0.05, -0.15), -20), ((0.25, -0.3, 0.2), 60)],
          [((0.55, -0.1, -0.05), -40), ((0.38, -0.2, 0.18), 15), ((0.56, -0.05, 0.09), 70)],
          [((0.52, -0.15, 0.07), 10), ((0.53, -0.1, -0.23), -55), ((0.30, -0.3, -0.05), 35)]]
    for k, st in enumerate(sp):
        part('spark%d' % k, 'chest_geo', 'chest', 'spark',
             cat(*[box(c, (0.09, 0.02, 0.018), (0, -a, 0)) for c, a in st]), smooth=False, group='spark%d' % k)
    return rp


BASE = dict(dz=-0.02, lean=6, spine=2, chest=2, head=0, hipR=16, knR=18, hipL=-14, knL=16, anR=0, anL=0,
            shR=8, elR=22, shL=2, elL=22, show=['intact'])


def P(**kw):
    d = dict(BASE)
    d.update(kw)
    return d


def st(**kw):
    return kit.stand(BASE, **kw)


def idle(i, n):
    # heavy 8-frame breath: chest swells, shoulders rise, a slow sway of the weight between the feet
    b = S(TAU * i / n)
    w = S(TAU * i / n - 0.9)
    return st(dx=0.02 * w, dz=-0.03 + 0.018 * b, lean=6 + 1.5 * w, chest=2 + 4 * b, head=-2 * b,
              shR=8 + 5 * b, elR=22 + 4 * b, shL=2 + 5 * b + 2 * w, elL=22 + 4 * b)


# Stomp: 10 frames at a fps solved from bruteSpeed 1.6 (planted feet, no sliding): contact 0/5, down 1/6
# (heavy dip), passing 2-3/7-8, up 4/9.
WALK_N, SPEED, HALF_STRIDE, DUTY = 10, 1.6, 0.38, 0.6
WALK_FPS, WALK_D = kit.gait_fps(WALK_N, SPEED, HALF_STRIDE, DUTY)


def walk(i, n):
    g = kit.gait(i, n, kit.HUMANP, SPEED, WALK_FPS, duty=DUTY, lift=0.14, bob=0.05, lean=9)
    u = g.pop('u')
    sw = C(TAU * u)
    bob2 = C(2 * TAU * (u - 0.08))
    p = P(lean=9, chest=3 - 3 * bob2, head=2 + 3 * bob2, pelvis=-4 * sw, spine=2,
          shL=4 + 26 * sw, elL=26 + 10 * bob2, shR=6 - 26 * sw, elR=26 + 10 * bob2)
    p.update(g)
    return p


# Windup: anticipation (rears up and back, fists drawn) -> drops into a low coiled crouch, visor flares.
def WINDUP_POSES():
    return [
        st(dx=-0.06, dz=0.0, lean=-6, chest=-6, head=-8, shR=-20, elR=70, shL=-14, elL=70),
        st(dx=-0.10, dz=-0.06, lean=4, chest=0, head=6, shR=-34, elR=90, shL=-24, elL=88, show=['intact', 'flare']),
        st(dx=-0.08, dz=-0.14, lean=24, chest=8, head=34, shR=-30, elR=82, shL=40, elL=84, fL=-0.30, show=['intact', 'flare']),
        st(dx=-0.06, dz=-0.17, lean=30, chest=9, head=40, shR=-32, elR=84, shL=44, elL=90, fL=-0.32, show=['intact', 'flare']),
        st(dx=-0.07, dz=-0.17, lean=30, chest=9, head=40, shR=-33, elR=84, shL=45, elL=90, fL=-0.32, show=['intact', 'flare']),
    ]


# Charge: 8-frame sprint at bruteChargeSpeed 11 (fps solved from it, long flight frames).
CH_N, CH_SPEED, CH_HALF, CH_DUTY = 8, 11.0, 0.5, 0.3
CH_FPS, CH_D = kit.gait_fps(CH_N, CH_SPEED, CH_HALF, CH_DUTY)


def charge(i, n):
    g = kit.gait(i, n, kit.HUMANP, CH_SPEED, CH_FPS, duty=CH_DUTY, lift=0.22, bob=0.05, lean=32)
    u = g.pop('u')
    sw = C(TAU * u)
    p = P(lean=32, chest=8, head=36, shR=-30 - 10 * sw, elR=85, shL=45 + 10 * sw, elL=95, pelvis=-5 * sw,
          show=['intact', 'flare'])
    p.update(g)
    return p


def crashed(i, n):
    b = S(TAU * i / n)
    return P(dx=-0.10, dz=-0.12 + 0.01 * b, lean=-6 + 2 * b, chest=-8, head=-18 + 6 * b, hipR=30, knR=45, hipL=-6, knL=40,
             anL=10, shR=40 + 8 * b, elR=20, shL=55 - 8 * b, elL=25, show=['crack', 'spark%d' % (i % 3)])


def HURT_POSES():
    return [st(dx=-0.08, dz=-0.05, lean=-10, chest=-10, head=-22, shR=40, elR=60, shL=36, elL=56),
            st(dx=-0.09, dz=-0.06, lean=-11, chest=-10, head=-18, shR=38, elR=58, shL=34, elL=54),
            st(dx=-0.05, dz=-0.04, lean=-3, chest=-4, head=-8, shR=24, elR=40, shL=18, elL=38),
            st(dx=-0.01, dz=-0.02, lean=5, chest=1, head=-1, shR=11, elR=25, shL=5, elL=25)]


def DEATH_POSES():
    return [st(dx=-0.08, dz=-0.05, lean=-10, chest=-10, head=-22, shR=40, elR=50, shL=35, elL=50, show=['crack', 'spark0']),
            P(dx=-0.02, dz=-0.10, lean=0, chest=4, head=10, hipR=30, knR=50, hipL=-4, knL=55, shR=30, elR=30, shL=20, elL=30,
              show=['crack', 'spark1']),
            P(dz=-0.38, lean=8, chest=8, head=24, hipR=10, knR=95, anR=70, hipL=0, knL=95, anL=70, shR=20, elR=15, shL=10, elL=15,
              show=['crack', 'spark2']),
            P(dx=0.08, dz=-0.50, lean=40, chest=10, head=50, hipR=30, knR=100, anR=10, hipL=20, knL=100, anL=10,
              shR=60, elR=20, shL=60, elL=20, show=['crack']),
            P(dx=0.12, dz=-0.67, lean=86, spine=4, chest=4, head=88, hipR=-80, knR=8, anR=10, hipL=-78, knL=10, anL=10,
              shR=104, elR=30, shL=99, elL=25, show=['crack', 'spark0']),
            P(dx=0.12, dz=-0.63, lean=82, spine=4, chest=4, head=84, hipR=-76, knR=10, anR=10, hipL=-74, knL=12, anL=10,
              shR=96, elR=30, shL=92, elL=25, show=['crack']),
            P(dx=0.12, dz=-0.67, lean=84, spine=3, chest=3, head=88, hipR=-82, knR=6, anR=10, hipL=-80, knL=8, anL=10,
              shR=100, elR=30, shL=96, elL=25, show=['crack'])]


ANIMS = [
    dict(name='idle', n=8, fps=7, loop=True, pose=idle),
    dict(name='walk', n=WALK_N, fps=WALK_FPS, loop=True, pose=walk),
    dict(name='windup', n=5, fps=10, loop=False, pose=lambda i, n: WINDUP_POSES()[i]),
    dict(name='charge', n=CH_N, fps=CH_FPS, loop=True, pose=charge),
    dict(name='crashed', n=6, fps=10, loop=True, pose=crashed),
    dict(name='hurt', n=4, fps=16, loop=False, pose=lambda i, n: HURT_POSES()[i]),
    dict(name='death', n=7, fps=10, loop=False, pose=lambda i, n: DEATH_POSES()[i]),
]

META = dict(cell_w=4.4, cell_h=3.2, pad_bottom=0.25,
            pivot_note='feet centre = bottom-centre of the 1.5 x 2.1 collision body; sprites face right',
            emissive_encoding='R = attack glow: shoulder-vent flare (windup/charge) + exposed core (crashed, death) + sparks (crashed), G = visor (wider flare in windup/charge), B = amber light strips (gauntlets, shoulder vents, breastplate); A = 255 where any mask is set')

if __name__ == '__main__':
    a = kit.args()
    kit.init()
    build()
    kit.animate(ANIMS, META, a['out'])

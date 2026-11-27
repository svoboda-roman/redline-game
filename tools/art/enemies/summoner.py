"""Summoner: the lich (body 0.9 x 1.7), a dead bishop: black robe, an antlered skull with ember eyes, open ribs over a
red burning heart, bone hands, three floating skull lanterns.

States: idle, flee (run), cast (arms raised, glyph ring + talismans flare), hurt, death.
Visibility groups: talis (floating talismans), glyph (cast ring), flare.
Run:  blender -b --factory-startup -P summoner.py -- --out summoner.blend   (see tools/art/common/make_char.sh)
"""
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'common'))
import kit  # noqa: E402
from kit import part, cat, box, tube, ellipsoid, ecyl, shell, lathe, extrude2d, S, C, TAU, D  # noqa: E402
import math  # noqa: E402

TALIS = [(-0.34, 0.30), (-0.42, 0.05), (-0.30, -0.20)]  # (x, z) rest offset from the chest, behind the back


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
    rp = kit.humanoid(thigh=0.36, shin=0.36, ankle=0.08, hip_w=0.07, spine=0.12, chest=0.19, neck=0.18, head=0.06,
                      sh_w=0.16, sh_z=0.13, upper=0.25, fore=0.23)
    kit.set_rig(rp)
    kit.legs(thigh_mat='helmet', shin_mat='bone', boot_mat='bone', r=(0.05, 0.04, 0.03, 0.024), boot=(0.13, 0.05, 0.045))
    # the lich: a dead bishop in a black robe, an antlered skull, a burning heart in the open ribs, skull lanterns around it
    for s, sy in (('R', -1), ('L', 1)):
        part('upper_' + s, 'sh_' + s, 'sh_' + s, 'helmet', cat(ellipsoid((0, 0, 0), (0.05,) * 3),
                                                               tube((0, 0, 0), (0, 0, -0.25), 0.05, 0.06)))
        part('sleeve_' + s, 'el_' + s, 'el_' + s, 'helmet', shell((0, 0), 0, 360, [(0.02, 0.06, 0.06), (-0.24, 0.12, 0.12)], 14,
             jag=[0.0, -0.04, 0.0, -0.05, 0.01, -0.03, 0.0, -0.05, 0.0, -0.04, 0.01, -0.03, 0.0, -0.05, 0.0]))
        part('fore_' + s, 'el_' + s, 'el_' + s, 'bone', tube((0, 0, 0), (0, 0, -0.23), 0.018, 0.014, 6))
        part('hand_' + s, 'wr_' + s, 'wr_' + s, 'bone', cat(box((0.01, 0, -0.025), (0.035, 0.035, 0.04)),
                                                            *[tube((0.01, y, -0.04), (0.04, y * 1.4, -0.14), 0.006, 0.003, 5) for y in (-0.02, -0.007, 0.007, 0.02)]), bevel=0.004)
    part('robe', 'pelvis_geo', 'pelvis', 'helmet', shell((0, 0), -150, 150, [(0.06, 0.13, 0.14), (-0.30, 0.20, 0.21), (-0.62, 0.27, 0.28)], 16,
         jag=[0.0, -0.06, 0.0, -0.08, 0.02, -0.05, 0.0, -0.08, 0.0, -0.05, 0.02, -0.08, 0.0, -0.06, 0.0, -0.08, 0.0]))
    part('hips', 'pelvis_geo', 'pelvis', 'helmet', ellipsoid((0, 0, -0.02), (0.11, 0.12, 0.09)))
    part('belly', 'spine_geo', 'spine', 'helmet', ellipsoid((0.0, 0, 0.06), (0.11, 0.12, 0.10)))
    part('spine_bones', 'spine_geo', 'spine', 'bone', cat(*[ellipsoid((0.06, 0, 0.0 + 0.05 * k), (0.02, 0.025, 0.018)) for k in range(3)]))
    part('torso_back', 'chest_geo', 'chest', 'helmet', shell((0, 0), 60, 300, [(-0.10, 0.13, 0.15), (0.14, 0.13, 0.15)], 14))
    part('ribs', 'chest_geo', 'chest', 'bone', cat(*[shell((0, 0), -75, 75, [(z, 0.115, 0.13), (z + 0.016, 0.118, 0.133)], 10)
                                                  for z in (-0.06, -0.02, 0.02, 0.06)]))
    part('heart', 'chest_geo', 'chest', 'red', ellipsoid((0.04, 0, 0.0), (0.045, 0.05, 0.05)))
    part('stole', 'chest_geo', 'chest', 'olive', shell((0, 0), 30, 330, [(0.08, 0.15, 0.16), (0.20, 0.10, 0.11)], 14))
    part('stole_tails', 'chest_geo', 'chest', 'olive', cat(box((0.14, -0.08, -0.20), (0.02, 0.05, 0.42)), box((0.14, 0.08, -0.20), (0.02, 0.05, 0.42))))
    part('pendant', 'chest_geo', 'chest', 'bone', ellipsoid((0.16, 0.08, -0.18), (0.02, 0.03, 0.035)))
    H = 'head_geo'
    part('neck_m', H, 'head', 'bone', cat(*[ellipsoid((0, 0, -0.10 + 0.03 * k), (0.02, 0.022, 0.014)) for k in range(4)]))
    part('face', H, 'head', 'bone', cat(ellipsoid((0.01, 0, 0.05), (0.075, 0.07, 0.08)),
                                        box((0.06, 0, -0.02), (0.06, 0.06, 0.03), (0, 15, 0))))
    part('sockets', H, 'head', 'helmet', cat(box((0.075, -0.028, 0.045), (0.02, 0.028, 0.026)), box((0.075, 0.028, 0.045), (0.02, 0.028, 0.026))))
    part('visor', H, 'head', 'eye', cat(box((0.085, -0.026, 0.045), (0.012, 0.014, 0.012)), box((0.085, 0.026, 0.045), (0.012, 0.014, 0.012))))
    part('cowl', H, 'head', 'helmet', shell((0, 0), 70, 290, [(0.14, 0.08, 0.085), (-0.12, 0.13, 0.14)], 14))
    ant = []
    for sy in (-1, 1):
        y = sy * 0.05
        ant += [tube((-0.01, y, 0.11), (-0.06, y * 1.6, 0.26), 0.016, 0.012, 6),
                tube((-0.06, y * 1.6, 0.26), (-0.14, y * 1.9, 0.38), 0.012, 0.004, 6),
                tube((-0.05, y * 1.55, 0.23), (0.04, y * 1.7, 0.33), 0.009, 0.002, 6),
                tube((-0.10, y * 1.8, 0.32), (-0.04, y * 1.9, 0.44), 0.008, 0.002, 6),
                tube((-0.08, y * 1.7, 0.29), (-0.20, y * 1.9, 0.30), 0.008, 0.002, 6)]
    part('antlers', H, 'head', 'bone', cat(*ant))
    part('cowl_band', H, 'head', 'talisman', ecyl((0.0, 0), 0.10, 0.115, 0.082, 0.08, 18))
    # floating skull lanterns, each on its own chest-child joint so it can bob (loc) independently
    for k, (x, z) in enumerate(TALIS):
        kit.joint('talis%d' % k, 'chest', (x, 0.05, z))
        part('talis%d' % k, 'talis%d' % k, 'talis%d' % k, 'bone', cat(ellipsoid((0, 0, 0), (0.045, 0.04, 0.045)),
                                                                      box((0.025, 0, -0.04), (0.04, 0.035, 0.02))))
        part('talis_eye%d' % k, 'talis%d' % k, 'talis%d' % k, 'talisman', cat(box((0.042, -0.014, 0.0), (0.01, 0.014, 0.014)),
                                                                              box((0.042, 0.014, 0.0), (0.01, 0.014, 0.014))), smooth=False)
        part('talis_glyph%d' % k, 'talis%d' % k, 'talis%d' % k, 'glow', tube((0, 0, 0.04), (0, 0, 0.11), 0.022, 0.002, 8),
             smooth=False, group='flare')
    kit.joint('glyph', 'chest', (0.45, -0.05, 0.42))
    seg = []
    for j in range(10):
        a0 = TAU * j / 10
        pts = []
        for t in (0, 1):
            a = a0 + t * TAU / 10 * 0.7
            pts.append((0.18 * math.cos(a), 0.18 * math.sin(a)))
        for t in (1, 0):
            a = a0 + t * TAU / 10 * 0.7
            pts.append((0.14 * math.cos(a), 0.14 * math.sin(a)))
        seg.append(extrude2d(pts, 0, 0.01))
    part('glyph_ring', 'glyph', 'glyph', 'glow', cat(*seg), smooth=False, group='glyph')
    part('glyph_core', 'glyph', 'glyph', 'talisman', extrude2d([(0, 0.08), (0.06, 0), (0, -0.08), (-0.06, 0)], 0, 0.01),
         smooth=False, group='glyph')
    return rp


BASE = dict(dz=-0.02, lean=2, spine=2, chest=2, head=6, hipR=8, knR=10, hipL=-6, knL=8,
            shR=12, elR=60, shL=8, elL=62)


def bob(i, n, amp=0.03):
    return {'talis%d' % k: (0.0, amp * S(TAU * i / n + k * 2.1)) for k in range(3)}


def P(**kw):
    d = dict(BASE)
    d.update(kw)
    return d


def st(**kw):
    return kit.stand(BASE, **kw)


def idle(i, n):
    b = S(TAU * i / n)
    w = S(TAU * i / n - 0.9)
    return st(dx=0.012 * w, dz=-0.02 + 0.01 * b, lean=2 + w, chest=2 + 3 * b, head=6 - 2 * b,
              shR=12 + 3 * b, shL=8 + 3 * b, loc=bob(i, n))


# Flee sprint: 10 frames, fps solved from summonerSpeed 6.0 (planted feet, long flight), robes trailing.
WALK_N, SPEED, HALF_STRIDE, DUTY = 10, 6.0, 0.32, 0.35
WALK_FPS, WALK_D = kit.gait_fps(WALK_N, SPEED, HALF_STRIDE, DUTY)


def flee(i, n):
    g = kit.gait(i, n, kit.HUMANP, SPEED, WALK_FPS, duty=DUTY, lift=0.2, bob=0.04, lean=16)
    u = g.pop('u')
    ph = TAU * u
    sw = C(ph)
    p = P(lean=16, chest=4, head=0, shL=-20 + 34 * sw, elL=70, shR=-20 - 34 * sw, elR=70, pelvis=-4 * sw,
          loc={'talis%d' % k: (-0.10, 0.05 * S(ph * 2 + k)) for k in range(3)})
    p.update(g)
    return p


def CAST_POSES():
    # anticipation crouch (arms gather low) -> sweep up -> hold with glyph -> release follow-through
    out = []
    for i, (k, crouch, fx) in enumerate([(-0.25, 1.0, []), (0.4, 0.4, ['flare']), (1.0, 0.0, ['flare', 'glyph']),
                                         (1.1, 0.0, ['flare', 'glyph']), (1.0, 0.0, ['flare', 'glyph']), (0.9, 0.1, ['flare', 'glyph'])]):
        kk = max(0.0, k)
        up = {'talis%d' % j: (0.10 * kk + 0.05 * j * kk, 0.25 * k + 0.02 * S(TAU * i / 6 + j)) for j in range(3)}
        out.append(st(dz=-0.02 - 0.07 * crouch, lean=-4 * k + 8 * crouch, chest=-6 * k + 4 * crouch, head=-10 * k + 6 * crouch,
                      shR=12 + 140 * k, elR=60 - 45 * kk, shL=8 + 150 * k, elL=62 - 50 * kk, loc=up, show=fx))
    return out


def HURT_POSES():
    return [st(dx=-0.09, dz=-0.04, lean=-16, chest=-10, head=-20, shR=44, elR=60, shL=54, elL=50, loc=bob(1, 4, 0.08)),
            st(dx=-0.10, dz=-0.05, lean=-17, chest=-10, head=-17, shR=42, elR=60, shL=52, elL=50, loc=bob(1, 4, 0.06)),
            st(dx=-0.05, dz=-0.03, lean=-6, chest=-4, head=-6, shR=28, elR=60, shL=28, elL=56, loc=bob(2, 4)),
            st(dx=-0.01, dz=-0.02, lean=1, chest=1, head=4, shR=15, elR=60, shL=11, elL=60, loc=bob(3, 4))]


def DEATH_POSES():
    return [HURT_POSES()[0],
            P(dx=-0.04, dz=-0.10, lean=0, head=14, hipR=30, knR=50, hipL=-4, knL=55, shR=20, elR=40, shL=20, elL=30,
              loc={'talis%d' % k: (0.0, -0.15) for k in range(3)}),
            P(dz=-0.34, lean=6, head=24, hipR=8, knR=95, anR=70, hipL=0, knL=95, anL=70, shR=20, elR=30, shL=10, elL=20,
              loc={'talis%d' % k: (0.05, -0.40) for k in range(3)}),
            P(dx=0.06, dz=-0.42, lean=40, head=50, hipR=30, knR=100, hipL=20, knL=100, shR=50, elR=30, shL=50, elL=20,
              loc={'talis%d' % k: (0.2, -0.65) for k in range(3)}),
            P(dx=0.06, dz=-0.57, lean=87, spine=3, chest=3, head=90, hipR=-80, knR=8, anR=10, hipL=-78, knL=10, anL=10,
              shR=97, elR=20, shL=92, elL=20, loc={'talis%d' % k: (0.2, -0.72) for k in range(3)}),
            P(dx=0.06, dz=-0.53, lean=82, spine=3, chest=3, head=86, hipR=-77, knR=10, anR=10, hipL=-75, knL=12, anL=10,
              shR=92, elR=20, shL=88, elL=20, loc={'talis%d' % k: (0.2, -0.76) for k in range(3)}),
            P(dx=0.06, dz=-0.56, lean=84, spine=3, chest=3, head=88, hipR=-80, knR=8, anR=10, hipL=-78, knL=10, anL=10,
              shR=95, elR=20, shL=90, elL=20, loc={'talis%d' % k: (0.2, -0.75) for k in range(3)})]


ANIMS = [
    dict(name='idle', n=8, fps=8, loop=True, pose=idle),
    dict(name='flee', n=WALK_N, fps=WALK_FPS, loop=True, pose=flee),
    dict(name='cast', n=6, fps=10, loop=False, pose=lambda i, n: CAST_POSES()[i]),
    dict(name='hurt', n=4, fps=16, loop=False, pose=lambda i, n: HURT_POSES()[i]),
    dict(name='death', n=7, fps=12, loop=False, pose=lambda i, n: DEATH_POSES()[i]),
]

META = dict(cell_w=3.0, cell_h=2.8, pad_bottom=0.45,  # 0.45: death_03 slumps below the feet line
            pivot_note='feet centre = bottom-centre of the 0.9 x 1.7 collision body; sprites face right',
            emissive_encoding='R = attack glow: talisman glyphs (cast frames 1-5) + glyph ring (cast frames 2-5), G = visor, B = amber light strips (cuffs, spine) + holo-talisman paper; A = 255 where any mask is set')

if __name__ == '__main__':
    a = kit.args()
    kit.init()
    build()
    kit.animate(ANIMS, META, a['out'])

"""Shooter: the watcher (body 0.9 x 1.5), a gaunt faceless seraph in bleached grave-robes: a crown of red eyes and a
halo, two pairs of small wings with red eyes in the feathers, a crossbow of bone.

States: idle, walk, aim (windup: barrel rails glow), fire (muzzle flash + recoil), hurt, death.
Visibility groups: charge (barrel glow), flash.
Run:  blender -b --factory-startup -P shooter.py -- --out shooter.blend   (see tools/art/common/make_char.sh)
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
    rp = kit.humanoid(thigh=0.34, shin=0.33, ankle=0.08, hip_w=0.08, spine=0.11, chest=0.17, neck=0.18, head=0.06,
                      sh_w=0.16, sh_z=0.13, upper=0.24, fore=0.22)
    kit.set_rig(rp)
    kit.weapon('rifle', 'R', 'wp')
    # the watcher: a gaunt seraph in bleached grave-robes, no face, a ring of red eyes for a crown, eyed wings
    kit.legs(thigh_mat='shroud', shin_mat='bone', boot_mat='bone', r=(0.05, 0.04, 0.034, 0.026), boot=(0.13, 0.05, 0.045))
    kit.arms({'R': ('pale', 'bone'), 'L': ('pale', 'bone')}, r=(0.036, 0.03, 0.03, 0.024), hand=(0.05, 0.045, 0.07), hand_mat='bone')
    for s in 'RL':
        part('claws_' + s, 'wr_' + s, 'wr_' + s, 'bone', cat(*_claws(s, length=0.08, r=0.009)))
    part('hips', 'pelvis_geo', 'pelvis', 'pale', ellipsoid((0, 0, -0.02), (0.10, 0.11, 0.08)))
    part('robe_skirt', 'pelvis_geo', 'pelvis', 'pale', shell((0, 0), -160, 160, [(0.05, 0.11, 0.12), (-0.40, 0.19, 0.20)], 16,
         jag=[0.0, -0.06, 0.0, -0.08, 0.02, -0.04, 0.0, -0.08, 0.0, -0.05, 0.02, -0.07, 0.0, -0.06, 0.0, -0.08, 0.0]))
    part('belly', 'spine_geo', 'spine', 'pale', ellipsoid((0.0, 0, 0.06), (0.09, 0.11, 0.10)))
    part('torso', 'chest_geo', 'chest', 'pale', ellipsoid((0.02, 0, 0.04), (0.12, 0.145, 0.15)))
    part('sash', 'chest_geo', 'chest', 'olive', box((0.08, 0, 0.0), (0.03, 0.05, 0.34), (0, 0, 0), ), bevel=0.004)
    # two pairs of small wings, each feather row with an open red eye
    part('wings_far', 'chest_geo', 'chest', 'plume', cat(_wing((-0.12, 0.18), 0.42, 0.26, 0.10, feathers=5),
                                                         _wing((-0.12, 0.0), 0.32, 0.18, 0.12, feathers=4)), smooth=False)
    part('wings_near', 'chest_geo', 'chest', 'plume', cat(_wing((-0.12, 0.20), 0.36, 0.22, -0.10, feathers=5),
                                                          _wing((-0.12, 0.02), 0.28, 0.16, -0.12, feathers=4)), smooth=False)
    eyes = [(-0.30, 0.14), (-0.40, 0.12), (-0.22, 0.04), (-0.32, -0.04)]
    part('wing_eyes', 'chest_geo', 'chest', 'red', cat(*[ellipsoid((x, -0.115, z), (0.018, 0.012, 0.012)) for x, z in eyes]))
    H = 'head_geo'
    part('neck_m', H, 'head', 'pale', tube((0, 0, -0.12), (0, 0, 0.0), 0.03, 0.03))
    part('veil', H, 'head', 'pale', shell((0, 0), -170, 170, [(0.14, 0.07, 0.075), (-0.10, 0.11, 0.115)], 14,
         jag=[0.0, -0.03, 0.0, -0.04, 0.0, -0.02, 0.0, -0.04, 0.0, -0.03, 0.0, -0.04, 0.0, -0.03, 0.0]))
    part('face', H, 'head', 'bone', ellipsoid((0.02, 0, 0.05), (0.075, 0.07, 0.10)))
    part('monocle', H, 'head', 'eye', ellipsoid((0.09, 0, 0.06), (0.012, 0.03, 0.04)))
    part('eye_crown', H, 'head', 'red', cat(*[ellipsoid((0.02 + 0.07 * c, 0.07 * s_, 0.15), (0.014, 0.014, 0.014))
                                              for c, s_ in ((1, 0), (0.7, -0.7), (0.7, 0.7), (0.1, -1), (0.1, 1))]))
    part('halo', H, 'head', 'talisman', _ring(-0.03, 0.15, 0.12, 0.14, 16, y0=0.02, t=0.012), smooth=False)
    # crossbow of bone and gold
    part('stock', 'rifle', 'rifle', 'bone', box((-0.14, 0, -0.02), (0.20, 0.04, 0.06)), bevel=0.01)
    part('receiver', 'rifle', 'rifle', 'pinion', box((0.12, 0, 0.01), (0.40, 0.045, 0.05)), bevel=0.01)
    part('grip', 'rifle', 'rifle', 'bone', box((0.0, 0, -0.05), (0.04, 0.035, 0.08), (0, -15, 0)))
    part('trigger', 'rifle', 'rifle', 'gunmetal', box((0.04, 0, -0.03), (0.06, 0.012, 0.012), (0, 25, 0)))
    part('prod', 'rifle', 'rifle', 'bone', cat(box((0.30, -0.10, 0.04), (0.04, 0.22, 0.03), (20, 0, 18)),
                                              box((0.30, 0.10, 0.04), (0.04, 0.22, 0.03), (-20, 0, 18))))
    part('string', 'rifle', 'rifle', 'cloth', cat(tube((0.32, -0.21, 0.08), (0.10, 0, 0.04), 0.005, 0.005, 4),
                                                 tube((0.32, 0.21, 0.08), (0.10, 0, 0.04), 0.005, 0.005, 4)))
    part('bolt', 'rifle', 'rifle', 'gunmetal', tube((0.10, 0, 0.045), (0.40, 0, 0.045), 0.008, 0.008, 6))
    part('bolt_head', 'rifle', 'rifle', 'steel', tube((0.40, 0, 0.045), (0.46, 0, 0.045), 0.016, 0.0, 6))
    part('charge', 'rifle', 'rifle', 'glow', tube((0.38, 0, 0.045), (0.48, 0, 0.045), 0.026, 0.004, 8), group='charge')
    part('flash', 'rifle', 'rifle', 'glow', extrude2d([(0.50, 0.0), (0.58, 0.04), (0.70, 0.0), (0.58, -0.04)], 0, 0.02), group='flash')
    part('flash_core', 'rifle', 'rifle', 'spark', extrude2d([(0.50, 0.0), (0.56, 0.018), (0.63, 0.0), (0.56, -0.018)], -0.02, 0.01), group='flash')
    return rp


BASE = dict(dz=-0.02, lean=3, spine=2, chest=2, head=4, hipR=12, knR=14, hipL=-10, knL=12,
            shR=20, elR=70, wp=60, shL=30, elL=60)


def P(**kw):
    d = dict(BASE)
    d.update(kw)
    return d


def st(**kw):
    return kit.stand(BASE, **kw)


def idle(i, n):
    b = S(TAU * i / n)
    w = S(TAU * i / n - 0.9)
    return st(dx=0.015 * w, dz=-0.02 + 0.012 * b, lean=3 + 1.2 * w, chest=2 + 3 * b, head=4 - 2 * b,
              shR=20 + 3 * b, wp=60 + 3 * b - 2 * w, shL=30 + 3 * b, elL=60 - 2 * b)


# Patrol walk with the rifle at port arms: 10 frames, fps solved from shooterSpeed 2.0 (planted feet);
# the rifle bobs after each footfall.
WALK_N, SPEED, HALF_STRIDE, DUTY = 10, 2.0, 0.28, 0.5
WALK_FPS, WALK_D = kit.gait_fps(WALK_N, SPEED, HALF_STRIDE, DUTY)


def walk(i, n):
    g = kit.gait(i, n, kit.HUMANP, SPEED, WALK_FPS, duty=DUTY, lift=0.13, bob=0.03, lean=6)
    u = g.pop('u')
    sw = C(TAU * u)
    bob2 = C(2 * TAU * (u - 0.08))
    p = P(lean=6, chest=2 - 2 * bob2, head=5 + 2 * bob2, pelvis=-3 * sw, shR=18 + 4 * bob2 - 3 * sw,
          shL=28 + 4 * bob2 + 3 * sw, wp=58 - 6 * bob2)
    p.update(g)
    return p


AIM = dict(lean=-2, chest=-2, head=0, shR=55, elR=40, wp=0, shL=82, elL=12)


def AIM_POSES():
    # anticipation dip (rifle drops, knees give), then the snap up into the aim and the charge glow
    seq = [(0.0, dict(dz=-0.05, lean=6, chest=4, head=8, shR=14, elR=80, wp=70, shL=24, elL=66)),
           (0.55, {}), (1.0, {}), (1.0, dict(show=['charge'])), (1.0, dict(show=['charge']))]
    out = []
    for k, extra in seq:
        d = {key: BASE.get(key, 0) + (v - BASE.get(key, 0)) * k for key, v in AIM.items()}
        d.update(extra)
        dz = d.pop('dz', -0.03 - 0.02 * k)
        out.append(st(dz=dz, fR=0.20, **d))
    return out


def FIRE_POSES():
    # kick (flash), recoil peak, follow-through settle, back on target
    rec = [(0.8, ['flash', 'charge']), (1.0, []), (0.45, []), (0.1, [])]
    return [st(dx=-0.05 * r, dz=-0.05, fR=0.20, **dict(AIM, chest=-2 - 10 * r, head=-6 * r, wp=10 * r, shR=55 + 8 * r, elR=40 + 6 * r),
               show=sh) for r, sh in rec]


def HURT_POSES():
    return [st(dx=-0.09, dz=-0.05, lean=-18, chest=-10, head=-22, shR=44, elR=72, wp=86, shL=56, elL=50),
            st(dx=-0.10, dz=-0.06, lean=-19, chest=-10, head=-19, shR=42, elR=71, wp=82, shL=52, elL=50),
            st(dx=-0.05, dz=-0.04, lean=-6, chest=-4, head=-6, shR=30, elR=70, wp=70, shL=40, elL=56),
            st(dx=-0.01, dz=-0.02, lean=2, chest=1, head=2, shR=22, elR=70, wp=62, shL=32, elL=60)]


def DEATH_POSES():
    return [HURT_POSES()[0],
            P(dx=-0.04, dz=-0.10, lean=-4, head=10, hipR=30, knR=50, hipL=-4, knL=55, shR=20, elR=40, wp=30, shL=20, elL=30),
            P(dz=-0.30, lean=4, head=20, hipR=8, knR=95, anR=70, hipL=0, knL=95, anL=70, shR=10, elR=20, wp=-20, shL=10, elL=20),
            P(dx=0.06, dz=-0.38, lean=40, head=50, hipR=30, knR=100, hipL=20, knL=100, shR=50, elR=30, wp=-10, shL=50, elL=20),
            P(dx=0.08, dz=-0.53, lean=87, spine=3, chest=3, head=90, hipR=-80, knR=8, anR=10, hipL=-78, knL=10, anL=10,
              shR=97, elR=20, wp=-6, shL=92, elL=20),
            P(dx=0.08, dz=-0.49, lean=82, spine=3, chest=3, head=86, hipR=-77, knR=10, anR=10, hipL=-75, knL=12, anL=10,
              shR=92, elR=20, wp=0, shL=88, elL=20),
            P(dx=0.08, dz=-0.53, lean=86, spine=2, chest=2, head=90, hipR=-82, knR=6, anR=10, hipL=-80, knL=8, anL=10,
              shR=96, elR=20, wp=-4, shL=92, elL=20)]


ANIMS = [
    dict(name='idle', n=8, fps=8, loop=True, pose=idle),
    dict(name='walk', n=WALK_N, fps=WALK_FPS, loop=True, pose=walk),
    dict(name='aim', n=5, fps=10, loop=False, pose=lambda i, n: AIM_POSES()[i]),
    dict(name='fire', n=4, fps=16, loop=False, pose=lambda i, n: FIRE_POSES()[i]),
    dict(name='hurt', n=4, fps=16, loop=False, pose=lambda i, n: HURT_POSES()[i]),
    dict(name='death', n=7, fps=12, loop=False, pose=lambda i, n: DEATH_POSES()[i]),
]

META = dict(cell_w=4.2, cell_h=2.4, pad_bottom=0.25,  # 4.2: the death fall (frames 4-5) reaches ~1.9 units forward
            pivot_note='feet centre = bottom-centre of the 0.9 x 1.5 collision body; sprites face right; muzzle at about +0.8 world units from the pivot in aim/fire',
            emissive_encoding='R = attack glow: barrel charge (aim frames 3-4, fire 0) + muzzle flash (fire 0), G = monocle, B = amber light strips (rail, backpack); A = 255 where any mask is set')

if __name__ == '__main__':
    a = kit.args()
    kit.init()
    build()
    kit.animate(ANIMS, META, a['out'])

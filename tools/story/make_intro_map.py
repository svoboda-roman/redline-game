"""The stage of the story intro cutscene (RedlineGame.Intro.cs) -> Assets/Resources/Intro01.txt.

Night meadow plain (the riot) on the left, the old crypt the Ronin slides into, the Moon Tower (castle stone, flat roof) on the right, and a sealed
pocket at the far right where the player is parked out of every shot. The intro only uses the sim's map (it never
steps), so the stage has no enemies, waves or story pieces.

  python make_intro_map.py <out_file>
"""
import sys

W, H = 112, 72
GROUND = 3                    # rows 0..2 solid, feet at y = 3
TOWER = (85, 93)              # inclusive x range of the Moon Tower; its roof edges sit on lamp-cell centres (LampField,
                              # 10-wide cells) so the planner puts its lamps on the two lips, beside the angel, not before her
TOWER_TOP = 58                # last solid row of the tower body; roof row TOWER_TOP + 1, the angel stands on top of it
POCKET = (104, 108)
CRYPT = (60, 72)               # inclusive x range of the crypt (door line at x = 60)
CRYPT_TOP = 9                 # its roof row
PIT = (65, 68)                # the shaft in its floor

grid = [['.'] * W for _ in range(H)]
for y in range(GROUND):
    for x in range(W):
        grid[y][x] = '#'
# a low rise at the left edge and a broken field wall on the plain (none on the Ronin's run to the crypt, x 44..60)
for x in range(0, 5):
    for y in range(GROUND, GROUND + 3):
        grid[y][x] = '#'
for x0, w, h in ((12, 2, 1),):
    for x in range(x0, x0 + w):
        for y in range(GROUND, GROUND + h):
            grid[y][x] = '#'
# the Moon Tower
for x in range(TOWER[0], TOWER[1] + 1):
    for y in range(GROUND, TOWER_TOP + 1):
        grid[y][x] = '#'
# flat roof: every cell of the castle zone is solid, so no zone border opens a gatehouse up here
for x in range(TOWER[0], TOWER[1] + 1):
    grid[TOWER_TOP + 1][x] = '#'
# the old crypt the Ronin slides into (crypt zone: its border with the meadow raises a gate over the door at x = CRYPT[0])
cx0, cx1 = CRYPT
for x in range(cx0, cx1 + 1):
    grid[CRYPT_TOP][x] = '#'                 # roof
for y in range(GROUND, CRYPT_TOP):
    grid[y][cx1] = '#'                       # back wall
for x in range(PIT[0], PIT[1] + 1):
    for y in range(GROUND):
        grid[y][x] = '.'                     # the shaft he falls down (wider than his sprite, so no rim cuts through him)
# the player's pocket, out of every shot
px0, px1 = POCKET
for y in range(GROUND, GROUND + 4):
    grid[y][px0] = grid[y][px1] = '#'
for x in range(px0, px1 + 1):
    grid[GROUND + 4][x] = '#'
grid[GROUND][(px0 + px1) // 2] = 'P'

lines = [';story', ';Intro01 - stage of the story intro cutscene (tools/story/make_intro_map.py)',
         ';zone meadow', ';zone castle %d 0 %d %d' % (TOWER[0], TOWER[1], TOWER_TOP + 1),
         ';zone crypt %d 0 %d %d' % (CRYPT[0], CRYPT[1], CRYPT_TOP)]
lines += [''.join(grid[y]) for y in range(H - 1, -1, -1)]
open(sys.argv[1], 'w', newline='\n').write('\n'.join(lines) + '\n')
print('wrote', sys.argv[1])

"""Makes the ground of the 1200 x 1200 m world: heights, ground colours and river surfaces.

Run with Blender's Python:  blender --background --python world_terrain.py -- <output folder>
The curves are in the pixels of the map drawing (draft 51); north is up. World: x east, z north, metres, lake surface at 0.
"""
import json, math, os, sys
import numpy as np

OUT = sys.argv[-1]
N, SIZE, BASE, HIGH = 1025, 1200.0, -10.0, 260.0
X = lambda px: (np.asarray(px, float) - 40) / 980 * SIZE - SIZE / 2
Z = lambda py: SIZE / 2 - (np.asarray(py, float) - 90) / 980 * SIZE
axis = np.linspace(-SIZE / 2, SIZE / 2, N)
gx, gz = np.meshgrid(axis, axis)                      # rows go from south to north, as Unity wants them
px, py = (gx + 600) / SIZE * 980 + 40, (600 - gz) / SIZE * 980 + 90
rng = np.random.default_rng(12)


def ss(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def noise(scale, seed, at=None):
    """smooth, natural noise from about 0 to 1; scale in metres"""
    turn, r = seed * 1.7, np.random.default_rng(seed)
    a, b = at or (gx, gz)
    u = (a * math.cos(turn) - b * math.sin(turn)) / scale + 200.37
    v = (a * math.sin(turn) + b * math.cos(turn)) / scale + 200.71
    way = r.random((400, 400)) * 2 * math.pi
    i, j = np.floor(u).astype(int), np.floor(v).astype(int)
    f, h = u - i, v - j

    def corner(p, q):
        w = way[(j + q) % 400, (i + p) % 400]
        return np.cos(w) * (f - p) + np.sin(w) * (h - q)

    e, g = f ** 3 * (f * (f * 6 - 15) + 10), h ** 3 * (h * (h * 6 - 15) + 10)
    n = (corner(0, 0) * (1 - e) + corner(1, 0) * e) * (1 - g) + (corner(0, 1) * (1 - e) + corner(1, 1) * e) * g
    return np.clip(.5 + n * .78, 0, 1)


def fbm(scale, seed, octaves=4, ridged=False, at=None):
    total = norm = 0
    for o in range(octaves):
        n = noise(scale / 2 ** o, seed + o, at)
        total = total + (1 - abs(2 * n - 1) if ridged else n) * .5 ** o
        norm += .5 ** o
    return total / norm


def curve(points, step=3.0):
    """a smooth line through (px, py, value) points, resampled evenly: x, z, value"""
    p = np.array([(X(a), Z(b), c) for a, b, c in points], float)
    p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    out = []
    for a, b, c, d in zip(p, p[1:], p[2:], p[3:]):
        # spaced by distance (centripetal), so points close together do not make the line loop
        t0, t1, t2, t3 = np.r_[0, np.cumsum([math.dist(m[:2], n[:2]) ** .5 for m, n in ((a, b), (b, c), (c, d))])]
        for u in np.linspace(0, 1, 40, endpoint=False):
            t = t1 + (t2 - t1) * u
            a1, a2, a3 = (a * (t1 - t) + b * (t - t0)) / (t1 - t0), (b * (t2 - t) + c * (t - t1)) / (t2 - t1), (c * (t3 - t) + d * (t - t2)) / (t3 - t2)
            b1, b2 = (a1 * (t2 - t) + a2 * (t - t0)) / (t2 - t0), (a2 * (t3 - t) + a3 * (t - t1)) / (t3 - t1)
            q = (b1 * (t2 - t) + b2 * (t - t1)) / (t2 - t1)
            q[2] = b[2] + (c[2] - b[2]) * u
            out.append(q)
    out = np.array(out + [p[-2]])
    s = np.r_[0, np.cumsum(np.hypot(*np.diff(out[:, :2], axis=0).T))]
    t = np.linspace(0, s[-1], max(2, int(s[-1] / step)))
    return np.stack([np.interp(t, s, out[:, k]) for k in range(3)], 1)


def nearest(line, soft=14.0):
    """distance to the line, the value at the nearest point, and the same value blended smoothly between points"""
    dist, value, blend = (np.empty(N * N, np.float32) for _ in range(3))
    flat = np.stack([gx.ravel(), gz.ravel()], 1).astype(np.float32)
    pts, vals = line[:, :2].astype(np.float32), line[:, 2].astype(np.float32)
    for k in range(0, N * N, 30000):
        d = np.sqrt(((flat[k:k + 30000, None] - pts[None]) ** 2).sum(2))
        i = d.argmin(1)
        low = d[np.arange(len(i)), i]
        w = np.exp(-(d - low[:, None]) / soft)
        dist[k:k + 30000], value[k:k + 30000] = low, vals[i]
        blend[k:k + 30000] = (w * vals).sum(1) / w.sum(1)
    return dist.reshape(N, N), value.reshape(N, N), blend.reshape(N, N)


# ---- broad shapes
north = 585 - 70 * ss(690, 790, px) + 70 * (noise(170, 40) - .5)          # foot of the mountains
mountain = ss(0, 165, north - py)
crest = np.interp(py, [90, 170, 260, 360, 470, 560], [205, 185, 135, 118, 92, 60])
bend = (gx + 70 * (noise(190, 45) - .5), gz + 70 * (noise(190, 46) - .5))
ridges = np.clip((fbm(250, 50, 3, True, bend) - .35) / .5, 0, 1)
peaks = 0
for a, b, h in ((130, 175, 45), (230, 150, 55), (420, 155, 60), (560, 140, 75), (690, 150, 60), (820, 165, 55), (950, 185, 50), (95, 300, 45), (195, 310, 50), (400, 295, 50), (655, 345, 55), (900, 310, 50), (985, 355, 45)):
    peaks = np.maximum(peaks, h * np.clip(1 - np.hypot(px - a, py - b) / 74, 0, 1) ** 1.25)
high = crest * (.34 + .62 * ridges ** 1.25) + peaks * (.7 + .5 * ridges) + 9 * (fbm(48, 60, 3) - .5)

south = np.interp(px, [40, 300, 400, 440, 520, 640, 760, 860, 1040], [585, 600, 650, 725, 785, 798, 780, 800, 780])
hills = ss(0, 260, py - np.maximum(south, 770)) * 44 + ss(20, 150, py - np.maximum(south, 770)) * 62 * (fbm(165, 70, 3) - .42)
forest = ss(-10, 60, py - south)
plains = 4.2 + 5 * (fbm(170, 80, 3) - .4) + 2.0 * ss(690, 900, px)
low = np.maximum(plains + forest * (3 + 8 * (fbm(110, 90, 4) - .45)) + hills, 2.0)
ground = low + (high - low) * mountain
border = np.maximum(ss(545, 600, abs(gx)), ss(560, 600, -gz))
ground += border * (8 + 22 * noise(90, 47)) * (1 - mountain)

# ---- valleys, and a climb from the highest one to the peaks
VALLEYS = [curve(v) for v in (
    [(500, 600, 7), (485, 520, 22), (520, 450, 38), (470, 380, 47), (505, 310, 54), (585, 270, 60)],
    [(850, 590, 6), (830, 510, 23), (770, 450, 39), (800, 370, 49), (745, 300, 56), (660, 280, 59), (585, 270, 60)],
    [(770, 450, 39), (690, 430, 45), (600, 455, 43), (520, 450, 38)])]
CLIMB = curve([(585, 270, 60), (640, 232, 84), (560, 205, 112), (650, 168, 145), (590, 132, 172)])
total = np.zeros((N, N))
floor = np.zeros((N, N))
away = np.full((N, N), 1e9)
for line in VALLEYS:
    d, _, f = nearest(line, 22)
    w = np.exp(-d / 14) + 1e-30
    floor, total, away = floor + w * f, total + w, np.minimum(away, d)
floor = floor / total + 2.5 * (noise(34, 95) - .5)
wide = away + 16 * (noise(60, 97) - .5)
k = ss(13, 74, wide)
walls = np.maximum(ground, floor + 24 * k)
walls = ground + (walls - ground) * ss(0, .5, mountain)
ground = floor + (walls - floor) * k
d, _, f = nearest(CLIMB, 9)
ground = f + (ground - f) * ss(4.5, 34, d)

# ---- lake
angle = np.arctan2(-(gz - Z(690)), gx - X(860))
shore = np.hypot((gx - X(860)) / 137, (gz - Z(690)) / 83) / (1 + .07 * np.sin(3 * angle + 1)) + .10 * (noise(45, 110) - .5)
basin = np.interp(shore, [0, .55, .93, 1.0, 1.10], [-7, -5, -.9, .1, 1.6])
ground = np.where(shore < 1.45, basin + (ground - basin) * ss(1.06, 1.45, shore), ground)

# ---- the home stands on a level place in the hillside; its front gate faces northwest
HOME, HOME_Y, HOME_YAW = (float(X(800)), float(Z(893))), 30.0, 145.0
c, s = math.cos(math.radians(HOME_YAW)), math.sin(math.radians(HOME_YAW))
hx, hz = gx - HOME[0], gz - HOME[1]
lx, lz = hx * c - hz * s, hx * s + hz * c
yard = np.maximum(abs(lx), abs(lz))
ground = HOME_Y - .07 + (ground - HOME_Y) * ss(0, 48, np.hypot(np.maximum(abs(lx) - 21.5, 0), np.maximum(abs(lz) - 21.5, 0)) + 6 * (noise(30, 120) - .5))
GATE = (HOME[0] - s * 20, HOME[1] - c * 20)
gate = ((GATE[0] + 600) / SIZE * 980 + 40, (600 - GATE[1]) / SIZE * 980 + 90)

# ---- paths
PATH = curve([(*gate, 29.93), (764, 855, 27.5), (738, 838, 23.5), (706, 822, 18), (672, 800, 11), (646, 774, 5), (631, 750, 2.5), (625, 726, 2.5), (612, 700, 4), (580, 672, 5.5), (562, 640, 6), (565, 612, 7)])
REAR = curve([(800 + (7.5 * c + 20 * s) / SIZE * 980, 893 - (-7.5 * s + 20 * c) / SIZE * 980, 29.93), (838, 944, 33), (862, 976, 38), (850, 1010, 44)])
pathway = {}
for name, line in (("front", PATH), ("rear", REAR)):
    d, _, level = nearest(line, 7)
    ground = np.where(d < 17, level + (ground - level) * ss(2.6, 17, d), ground)
    pathway[name] = d
ground = np.where(yard < 21.0, HOME_Y - .07, ground)

# ---- rivers: value = height of the water. a big drop between two points is a waterfall
RIVER = [(300, 250, 74), (285, 300, 67), (290, 327, 64), (291, 330, 44), (330, 410, 42), (288, 470, 40), (272, 487, 39), (270, 490, 19), (235, 570, 10), (255, 650, 4.6), (330, 712, 2.6), (430, 742, 1.5), (540, 748, .9), (628, 739, .6), (700, 724, .25), (752, 709, .0), (790, 700, .0)]
STREAM = [(560, 985, 40), (585, 930, 33), (567, 875, 29), (566, 871, 15), (590, 820, 7), (570, 752, 1.1)]
river, stream = curve(RIVER, 2.0), curve(STREAM, 2.0)
d1, w1, v1 = nearest(river)
far = w1 + (v1 - w1) * ss(10, 30, d1)
ravine = far + 2.2 + (np.maximum(ground, far + 3) - far - 2.2) * ss(9, 58, d1 + 12 * (noise(40, 99) - .5))
ground = ground + (ravine - ground) * ss(.02, .45, mountain)              # the river's own valley in the mountains
wet = np.zeros((N, N))
for (d, w), half, bank in (((d1, w1), 6.0, 20), (nearest(stream)[:2], 2.6, 14)):
    bed = np.interp(d, [0, half * .7, half + .6, half + 2.6], [-1.7, -1.4, .15, .95]) + w
    keep = shore > .97
    ground = np.where((d < half + bank) & keep, bed + (ground - bed) * ss(half + 2.2, half + bank, d), ground)
    wet = np.maximum(wet, 1 - ss(half + 1, half + 4, d))

ground = np.clip(ground, BASE + 1, BASE + HIGH - 1)

# ---- ground colours: grass, forest floor, dirt, rock, snow
step = SIZE / (N - 1)
slope = np.hypot(*np.gradient(ground, step))
rough = fbm(24, 130, 3)
rock = np.maximum(ss(.72, 1.0, slope + .35 * (rough - .5)), ss(78, 108, ground + 26 * (rough - .5)) * mountain)
snow = ss(112, 134, ground + 30 * (rough - .5)) * (1 - ss(1.25, 1.75, slope))
track = np.maximum(1 - ss(1.5, 3.0, pathway["front"] + 1.4 * (rough - .5)), 1 - ss(1.2, 2.6, pathway["rear"] + 1.6 * (rough - .5)))
track *= 1 - .92 * ss(700, 625, py) * (px < 640) * (rough > .42 + .16 * ss(620, 700, py))
dirt = np.clip(np.maximum.reduce([track, wet, 1 - ss(1.08, 1.20, shore + .06 * (rough - .5))]), 0, 1)
woods = np.clip(forest * ss(.30, .62, fbm(60, 140, 3) + .35 * hills / 40), 0, 1)
layers = np.zeros((N, N, 5), np.float32)
layers[..., 0], layers[..., 1] = 1 - woods, woods
for k, m in ((3, rock), (4, snow), (2, dirt)):
    layers *= 1 - m[..., None]
    layers[..., k] += m

# ---- water surfaces, split at the waterfalls
def ribbons(line, half):
    parts, falls, now = [], [], []
    for i in range(len(line)):
        a, b = line[max(i - 1, 0)], line[min(i + 1, len(line) - 1)]
        t = (b - a)[:2] / np.hypot(*(b - a)[:2])
        if i and line[i - 1, 2] - line[i, 2] > 2:
            falls.append([*map(float, line[i, :2]), float(line[i, 2]), float(line[i - 1, 2]), math.degrees(math.atan2(t[0], t[1]))])
            parts.append(now)
            now = []
        side = np.array((-t[1], t[0])) * (half + 1.3)
        now.append([*map(float, line[i, :2] + side), *map(float, line[i, :2] - side), float(line[i, 2])])
    return parts + [now], [f for f in falls]


# a waterfall may take a few steps; join them
def join(falls):
    out = []
    for f in falls:
        if out and math.dist(out[-1][:2], f[:2]) < 14:
            out[-1][:3] = f[:3]
        else:
            out.append(f)
    return out


r_parts, r_falls = ribbons(river, 6.0)
s_parts, s_falls = ribbons(stream, 2.6)
os.makedirs(OUT, exist_ok=True)
(((ground - BASE) / HIGH) * 65535).astype("<u2").tofile(os.path.join(OUT, "heights.raw"))
(layers * 255).round().astype("u1").tofile(os.path.join(OUT, "layers.raw"))
with open(os.path.join(OUT, "world.txt"), "w") as f:
    f.write(f"home {HOME[0]:.3f} {HOME_Y} {HOME[1]:.3f} {HOME_YAW}\n")
    i = int(np.argmin(np.array([np.hypot(river[:, 0] - q[0], river[:, 1] - q[1]).min() for q in PATH])))
    t = PATH[i + 2] - PATH[i - 2]
    bank = river[np.argmin(np.hypot(river[:, 0] - PATH[i, 0], river[:, 1] - PATH[i, 1])), 2] + 1.0   # level with the river banks
    f.write(f"bridge {PATH[i, 0]:.3f} {bank:.2f} {PATH[i, 1]:.3f} {math.degrees(math.atan2(t[0], t[1])):.2f}\n")
    for x, z, lo, hi, yaw in join(r_falls):
        f.write(f"fall {x:.2f} {lo:.2f} {z:.2f} {yaw:.1f} {hi - lo:.2f} 12\n")
    for x, z, lo, hi, yaw in join(s_falls):
        f.write(f"fall {x:.2f} {lo:.2f} {z:.2f} {yaw:.1f} {hi - lo:.2f} 5.5\n")
    f.write(f"lake {X(860):.2f} 0 {Z(690):.2f} 330 220\n")
    for name, parts in (("River", r_parts), ("Stream", s_parts)):
        for p in parts:
            if len(p) > 1:
                f.write(f"ribbon {name} " + " ".join(f"{v:.3f}" for q in p for v in q) + "\n")
with open(os.path.join(OUT, "routes.txt"), "w") as f:      # for walking tests
    for name, line in (("path", PATH), ("rear", REAR), ("west valley", VALLEYS[0]), ("east valley", VALLEYS[1]), ("middle valley", VALLEYS[2]), ("climb", CLIMB)):
        f.write(name.replace(" ", "_") + " " + " ".join(f"{v:.2f}" for q in line for v in q[:2]) + "\n")
np.savez(os.path.join(OUT, "check.npz"), ground=ground, slope=slope, layers=layers)

at = lambda x, z: float(ground[int(round((z + 600) / step)), int(round((x + 600) / step))])
grade = lambda l: max(abs(at(*b[:2]) - at(*a[:2])) / math.dist(a[:2], b[:2]) for a, b in zip(l[::3], l[3::3]))
print("HEIGHT", ground.min().round(1), ground.max().round(1), "gate", at(*GATE), "bridge", PATH[i].round(2), "falls", [[round(v, 1) for v in q] for q in join(r_falls) + join(s_falls)])
for v in VALLEYS:
    print("VALLEY", [round(at(*q[:2])) for q in v[::6]])
print("STEEPEST path %.2f rear %.2f valleys %s climb %.2f" % (grade(PATH), grade(REAR), [round(grade(v), 2) for v in VALLEYS], grade(CLIMB)))

import bpy
col = np.array([(.42, .60, .26), (.30, .47, .20), (.62, .47, .30), (.47, .46, .45), (.95, .97, 1.)])
gy, gxx = np.gradient(ground, step)
shade = np.clip((1.0 + .8 * (gxx * -.6 + gy * -.6 + 0) / np.sqrt(1 + slope ** 2)), .35, 1.5)
rgb = (layers @ col) * shade[..., None]
for d, w, h in ((d1, w1, 6.0), (*nearest(stream)[:2], 2.6)):
    rgb[(ground < w + .02) & (d < h + 2)] = (.25, .5, .68)
rgb[(ground < 0) & (shore < 1.1)] = (.25, .5, .68)
rgb[(yard < 19.5) & (yard > 18)] = (.2, .2, .2)
img = np.ones((N, N, 4), np.float32)
img[..., :3] = np.clip(rgb, 0, 1)
im = bpy.data.images.new("p", N, N)
im.pixels.foreach_set(img.ravel())
im.filepath_raw = os.path.join(OUT, "preview.png")
im.file_format = "PNG"
im.save()

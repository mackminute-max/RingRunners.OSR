# Usage: python tools/track_layouts.py from a folder beside ../layouts holding the six layout drawings (1.jpg .. 6.webp);
# writes ../layouts/metres.json and fit_*.png overlays. Points are image pixels in race direction.
"""Hand-placed centre-line points (image pixels, race direction) for the six layouts, snapped to the dark track band,
resampled, scaled to metres and checked (length, tightest corner, closest pass of two separate parts of the lap)."""
import json
import math
import sys

import numpy as np
from PIL import Image, ImageDraw

P = {
    "1.jpg": [(831, 150), (760, 206), (692, 260), (669, 278), (654, 296), (615, 312), (585, 327), (540, 348), (515, 362),
              (513, 385), (510, 405), (500, 415), (462, 423), (430, 430), (400, 442), (396, 462), (369, 477), (346, 485),
              (330, 478), (318, 466), (292, 462), (246, 465), (185, 477), (123, 500), (77, 527), (62, 552), (77, 575),
              (108, 569), (138, 538), (162, 515), (192, 506), (246, 508), (285, 500), (308, 508), (323, 525), (346, 527),
              (377, 512), (408, 477), (431, 454), (477, 435), (523, 415), (538, 404), (585, 354), (638, 327), (677, 319),
              (692, 292), (723, 258), (754, 250), (800, 258), (840, 262), (880, 248), (908, 231), (954, 185), (985, 131),
              (1006, 75), (1014, 42), (995, 28), (962, 46), (900, 92)],
    "2.jpg": [(330, 306), (400, 309), (440, 309), (465, 300), (478, 285), (470, 268), (450, 262), (400, 258), (350, 250),
              (320, 240), (290, 228), (265, 232), (250, 240), (235, 242), (220, 230), (205, 205), (203, 182), (212, 166),
              (230, 160), (280, 160), (330, 160), (350, 165), (372, 180), (395, 195), (415, 198), (440, 190), (458, 190),
              (472, 200), (482, 215), (505, 230), (520, 245), (530, 268), (545, 292), (562, 312), (590, 326), (630, 337),
              (665, 330), (688, 305), (698, 280), (688, 256), (668, 242), (620, 216), (560, 186), (500, 156), (440, 120),
              (400, 96), (360, 78), (320, 71), (280, 70), (245, 75), (200, 89), (160, 103), (110, 120), (78, 140),
              (63, 160), (70, 187), (86, 212), (106, 236), (130, 256), (160, 274), (200, 289), (240, 298), (280, 303)],
    "3.png": [(165, 520), (250, 600), (340, 690), (420, 770), (455, 795), (475, 793), (482, 770), (475, 730), (462, 690),
              (459, 655), (470, 620), (500, 600), (560, 580), (600, 558), (622, 522), (642, 492), (680, 474), (702, 452),
              (716, 420), (736, 390), (770, 375), (800, 378), (840, 395), (875, 408), (900, 400), (930, 370), (960, 355),
              (988, 364), (1005, 390), (1030, 400), (1080, 395), (1140, 386), (1165, 368), (1200, 330), (1250, 280),
              (1295, 230), (1318, 195), (1302, 178), (1250, 185), (1100, 210), (950, 230), (800, 248), (650, 260),
              (545, 263), (532, 280), (550, 312), (572, 348), (590, 380), (603, 398), (585, 404), (555, 400), (543, 380),
              (530, 350), (505, 318), (478, 312), (458, 322), (458, 345), (476, 375), (497, 410), (508, 445), (500, 480),
              (478, 502), (448, 515), (418, 520), (388, 514), (362, 498), (340, 472), (318, 440), (297, 408),
              (278, 378), (262, 366), (238, 372), (195, 386), (145, 402), (98, 420), (78, 440), (92, 465), (125, 490)],
    "4.webp": [(235, 115), (280, 130), (330, 147), (370, 160), (385, 170), (383, 182), (372, 195), (368, 210), (372, 225),
               (368, 243), (352, 258), (328, 266), (300, 267), (270, 261), (240, 250), (210, 240), (188, 235), (170, 240),
               (155, 252), (138, 262), (120, 262), (104, 255), (85, 250), (60, 255), (40, 270), (33, 290), (42, 308),
               (60, 315), (82, 311), (110, 308), (150, 300), (200, 288), (240, 279), (262, 278), (292, 283), (330, 285),
               (362, 281), (392, 273), (422, 258), (460, 232), (500, 208), (530, 185), (558, 160), (574, 143), (566, 130),
               (547, 125), (536, 112), (543, 100), (562, 92), (580, 84), (583, 68), (573, 56), (571, 38), (571, 24),
               (560, 20), (540, 27), (480, 43), (400, 62), (300, 80), (200, 97), (130, 112), (80, 119), (60, 129),
               (72, 143), (92, 150), (112, 150), (132, 144), (147, 133), (163, 117), (180, 113), (200, 111), (216, 112)],
    "5.webp": [(2420, 1745), (2250, 1630), (2080, 1520), (1990, 1460), (1955, 1400), (1950, 1300), (1960, 1180),
               (1940, 1080), (1880, 1000), (1800, 920), (1735, 845), (1725, 800), (1752, 778), (1830, 750), (1898, 720),
               (1908, 682), (1878, 652), (1800, 632), (1700, 626), (1610, 630), (1560, 662), (1480, 762), (1380, 890),
               (1260, 1050), (1130, 1220), (1010, 1370), (980, 1440), (995, 1520), (1050, 1540), (1150, 1542),
               (1192, 1572), (1200, 1640), (1162, 1700), (1100, 1700), (1000, 1660), (880, 1600), (780, 1540),
               (722, 1460), (700, 1300), (680, 1100), (660, 900), (642, 760), (660, 682), (722, 630), (820, 600),
               (950, 570), (1100, 540), (1250, 530), (1380, 510), (1450, 482), (1530, 432), (1580, 420), (1680, 450),
               (1760, 470), (1820, 452), (1880, 402), (1950, 385), (2010, 392), (2060, 440), (2100, 510), (2170, 570),
               (2300, 640), (2500, 730), (2700, 820), (2900, 920), (3100, 1010), (3200, 1070), (3255, 1150),
               (3245, 1230), (3180, 1282), (3090, 1332), (3000, 1410), (2900, 1500), (2812, 1578), (2785, 1622),
               (2812, 1660), (2832, 1702), (2800, 1760), (2740, 1820), (2680, 1850), (2620, 1860), (2560, 1850),
               (2490, 1805)],
    "6.webp": [(500, 152), (700, 152), (900, 152), (1100, 152), (1280, 152), (1440, 156), (1470, 175), (1482, 230),
               (1502, 265), (1530, 292), (1545, 325), (1530, 385), (1500, 455), (1470, 530), (1440, 605), (1402, 700),
               (1372, 780), (1345, 840), (1352, 882), (1385, 920), (1398, 960), (1380, 1000), (1340, 1032),
               (1300, 1062), (1272, 1075), (1248, 1065), (1240, 1035), (1240, 960), (1242, 860), (1240, 760),
               (1234, 700), (1208, 670), (1170, 658), (1140, 638), (1110, 600), (1080, 566), (1048, 550), (1008, 551),
               (968, 566), (920, 580), (880, 570), (840, 540), (800, 502), (760, 472), (700, 447), (640, 432),
               (560, 425), (470, 425), (390, 428), (360, 418), (340, 380), (320, 330), (302, 292), (285, 266),
               (268, 268), (255, 292), (230, 300), (170, 300), (110, 300), (98, 280), (106, 240), (140, 190),
               (200, 160), (300, 152), (400, 152)],
}

# Target lap lengths in metres.
TARGET = {"1.jpg": 4600, "2.jpg": 3900, "3.png": 4300, "4.webp": 4100, "5.webp": 4400, "6.webp": 3900}


def mask_of(name):
    im = Image.open("../layouts/" + name).convert("RGB")
    a = np.asarray(im).astype(np.float32)
    return im, a.mean(axis=2) < (100 if name.startswith(("5", "6")) else 85)


def inside(mask, p):
    x, y = int(round(p[0])), int(round(p[1]))
    return 0 <= y < mask.shape[0] and 0 <= x < mask.shape[1] and mask[y, x]


def snap(mask, pts):
    pts = np.array(pts, float)
    out = pts.copy()
    n = len(pts)
    spans = []
    for i in range(n):
        t = pts[(i + 1) % n] - pts[i - 1]
        t /= np.linalg.norm(t)
        nrm = np.array([-t[1], t[0]])
        p = pts[i]
        if not inside(mask, p):
            continue
        l = r = 0
        while l < 120 and inside(mask, p + nrm * (l + 1)): l += 1
        while r < 120 and inside(mask, p - nrm * (r + 1)): r += 1
        spans.append(l + r)
        out[i] = p + nrm * (l - r) / 2
    band = float(np.median(spans)) if spans else 0
    # Undo snaps where the band was merged with something else.
    for i in range(n):
        if np.linalg.norm(out[i] - pts[i]) > band * .45:
            out[i] = pts[i]
    return out, band


def catmull(pts, per=24):
    n = len(pts)
    res = []
    for i in range(n):
        a, p, q, b = pts[i - 1], pts[i], pts[(i + 1) % n], pts[(i + 2) % n]
        for k in range(per):
            t = k / per
            res.append(.5 * (2 * p + (q - a) * t + (2 * a - 5 * p + 4 * q - b) * t * t + (3 * p - a - 3 * q + b) * t ** 3))
    return np.array(res)


def analyse(curve):
    seg = np.linalg.norm(np.diff(np.vstack([curve, curve[:1]]), axis=0), axis=1)
    s = np.concatenate([[0], np.cumsum(seg)])[:-1]
    length = seg.sum()
    # Radius over 3-point chords about 12 m apart.
    n = len(curve)
    step = max(1, int(round(12 / (length / n))))
    rmin, rat = 1e9, 0
    for i in range(n):
        a, b, c = curve[i - step], curve[i], curve[(i + step) % n]
        ab, bc, ca = np.linalg.norm(b - a), np.linalg.norm(c - b), np.linalg.norm(a - c)
        area = abs((b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])) / 2
        r = ab * bc * ca / (4 * area) if area > 1e-6 else 1e9
        if r < rmin: rmin, rat = r, s[i]
    # Closest approach between points more than 150 m apart along the lap.
    sep, sat = 1e9, (0, 0)
    sub = curve[::2]
    ss = s[::2]
    d = np.linalg.norm(sub[:, None] - sub[None], axis=2)
    gap = np.abs(ss[:, None] - ss[None])
    gap = np.minimum(gap, length - gap)
    d[gap < 150] = 1e9
    i, j = np.unravel_index(np.argmin(d), d.shape)
    return length, rmin, rat, d[i, j], (ss[i], ss[j])



def resample(curve, spacing):
    closed = np.vstack([curve, curve[:1]])
    seg = np.linalg.norm(np.diff(closed, axis=0), axis=1)
    s = np.concatenate([[0], np.cumsum(seg)])
    n = max(8, int(round(s[-1] / spacing)))
    t = np.linspace(0, s[-1], n, endpoint=False)
    return np.stack([np.interp(t, s, closed[:, 0]), np.interp(t, s, closed[:, 1])], axis=1)


def relax(pts, dmin=34.0, rmin=19.0, iterations=500, stray=1e9):
    p = resample(catmull(pts), 8.0)
    original = resample(catmull(pts), 2.0)
    for it in range(iterations):
        n = len(p)
        seg = np.linalg.norm(np.diff(np.vstack([p, p[:1]]), axis=0), axis=1)
        s = np.concatenate([[0], np.cumsum(seg)])[:-1]
        L = seg.sum()
        d = p[:, None] - p[None]
        dist = np.linalg.norm(d, axis=2) + 1e-9
        gap = np.abs(s[:, None] - s[None]); gap = np.minimum(gap, L - gap)
        close = (gap > 140) & (dist < dmin)
        push = np.zeros_like(p)
        if close.any():
            amt = np.where(close, (dmin - dist) / dist * .25, 0)
            push = (d * amt[:, :, None]).sum(axis=1)
        p = p + push
        k = 3
        a, b = np.roll(p, k, axis=0), np.roll(p, -k, axis=0)
        ab, bc, ca = np.linalg.norm(p - a, axis=1), np.linalg.norm(b - p, axis=1), np.linalg.norm(a - b, axis=1)
        area = np.abs((p[:, 0] - a[:, 0]) * (b[:, 1] - a[:, 1]) - (p[:, 1] - a[:, 1]) * (b[:, 0] - a[:, 0])) / 2
        r = ab * bc * ca / (4 * area + 1e-9)
        tight = r < rmin
        mid = (np.roll(p, 1, axis=0) + np.roll(p, -1, axis=0)) / 2
        p = np.where(tight[:, None], p + (mid - p) * .35, p)
        # spread the fix over neighbours too
        tight2 = np.convolve(np.tile(tight.astype(float), 3), np.ones(9), 'same')[n:2 * n] > 0
        p = np.where(tight2[:, None], p + (mid - p) * .08, p)
        # Keep the drawn shape: no point strays more than `stray` metres from the traced line.
        near = np.argmin(np.linalg.norm(p[:, None] - original[None], axis=2), axis=1)
        off = p - original[near]
        dist = np.linalg.norm(off, axis=1)
        far = dist > stray
        p[far] = original[near[far]] + off[far] / dist[far, None] * stray
        if it % 10 == 9:
            p = resample(p, 8.0)
    # Taubin smoothing: removes the small wobble the relaxation leaves without shrinking the corners.
    for _ in range(30):
        for f in (.5, -.53):
            p = p + f * ((np.roll(p, 1, axis=0) + np.roll(p, -1, axis=0)) / 2 - p)
    return resample(p, 8.0)


def main():
    out = {}
    for name, pts in P.items():
        im, mask = mask_of(name)
        snapped, band = snap(mask, pts)
        curve = catmull(snapped)
        length_px = analyse(curve)[0]
        scale = TARGET[name] / length_px
        metres = snapped * scale
        metres[:, 1] *= -1
        metres -= metres[0]
        before = analyse(catmull(metres))
        final = relax(metres)
        final -= final[0]
        length, rmin, rat, sep, at = analyse(catmull(final))
        print(f"{name}: {len(final)} pts, lap {length:.0f} m, tightest r {rmin:.0f} m at {rat:.0f} m (was {before[1]:.0f}), "
              f"closest pass {sep:.0f} m at {at[0]:.0f}/{at[1]:.0f} m (was {before[3]:.0f})")
        out[name] = [[round(float(x), 1), round(float(z), 1)] for x, z in final]
        # overlay final back onto the image
        back = final + metres[0] * 0
        img_pts = (final + (snapped[0] * scale * np.array([1, -1]))) / scale
        img_pts[:, 1] *= -1
        dense = catmull(img_pts)
        draw = ImageDraw.Draw(im)
        draw.line([tuple(q) for q in np.vstack([dense, dense[:1]])], fill=(255, 0, 255), width=max(2, int(band / 5)))
        draw.ellipse([img_pts[0][0] - 6, img_pts[0][1] - 6, img_pts[0][0] + 6, img_pts[0][1] + 6], outline=(0, 220, 0), width=3)
        im.thumbnail((1400, 1400))
        im.save("../layouts/fit_" + name.split(".")[0] + ".png")
    json.dump(out, open("../layouts/metres.json", "w"))


main()

"""Renders the mod icon: Hel's portrait shattering, with her star map glowing through the breaks.

python make_icon.py
Writes icon.png and icon_1024.png beside this script and icon.png into ../Package. Needs Pillow,
numpy and Valheim's Norse font (Norse-Bold.otf) installed for the current user.
"""
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

S = 2048
HERE = Path(__file__).resolve().parent

# Palette from Hel's star map in DefaultStarMaps.cs and her rune's strokes from RuneArt.cs.
# crop stays inside the round 512 px painting; face is the ellipse kept readable; impact is where
# the break centres, beside the face; bloom tames the glow of her near-white palette.
HEL = dict(
    rune=[[(0.3, 0.06), (0.3, 0.94)], [(0.7, 0.06), (0.7, 0.94)], [(0.3, 0.64), (0.7, 0.36)]],
    primary="#E8E2D0", secondary="#5A7FA8", glow="#9FD8FF",
    art="helltest6.png", crop=(106, 70, 406, 370), face=(0.5, 0.42, 0.17, 0.2),
    impact=(0.80, 0.58), hole=0.16, bloom=0.5,
)


def rgb(hex_color):
    h = hex_color.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)], np.float32)


def mix(a, b, t):
    return a * (1 - t) + b * t


def to_img(arr):
    return Image.fromarray(np.clip(arr * 255, 0, 255).astype(np.uint8))


def from_img(img):
    return np.asarray(img).astype(np.float32) / 255


def blur(arr, radius):
    return from_img(to_img(arr).filter(ImageFilter.GaussianBlur(radius)))


def col8(c):
    return tuple(int(v * 255) for v in np.clip(c, 0, 1))


class Layer:
    def __init__(self):
        self.img = Image.new("RGB", (S, S))
        self.draw = ImageDraw.Draw(self.img)

    def line(self, p, q, ca, cb, width, steps=12):
        for i in range(steps):
            t0, t1 = i / steps, (i + 1) / steps
            a = (p[0] + (q[0] - p[0]) * t0, p[1] + (q[1] - p[1]) * t0)
            b = (p[0] + (q[0] - p[0]) * t1, p[1] + (q[1] - p[1]) * t1)
            c = col8(mix(ca, cb, (t0 + t1) / 2))
            self.draw.line([a, b], fill=c, width=width)
            r = width / 2
            self.draw.ellipse([b[0] - r, b[1] - r, b[0] + r, b[1] + r], fill=c)

    def disk(self, p, r, color):
        self.draw.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], fill=col8(color))

    def ring(self, p, r, color, width):
        self.draw.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], outline=col8(color), width=width)

    def arr(self):
        return from_img(self.img)


def star_map(d, rng):
    """The deity's star map centred on the impact: six paths round a rune ring, on a night sky."""
    cx, cy = d["impact"][0] * S, d["impact"][1] * S
    prim, sec, glow = rgb(d["primary"]), rgb(d["secondary"]), rgb(d["glow"])
    white = np.ones(3, np.float32)

    def polar(r, a):
        a = math.radians(a)
        return (cx + r * S * math.cos(a), cy + r * S * math.sin(a))

    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32) / S
    dist = np.sqrt((xx - d["impact"][0]) ** 2 + (yy - d["impact"][1]) ** 2)
    base = mix(rgb("#1a1630"), rgb("#05060c"), np.clip(dist / 0.8, 0, 1)[..., None])

    def noise(scale):
        small = rng.random((scale, scale)).astype(np.float32)
        return from_img(Image.fromarray((small * 255).astype(np.uint8)).resize((S, S), Image.BICUBIC))

    cloud = 0.55 * noise(6) + 0.3 * noise(14) + 0.15 * noise(40)
    for ox, oy, rad, c, k in [(0.75, 0.45, 0.3, prim, 0.35), (0.95, 0.85, 0.3, rgb("#1E6B7A"), 0.35),
                              (0.6, 0.8, 0.25, sec, 0.18), (0.95, 0.3, 0.25, glow, 0.25)]:
        g = np.exp(-(((xx - ox) ** 2 + (yy - oy) ** 2) / rad ** 2))
        base += c * (g * cloud * k)[..., None]

    stars = Layer()
    for _ in range(500):
        stars.disk((rng.random() * S, rng.random() * S), rng.choice([2.5, 3.5, 5, 7], p=[0.45, 0.3, 0.18, 0.07]),
                   mix(white, rng.choice([glow, sec, white]), 0.35) * rng.uniform(0.35, 1.0))
    s = stars.arr()
    base += s + blur(s, 6) * 0.8

    core, halo = Layer(), Layer()

    def link(p, q, ca, cb, w=10):
        core.line(p, q, mix(ca, glow, 0.35), mix(cb, glow, 0.35), w)
        halo.line(p, q, mix(ca, glow, 0.6), mix(cb, glow, 0.6), w * 3)

    def node(p, c, r):
        halo.disk(p, r * 2.6, mix(c, glow, 0.6))
        core.disk(p, r, mix(c, white, 0.55))
        core.disk(p, r * 0.5, white)

    n, a0 = 6, -90
    step = 360 / n
    R0, R1, R2, R3, ROUT = 0.112, 0.16, 0.235, 0.305, 0.37
    RM1, RM2 = 0.198, 0.27
    ring_col = rgb("#B8B4E0") * 0.6
    core.ring((cx, cy), ROUT * S, ring_col, 6)
    halo.ring((cx, cy), ROUT * S, ring_col * 0.6, 22)

    def spoke(k, r):
        return polar(r, a0 + k * step)

    def mid(k, r):
        return polar(r, a0 + (k + 0.5) * step)

    for k in range(n):
        link(spoke(k, R0), spoke(k, R1), prim, prim)
        link(spoke(k, R1), spoke(k, R2), prim, prim)
        link(spoke(k, R2), spoke(k, R3), prim, prim)
        link(spoke(k, R3), spoke(k, ROUT), prim, glow)
        link(spoke(k, R1), mid(k, RM1), prim, prim)
        link(mid(k, RM1), spoke(k + 1, R1), prim, prim)
        link(spoke(k, R2), mid(k, RM2), prim, prim)
        link(mid(k, RM2), spoke(k + 1, R2), prim, prim)
        link(mid(k, RM1), mid(k, RM2), prim, prim)
        for side in (-1, 1):
            tip = polar(RM2 + 0.05, a0 + (k + 0.5) * step + side * 7)
            tip2 = polar(RM2 + 0.085, a0 + (k + 0.5) * step + side * 12)
            link(mid(k, RM2), tip, sec, sec, 7)
            link(tip, tip2, sec, sec, 7)
            node(tip, sec, 12)
            node(tip2, sec, 12)
    for k in range(n):
        node(spoke(k, R1), prim, 16)
        node(spoke(k, R2), prim, 26)
        node(spoke(k, R3), prim, 16)
        node(mid(k, RM1), prim, 16)
        node(mid(k, RM2), prim, 18)
        p = spoke(k, ROUT)
        core.disk(p, 44, np.array([0.03, 0.03, 0.07]))
        core.ring(p, 38, mix(glow, white, 0.5), 9)
        halo.ring(p, 38, glow, 30)
        core.disk(p, 12, mix(glow, white, 0.7))

    c_a, h_a = core.arr(), halo.arr()
    bloom = d.get("bloom", 1.0)
    base = base + (blur(h_a, 8) * 0.6 + blur(h_a, 26) * 0.55 + blur(h_a, 70) * 0.4) * bloom
    base = np.maximum(base, c_a * 0.95) + c_a * 0.15 * bloom

    shade = np.clip(1 - (dist - R0 + 0.01) / 0.01, 0, 1)[..., None] * 0.85
    base = base * (1 - shade) + rgb("#0b0a1a") * shade
    core, halo = Layer(), Layer()
    pale = mix(glow, white, 0.4) * 0.8
    core.ring((cx, cy), 0.108 * S, pale, 7)
    core.ring((cx, cy), 0.068 * S, pale * 0.8, 5)
    halo.ring((cx, cy), 0.108 * S, glow * 0.6, 24)
    h = 0.032 * S
    count = 9
    for k in range(count):
        a = a0 + k * 360 / count
        px, py = polar(0.088, a)
        rot = math.radians(a + 90)
        for stroke in d["rune"]:
            pts = []
            for (u, v) in stroke:
                lx, ly = (u - 0.5) * h, -(v - 0.5) * h
                pts.append((px + lx * math.cos(rot) - ly * math.sin(rot), py + lx * math.sin(rot) + ly * math.cos(rot)))
            for i in range(len(pts) - 1):
                core.line(pts[i], pts[i + 1], mix(prim, glow, 0.3), mix(prim, glow, 0.3), 6, steps=1)
                halo.line(pts[i], pts[i + 1], mix(prim, glow, 0.6), mix(prim, glow, 0.6), 12, steps=1)
        core.disk(polar(0.088, a + 180 / count), 6, pale)
    heart = Layer()
    for i in range(8):
        a = a0 + i * 45
        length, width = (0.058, 0.011) if i % 2 == 0 else (0.032, 0.008)
        heart.draw.polygon([polar(length, a), polar(width, a + 90), (cx, cy), polar(width, a - 90)],
                           fill=col8(mix(sec, white, 0.6)))
    heart.disk((cx, cy), 0.015 * S, white)
    c_a, h_a, s_a = core.arr(), halo.arr(), heart.arr()
    base = base + (h_a * 0.3 + blur(h_a, 10) * 0.9 + blur(h_a, 30) * 0.5) * bloom
    base = np.maximum(base, c_a) + c_a * 0.2 * bloom
    base = base + blur(s_a, 6) * 0.9 + blur(s_a, 22) * 0.8 + blur(s_a, 60) * 0.6 + blur(s_a * glow, 120) * 0.6
    return np.maximum(base, s_a)


def shatter(d, rng):
    """Log-polar Voronoi round the impact: thin wedges near it, larger shards further out, like
    struck glass. Returns the shard label of each pixel and each shard's seed radius and angle."""
    px, py = d["impact"][0] * S, d["impact"][1] * S
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    r = np.hypot(xx - px, yy - py) / S
    th = np.arctan2(yy - py, xx - px)
    lr = np.log(r + 0.015)

    # Shared directions give long straight radial cracks; rings sit close near the impact and
    # sparse beyond it, so only a crack or two crosses the face.
    offset = rng.random() * 2 * math.pi
    rays = [offset + (i + rng.uniform(-0.25, 0.25)) * 2 * math.pi / 10 for i in range(10)]
    seeds = []
    for ring, radius in enumerate([0.035, 0.05, 0.072, 0.1, 0.14, 0.2, 0.28, 0.6, 1.1]):
        angles = list(rays)
        if 3 <= ring <= 6:
            angles += [(rays[i] + rays[(i + 1) % 10] + (2 * math.pi if i == 9 else 0)) / 2
                       for i in range(10) if rng.random() < 0.6]
        for a in angles:
            seeds.append((radius * math.exp(rng.uniform(-0.1, 0.1)), a + rng.uniform(-0.05, 0.05)))

    best = np.full((S, S), np.inf, np.float32)
    label = np.zeros((S, S), np.int32)
    for i, (rs, a) in enumerate(seeds):
        da = np.abs(th - a)
        da = np.minimum(da, 2 * math.pi - da)
        dist = (1.9 * (lr - math.log(rs + 0.015))) ** 2 + da ** 2
        closer = dist < best
        best[closer] = dist[closer]
        label[closer] = i
    return label, seeds


def soft_erode(mask, r):
    return (blur(mask, r) > 0.92).astype(np.float32)


def soft_dilate(mask, r):
    return (blur(mask, r) > 0.08).astype(np.float32)


def main(d=HEL):
    rng = np.random.default_rng(11)
    backdrop = star_map(d, rng)
    portrait = Image.open(HERE / d["art"]).convert("RGBA").crop(d["crop"]).resize((S, S), Image.LANCZOS)

    label, seeds = shatter(d, rng)
    ix, iy = d["impact"]
    fx, fy, frx, fry = d["face"]
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32) / S
    face = ((xx - fx) / frx) ** 2 + ((yy - fy) / fry) ** 2 < 1
    on_face = np.bincount(label[face], minlength=len(seeds)) > 0

    # Every piece is a shard: gone near the impact, flung further the nearer it was, and the ones
    # over the face only nudged so the face still reads.
    shards = []
    for i, (rs, a) in enumerate(seeds):
        jitter = rng.uniform(-0.03, 0.03)
        if not on_face[i] and (rs < d["hole"] + jitter or (rs < d["hole"] + 0.12 + jitter and math.cos(a) > 0.1 and rng.random() < 0.6)):
            continue
        m = max(0.07 * S * math.exp(-(rs - d["hole"]) / 0.1), 3.0) * rng.uniform(0.7, 1.2)
        turn = rng.uniform(-1, 1) * min(10.0, m / 10)
        if on_face[i]:
            m, turn = min(m, 6.0), 0.0
        gap = 3 if m < 8 else 5 if m < 25 else 9
        shards.append((m, i, m * math.cos(a), m * math.sin(a), turn, gap))
    shards.sort()

    glow = rgb(d["glow"])
    front = Image.new("RGBA", (S, S))
    for m, i, dx, dy, turn, gap in shards:
        ys, xs = np.nonzero(label == i)
        if len(xs) == 0:
            continue
        pad = int(m) + 24
        x0, x1 = max(xs.min() - pad, 0), min(xs.max() + pad, S)
        y0, y1 = max(ys.min() - pad, 0), min(ys.max() + pad, S)
        mask = Image.fromarray(((label[y0:y1, x0:x1] == i) * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(gap))
        patch = portrait.crop((x0, y0, x1, y1))
        patch.putalpha(Image.fromarray(np.minimum(np.asarray(mask), np.asarray(patch.getchannel("A")))))
        moved = patch.rotate(turn, resample=Image.BICUBIC, center=(xs.mean() - x0, ys.mean() - y0), translate=(dx, dy))
        a = moved.getchannel("A")
        if m > 12:
            shadow = Image.new("RGBA", moved.size)
            shadow.putalpha(a.filter(ImageFilter.GaussianBlur(10)).point(lambda v: int(v * 0.7)))
            front.alpha_composite(shadow, (x0 + 10, y0 + 14))
        front.alpha_composite(moved, (x0, y0))
        rim = from_img(a) - from_img(a.filter(ImageFilter.MinFilter(5)))
        rim_rgba = np.zeros((*rim.shape, 4), np.float32)
        rim_rgba[..., :3] = mix(glow, np.ones(3), 0.4)
        rim_rgba[..., 3] = np.clip(rim * min(0.85, 0.15 + m / 40), 0, 1)
        front.alpha_composite(Image.fromarray((rim_rgba * 255).astype(np.uint8)), (x0, y0))

    f = from_img(front)
    cover = f[..., 3:4]
    base = backdrop * (1 - cover) + f[..., :3]

    # Thin seams glow along their length; the open break spills light onto the shards round it.
    open_area = 1 - cover[..., 0]
    big = soft_dilate(soft_erode(open_area, 12), 12)
    reach = np.hypot(xx - ix, yy - iy)
    seam = (np.clip(open_area - big, 0, 1) * np.clip(1.15 - reach / 0.45, 0.25, 1))[..., None]
    base = base + seam * mix(glow, np.ones(3), 0.5) * 0.8 + blur(seam * glow, 5) * 1.6 + blur(seam * rgb(d["primary"]), 18) * 0.8
    spill = blur(big[..., None] * glow, 40) * 0.55 + blur(big[..., None] * rgb(d["primary"]), 110) * 0.35
    base = base + spill * cover

    glints = Layer()
    for _ in range(70):
        a = rng.uniform(-math.pi, math.pi)
        if math.cos(a) < -0.3 and rng.random() < 0.7:
            continue
        rr = rng.uniform(0.1, 0.5)
        gx, gy = (ix + rr * math.cos(a)) * S, (iy + rr * math.sin(a)) * S
        size = rng.uniform(10, 30)
        pts = [(gx + size * math.cos(t), gy + size * 0.6 * math.sin(t)) for t in rng.uniform(0, 2 * math.pi, 3)]
        glints.draw.polygon(pts, fill=col8(mix(glow, np.ones(3), 0.6) * rng.uniform(0.5, 1)))
    g = glints.arr()
    base = np.maximum(base, g) + blur(g, 8) * 0.8

    base = title(base)
    v = np.clip(1 - (np.sqrt((xx - 0.5) ** 2 + (yy - 0.5) ** 2) - 0.45) / 0.35, 0.55, 1)
    base = base * v[..., None]

    img = to_img(np.clip(base, 0, 1))
    img.resize((1024, 1024), Image.LANCZOS).save(HERE / "icon_1024.png", optimize=True)
    icon = img.resize((256, 256), Image.LANCZOS)
    icon.save(HERE / "icon.png", optimize=True)
    icon.save(HERE.parent / "Package" / "icon.png", optimize=True)


def title(base):
    font_path = str(Path.home() / "AppData/Local/Microsoft/Windows/Fonts/Norse-Bold.otf")
    font_size = 10
    while True:
        box = ImageFont.truetype(font_path, font_size).getbbox("AESIR LINEAGE", anchor="mm")
        if box[3] - box[1] >= 0.16 * S:
            break
        font_size += 4
    font = ImageFont.truetype(font_path, font_size)
    rows = [("AESIR", 0.104), ("LINEAGE", 0.896)]
    mask, outline = Image.new("L", (S, S)), Image.new("L", (S, S))
    md, od = ImageDraw.Draw(mask), ImageDraw.Draw(outline)
    for text, cy in rows:
        od.text((S / 2, cy * S), text, font=font, anchor="mm", fill=255, stroke_width=22, stroke_fill=255)
        md.text((S / 2, cy * S), text, font=font, anchor="mm", fill=255)
    m = from_img(mask)[..., None]
    o = from_img(outline)[..., None]
    shadow = from_img(outline.filter(ImageFilter.GaussianBlur(40)))[..., None]
    base = base * (1 - np.clip(shadow * 1.6, 0, 0.92))
    base = base * (1 - o) + rgb("#120a06") * o
    yy = np.mgrid[0:S, 0:S][0].astype(np.float32) / S
    fill = np.zeros((S, S, 3), np.float32)
    for _, cy in rows:
        top, bottom = cy - 0.08, cy + 0.08
        t = np.clip((yy - top) / (bottom - top), 0, 1)[..., None]
        band = ((yy > top - 0.02) & (yy < bottom + 0.02))[..., None]
        fill = np.where(band, mix(rgb("#FFF6DA"), rgb("#E6A847"), t), fill)
    glow = blur(np.repeat(m, 3, axis=2) * rgb("#F5B83D"), 24) * 0.45
    return base * (1 - m) + fill * m + glow * (1 - o)


if __name__ == "__main__":
    main()

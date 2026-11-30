"""EAS Pekan 13 — generator texture PBR untuk scene "Outpost-13 Workshop".

Membuat dua kelompok texture ke ``EAS/Assets/EAS/Textures``:

1. Texture procedural buatan kelompok (tileable, 1 texture = 1 m x 1 m pada UV meter):
   kayu (planks), batu (stone blocks), beton (pavers), pelat logam (tread plate),
   rumput (ground), serta texture emission untuk layar terminal dan papan nama.
2. Konversi texture PBR dari aset yang sudah ada ke format URP Lit:
   - Sci-Fi Crate (P9/P10, buatan kelompok)   -> basecolor, normal, emission, MetallicSmoothness
   - Metal Toolbox (Poly Haven, CC0)          -> basecolor, normal, AO, MetallicSmoothness

URP Lit (workflow Metallic) membaca Metallic dari channel R dan Smoothness dari channel A
pada satu texture, sehingga roughness harus dibalik (smoothness = 1 - roughness) lalu
dipaketkan bersama metallic.

    python EAS/tools/make_textures.py
"""

import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
EAS = os.path.dirname(HERE)
REPO = os.path.dirname(EAS)
OUT = os.path.join(EAS, "Assets", "EAS", "Textures")
P10 = os.path.join(REPO, "components", "praktikum", "pertemuan-10")
N = 1024


def log(msg):
    print(f"[EAS-tex] {msg}", flush=True)


# ---------------------------------------------------------------------------
# noise helpers (semua periodik supaya texture tileable)
# ---------------------------------------------------------------------------
def value_noise(n, fx, fy, rng):
    grid = rng.random((fy, fx))
    xs = np.arange(n) * fx / n
    ys = np.arange(n) * fy / n
    x0 = np.floor(xs).astype(int)
    y0 = np.floor(ys).astype(int)
    tx = xs - x0
    ty = ys - y0
    tx = tx * tx * (3 - 2 * tx)
    ty = ty * ty * (3 - 2 * ty)
    x1 = (x0 + 1) % fx
    y1 = (y0 + 1) % fy
    a = grid[np.ix_(y0, x0)]
    b = grid[np.ix_(y0, x1)]
    c = grid[np.ix_(y1, x0)]
    d = grid[np.ix_(y1, x1)]
    top = a + (b - a) * tx[None, :]
    bot = c + (d - c) * tx[None, :]
    return top + (bot - top) * ty[:, None]


def fbm(n, fx, fy, seed, octaves=5, gain=0.5):
    rng = np.random.default_rng(seed)
    total = np.zeros((n, n))
    amp, norm = 1.0, 0.0
    for _ in range(octaves):
        total += value_noise(n, fx, fy, rng) * amp
        norm += amp
        amp *= gain
        fx *= 2
        fy *= 2
    return total / norm


def normal_from_height(h, strength):
    """Normal map konvensi OpenGL (Y+ ke atas), yang dipakai Unity."""
    dhdu = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5
    dhdv = (np.roll(h, 1, axis=0) - np.roll(h, -1, axis=0)) * 0.5  # baris atas = v lebih besar
    nx = -dhdu * strength * h.shape[1]
    ny = -dhdv * strength * h.shape[0]
    nz = np.ones_like(h)
    length = np.sqrt(nx * nx + ny * ny + nz * nz)
    rgb = np.stack([nx / length, ny / length, nz / length], axis=-1) * 0.5 + 0.5
    return (rgb * 255).clip(0, 255).astype(np.uint8)


def lerp(a, b, t):
    a = np.asarray(a, dtype=float)
    b = np.asarray(b, dtype=float)
    return a + (b - a) * t[..., None]


def save_rgb(name, arr):
    Image.fromarray((np.clip(arr, 0, 1) * 255).astype(np.uint8), "RGB").save(os.path.join(OUT, name))
    log(f"wrote {name}")


def save_normal(name, rgb8):
    Image.fromarray(rgb8, "RGB").save(os.path.join(OUT, name))
    log(f"wrote {name}")


def save_mask(name, metallic, smoothness):
    """R = metallic, G/B = 0, A = smoothness (format _MetallicGlossMap URP Lit)."""
    metallic = np.broadcast_to(np.asarray(metallic, dtype=float), smoothness.shape)
    rgba = np.zeros(smoothness.shape + (4,))
    rgba[..., 0] = metallic
    rgba[..., 3] = smoothness
    Image.fromarray((rgba.clip(0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, name))
    log(f"wrote {name}")


# ---------------------------------------------------------------------------
# 1. kayu — papan 0.2 m, sambungan acak, serat memanjang
# ---------------------------------------------------------------------------
def make_wood():
    rng = np.random.default_rng(11)
    v = np.arange(N)[:, None] / N
    u = np.arange(N)[None, :] / N
    plank_w = 0.2
    plank = np.floor(v / plank_w).astype(int) % 5
    offsets = rng.random(5)
    tints = rng.uniform(-0.08, 0.08, 5)
    seam_u = (u + offsets[plank]) % 1.0
    grain = fbm(N, 2, 48, seed=12, octaves=5)
    rings = np.sin((grain * 9 + v * 40) * np.pi) * 0.5 + 0.5
    t = (0.55 * grain + 0.45 * rings) + tints[plank]
    dark = (0.30, 0.17, 0.08)
    light = (0.62, 0.40, 0.22)
    albedo = lerp(dark, light, np.clip(t, 0, 1))

    in_plank = (v % plank_w) / plank_w
    groove = np.minimum(in_plank, 1 - in_plank) * plank_w  # jarak (m) ke tepi papan
    groove = np.minimum(groove, np.minimum(seam_u, 1 - seam_u))
    gap = np.clip(groove / 0.004, 0, 1)
    albedo *= (0.35 + 0.65 * gap)[..., None]
    height = gap * 0.6 + grain * 0.4
    save_rgb("T_Wood_BaseColor.png", albedo)
    save_normal("T_Wood_Normal.png", normal_from_height(height, 0.004))
    save_mask("T_Wood_MetallicSmoothness.png", 0.0, 0.25 + 0.2 * rings * gap)


# ---------------------------------------------------------------------------
# 2. batu — blok 0.5 x 0.25 m dengan nat 1 cm, pola running bond
# ---------------------------------------------------------------------------
def make_stone():
    rng = np.random.default_rng(21)
    v = np.arange(N)[:, None] / N * np.ones((1, N))
    u = np.arange(N)[None, :] / N * np.ones((N, 1))
    bw, bh = 0.5, 0.25
    row = np.floor(v / bh).astype(int)
    uu = (u + (row % 2) * bw * 0.5) % 1.0
    col = np.floor(uu / bw).astype(int)
    block_id = (row * 7 + col * 13) % 32
    tint = rng.uniform(-0.1, 0.1, 32)[block_id]
    du = np.minimum(uu % bw, bw - uu % bw)
    dv = np.minimum(v % bh, bh - v % bh)
    edge = np.minimum(du, dv)
    mortar = np.clip((edge - 0.005) / 0.006, 0, 1)
    rough = fbm(N, 8, 8, seed=22, octaves=6)
    base = lerp((0.33, 0.32, 0.30), (0.58, 0.56, 0.52), np.clip(rough + tint, 0, 1))
    mortar_col = np.array((0.22, 0.21, 0.20))
    albedo = base * mortar[..., None] + mortar_col * (1 - mortar[..., None])
    height = mortar * (0.7 + 0.3 * rough)
    save_rgb("T_Stone_BaseColor.png", albedo)
    save_normal("T_Stone_Normal.png", normal_from_height(height, 0.006))
    save_mask("T_Stone_MetallicSmoothness.png", 0.0, 0.08 + 0.12 * rough * mortar)


# ---------------------------------------------------------------------------
# 3. beton paver — ubin 0.5 m untuk jalur eksplorasi
# ---------------------------------------------------------------------------
def make_concrete():
    v = np.arange(N)[:, None] / N * np.ones((1, N))
    u = np.arange(N)[None, :] / N * np.ones((N, 1))
    tile = 0.5
    du = np.minimum(u % tile, tile - u % tile)
    dv = np.minimum(v % tile, tile - v % tile)
    joint = np.clip((np.minimum(du, dv) - 0.003) / 0.004, 0, 1)
    n1 = fbm(N, 6, 6, seed=31, octaves=6)
    spots = (fbm(N, 24, 24, seed=32, octaves=3) > 0.68).astype(float) * 0.12
    g = 0.50 + (n1 - 0.5) * 0.25 - spots
    albedo = np.stack([g, g * 0.98, g * 0.95], -1) * (0.55 + 0.45 * joint[..., None])
    height = joint * 0.8 + n1 * 0.2
    save_rgb("T_Concrete_BaseColor.png", albedo)
    save_normal("T_Concrete_Normal.png", normal_from_height(height, 0.004))
    save_mask("T_Concrete_MetallicSmoothness.png", 0.0, 0.18 + 0.1 * n1)


# ---------------------------------------------------------------------------
# 4. pelat logam bermotif (tread plate) — lantai workshop
# ---------------------------------------------------------------------------
def make_metal():
    v = np.arange(N)[:, None] / N * np.ones((1, N))
    u = np.arange(N)[None, :] / N * np.ones((N, 1))
    cell = 0.0625
    cu = (u % cell) / cell - 0.5
    cv = (v % cell) / cell - 0.5
    odd = (np.floor(u / cell) + np.floor(v / cell)) % 2
    a = np.where(odd > 0, cu + cv, cu - cv) * 0.7071
    b = np.where(odd > 0, cu - cv, cu + cv) * 0.7071
    bump = np.clip(1 - (a / 0.30) ** 2 - (b / 0.07) ** 2, 0, 1) ** 0.5
    scratches = fbm(N, 64, 2, seed=41, octaves=3)
    grime = fbm(N, 4, 4, seed=42, octaves=5)
    g = 0.52 + (scratches - 0.5) * 0.12 - np.clip((grime - 0.6) / 0.1, 0, 1) * 0.06
    albedo = np.stack([g, g, g * 1.02], -1)
    save_rgb("T_MetalPlate_BaseColor.png", albedo)
    save_normal("T_MetalPlate_Normal.png", normal_from_height(bump * 0.5 + scratches * 0.03, 0.006))
    save_mask("T_MetalPlate_MetallicSmoothness.png", 1.0, np.clip(0.62 - (grime > 0.62) * 0.25 + scratches * 0.1, 0, 1))


# ---------------------------------------------------------------------------
# 5. rumput/tanah — ground di luar workshop
# ---------------------------------------------------------------------------
def make_grass():
    n1 = fbm(N, 4, 4, seed=51, octaves=6)
    n2 = fbm(N, 64, 64, seed=52, octaves=3)
    dirt = np.clip((n1 - 0.55) / 0.12, 0, 1)
    grass = lerp((0.10, 0.22, 0.05), (0.26, 0.42, 0.12), n2)
    soil = lerp((0.22, 0.16, 0.10), (0.36, 0.28, 0.18), n2)
    albedo = grass * (1 - dirt[..., None]) + soil * dirt[..., None]
    save_rgb("T_Grass_BaseColor.png", albedo)
    save_normal("T_Grass_Normal.png", normal_from_height(n2 * 0.6 + n1 * 0.4, 0.003))
    save_mask("T_Grass_MetallicSmoothness.png", 0.0, 0.05 + 0.1 * dirt)


# ---------------------------------------------------------------------------
# 6. emission: layar terminal & papan nama
# ---------------------------------------------------------------------------
def font(size, bold=False):
    for name in (("consolab.ttf" if bold else "consola.ttf"), "arialbd.ttf", "arial.ttf"):
        path = os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", name)
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def make_screen():
    w, h = 1024, 640
    img = Image.new("RGB", (w, h), (4, 12, 22))
    d = ImageDraw.Draw(img)
    cyan, dim, amber = (60, 230, 255), (20, 90, 120), (255, 170, 40)
    for x in range(0, w, 32):
        d.line([(x, 0), (x, h)], fill=(8, 26, 40))
    for y in range(0, h, 32):
        d.line([(0, y), (w, y)], fill=(8, 26, 40))
    d.rectangle([16, 16, w - 16, h - 16], outline=cyan, width=4)
    d.text((40, 34), "OUTPOST-13 // WORKSHOP CONTROL", font=font(40, True), fill=cyan)
    d.line([(40, 90), (w - 40, 90)], fill=dim, width=3)
    rows = [("POWER GRID", "ONLINE", cyan), ("LAMP CIRCUIT A", "READY", cyan),
            ("HANGAR DOOR", "LOCKED", amber), ("PAINT BOOTH", "IDLE", cyan), ("AIR TEMP", "21.4 C", cyan)]
    for i, (k, val, col) in enumerate(rows):
        y = 120 + i * 52
        d.text((40, y), k, font=font(30), fill=dim)
        d.text((380, y), val, font=font(30, True), fill=col)
    xs = np.linspace(600, w - 50, 90)
    ys = 380 - 120 * (0.5 + 0.35 * np.sin(np.linspace(0, 9, 90)) + 0.15 * np.sin(np.linspace(0, 37, 90)))
    d.rectangle([590, 120, w - 40, 400], outline=dim, width=2)
    d.line(list(zip(xs, ys)), fill=cyan, width=4)
    for i in range(12):
        x = 600 + i * 30
        d.rectangle([x, 560 - (i * 37 % 120) - 40, x + 18, 560], fill=cyan if i % 4 else amber)
    d.text((40, 560), "PRESS [E] FOR INFO", font=font(30, True), fill=amber)
    img = Image.blend(img, img.filter(ImageFilter.GaussianBlur(2)), 0.3)
    img.save(os.path.join(OUT, "T_Screen_Emission.png"))
    log("wrote T_Screen_Emission.png")


def make_sign():
    w, h = 1024, 256
    img = Image.new("RGB", (w, h), (6, 6, 8))
    d = ImageDraw.Draw(img)
    orange = (255, 140, 30)
    d.rectangle([10, 10, w - 10, h - 10], outline=orange, width=8)
    f = font(110, True)
    text = "OUTPOST-13"
    tw = d.textlength(text, font=f)
    d.text(((w - tw) / 2, 30), text, font=f, fill=orange)
    f2 = font(44, True)
    sub = "WORKSHOP  //  KELOMPOK 1"
    sw = d.textlength(sub, font=f2)
    d.text(((w - sw) / 2, 170), sub, font=f2, fill=(80, 220, 255))
    img.save(os.path.join(OUT, "T_Sign_Emission.png"))
    log("wrote T_Sign_Emission.png")


# ---------------------------------------------------------------------------
# 7. konversi PBR aset yang sudah ada
# ---------------------------------------------------------------------------
def load_gray(path):
    return np.asarray(Image.open(path).convert("L"), dtype=float) / 255.0


def convert_crate():
    src = os.path.join(P10, "textures")
    Image.open(os.path.join(src, "crate_basecolor.png")).convert("RGB").save(os.path.join(OUT, "T_SciFiCrate_BaseColor.png"))
    Image.open(os.path.join(src, "crate_normal.png")).convert("RGB").save(os.path.join(OUT, "T_SciFiCrate_Normal.png"))
    Image.open(os.path.join(src, "crate_emission.png")).convert("RGB").save(os.path.join(OUT, "T_SciFiCrate_Emission.png"))
    metal = load_gray(os.path.join(src, "crate_metallic.png"))
    rough = load_gray(os.path.join(src, "crate_roughness.png"))
    save_mask("T_SciFiCrate_MetallicSmoothness.png", metal, 1.0 - rough)
    log("converted Sci-Fi Crate maps")


def convert_toolbox():
    src = os.path.join(P10, "extra", "textures")
    Image.open(os.path.join(src, "metal_toolbox_diff_1k.jpg")).convert("RGB").save(os.path.join(OUT, "T_Toolbox_BaseColor.png"))
    Image.open(os.path.join(src, "metal_toolbox_nor_gl_1k.jpg")).convert("RGB").save(os.path.join(OUT, "T_Toolbox_Normal.png"))
    Image.open(os.path.join(src, "metal_toolbox_ao_1k.jpg")).convert("RGB").save(os.path.join(OUT, "T_Toolbox_AO.png"))
    metal = load_gray(os.path.join(src, "metal_toolbox_metal_1k.jpg"))
    rough = load_gray(os.path.join(src, "metal_toolbox_rough_1k.jpg"))
    save_mask("T_Toolbox_MetallicSmoothness.png", metal, 1.0 - rough)
    log("converted Metal Toolbox maps")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    make_wood()
    make_stone()
    make_concrete()
    make_metal()
    make_grass()
    make_screen()
    make_sign()
    convert_crate()
    convert_toolbox()
    log("done")

#!/usr/bin/env python3
"""
Makes the mod database and README images from the mod's own regrowth rules:
  docs/moddb/logo-480.png          480x480 card image (the database needs exactly 480x480)
  docs/moddb/banner-1280x400.png   header image for the top of the description
  docs/moddb/spread-1280.png       a forest edge creeping into meadow over five years
  docs/moddb/burn-1280.png         a burned pine and oak wood recovering over three years

The frames come from the offline simulation (tests/, simulate mode), which runs the mod's real
code on a grid world, so the pictures show what the rules actually do.
Usage:  python tools/make_mod_images.py [fonts dir with Cardo-Regular/Bold/Italic.ttf]
"""
import json, os, subprocess, sys, tempfile
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "docs", "moddb")
FONTS = sys.argv[1] if len(sys.argv) > 1 else "/usr/share/fonts/truetype/google-fonts/ofl/cardo"

# Same palette as Blight & Blossom's images, with a leaf-green accent.
BG = (38, 33, 24, 255)        # dark soil
PAPER = (240, 232, 212, 255)  # parchment text
MUTED = (196, 180, 140, 255)
ACCENT = (160, 196, 98, 255)
FRAME = (20, 18, 13, 255)

GROUND = {".": (122, 148, 78), ",": (84, 96, 50), "=": (150, 128, 92), "~": (70, 104, 140), "#": (138, 150, 84)}
ASH = (58, 52, 46)
TREES = {  # canopy, darker edge, sapling
    "O": ((58, 96, 38), (34, 60, 24), (120, 160, 70)),
    "B": ((150, 176, 72), (96, 122, 44), (190, 210, 110)),
    "M": ((176, 96, 44), (112, 58, 28), (214, 150, 90)),
    "P": ((30, 74, 58), (16, 46, 36), (80, 130, 100)),
}
NAMES = {"O": "Oak", "B": "Birch", "M": "Maple", "P": "Pine"}


def font(name, size):
    try:
        return ImageFont.truetype(os.path.join(FONTS, name), size)
    except OSError:
        return ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSerif.ttf", size)


BOLD = lambda s: font("Cardo-Bold.ttf", s)
REG = lambda s: font("Cardo-Regular.ttf", s)
ITAL = lambda s: font("Cardo-Italic.ttf", s)


def simulate():
    out = os.path.join(tempfile.mkdtemp(), "sim.json")
    subprocess.check_call(["dotnet", "run", "-c", "Release", "--", "simulate", out],
                          cwd=os.path.join(ROOT, "tests"), stdout=subprocess.DEVNULL)
    with open(out) as f:
        return json.load(f)


def render(scene, frame, cell, crop=None, burn=None, burn_age=0.0):
    """Top-down picture of one frame: ground, then canopies, then saplings."""
    w, h, cells = scene["w"], scene["h"], frame["cells"]
    x0, z0, x1, z1 = crop or (0, 0, w, h)
    im = Image.new("RGBA", ((x1 - x0) * cell, (z1 - z0) * cell), BG)
    d = ImageDraw.Draw(im)

    def at(x, z):
        return cells[z * w + x]

    for z in range(z0, z1):
        for x in range(x0, x1):
            c = at(x, z)
            col = GROUND.get(c, GROUND[","] if c.isalpha() and burn is None else GROUND["."])
            if c.isalpha():
                col = GROUND[","] if (x < 31 or burn) else GROUND["."]
            if burn and burn[0] <= x < burn[2] and burn[1] <= z < burn[3]:
                t = min(1.0, burn_age)   # ash greens over as the burn recovers
                col = tuple(int(ASH[i] + (GROUND[","][i] - ASH[i]) * t) for i in range(3))
            px, pz = (x - x0) * cell, (z - z0) * cell
            d.rectangle([px, pz, px + cell - 1, pz + cell - 1], fill=col)
            if c == "#" and (x + z) % 3 == 0:
                d.rectangle([px, pz, px + cell - 1, pz + cell - 1], fill=(150, 160, 96))

    r = cell * 1.55
    for z in range(z0, z1):
        for x in range(x0, x1):
            c = at(x, z)
            if c in TREES:
                cx, cz = (x - x0 + 0.5) * cell, (z - z0 + 0.5) * cell
                canopy, edge, _ = TREES[c]
                d.ellipse([cx - r, cz - r, cx + r, cz + r], fill=canopy, outline=edge, width=max(1, cell // 4))
    for z in range(z0, z1):
        for x in range(x0, x1):
            c = at(x, z)
            if c.upper() in TREES and c.islower():
                cx, cz = (x - x0 + 0.5) * cell, (z - z0 + 0.5) * cell
                rs = cell * 0.55
                d.ellipse([cx - rs, cz - rs, cx + rs, cz + rs], fill=TREES[c.upper()][2], outline=TREES[c.upper()][1])
    return im


def framed(im):
    f = Image.new("RGBA", (im.width + 4, im.height + 4), FRAME)
    f.paste(im, (2, 2))
    return f


def legend(d, x, y, items, size=24):
    for label, colour, small in items:
        rr = 7 if small else 11
        d.ellipse([x, y + 14 - rr, x + 2 * rr, y + 14 + rr], fill=colour)
        d.text((x + 2 * rr + 8, y), label, font=REG(size), fill=MUTED)
        x += 2 * rr + 18 + d.textlength(label, font=REG(size)) + 22
    return x


def panels(scene, size, title, subtitle, crop, cell, burn=None, ages=None, note=None):
    W, H = size
    im = Image.new("RGBA", (W, H), BG)
    d = ImageDraw.Draw(im)
    d.text((48, 30), title, font=BOLD(54), fill=PAPER)
    d.text((50, 96), subtitle, font=ITAL(28), fill=MUTED)
    frames = scene["frames"]
    tiles = [framed(render(scene, f, cell, crop, burn, ages[i] if ages else 0)) for i, f in enumerate(frames)]
    gap = (W - 96 - sum(t.width for t in tiles)) // (len(tiles) - 1)
    x = 48
    for t, f in zip(tiles, frames):
        im.paste(t, (x, 160))
        lw = d.textlength(f["label"], font=REG(30))
        d.text((x + (t.width - lw) / 2, 160 + t.height + 10), f["label"], font=REG(30), fill=PAPER)
        x += t.width + gap
    y = 160 + tiles[0].height + 60
    items = [(NAMES[k], TREES[k][0], False) for k in "OBMP"] + [("seedling", TREES["B"][2], True)]
    legend(d, 48, y, items)
    if note:
        d.text((48, y + 40), note, font=ITAL(24), fill=MUTED)
    return im


def main():
    os.makedirs(OUT, exist_ok=True)
    sim = simulate()
    edge, burn = sim["edge"], sim["burn"]

    spread = panels(edge, (1280, 720), "Forest edges creep outward",
                    "Every tree throws seed; a few take root in the meadow, and in time seed themselves",
                    crop=(14, 8, 86, 88), cell=4,
                    note="The hatched land claim stays clear. Simulated with the mod's own rules, five in-game years.")
    spread.convert("RGB").save(os.path.join(OUT, "spread-1280.png"))

    b = (32, 32, 72, 72)
    burned = panels(burn, (1280, 720), "Burned forest comes back",
                    "Oaks sprout from their roots, fire opens the pine cones, pioneers blow in",
                    crop=(20, 20, 84, 84), cell=4, burn=b, ages=[0, 0.15, 0.55, 1.0],
                    note="A pine and oak wood after a fire, over three in-game years.")
    burned.convert("RGB").save(os.path.join(OUT, "burn-1280.png"))

    # Banner: title on the left, the edge creeping on the right.
    ban = Image.new("RGBA", (1280, 400), BG)
    d = ImageDraw.Draw(ban)
    d.text((52, 92), "Forest Regrowth", font=BOLD(84), fill=PAPER)
    d.text((56, 196), "Forests that spread, fill in and recover", font=ITAL(34), fill=MUTED)
    d.text((58, 262), "creeping edges  ·  burns that heal  ·  lightning", font=REG(30), fill=ACCENT)
    x = 760
    for f in (edge["frames"][0], edge["frames"][2], edge["frames"][3]):
        t = framed(render(edge, f, 4, (22, 14, 50, 84)))
        ban.paste(t, (x, 46))
        lw = d.textlength(f["label"], font=REG(24))
        d.text((x + (t.width - lw) / 2, 46 + t.height + 6), f["label"], font=REG(24), fill=MUTED)
        x += t.width + 16
    ban.convert("RGB").save(os.path.join(OUT, "banner-1280x400.png"))

    # Logo: name over four burn-recovery tiles.
    logo = Image.new("RGBA", (480, 480), BG)
    d = ImageDraw.Draw(logo)
    for text, fnt, col, y in (("Forest", BOLD(76), PAPER, 14), ("Regrowth", BOLD(58), ACCENT, 92)):
        d.text(((480 - d.textlength(text, font=fnt)) / 2, y), text, font=fnt, fill=col)
    sub = "Forests that live"
    d.text(((480 - d.textlength(sub, font=ITAL(26))) / 2, 160), sub, font=ITAL(26), fill=MUTED)
    tiles = [(edge, edge["frames"][0], (24, 30, 56, 56), None, 0), (edge, edge["frames"][3], (24, 30, 56, 56), None, 0),
             (burn, burn["frames"][0], (40, 40, 66, 66), b, 0), (burn, burn["frames"][3], (40, 40, 66, 66), b, 1)]
    for i, (scene, f, crop, bb, age) in enumerate(tiles):
        t = framed(render(scene, f, 4, crop, bb, age)).resize((106, 106), Image.NEAREST)
        logo.paste(t, (16 + i * 114, 230))
    for i, label in enumerate(("before", "5 years", "burned", "3 years")):
        lw = d.textlength(label, font=REG(20))
        d.text((16 + i * 114 + (106 - lw) / 2, 342), label, font=REG(20), fill=MUTED)
    tag = "server-side · climate-aware"
    d.text(((480 - d.textlength(tag, font=REG(24))) / 2, 408), tag, font=REG(24), fill=ACCENT)
    logo.convert("RGB").save(os.path.join(OUT, "logo-480.png"))
    print("Wrote images to", OUT)


if __name__ == "__main__":
    main()

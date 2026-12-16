# Animal Fighter character sprites - drawn procedurally with PIL (no external assets)
from PIL import Image, ImageDraw, ImageFilter, ImageChops, ImageOps
import math, os, sys

OUT = sys.argv[1] if len(sys.argv) > 1 else "/tmp/art/out2"
os.makedirs(OUT, exist_ok=True)

SZ = 160          # final size
K = 4             # supersample
N = SZ * K
LINE = (38, 26, 30, 255)

def mask():
    return Image.new("L", (N, N), 0)

def sc(v):
    return v * K

def ell(m, cx, cy, rx, ry, angle=0):
    if angle == 0:
        ImageDraw.Draw(m).ellipse([sc(cx-rx), sc(cy-ry), sc(cx+rx), sc(cy+ry)], fill=255)
        return m
    tmp = Image.new("L", (int(sc(rx*2+4)), int(sc(ry*2+4))), 0)
    ImageDraw.Draw(tmp).ellipse([sc(2), sc(2), sc(rx*2+2), sc(ry*2+2)], fill=255)
    tmp = tmp.rotate(angle, expand=True, resample=Image.BICUBIC)
    m.paste(255, (int(sc(cx)-tmp.width/2), int(sc(cy)-tmp.height/2)), tmp)
    return m

def poly(m, pts):
    ImageDraw.Draw(m).polygon([(sc(x), sc(y)) for x, y in pts], fill=255)
    return m

def rrect(m, x0, y0, x1, y1, r):
    ImageDraw.Draw(m).rounded_rectangle([sc(x0), sc(y0), sc(x1), sc(y1)], sc(r), fill=255)
    return m

def shift(m, dx, dy):
    return ImageChops.offset(m, int(dx), int(dy))

def mul(c, f):
    return tuple(max(0, min(255, int(v*f))) for v in c[:3]) + (255,)

class Sprite:
    def __init__(self):
        self.img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
        self.sil = mask()

    def part(self, m, color, outline=True, shade=True, ow=2.2, light=1.0):
        if outline:
            o = m.filter(ImageFilter.MaxFilter(int(ow*K)*2+1))
            self.img.paste(LINE, (0, 0), o)
        base = Image.new("RGBA", (N, N), color)
        if shade:
            # inner shadow on bottom-right, rim light top-left
            sh = ImageChops.subtract(m, shift(m, -sc(5), -sc(6))).filter(ImageFilter.GaussianBlur(sc(2.5)))
            sh = ImageChops.multiply(sh, m)
            base.paste(mul(color, 0.68), (0, 0), sh)
            hl = ImageChops.subtract(m, shift(m, sc(4), sc(5))).filter(ImageFilter.GaussianBlur(sc(2)))
            hl = ImageChops.multiply(hl, m).point(lambda v: int(v*0.55*light))
            base.paste(mul(color, 1.28), (0, 0), hl)
        self.img.paste(base, (0, 0), m)
        self.sil = ImageChops.lighter(self.sil, m)

    def flat(self, m, color):
        self.img.paste(color, (0, 0), m)

    def line(self, pts, color, w):
        ImageDraw.Draw(self.img).line([(sc(x), sc(y)) for x, y in pts], fill=color, width=int(sc(w)), joint="curve")

    def done(self, outline=True):
        img = self.img
        if outline:
            # outer silhouette outline (thicker)
            a = img.split()[3].point(lambda v: 255 if v > 30 else 0)
            o = a.filter(ImageFilter.MaxFilter(int(1.6*K)*2+1))
            back = Image.new("RGBA", (N, N), (0, 0, 0, 0))
            back.paste(LINE, (0, 0), o)
            back.alpha_composite(img)
            img = back
        return img.resize((SZ, SZ), Image.LANCZOS)

# ---------------- shared pieces ----------------
def eyes(s, cx, cy, iris, style="normal", gap=13, size=1.0):
    d = ImageDraw.Draw(s.img)
    for side in (-1, 1):
        ex = cx + side*gap
        if style == "closed":
            s.line([(ex-6, cy), (ex, cy+3), (ex+6, cy)], LINE, 2.4)
            continue
        if style == "hurt":
            s.line([(ex-6, cy-4), (ex+5, cy), (ex-6, cy+4)] if side < 0 else [(ex+6, cy-4), (ex-5, cy), (ex+6, cy+4)], LINE, 2.6)
            continue
        if style == "dead":
            s.line([(ex-5, cy-5), (ex+5, cy+5)], LINE, 2.6)
            s.line([(ex-5, cy+5), (ex+5, cy-5)], LINE, 2.6)
            continue
        rx, ry = 5.6*size, 7.2*size
        if style == "sharp":
            ry = 5.0*size
        m = ell(mask(), ex, cy, rx, ry)
        if style == "sharp":
            # cut top with slanted lid
            cut = poly(mask(), [(ex-9, cy-9), (ex+9, cy-9), (ex+9, cy-9+ (6 if side>0 else 0)), (ex-9, cy-9 + (0 if side>0 else 6)), ])
            cut = poly(mask(), [(ex-9, cy-12), (ex+9, cy-12), (ex+9, cy - (1 if side < 0 else 5)), (ex-9, cy - (5 if side < 0 else 1))])
            m = ImageChops.subtract(m, cut)
        s.flat(m, (30, 22, 30, 255))
        irm = ImageChops.multiply(m, ell(mask(), ex, cy+2.5*size, rx*0.85, ry*0.7))
        s.flat(irm, iris)
        if style == "sharp":
            s.flat(ImageChops.multiply(m, ell(mask(), ex, cy+1, 1.3, ry)), (20, 10, 20, 255))
        s.flat(ImageChops.multiply(m, ell(mask(), ex-1.8*size, cy-2.6*size, 2.0*size, 2.2*size)), (255, 255, 255, 255))
        s.flat(ImageChops.multiply(m, ell(mask(), ex+2.0*size, cy+3.0*size, 1.0*size, 1.0*size)), (255, 255, 255, 220))

def brows(s, cx, cy, gap, kind):
    for side in (-1, 1):
        ex = cx + side*gap
        if kind == "confident":
            s.line([(ex-side*6, cy-2), (ex+side*6, cy+1)], LINE, 2.6)
        elif kind == "strong":
            s.line([(ex-side*7, cy-3), (ex+side*6, cy+1)], LINE, 4.0)
        elif kind == "playful":
            s.line([(ex-5, cy+ (0 if side < 0 else -2)), (ex+5, cy + (-2 if side < 0 else 0))], LINE, 2.2)
        elif kind == "angry":
            s.line([(ex-side*6, cy-3), (ex+side*6, cy+2)], LINE, 2.6)

def blush(s, cx, cy, gap, col=(255, 120, 140, 120)):
    for side in (-1, 1):
        m = ell(mask(), cx+side*gap, cy, 5, 2.8).filter(ImageFilter.GaussianBlur(sc(1)))
        s.flat(m, col)

def mouth(s, cx, cy, kind):
    if kind == "smirk":
        s.line([(cx-5, cy), (cx, cy+2), (cx+6, cy-2)], LINE, 2.2)
    elif kind == "grin":
        m = poly(mask(), [(cx-6, cy-1), (cx+6, cy-1), (cx+3, cy+5), (cx-3, cy+5)])
        s.flat(m, (110, 30, 40, 255))
        s.flat(ImageChops.multiply(m, ell(mask(), cx+1, cy+5, 3, 2.5)), (240, 110, 120, 255))
        s.line([(cx-6, cy-1), (cx+6, cy-1)], LINE, 1.8)
    elif kind == "firm":
        s.line([(cx-6, cy+1), (cx+6, cy+1)], LINE, 2.6)
    elif kind == "tiny":
        s.line([(cx-3, cy), (cx, cy+2), (cx+3, cy)], LINE, 1.8)
    elif kind == "ouch":
        m = ell(mask(), cx, cy+2, 4, 3.5)
        s.flat(m, (110, 30, 40, 255))
    elif kind == "flat":
        s.line([(cx-4, cy+1), (cx+4, cy+1)], LINE, 2)

def nose(s, cx, cy, col=(70, 40, 45, 255), w=3.2):
    m = poly(mask(), [(cx-w, cy-1.5), (cx+w, cy-1.5), (cx, cy+2.2)])
    s.flat(m, col)

# --------------- pose -------------------
class Pose:
    def __init__(self, bob=0, step=0, attack=0, hurt=False, dead=False, arm=0):
        self.bob = bob; self.step = step; self.attack = attack; self.hurt = hurt; self.dead = dead; self.arm = arm

def feet(s, col, cx, y, spread, step, big=1.0):
    for side in (-1, 1):
        lift = step*side
        m = ell(mask(), cx+side*spread, y - max(0, lift)*3, 7.5*big, 5.5*big)
        s.part(m, col)

def shadow_none(): pass

# ---------------- RABBIT : agile swordsman ----------------
def rabbit(p):
    s = Sprite()
    fur = (244, 242, 248, 255); inner = (255, 170, 190, 255)
    leather = (150, 92, 52, 255); scarf = (52, 120, 230, 255)
    b = p.bob
    cx, hy = 80, 62 + b
    # tail
    s.part(ell(mask(), 101, 122+b, 7, 6), fur)
    # scarf tail flying behind
    s.part(poly(mask(), [(92, 92+b), (122, 84+b+p.step*2), (126, 96+b+p.step*2), (98, 100+b)]), scarf)
    # feet
    feet(s, fur, cx, 138, 10, p.step)
    # body (slim)
    s.part(ell(mask(), cx, 112+b, 17, 20), fur)
    # leather armor
    arm = ImageChops.multiply(ell(mask(), cx, 112+b, 17, 20), rrect(mask(), cx-20, 100+b, cx+20, 128+b, 4))
    s.part(arm, leather, outline=False)
    s.line([(cx-16, 112+b), (cx+16, 112+b)], mul(leather, 0.6), 1.6)
    s.line([(cx, 100+b), (cx, 127+b)], mul(leather, 0.6), 1.6)
    s.part(rrect(mask(), cx-17, 120+b, cx+17, 125+b, 2), (90, 55, 35, 255))  # belt
    s.part(rrect(mask(), cx-3, 119+b, cx+3, 126+b, 1), (230, 200, 90, 255))
    # back arm
    s.part(ell(mask(), cx-19, 112+b, 5.5, 8), fur)
    # dagger arm
    ax = cx + 20 + p.attack*10
    ay = 110 + b - p.attack*4
    if p.attack:
        # slash arc
        d = ImageDraw.Draw(s.img)
        d.arc([sc(cx-6), sc(70+b), sc(cx+48), sc(130+b)], 300, 60, fill=(180, 220, 255, 200), width=int(sc(5)))
        d.arc([sc(cx-2), sc(74+b), sc(cx+44), sc(126+b)], 310, 50, fill=(255, 255, 255, 230), width=int(sc(2)))
    blade = poly(mask(), [(ax+2, ay-4), (ax+6, ay-28), (ax+9, ay-4)]) if not p.attack else poly(mask(), [(ax+4, ay-2), (ax+30, ay-14), (ax+6, ay+3)])
    s.part(blade, (215, 225, 238, 255), ow=1.6)
    if not p.attack:
        s.part(rrect(mask(), ax-1, ay-5, ax+12, ay-2, 1), (200, 160, 60, 255), ow=1.4)
    s.part(ell(mask(), ax+3, ay, 5.5, 6), fur)
    # ears
    tilt = 4*p.step
    for side, ang in ((-1, 10 + tilt), (1, -14 + tilt)):
        ex = cx + side*12
        s.part(ell(mask(), ex+side*2, 24+b, 7.5, 22, ang), fur)
        s.flat(ell(mask(), ex+side*2, 26+b, 3.6, 15, ang), inner)
    # head
    s.part(ell(mask(), cx, hy, 30, 26), fur)
    # scarf wrap around neck
    s.part(rrect(mask(), cx-22, 84+b, cx+22, 96+b, 6), scarf)
    s.line([(cx-14, 90+b), (cx+12, 91+b)], mul(scarf, 0.7), 1.6)
    # face
    if p.dead:
        eyes(s, cx, hy+2, None, "dead")
    elif p.hurt:
        eyes(s, cx, hy+2, None, "hurt"); mouth(s, cx, hy+16, "ouch")
    else:
        eyes(s, cx, hy+2, (80, 150, 240, 255), "normal")
        brows(s, cx, hy-9, 13, "confident")
        mouth(s, cx, hy+15, "smirk")
    blush(s, cx, hy+11, 20)
    nose(s, cx, hy+10, (230, 120, 140, 255), 2.6)
    return s.done()

# ---------------- FOX : ranged gunner ----------------
def fox(p):
    s = Sprite()
    fur = (242, 128, 40, 255); white = (255, 242, 225, 255); jacket = (115, 72, 48, 255)
    b = p.bob
    cx, hy = 78, 62 + b
    # big tail behind (right side)
    sw = p.step*4
    tail = ell(mask(), 112, 108+b, 16, 26, -35 + sw)
    s.part(tail, fur)
    s.part(ImageChops.multiply(tail, ell(mask(), 124, 88+b, 12, 12)), white, outline=False)
    feet(s, (90, 55, 35, 255), cx, 138, 10, p.step)
    # body + jacket
    s.part(ell(mask(), cx, 112+b, 18, 20), jacket)
    s.part(poly(mask(), [(cx-6, 95+b), (cx+6, 95+b), (cx+3, 126+b), (cx-3, 126+b)]), white, outline=False)
    s.line([(cx-7, 97+b), (cx-4, 126+b)], mul(jacket, 0.6), 1.6)
    s.line([(cx+7, 97+b), (cx+4, 126+b)], mul(jacket, 0.6), 1.6)
    s.part(rrect(mask(), cx-15, 102+b, cx-9, 108+b, 1), (200, 180, 120, 255), ow=1.2)  # pocket badge
    # back arm
    s.part(ell(mask(), cx-19, 112+b, 6, 8), jacket)
    # blaster arm
    ax = cx + 21 + p.attack*6
    ay = 112 + b - p.attack*6
    gun = rrect(mask(), ax-2, ay-8, ax+18 + p.attack*4, ay-1, 2)
    s.part(gun, (70, 75, 90, 255), ow=1.6)
    s.part(rrect(mask(), ax+2, ay-2, ax+8, ay+7, 1), (55, 58, 70, 255), ow=1.4)
    s.flat(rrect(mask(), ax+4, ay-6, ax+14, ay-4, 1), (90, 230, 255, 255))
    if p.attack:
        mf = ell(mask(), ax+28, ay-4.5, 8, 6).filter(ImageFilter.GaussianBlur(sc(1.2)))
        s.flat(mf, (255, 230, 120, 255))
        s.flat(ell(mask(), ax+28, ay-4.5, 4, 3), (255, 255, 240, 255))
    s.part(ell(mask(), ax, ay+1, 6, 6), jacket)
    # ears
    for side in (-1, 1):
        ex = cx + side*18
        m = poly(mask(), [(ex - 10, 50+b), (ex + side*2, 16+b + abs(p.step)), (ex + 10, 48+b)])
        s.part(m, fur)
        s.flat(poly(mask(), [(ex-5, 46+b), (ex+side*2, 26+b), (ex+5, 46+b)]), (60, 35, 30, 255))
    # head
    head = ell(mask(), cx, hy, 30, 25)
    s.part(head, fur)
    s.part(ImageChops.multiply(head, poly(mask(), [(cx-30, hy+2), (cx, hy+28), (cx+30, hy+2), (cx+30, hy+30), (cx-30, hy+30)])), white, outline=False)
    s.part(ImageChops.multiply(head, ell(mask(), cx, hy+14, 14, 12)), white, outline=False)
    # goggles on forehead
    s.part(rrect(mask(), cx-28, hy-17, cx+28, hy-11, 3), (60, 45, 40, 255), ow=1.2)
    for side in (-1, 1):
        g = ell(mask(), cx+side*11, hy-15, 8, 6.5)
        s.part(g, (120, 120, 130, 255), ow=1.6)
        s.part(ell(mask(), cx+side*11, hy-15, 5.5, 4.5), (255, 200, 60, 255), outline=False)
        s.flat(ell(mask(), cx+side*11-2, hy-17, 1.8, 1.4), (255, 255, 230, 255))
    if p.dead:
        eyes(s, cx, hy+3, None, "dead")
    elif p.hurt:
        eyes(s, cx, hy+3, None, "hurt"); mouth(s, cx, hy+17, "ouch")
    else:
        eyes(s, cx, hy+3, (70, 170, 90, 255), "normal", gap=12, size=0.95)
        brows(s, cx, hy-6, 12, "playful")
        mouth(s, cx, hy+16, "grin")
    blush(s, cx, hy+11, 20)
    nose(s, cx, hy+11, (45, 30, 30, 255), 3)
    return s.done()

# ---------------- BEAR : heavy tank ----------------
def bear(p):
    s = Sprite()
    fur = (148, 94, 58, 255); muzzle = (218, 182, 140, 255); steel = (150, 162, 178, 255)
    b = p.bob
    cx, hy = 80, 58 + b
    feet(s, mul(fur, 0.8), cx, 140, 14, p.step, big=1.25)
    # big body
    s.part(ell(mask(), cx, 112+b, 28, 26), fur)
    s.part(ell(mask(), cx, 116+b, 17, 16), muzzle, outline=False)
    # chest plate strap
    s.line([(cx-24, 96+b), (cx+20, 128+b)], (80, 60, 45, 255), 4)
    # gauntlets (both arms)
    pr = p.attack*10
    for side in (-1, 1):
        ax = cx + side*30 + (pr if side > 0 else 0)
        ay = 116 + b - (p.attack*8 if side > 0 else 0)
        s.part(ell(mask(), ax, ay-6, 8, 10), fur)
        g = rrect(mask(), ax-10, ay-2, ax+10, ay+14, 5)
        s.part(g, steel)
        for k in range(3):
            s.line([(ax-6+k*6, ay+1), (ax-6+k*6, ay+5)], mul(steel, 0.6), 1.6)
    if p.attack:
        d = ImageDraw.Draw(s.img)
        for r in (14, 20):
            d.arc([sc(cx+40-r), sc(108+b-r), sc(cx+40+r), sc(108+b+r)], 300, 60, fill=(255, 240, 180, 220), width=int(sc(2.5)))
    # ears
    for side in (-1, 1):
        s.part(ell(mask(), cx+side*26, 30+b, 11, 11), fur)
        s.flat(ell(mask(), cx+side*26, 31+b, 5.5, 5.5), muzzle)
    # head (wide)
    s.part(ell(mask(), cx, hy, 36, 28), fur)
    # shoulder pauldrons over head-bottom sides
    for side in (-1, 1):
        pm = ell(mask(), cx+side*28, 92+b, 15, 11, side*12)
        s.part(pm, steel)
        for k in (-6, 0, 6):
            s.flat(ell(mask(), cx+side*28+k, 90+b, 1.4, 1.4), (230, 235, 240, 255))
    # scar
    s.line([(cx+18, hy-14), (cx+24, hy-4)], (110, 60, 40, 255), 2)
    s.part(ell(mask(), cx, hy+12, 14, 10), muzzle, outline=False)
    if p.dead:
        eyes(s, cx, hy, None, "dead", gap=15)
    elif p.hurt:
        eyes(s, cx, hy, None, "hurt", gap=15); mouth(s, cx, hy+18, "ouch")
    else:
        eyes(s, cx, hy, (60, 40, 30, 255), "normal", gap=15, size=0.8)
        brows(s, cx, hy-8, 15, "strong")
        mouth(s, cx, hy+18, "firm")
    nose(s, cx, hy+9, (50, 30, 28, 255), 5)
    blush(s, cx, hy+10, 25, (230, 110, 100, 90))
    return s.done()

# ---------------- CAT : assassin ----------------
def cat(p):
    s = Sprite()
    fur = (92, 92, 106, 255); light = (165, 165, 180, 255); hood = (118, 62, 176, 255)
    b = p.bob
    cx, hy = 80, 70 + b
    # tail (curvy)
    tw = p.step*3
    s.line([(96, 128+b), (112, 120+b), (116, 104+b+tw), (110, 92+b+tw)], LINE, 9)
    s.line([(96, 128+b), (112, 120+b), (116, 104+b+tw), (110, 92+b+tw)], fur, 5.5)
    feet(s, fur, cx, 138, 8, p.step, big=0.85)
    # small body in hood cloak
    s.part(poly(mask(), [(cx-17, 100+b), (cx+17, 100+b), (cx+21, 132+b), (cx-21, 132+b)]), hood)
    s.part(poly(mask(), [(cx-5, 102+b), (cx+5, 102+b), (cx+3, 130+b), (cx-3, 130+b)]), mul(hood, 0.55), outline=False)
    s.part(rrect(mask(), cx-17, 118+b, cx+17, 122+b, 2), (50, 40, 60, 255), outline=False)
    # twin daggers
    for side in (-1, 1):
        at = p.attack if side > 0 else p.attack*0.6
        ax = cx + side*(20 + at*8)
        ay = 116 + b - at*10
        if p.attack:
            bl = poly(mask(), [(ax, ay-2), (ax+side*24, ay-16), (ax+side*3, ay+3)])
        else:
            bl = poly(mask(), [(ax-2, ay-2), (ax+side*3, ay-22), (ax+3, ay-2)])
        s.part(bl, (205, 210, 230, 255), ow=1.5)
        s.flat(ImageChops.multiply(bl, shift(bl, sc(1.5), sc(1.5))), (160, 120, 230, 120))
        s.part(ell(mask(), ax, ay, 5, 5.5), fur)
    if p.attack:
        d = ImageDraw.Draw(s.img)
        d.line([(sc(cx-34), sc(92+b)), (sc(cx+40), sc(84+b))], fill=(200, 150, 255, 200), width=int(sc(3)))
        d.line([(sc(cx-28), sc(100+b)), (sc(cx+42), sc(94+b))], fill=(255, 255, 255, 200), width=int(sc(1.5)))
    # hood back + ears through hood
    hm = ell(mask(), cx, hy-2, 32, 30)
    s.part(hm, hood)
    for side in (-1, 1):
        ex = cx + side*20
        s.part(poly(mask(), [(ex-9, 52+b), (ex+side*4, 26+b), (ex+9, 50+b)]), fur)
        s.flat(poly(mask(), [(ex-4, 48+b), (ex+side*4, 34+b), (ex+4, 48+b)]), (230, 150, 170, 255))
    # face inside hood
    fm = ell(mask(), cx, hy+3, 24, 21)
    s.part(fm, fur, ow=1.6)
    s.part(ImageChops.multiply(fm, ell(mask(), cx, hy+14, 12, 9)), light, outline=False)
    s.line([(cx-14, hy-15), (cx-24, hy-8)], LINE, 1.8)   # hood seam edge
    s.part(rrect(mask(), cx-26, hy+18, cx+26, hy+26, 4), mul(hood, 0.85))  # hood collar
    for side in (-1, 1):
        for k in (0, 4):
            s.line([(cx+side*14, hy+10+k), (cx+side*30, hy+7+k*1.6)], (220, 220, 230, 255), 1.2)
    if p.dead:
        eyes(s, cx, hy+3, None, "dead", gap=10)
    elif p.hurt:
        eyes(s, cx, hy+3, None, "hurt", gap=10); mouth(s, cx, hy+15, "ouch")
    else:
        eyes(s, cx, hy+3, (250, 210, 50, 255), "sharp", gap=10, size=0.95)
        mouth(s, cx, hy+15, "tiny")
    nose(s, cx, hy+11, (220, 130, 150, 255), 2.2)
    return s.done()

ANIMALS = {"rabbit": rabbit, "fox": fox, "bear": bear, "cat": cat}

def dead_pose(fn):
    img = fn(Pose(dead=True))
    img = img.resize((132, 132), Image.LANCZOS)
    big = Image.new("RGBA", (160, 160), (0, 0, 0, 0))
    big.alpha_composite(img, (14, 14))
    img = big.rotate(80, resample=Image.BICUBIC, center=(80, 80))
    img = ImageChops.offset(img, 0, 22)
    # dizzy stars
    d = ImageDraw.Draw(img)
    for (x, y) in [(56, 62), (74, 52), (92, 62)]:
        pts = []
        for i in range(10):
            r = 6 if i % 2 == 0 else 2.6
            a = -math.pi/2 + i*math.pi/5
            pts.append((x+r*math.cos(a), y+r*math.sin(a)))
        d.polygon(pts, fill=(255, 225, 80, 255), outline=LINE)
    return img

def hurt_pose(fn):
    img = fn(Pose(hurt=True, bob=1))
    img = img.rotate(-8, resample=Image.BICUBIC, center=(80, 130))
    # white flash rim
    a = img.split()[3]
    red = Image.new("RGBA", img.size, (255, 70, 70, 255))
    mixed = Image.blend(img, red, 0.35)
    mixed.putalpha(a)
    img = mixed
    return img

for name, fn in ANIMALS.items():
    fn(Pose(bob=0)).save(f"{OUT}/{name}_idle0.png")
    fn(Pose(bob=2)).save(f"{OUT}/{name}_idle1.png")
    fn(Pose(bob=-1, step=1)).save(f"{OUT}/{name}_walk0.png")
    fn(Pose(bob=-1, step=-1)).save(f"{OUT}/{name}_walk1.png")
    fn(Pose(attack=1, bob=0)).save(f"{OUT}/{name}_attack.png")
    hurt_pose(fn).save(f"{OUT}/{name}_hit.png")
    dead_pose(fn).save(f"{OUT}/{name}_dead.png")
    print("done", name)

# Animal Fighter map backgrounds (20x12 arena, 64px per cell, 3 cells margin)
from PIL import Image, ImageDraw, ImageFilter, ImageChops
import math, random, os, sys

OUT = sys.argv[1] if len(sys.argv) > 1 else "/tmp/art/out2"
T = 64; W = 20; H = 12; M = 5
MW, MH = (W + 2*M)*T, (H + 2*M)*T
X0, Y0 = M*T, M*T
X1, Y1 = X0 + W*T, Y0 + H*T

def cell(x, y):  # grid coords (y up) -> top-left pixel
    return X0 + x*T, Y0 + (H-1-y)*T

def lerp(a, b, t):
    return tuple(int(a[i] + (b[i]-a[i])*t) for i in range(len(a)))

def vgrad(w, h, top, bot):
    g = Image.new("RGBA", (1, h))
    for y in range(h):
        g.putpixel((0, y), lerp(top, bot, y/(h-1)))
    return g.resize((w, h))

def soft_shadow(img, m, off=(10, 14), blur=12, alpha=120):
    sh = Image.new("RGBA", img.size, (0, 0, 0, 0))
    a = ImageChops.offset(m, *off).filter(ImageFilter.GaussianBlur(blur)).point(lambda v: v*alpha//255)
    sh.putalpha(a)
    img.alpha_composite(sh)

def noise(size, seed, scale=6, amp=1.0):
    rnd = random.Random(seed)
    small = Image.new("L", (max(1, size[0]//scale), max(1, size[1]//scale)))
    small.putdata([rnd.randint(0, 255) for _ in range(small.width*small.height)])
    return small.resize(size, Image.BICUBIC).filter(ImageFilter.GaussianBlur(scale/2))

def tex(img, seed, strength=22, scale=5):
    n = noise(img.size, seed, scale)
    dark = Image.new("RGBA", img.size, (0, 0, 0, 255))
    lite = Image.new("RGBA", img.size, (255, 255, 255, 255))
    a = img.split()[3]
    dm = n.point(lambda v: max(0, 128 - v) * strength // 128)
    lm = n.point(lambda v: max(0, v - 128) * strength // 128)
    dm = ImageChops.multiply(dm, a); lm = ImageChops.multiply(lm, a)
    img.paste(dark, (0, 0), dm); img.paste(lite, (0, 0), lm)

# =========================================================
# MAP 01  붕괴하는 유적
# =========================================================
def map01():
    rnd = random.Random(11)
    img = vgrad(MW, MH, (26, 22, 52, 255), (6, 6, 18, 255))
    d = ImageDraw.Draw(img)
    # abyss glow + mist
    glow = Image.new("RGBA", (MW, MH), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    for _ in range(26):
        x = rnd.randrange(MW); y = rnd.randrange(MH); r = rnd.randint(60, 180)
        gd.ellipse([x-r, y-r*0.4, x+r, y+r*0.4], fill=(110, 80, 200, 40))
    glow = glow.filter(ImageFilter.GaussianBlur(30))
    img.alpha_composite(glow)
    for _ in range(140):
        x = rnd.randrange(MW); y = rnd.randrange(MH); r = rnd.choice([1, 1, 2])
        d.ellipse([x-r, y-r, x+r, y+r], fill=(210, 200, 255, rnd.randint(60, 180)))
    # floating debris in margin
    def rock(cx, cy, r, col=(110, 100, 118)):
        pts = []
        for i in range(7):
            a = i/7*2*math.pi + rnd.random()*0.4
            rr = r*(0.7 + rnd.random()*0.4)
            pts.append((cx + rr*math.cos(a), cy + rr*0.75*math.sin(a)))
        m = Image.new("L", (MW, MH)); ImageDraw.Draw(m).polygon(pts, fill=255)
        soft_shadow(img, m, (6, 26), 10, 90)
        ImageDraw.Draw(img).polygon([(x, y+r*0.5) for x, y in pts], fill=(60, 50, 70, 255))
        ImageDraw.Draw(img).polygon(pts, fill=col + (255,), outline=(40, 34, 48, 255))
        ImageDraw.Draw(img).line(pts[:3], fill=(170, 160, 180, 255), width=2)
    for _ in range(22):
        while True:
            x = rnd.randrange(20, MW-20); y = rnd.randrange(20, MH-20)
            if not (X0-70 < x < X1+70 and Y0-70 < y < Y1+110): break
        rock(x, y, rnd.randint(10, 30))
    # cliff body (3/4 depth)
    cliff = Image.new("L", (MW, MH))
    cd = ImageDraw.Draw(cliff)
    cd.rounded_rectangle([X0-18, Y0-18, X1+18, Y1+70], 26, fill=255)
    soft_shadow(img, cliff, (0, 40), 30, 140)
    body = vgrad(MW, MH, (120, 104, 96, 255), (52, 42, 48, 255))
    img.paste(body, (0, 0), cliff)
    # strata lines on cliff face
    for k in range(5):
        yy = Y1 + 22 + k*10
        d.line([X0-10, yy + rnd.randint(-3, 3), X1+10, yy + rnd.randint(-3, 3)], fill=(70, 58, 60, 255), width=2)
    # hanging rocks under cliff
    for i in range(14):
        x = X0 + 40 + i*((X1-X0-80)//13)
        h = rnd.randint(30, 80)
        d.polygon([(x-22, Y1+66), (x+22, Y1+66), (x+rnd.randint(-6, 6), Y1+66+h)], fill=(58, 46, 52, 255))
    # rim
    d.rounded_rectangle([X0-18, Y0-18, X1+18, Y1+18], 22, fill=(150, 136, 124, 255), outline=(60, 50, 52, 255), width=4)
    # floor tiles
    floor = Image.new("RGBA", (MW, MH), (0, 0, 0, 0))
    fd = ImageDraw.Draw(floor)
    for y in range(H):
        for x in range(W):
            px, py = cell(x, y)
            v = rnd.randint(-14, 10)
            base = (176+v, 168+v, 156+v, 255)
            if rnd.random() < 0.12: base = (150+v, 160+v, 150+v, 255)  # mossy-ish
            fd.rounded_rectangle([px+2, py+2, px+T-3, py+T-3], 6, fill=base)
            fd.line([px+6, py+5, px+T-8, py+5], fill=lerp(base, (255, 255, 255, 255), 0.35), width=3)
            fd.line([px+5, py+T-6, px+T-6, py+T-6], fill=lerp(base, (0, 0, 0, 255), 0.35), width=3)
            fd.line([px+T-6, py+6, px+T-6, py+T-6], fill=lerp(base, (0, 0, 0, 255), 0.25), width=2)
            # engraved center rune on some tiles
            if (x + y*3) % 11 == 0:
                fd.ellipse([px+20, py+20, px+44, py+44], outline=lerp(base, (0, 0, 0, 255), 0.25), width=2)
    tex(floor, 5, 28, 4)
    img.alpha_composite(floor)
    d = ImageDraw.Draw(img)
    # natural cracks (decorative, more toward edges)
    def crack(x, y, length, ang, w=3):
        pts = [(x, y)]
        for _ in range(length):
            ang += rnd.uniform(-0.6, 0.6)
            x += math.cos(ang)*rnd.randint(8, 16); y += math.sin(ang)*rnd.randint(8, 16)
            pts.append((x, y))
        d.line(pts, fill=(64, 52, 50, 255), width=w, joint="curve")
        d.line([(a+1, b+2) for a, b in pts], fill=(210, 200, 190, 120), width=1)
        if rnd.random() < 0.6 and len(pts) > 2:
            bx, by = pts[len(pts)//2]
            crack(bx, by, length//2, ang + rnd.choice([-1, 1]), max(1, w-1))
    for _ in range(26):
        side = rnd.randrange(4)
        if side == 0: x, y, a = rnd.randint(X0, X1), Y0, math.pi/2
        elif side == 1: x, y, a = rnd.randint(X0, X1), Y1, -math.pi/2
        elif side == 2: x, y, a = X0, rnd.randint(Y0, Y1), 0
        else: x, y, a = X1, rnd.randint(Y0, Y1), math.pi
        crack(x, y, rnd.randint(3, 7), a)
    for _ in range(8):
        crack(rnd.randint(X0+100, X1-100), rnd.randint(Y0+100, Y1-100), rnd.randint(2, 4), rnd.random()*6.28, 2)
    # broken corner chunks of rim (decor only, outside tiles)
    for (cx, cy) in [(X0-18, Y0-18), (X1+18, Y0-18), (X0-18, Y1+18), (X1+18, Y1+18)]:
        d.polygon([(cx-26, cy), (cx, cy-22), (cx+24, cy+4), (cx, cy+26)], fill=(26, 22, 52, 255))
    # broken pillars outside arena
    def pillar(cx, cy, h, broken=True):
        m = Image.new("L", (MW, MH)); ImageDraw.Draw(m).rectangle([cx-20, cy-h, cx+20, cy], fill=255)
        soft_shadow(img, m, (16, 18), 8, 120)
        dd = ImageDraw.Draw(img)
        dd.ellipse([cx-28, cy-12, cx+28, cy+12], fill=(110, 98, 92, 255), outline=(50, 42, 44, 255), width=3)
        col = vgrad(40, h, (200, 192, 180, 255), (140, 130, 120, 255))
        img.alpha_composite(col, (cx-20, cy-h))
        for k in (-10, 0, 10):
            dd.line([cx+k, cy-h+4, cx+k, cy-4], fill=(120, 110, 104, 255), width=2)
        dd.rectangle([cx-20, cy-h, cx+20, cy], outline=(50, 42, 44, 255), width=3)
        top = [(cx-22, cy-h), (cx-8, cy-h-10), (cx+4, cy-h-2), (cx+22, cy-h-14), (cx+22, cy-h+6), (cx-22, cy-h+6)]
        dd.polygon(top, fill=(214, 206, 196, 255), outline=(50, 42, 44, 255))
    for (gx, gy, h) in [(X0-110, Y0+60, 110), (X1+110, Y0+120, 80), (X0-120, Y1-60, 70), (X1+100, Y1-40, 120),
                        (X0+300, Y0-110, 60), (X1-380, Y0-100, 90)]:
        pillar(gx, gy, h)
    # arena border glow (danger edge)
    edge = Image.new("RGBA", (MW, MH), (0, 0, 0, 0))
    ImageDraw.Draw(edge).rectangle([X0-3, Y0-3, X1+2, Y1+2], outline=(255, 130, 70, 200), width=4)
    img.alpha_composite(edge.filter(ImageFilter.GaussianBlur(3)))
    img.alpha_composite(edge)
    return img

# =========================================================
# MAP 02  폭풍의 숲
# =========================================================
def map02():
    rnd = random.Random(22)
    img = Image.new("RGBA", (MW, MH), (46, 104, 56, 255))
    tex(img, 9, 40, 18)
    # arena grass
    grass = Image.new("RGBA", (MW, MH), (0, 0, 0, 0))
    gd = ImageDraw.Draw(grass)
    for y in range(H):
        for x in range(W):
            px, py = cell(x, y)
            c = (118, 196, 92, 255) if (x+y) % 2 == 0 else (108, 186, 84, 255)
            gd.rectangle([px, py, px+T-1, py+T-1], fill=c)
    tex(grass, 3, 30, 7)
    # dirt path (decorative, flat - no collision)
    path = Image.new("L", (MW, MH))
    pd = ImageDraw.Draw(path)
    pts = [(X0, Y0 + 5.5*T)]
    for i in range(1, 11):
        pts.append((X0 + i*2*T, Y0 + 5.5*T + math.sin(i*0.9)*1.6*T))
    pd.line(pts, fill=255, width=70, joint="curve")
    pd.line([(X0 + 9*T, Y0), (X0 + 10*T, Y0 + 6*T), (X0 + 11*T, Y1)], fill=255, width=54, joint="curve")
    path = path.filter(ImageFilter.GaussianBlur(6))
    dirt = Image.new("RGBA", (MW, MH), (186, 150, 100, 255))
    tex(dirt, 4, 40, 4)
    grass.paste(dirt, (0, 0), ImageChops.multiply(path, grass.split()[3]))
    gd = ImageDraw.Draw(grass)
    # pebbles on path
    for _ in range(120):
        x = rnd.randrange(X0, X1); y = rnd.randrange(Y0, Y1)
        if path.getpixel((x, y)) > 140:
            r = rnd.randint(2, 4)
            gd.ellipse([x-r, y-r, x+r, y+r], fill=(150, 120, 86, 255))
    # grass blades
    for _ in range(1400):
        x = rnd.randrange(X0, X1); y = rnd.randrange(Y0, Y1)
        if path.getpixel((x, y)) > 60: continue
        c = rnd.choice([(80, 150, 66, 255), (140, 210, 100, 255), (92, 166, 74, 255)])
        gd.line([x, y, x + rnd.randint(-4, 4), y - rnd.randint(6, 11)], fill=c, width=2)
    # flowers
    for _ in range(70):
        x = rnd.randrange(X0+8, X1-8); y = rnd.randrange(Y0+8, Y1-8)
        if path.getpixel((x, y)) > 60: continue
        col = rnd.choice([(255, 255, 255, 255), (255, 214, 70, 255), (255, 140, 180, 255), (170, 150, 255, 255)])
        for a in range(5):
            ang = a*2*math.pi/5
            gd.ellipse([x+5*math.cos(ang)-3, y+5*math.sin(ang)-3, x+5*math.cos(ang)+3, y+5*math.sin(ang)+3], fill=col)
        gd.ellipse([x-2, y-2, x+2, y+2], fill=(240, 170, 40, 255))
    img.alpha_composite(grass)
    d = ImageDraw.Draw(img)
    # inner edge shadow so arena reads as a clearing
    em = Image.new("L", (MW, MH)); ImageDraw.Draw(em).rectangle([X0, Y0, X1, Y1], outline=255, width=26)
    sh = Image.new("RGBA", (MW, MH), (10, 40, 10, 0)); sh.putalpha(em.filter(ImageFilter.GaussianBlur(14)).point(lambda v: v*110//255))
    img.alpha_composite(sh)
    # border: low wooden fence line
    for x in range(X0-10, X1+10, 32):
        d.rectangle([x, Y0-14, x+8, Y0+2], fill=(120, 80, 50, 255), outline=(60, 40, 30, 255))
        d.rectangle([x, Y1-2, x+8, Y1+14], fill=(120, 80, 50, 255), outline=(60, 40, 30, 255))
    for y in range(Y0-10, Y1+10, 32):
        d.rectangle([X0-14, y, X0+2, y+8], fill=(120, 80, 50, 255), outline=(60, 40, 30, 255))
        d.rectangle([X1-2, y, X1+14, y+8], fill=(120, 80, 50, 255), outline=(60, 40, 30, 255))
    # trees, bushes, rocks outside arena only
    deco = []
    for _ in range(70):
        x = rnd.randrange(-20, MW+20); y = rnd.randrange(-20, MH+40)
        if X0-60 < x < X1+60 and Y0-60 < y < Y1+60: continue
        deco.append((y, x, rnd.choice(["tree", "tree", "bush", "rock"])))
    for y, x, kind in sorted(deco):
        if kind == "tree":
            r = rnd.randint(46, 70)
            m = Image.new("L", (MW, MH)); ImageDraw.Draw(m).ellipse([x-r, y-r, x+r, y+r], fill=255)
            soft_shadow(img, m, (18, 26), 14, 130)
            d = ImageDraw.Draw(img)
            d.rectangle([x-8, y+r-20, x+8, y+r+8], fill=(100, 66, 40, 255))
            d.ellipse([x-r, y-r, x+r, y+r], fill=(34, 92, 48, 255), outline=(18, 50, 28, 255), width=4)
            for k in range(5):
                a = k*1.25; rr = r*0.55
                d.ellipse([x+rr*math.cos(a)-r*0.45, y+rr*math.sin(a)-r*0.45-6, x+rr*math.cos(a)+r*0.45, y+rr*math.sin(a)+r*0.45-6], fill=(52, 128, 62, 255))
            d.ellipse([x-r*0.5, y-r*0.75, x+r*0.15, y-r*0.15], fill=(96, 176, 90, 255))
        elif kind == "bush":
            for k in range(3):
                bx = x + (k-1)*22
                d.ellipse([bx-22, y-18, bx+22, y+18], fill=(60, 140, 60, 255), outline=(24, 64, 30, 255), width=3)
                d.ellipse([bx-12, y-14, bx+4, y-2], fill=(120, 196, 104, 255))
            d.ellipse([x-6, y-4, x+2, y+4], fill=(230, 60, 80, 255))
        else:
            d.ellipse([x-26+10, y-14+14, x+26+10, y+16+14], fill=(0, 0, 0, 60))
            d.polygon([(x-26, y+8), (x-18, y-14), (x+8, y-20), (x+26, y-2), (x+20, y+16), (x-10, y+18)], fill=(140, 140, 150, 255), outline=(60, 60, 70, 255))
            d.line([(x-18, y-12), (x+6, y-18)], fill=(200, 200, 210, 255), width=3)
    # storm energy: blue electric arcs along the outer frame (decorative, static)
    energy = Image.new("RGBA", (MW, MH), (0, 0, 0, 0))
    ed = ImageDraw.Draw(energy)
    ed.rounded_rectangle([X0-34, Y0-34, X1+34, Y1+34], 40, outline=(90, 190, 255, 200), width=8)
    glowe = energy.filter(ImageFilter.GaussianBlur(10))
    img.alpha_composite(glowe); img.alpha_composite(glowe)
    for _ in range(40):
        side = rnd.randrange(4)
        if side < 2:
            x = rnd.randint(X0-30, X1+30); y = (Y0-34) if side == 0 else (Y1+34)
        else:
            y = rnd.randint(Y0-30, Y1+30); x = (X0-34) if side == 2 else (X1+34)
        pts = [(x, y)]
        for _ in range(4):
            pts.append((pts[-1][0] + rnd.randint(-14, 14), pts[-1][1] + rnd.randint(-14, 14)))
        ed.line(pts, fill=(200, 240, 255, 255), width=2)
    ed.rounded_rectangle([X0-34, Y0-34, X1+34, Y1+34], 40, outline=(200, 240, 255, 255), width=2)
    img.alpha_composite(energy)
    return img

# =========================================================
# MAP 03  기계 병기 연구소
# =========================================================
def map03():
    rnd = random.Random(33)
    img = Image.new("RGBA", (MW, MH), (34, 36, 44, 255))
    d = ImageDraw.Draw(img)
    # outer grating floor
    for x in range(0, MW, 16):
        d.line([x, 0, x, MH], fill=(44, 46, 56, 255), width=3)
    for y in range(0, MH, 64):
        d.line([0, y, MW, y], fill=(26, 28, 34, 255), width=4)
    # energy pipes around
    def pipe(pts, col=(80, 220, 255)):
        d.line(pts, fill=(20, 22, 28, 255), width=26, joint="curve")
        d.line(pts, fill=(96, 100, 116, 255), width=20, joint="curve")
        d.line([(x, y-5) for x, y in pts], fill=(150, 156, 170, 255), width=4)
        g = Image.new("RGBA", (MW, MH), (0, 0, 0, 0))
        ImageDraw.Draw(g).line(pts, fill=col + (255,), width=6, joint="curve")
        img.alpha_composite(g.filter(ImageFilter.GaussianBlur(6)))
        img.alpha_composite(g)
    pipe([(0, Y0-90), (MW, Y0-90)])
    pipe([(0, Y1+100), (X0+200, Y1+100), (X0+260, MH)], (255, 120, 80))
    pipe([(X1+110, 0), (X1+110, MH)], (80, 220, 255))
    pipe([(X0-100, 0), (X0-100, MH)], (140, 255, 140))
    d = ImageDraw.Draw(img)
    # arena metal panels
    floor = Image.new("RGBA", (MW, MH), (0, 0, 0, 0))
    fd = ImageDraw.Draw(floor)
    for y in range(H):
        for x in range(W):
            px, py = cell(x, y)
            v = rnd.randint(-6, 6)
            base = (132+v, 140+v, 152+v, 255)
            fd.rectangle([px, py, px+T-1, py+T-1], fill=base)
            fd.line([px+1, py+1, px+T-2, py+1], fill=(184, 190, 202, 255), width=2)
            fd.line([px+1, py+1, px+1, py+T-2], fill=(170, 176, 190, 255), width=2)
            fd.line([px, py+T-1, px+T-1, py+T-1], fill=(70, 74, 86, 255), width=3)
            fd.line([px+T-1, py, px+T-1, py+T-1], fill=(80, 84, 96, 255), width=3)
            for bx, by in [(7, 7), (T-8, 7), (7, T-8), (T-8, T-8)]:
                fd.ellipse([px+bx-3, py+by-3, px+bx+3, py+by+3], fill=(96, 100, 112, 255))
                fd.point((px+bx-1, py+by-1), fill=(220, 224, 232, 255))
            r = rnd.random()
            if r < 0.10:   # vent
                fd.rounded_rectangle([px+12, py+14, px+52, py+50], 4, fill=(70, 74, 86, 255))
                for k in range(5):
                    fd.line([px+16, py+19+k*7, px+48, py+19+k*7], fill=(40, 42, 50, 255), width=3)
            elif r < 0.18:  # diamond plate
                for k in range(5):
                    for j in range(5):
                        cx = px+12+k*10; cy = py+12+j*10
                        fd.line([cx-3, cy+2, cx+3, cy-2], fill=(170, 176, 188, 255), width=2)
    tex(floor, 8, 16, 3)
    img.alpha_composite(floor)
    d = ImageDraw.Draw(img)
    # grime / oil stains
    stain = Image.new("RGBA", (MW, MH), (0, 0, 0, 0))
    sd = ImageDraw.Draw(stain)
    for _ in range(10):
        x = rnd.randrange(X0+40, X1-40); y = rnd.randrange(Y0+40, Y1-40); r = rnd.randint(14, 36)
        sd.ellipse([x-r, y-r*0.7, x+r, y+r*0.7], fill=(30, 30, 40, 50))
    img.alpha_composite(stain.filter(ImageFilter.GaussianBlur(6)))
    # hazard stripes border
    bw = 22
    for i in range(X0-bw-60, X1+bw+60, 28):
        for (ya, yb) in [(Y0-bw, Y0), (Y1, Y1+bw)]:
            d.polygon([(i, yb), (i+14, yb), (i+14+bw, ya), (i+bw, ya)], fill=(250, 200, 40, 255))
    d.rectangle([X0-bw-60, Y0-bw, X0-bw, Y1+bw], fill=(34, 36, 44, 255))
    d.rectangle([X1+bw, Y0-bw, X1+bw+60, Y1+bw], fill=(34, 36, 44, 255))
    for j in range(Y0-bw, Y1+bw, 28):
        for (xa, xb) in [(X0-bw, X0), (X1, X1+bw)]:
            d.polygon([(xa, j), (xa, j+14), (xb, j+14+bw), (xb, j+bw)], fill=(250, 200, 40, 255))
    d.rectangle([X0-bw, Y0-bw, X1+bw-1, Y1+bw-1], outline=(20, 20, 24, 255), width=3)
    d.rectangle([X0-1, Y0-1, X1, Y1], outline=(20, 20, 24, 255), width=3)
    # turrets (decor, outside arena) pointing inward + red warning lights
    def turret(cx, cy, ang):
        m = Image.new("L", (MW, MH)); ImageDraw.Draw(m).ellipse([cx-34, cy-34, cx+34, cy+34], fill=255)
        soft_shadow(img, m, (10, 14), 8, 140)
        dd = ImageDraw.Draw(img)
        dd.regular_polygon((cx, cy, 36), 8, rotation=22.5, fill=(70, 74, 88, 255), outline=(20, 20, 26, 255))
        ex = cx + math.cos(ang)*46; ey = cy + math.sin(ang)*46
        nx, ny = -math.sin(ang)*8, math.cos(ang)*8
        dd.polygon([(cx+nx, cy+ny), (ex+nx, ey+ny), (ex-nx, ey-ny), (cx-nx, cy-ny)], fill=(50, 52, 62, 255), outline=(20, 20, 26, 255))
        dd.ellipse([cx-20, cy-20, cx+20, cy+20], fill=(120, 126, 142, 255), outline=(20, 20, 26, 255), width=3)
        dd.ellipse([cx-14, cy-16, cx+2, cy-4], fill=(180, 186, 200, 255))
        g = Image.new("RGBA", (MW, MH), (0, 0, 0, 0))
        ImageDraw.Draw(g).ellipse([cx-9, cy-9, cx+9, cy+9], fill=(255, 50, 40, 255))
        img.alpha_composite(g.filter(ImageFilter.GaussianBlur(8)))
        img.alpha_composite(g)
    for x in range(X0 + 2*T, X1 - T, 5*T):
        turret(x, Y0 - 70, math.pi/2)
        turret(x + T*2, Y1 + 70, -math.pi/2)
    for y in (Y0 + 3*T, Y1 - 3*T):
        turret(X0 - 70, y, 0)
        turret(X1 + 70, y, math.pi)
    # red warning lamps at corners with glow
    lamps = Image.new("RGBA", (MW, MH), (0, 0, 0, 0))
    ld = ImageDraw.Draw(lamps)
    for (cx, cy) in [(X0-50, Y0-50), (X1+50, Y0-50), (X0-50, Y1+50), (X1+50, Y1+50)]:
        ld.ellipse([cx-60, cy-60, cx+60, cy+60], fill=(255, 40, 30, 90))
    img.alpha_composite(lamps.filter(ImageFilter.GaussianBlur(30)))
    d = ImageDraw.Draw(img)
    for (cx, cy) in [(X0-50, Y0-50), (X1+50, Y0-50), (X0-50, Y1+50), (X1+50, Y1+50)]:
        d.ellipse([cx-14, cy-14, cx+14, cy+14], fill=(255, 70, 50, 255), outline=(40, 10, 10, 255), width=3)
        d.ellipse([cx-6, cy-8, cx+2, cy-2], fill=(255, 200, 190, 255))
    # machines on the sides
    for (mx, my) in [(X0-170, Y0+200), (X1+170, Y1-260), (X0-170, Y1-120)]:
        d.rounded_rectangle([mx-40, my-60, mx+40, my+60], 8, fill=(60, 64, 78, 255), outline=(18, 18, 24, 255), width=3)
        d.rectangle([mx-28, my-44, mx+28, my-10], fill=(20, 40, 50, 255))
        for k in range(3):
            d.line([mx-22, my-36+k*9, mx-22+rnd.randint(16, 44), my-36+k*9], fill=(90, 230, 255, 255), width=3)
        for k in range(3):
            d.ellipse([mx-26+k*20, my+14, mx-14+k*20, my+26], fill=[(255, 70, 60, 255), (255, 210, 60, 255), (90, 230, 120, 255)][k])
    return img

if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    map01().convert("RGB").save(f"{OUT}/map01_ruins.png")
    map02().convert("RGB").save(f"{OUT}/map02_forest.png")
    map03().convert("RGB").save(f"{OUT}/map03_lab.png")
    print("maps done", MW, MH)

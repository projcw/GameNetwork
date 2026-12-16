# items, effects, ui images for Animal Fighter
from PIL import Image, ImageDraw, ImageFilter, ImageChops, ImageFont
import math, os, sys

OUT = sys.argv[1] if len(sys.argv) > 1 else "/tmp/art/out2"
LINE = (38, 26, 30, 255)
K = 4

def big(w, h):
    return Image.new("RGBA", (w*K, h*K), (0, 0, 0, 0))

def small(img, w, h):
    return img.resize((w, h), Image.LANCZOS)

def glow_of(img, radius, alpha=1.0):
    a = img.split()[3].filter(ImageFilter.GaussianBlur(radius))
    return a.point(lambda v: min(255, int(v*alpha)))

# coin: 4 frames (spin)
def coin(frame):
    img = big(64, 64); d = ImageDraw.Draw(img)
    sx = [1.0, 0.7, 0.35, 0.7][frame]
    cx, cy, r = 32*K, 32*K, 26*K
    rx = r*sx
    d.ellipse([cx-rx-3*K, cy-r-3*K, cx+rx+3*K, cy+r+3*K], fill=LINE)
    d.ellipse([cx-rx, cy-r, cx+rx, cy+r], fill=(200, 130, 20, 255))
    d.ellipse([cx-rx*0.92, cy-r*0.92, cx+rx*0.86, cy+r*0.86], fill=(255, 196, 50, 255))
    d.ellipse([cx-rx*0.7, cy-r*0.7, cx+rx*0.7, cy+r*0.7], fill=(240, 170, 30, 255))
    d.ellipse([cx-rx*0.62, cy-r*0.62, cx+rx*0.62, cy+r*0.62], fill=(255, 210, 70, 255))
    if sx > 0.5:
        # paw print emboss
        for (ox, oy, rr) in [(0, 6, 8), (-9, -6, 3.5), (-3, -10, 3.5), (3, -10, 3.5), (9, -6, 3.5)]:
            d.ellipse([cx+ox*K*sx-rr*K*sx, cy+oy*K-rr*K, cx+ox*K*sx+rr*K*sx, cy+oy*K+rr*K], fill=(205, 135, 25, 255))
    d.ellipse([cx-rx*0.75, cy-r*0.8, cx-rx*0.2, cy-r*0.35], fill=(255, 250, 200, 200))
    return small(img, 64, 64)

def sparkle(img, x, y, s):
    d = ImageDraw.Draw(img)
    d.polygon([(x, y-s), (x+s*0.25, y-s*0.25), (x+s, y), (x+s*0.25, y+s*0.25), (x, y+s), (x-s*0.25, y+s*0.25), (x-s, y), (x-s*0.25, y-s*0.25)], fill=(255, 255, 255, 255))

def gem(frame):
    img = big(64, 64); d = ImageDraw.Draw(img)
    P = lambda pts: [(x*K, y*K) for x, y in pts]
    outer = [(32, 4), (56, 22), (32, 60), (8, 22)]
    d.polygon(P([(32, 1), (59, 22), (32, 63), (5, 22)]), fill=LINE)
    d.polygon(P(outer), fill=(40, 150, 220, 255))
    d.polygon(P([(8, 22), (56, 22), (32, 60)]), fill=(30, 110, 200, 255))
    d.polygon(P([(20, 22), (44, 22), (32, 60)]), fill=(70, 190, 250, 255))
    d.polygon(P([(32, 4), (8, 22), (20, 22)]), fill=(150, 230, 255, 255))
    d.polygon(P([(32, 4), (20, 22), (44, 22)]), fill=(200, 245, 255, 255))
    d.polygon(P([(32, 4), (44, 22), (56, 22)]), fill=(110, 210, 255, 255))
    out = small(img, 64, 64)
    sx, sy = [(22, 16), (40, 30), (28, 40), (44, 18)][frame]
    sparkle(out, sx, sy, 7)
    return out

def bullet():
    W, H = 96, 48
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    # trail
    tr = Image.new("RGBA", (W, H), (0, 0, 0, 0)); td = ImageDraw.Draw(tr)
    for i in range(30):
        t = i/30
        x = 10 + t*56; r = 3 + t*8
        td.ellipse([x-r, 24-r, x+r, 24+r], fill=(255, 150+int(80*t), 60, int(30+150*t)))
    img.alpha_composite(tr.filter(ImageFilter.GaussianBlur(2)))
    core = Image.new("RGBA", (W, H), (0, 0, 0, 0)); cd = ImageDraw.Draw(core)
    cd.ellipse([58, 12, 86, 36], fill=(255, 120, 40, 255))
    g = Image.new("RGBA", (W, H), (255, 160, 60, 0)); g.putalpha(glow_of(core, 6, 1.4))
    img.alpha_composite(g)
    cd.ellipse([56, 11, 88, 37], outline=(120, 30, 10, 255), width=2)
    img.alpha_composite(core)
    d = ImageDraw.Draw(img)
    d.ellipse([64, 16, 82, 30], fill=(255, 230, 150, 255))
    d.ellipse([70, 18, 78, 24], fill=(255, 255, 255, 255))
    return img

def burst(color, n=10, inner=0.45):
    S = 128
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    pts = []
    for i in range(n*2):
        r = 58 if i % 2 == 0 else 58*inner
        a = i*math.pi/n
        pts.append((64+r*math.cos(a), 64+r*math.sin(a)))
    d.polygon(pts, fill=color)
    g = Image.new("RGBA", (S, S), color[:3] + (0,)); g.putalpha(glow_of(img, 8, 0.9))
    out = Image.new("RGBA", (S, S), (0, 0, 0, 0)); out.alpha_composite(g); out.alpha_composite(img)
    d = ImageDraw.Draw(out)
    pts2 = [(64+(x-64)*0.55, 64+(y-64)*0.55) for x, y in pts]
    d.polygon(pts2, fill=(255, 255, 255, 255))
    return out

def poof():
    S = 128
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    for (x, y, r) in [(64, 70, 30), (38, 60, 20), (90, 60, 20), (48, 86, 20), (82, 88, 20), (64, 42, 20)]:
        d.ellipse([x-r-3, y-r-3, x+r+3, y+r+3], fill=(90, 90, 110, 255))
    for (x, y, r) in [(64, 70, 30), (38, 60, 20), (90, 60, 20), (48, 86, 20), (82, 88, 20), (64, 42, 20)]:
        d.ellipse([x-r, y-r, x+r, y+r], fill=(236, 236, 245, 255))
        d.ellipse([x-r*0.6, y-r*0.7, x, y-r*0.1], fill=(255, 255, 255, 255))
    return img

def particle():
    S = 32
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    g = Image.new("L", (S, S), 0); ImageDraw.Draw(g).ellipse([8, 8, 24, 24], fill=255)
    img.putalpha(g.filter(ImageFilter.GaussianBlur(3)))
    sparkle(img, 16, 16, 9)
    return img

def soft_circle(S=128, alpha=255):
    img = Image.new("RGBA", (S, S), (255, 255, 255, 0))
    g = Image.new("L", (S, S), 0); ImageDraw.Draw(g).ellipse([S*0.1, S*0.1, S*0.9, S*0.9], fill=alpha)
    img.putalpha(g.filter(ImageFilter.GaussianBlur(S*0.08)))
    return img

def shadow():
    img = Image.new("RGBA", (128, 64), (0, 0, 0, 0))
    g = Image.new("L", (128, 64), 0); ImageDraw.Draw(g).ellipse([14, 14, 114, 50], fill=130)
    img.putalpha(g.filter(ImageFilter.GaussianBlur(5)))
    return img

def me_ring():
    img = Image.new("RGBA", (128, 64), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    d.ellipse([6, 8, 122, 56], outline=(255, 220, 60, 255), width=5)
    g = Image.new("RGBA", (128, 64), (255, 220, 60, 0)); g.putalpha(glow_of(img, 4, 1.2))
    out = Image.new("RGBA", (128, 64), (0, 0, 0, 0)); out.alpha_composite(g); out.alpha_composite(img)
    d = ImageDraw.Draw(out)
    d.polygon([(64, 2), (56, -6), (72, -6)], fill=(255, 220, 60, 255))
    return out

def me_arrow():
    img = big(32, 32); d = ImageDraw.Draw(img)
    d.polygon([(2*K, 6*K), (30*K, 6*K), (16*K, 28*K)], fill=LINE)
    d.polygon([(6*K, 8*K), (26*K, 8*K), (16*K, 24*K)], fill=(255, 220, 60, 255))
    return small(img, 32, 32)

# ---------------- UI -----------------
def rounded(w, h, r, fill, border=None, bw=0, top=None):
    img = big(w, h); d = ImageDraw.Draw(img)
    if border:
        d.rounded_rectangle([0, 0, w*K-1, h*K-1], r*K, fill=border)
        d.rounded_rectangle([bw*K, bw*K, w*K-1-bw*K, h*K-1-bw*K], (r-bw)*K, fill=fill)
    else:
        d.rounded_rectangle([0, 0, w*K-1, h*K-1], r*K, fill=fill)
    if top:
        d.rounded_rectangle([bw*K+2*K, bw*K+2*K, w*K-1-bw*K-2*K, h*K*0.45], (r-bw)*K, fill=top)
    return small(img, w, h)

FONT = "/usr/share/fonts/opentype/inter/Inter-ExtraBold.otf"
def font(sz):
    try: return ImageFont.truetype(FONT, sz)
    except Exception: return ImageFont.load_default()

def logo():
    W, H = 1200, 340
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    f1 = font(150); f2 = font(110)
    def stroke_text(img, xy, text, f, fill_top, fill_bot, stroke):
        m = Image.new("L", img.size, 0); ImageDraw.Draw(m).text(xy, text, font=f, fill=255, anchor="mm")
        so = m.filter(ImageFilter.MaxFilter(stroke*2+1))
        sh = ImageChops.offset(so, 0, 12)
        layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
        layer.paste((40, 20, 30, 255), (0, 0), sh)
        layer.paste((40, 20, 30, 255), (0, 0), so)
        grad = Image.new("RGBA", img.size)
        gd = ImageDraw.Draw(grad)
        y0 = xy[1] - f.size//2; y1 = xy[1] + f.size//2
        for y in range(img.size[1]):
            t = min(1, max(0, (y - y0)/(y1 - y0)))
            gd.line([0, y, img.size[0], y], fill=tuple(int(fill_top[i]+(fill_bot[i]-fill_top[i])*t) for i in range(3)) + (255,))
        layer.paste(grad, (0, 0), m)
        hl = ImageChops.subtract(m, ImageChops.offset(m, 0, 6))
        layer.paste((255, 255, 255, 180), (0, 0), hl)
        img.alpha_composite(layer)
    stroke_text(img, (W//2, 110), "ANIMAL", f1, (255, 236, 120), (255, 150, 40), 14)
    stroke_text(img, (W//2, 245), "FIGHTER", f2, (120, 220, 255), (60, 110, 240), 12)
    # paw emblem
    d = ImageDraw.Draw(img)
    for (ox, oy, r) in [(0, 14, 22), (-24, -12, 10), (-8, -26, 10), (8, -26, 10), (24, -12, 10)]:
        d.ellipse([1110+ox-r-5, 90+oy-r-5, 1110+ox+r+5, 90+oy+r+5], fill=(40, 20, 30, 255))
    for (ox, oy, r) in [(0, 14, 22), (-24, -12, 10), (-8, -26, 10), (8, -26, 10), (24, -12, 10)]:
        d.ellipse([1110+ox-r, 90+oy-r, 1110+ox+r, 90+oy+r], fill=(255, 120, 140, 255))
    return img

def title_bg(chars_dir, with_chars=False):
    W, H = 1920, 1080
    bg = Image.open(f"{OUT}/map02_forest.png").convert("RGBA")
    bg = bg.resize((int(bg.width*1.2), int(bg.height*1.2)))
    bg = bg.crop(((bg.width-W)//2, (bg.height-H)//2, (bg.width-W)//2+W, (bg.height-H)//2+H))
    bg = bg.filter(ImageFilter.GaussianBlur(4))
    shade = Image.new("RGBA", (W, H), (10, 20, 40, 120)); bg.alpha_composite(shade)
    # light rays
    rays = Image.new("RGBA", (W, H), (0, 0, 0, 0)); rd = ImageDraw.Draw(rays)
    for i in range(12):
        a = i/12*2*math.pi
        rd.polygon([(W//2, 380), (W//2+2400*math.cos(a), 380+2400*math.sin(a)), (W//2+2400*math.cos(a+0.18), 380+2400*math.sin(a+0.18))], fill=(255, 240, 200, 30))
    bg.alpha_composite(rays.filter(ImageFilter.GaussianBlur(6)))
    # characters lineup bottom (로그인 화면에서는 UI 로 따로 그려서 기본은 안 넣음)
    if not with_chars:
        v = Image.new("L", (W, H), 0); ImageDraw.Draw(v).ellipse([-300, -300, W+300, H+300], fill=255)
        vig = Image.new("RGBA", (W, H), (0, 0, 0, 160)); vig.putalpha(ImageChops.invert(v.filter(ImageFilter.GaussianBlur(120))).point(lambda x: x*150//255))
        bg.alpha_composite(vig)
        return bg.convert("RGB")
    names = ["rabbit", "fox", "bear", "cat"]
    xs = [360, 760, 1160, 1560]
    for n, x in zip(names, xs):
        c = Image.open(f"{chars_dir}/{n}_idle0.png").resize((360, 360), Image.LANCZOS)
        sh = Image.new("RGBA", (360, 120), (0, 0, 0, 0)); ImageDraw.Draw(sh).ellipse([60, 30, 300, 100], fill=(0, 0, 0, 110))
        bg.alpha_composite(sh.filter(ImageFilter.GaussianBlur(10)), (x-180, 1000-90))
        bg.alpha_composite(c, (x-180, 1010-340))
    v = Image.new("L", (W, H), 0); ImageDraw.Draw(v).ellipse([-300, -300, W+300, H+300], fill=255)
    vig = Image.new("RGBA", (W, H), (0, 0, 0, 160)); vig.putalpha(ImageChops.invert(v.filter(ImageFilter.GaussianBlur(120))).point(lambda x: x*150//255))
    bg.alpha_composite(vig)
    return bg.convert("RGB")

def portrait_frame():
    return rounded(120, 120, 24, (40, 46, 80, 255), (20, 16, 30, 255), 5, (60, 70, 120, 255))

if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for i in range(4):
        coin(i).save(f"{OUT}/item_coin{i}.png")
        gem(i).save(f"{OUT}/item_gem{i}.png")
    bullet().save(f"{OUT}/bullet.png")
    burst((255, 200, 60, 255)).save(f"{OUT}/fx_hit.png")
    burst((120, 220, 255, 255), 8, 0.5).save(f"{OUT}/fx_pickup.png")
    poof().save(f"{OUT}/fx_poof.png")
    particle().save(f"{OUT}/fx_particle.png")
    soft_circle().save(f"{OUT}/fx_soft.png")
    shadow().save(f"{OUT}/shadow.png")
    me_ring().save(f"{OUT}/me_ring.png")
    me_arrow().save(f"{OUT}/me_arrow.png")
    rounded(96, 96, 24, (255, 255, 255, 255)).save(f"{OUT}/ui_round.png")             # tintable, 9-slice
    rounded(96, 96, 24, (36, 40, 70, 235), (16, 14, 26, 255), 5, (52, 60, 100, 235)).save(f"{OUT}/ui_panel.png")
    rounded(96, 96, 24, (255, 186, 50, 255), (60, 30, 20, 255), 5, (255, 220, 120, 255)).save(f"{OUT}/ui_button.png")
    rounded(96, 96, 24, (110, 120, 150, 255), (40, 36, 50, 255), 5, (150, 160, 190, 255)).save(f"{OUT}/ui_button_gray.png")
    logo().save(f"{OUT}/logo.png")
    title_bg(OUT).save(f"{OUT}/title_bg.png")
    print("items done")

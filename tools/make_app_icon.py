"""프로그램 아이콘(gvtrademap_cs/gvicon.ico)을 만들고, 메인 창의 아이콘(gvtrademap_cs_form.resx 의 $this.Icon)도 같은 것으로 바꾼다.

쓰는 법: python tools/make_app_icon.py <그림.png(투명, 정사각형)> [확인용.png]

48 픽셀부터는 그림(「황금 자침」, 2026-12-30 에 Codex 의 그림 생성으로 만들고 사용자가 고름)의 자침 자리에
더 굵은 자침을 덮어 그려 줄이고(사용자 요청: 원래 자침은 너무 가늘다), 32 픽셀까지는 대륙을 단순하게 따로 그린다.
"""
import base64, io, re, struct, sys
from PIL import Image, ImageDraw

SMALL, LARGE = (16, 20, 24, 32), (48, 64, 128, 256)
NAVY, SEA, LAND, GOLD, WHITE = "#020b33", "#0a2a9c", "#a8ffc8", "#ffcc00", "#ffffff"


def needle(d, k, a, b, half, edge, hub):
    """두 끝 a, b 와 허리의 반 너비로 자침을 그린다(k 배). hub 는 가운데 축의 반지름"""
    cx, cy = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
    n = ((a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2) ** 0.5
    ux, uy = (a[1] - b[1]) / n * half, -(a[0] - b[0]) / n * half
    l, r = (cx + ux, cy + uy), (cx - ux, cy - uy)
    p = lambda pts: [(x * k, y * k) for x, y in pts]
    d.line(p([a, r, b, l, a, r]), fill=NAVY, width=round(edge * 2 * k), joint="curve")
    d.polygon(p([a, r, l]), fill=GOLD)
    d.polygon(p([b, r, l]), fill=WHITE)
    if hub:
        c = lambda q: p([(cx - q, cy - q), (cx + q, cy + q)])
        d.ellipse(c(hub + edge), fill=NAVY)
        d.ellipse(c(hub), fill=GOLD)


def small(size):
    """64 를 한 변으로 보고 16 배로 그린 뒤 줄인다"""
    k = 16
    im = Image.new("RGBA", (64 * k, 64 * k), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    p = lambda pts: [(x * k, y * k) for x, y in pts]
    disc = Image.new("L", im.size, 0)
    ImageDraw.Draw(disc).ellipse(p([(4.500, 4.500), (59.500, 59.500)]), fill=255)
    d.ellipse(p([(1, 1), (63, 63)]), fill=NAVY)
    face = Image.new("RGBA", im.size, SEA)
    f = ImageDraw.Draw(face)
    for land in ([(2, 26), (10, 8), (30, 2), (33, 9), (24, 17), (20, 26), (12, 29)],      # 북아메리카
                 [(15, 33), (27, 36), (25, 46), (20, 58), (13, 46)],                      # 남아메리카
                 [(42, 4), (62, 14), (62, 36), (54, 50), (48, 51), (46, 38), (40, 34), (42, 26)]):  # 유럽·아프리카
        f.polygon(p(land), fill=LAND)
    im.paste(face, (0, 0), disc)
    needle(d, k, (53, 11), (11, 53), 10, 2.500, 4 if size >= 32 else 0)
    return im.resize((size, size), Image.LANCZOS)


def bmp(im):
    """ico 안의 32비트 BMP. 256 이 아닌 크기는 PNG 로 넣으면 읽지 못하는 곳이 있다"""
    w, h = im.size
    r, g, b, a = im.split()
    px = Image.merge("RGBA", (b, g, r, a)).transpose(Image.FLIP_TOP_BOTTOM).tobytes()
    mask = bytes(((w + 31) // 32 * 4) * h)
    return struct.pack("<IiiHHIIiiII", 40, w, h * 2, 1, 32, 0, len(px) + len(mask), 0, 0, 0, 0) + px + mask


def main():
    src = Image.open(sys.argv[1]).convert("RGBA")
    big = src.resize((src.width * 2,) * 2, Image.LANCZOS)      # 자침을 덮어 그린다(그림은 1024 기준)
    needle(ImageDraw.Draw(big), big.width / 1024, (800, 226), (238, 812), 125, 27, 58)
    src = big.resize(src.size, Image.LANCZOS)
    src = src.crop(src.getchannel("A").point(lambda v: 255 if v > 40 else 0).getbbox())
    side = max(src.size)
    sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    sq.paste(src, ((side - src.width) // 2, (side - src.height) // 2))
    ims = [small(s) for s in SMALL] + [sq.resize((s, s), Image.LANCZOS) for s in LARGE]
    blobs = []
    for im in ims:
        if im.width == 256:
            o = io.BytesIO(); im.save(o, "PNG", optimize=True); blobs.append(o.getvalue())
        else:
            blobs.append(bmp(im))
    pos = 6 + 16 * len(ims)
    head = struct.pack("<HHH", 0, 1, len(ims))
    for im, b in zip(ims, blobs):
        head += struct.pack("<BBBBHHII", im.width % 256, im.height % 256, 0, 0, 1, 32, len(b), pos)
        pos += len(b)
    with open("gvtrademap_cs/gvicon.ico", "wb") as f:
        f.write(head + b"".join(blobs))
    p = "gvtrademap_cs/form/gvtrademap_cs_form.resx"
    t = open(p, encoding="utf-8", newline="").read()
    nl = "\r\n" if "\r\n" in t else "\n"
    e = base64.b64encode(head + b"".join(blobs)).decode()
    v = nl + nl.join("        " + e[i:i + 80] for i in range(0, len(e), 80)) + nl
    t, n = re.subn(r'(<data name="\$this\.Icon"[^>]*>\s*<value>).*?(</value>)', lambda m: m.group(1) + v + m.group(2), t, flags=re.S)
    assert n == 1
    open(p, "w", encoding="utf-8", newline="").write(t)
    print("gvtrademap_cs/gvicon.ico", [i.width for i in ims], pos, "바이트")
    if len(sys.argv) > 2:
        m = Image.new("RGB", (1000, 420), "#f3f3f3"); m.paste("#1c1f24", (0, 210, 1000, 420))
        for y in (10, 220):
            x = 10
            for im in ims[:5]:
                z = im.resize((im.width * 4,) * 2, 0); m.paste(z, (x, y), z); x += z.width + 12
            x = 760
            for im in ims[:5]: m.paste(im, (x, y), im); x += im.width + 8
            z = ims[6]; m.paste(z, (780, y + 60), z)
        m.save(sys.argv[2])


main()

# -*- coding: utf-8 -*-
# 아이콘 그림(gvtrademap_cs/map/gv_pics20.png)을 도형으로 그려 만든다.
#
#   python tools/make_icons.py [출력 png] [--preview 미리보기 png] [--bitmaps gvtrademap_cs/image]
#
# 그림을 고쳤으면 --bitmaps 로 대화상자용 bmp(resx 에 묶인다)도 함께 다시 만든다.
#
# 칸의 좌표는 icons.cs 의 사각형과 같은 256×256 기준이고, 그림은 그 4 배(1024×1024)로 만든다.
# 다른 그림을 가져다 쓰지 않고 모두 여기서 그린다. 그림을 고치려면 이 파일을 고쳐 다시 돌린다.
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFilter

OUT_SCALE = 4       # 칸 좌표 1 이 그림의 몇 픽셀인가
SS = 4              # 그릴 때는 이만큼 더 크게 그린 뒤 줄인다(가장자리를 부드럽게)
PX = OUT_SCALE * SS

INK = (46, 36, 28, 255)
WHITE = (255, 255, 255, 255)
CLEAR = (0, 0, 0, 0)

WOOD = (156, 104, 56, 255)
WOOD_L = (204, 150, 88, 255)
WOOD_D = (112, 72, 40, 255)
SAIL = (252, 246, 230, 255)
SAIL_S = (220, 210, 186, 255)
RED = (220, 66, 50, 255)
RED_D = (168, 44, 36, 255)
BLUE = (56, 124, 206, 255)
BLUE_L = (126, 186, 240, 255)
BLUE_D = (32, 70, 140, 255)
NAVY = (32, 48, 96, 255)
GOLD = (244, 194, 54, 255)
GOLD_D = (206, 146, 34, 255)
GREEN = (76, 166, 86, 255)
GREEN_D = (44, 120, 60, 255)
STEEL = (140, 152, 168, 255)
STEEL_L = (208, 216, 226, 255)
STEEL_D = (84, 92, 106, 255)
PAPER = (246, 234, 204, 255)
SKIN = (244, 206, 168, 255)
STONE = (240, 222, 184, 255)
STONE_S = (214, 192, 150, 255)
BONE = (242, 238, 224, 255)
PURPLE = (150, 86, 204, 255)
ORANGE = (244, 142, 30, 255)
GLASS = (196, 228, 246, 255)

O = 0.55            # 도형 바깥으로 나가는 테두리 두께
# 지도 위에 그리는 것(메모·배·재해)은 검은 테두리를 쓰지 않는다. 작게 그리면 검은 선이 깨져 보인다
# 대신 도형과 같은 색의 진한 테두리, 흰 바깥 테두리, 옅은 그림자를 쓴다(도시 기호 m_symbol 과 같은 방식)
SOFT = False


def soft_ink(fill):
    if not SOFT:
        return INK
    r, g, b = fill[0], fill[1], fill[2]
    m = max(r, g, b)
    if m - min(r, g, b) < 24:
        k = 0.50 if m > 128 else 0.62       # 흰색·회색은 회색 테두리
    else:
        k = 0.58
    return (int(r * k), int(g * k), int(b * k), 255)


class T:
    """칸 하나. 좌표는 칸 좌표(실수)로 넘긴다."""

    def __init__(self, w, h, design=None):
        self.w, self.h = w, h
        self.im = Image.new('RGBA', (int(round(w * PX)), int(round(h * PX))), CLEAR)
        self.d = ImageDraw.Draw(self.im)
        self.sc, self.ox, self.oy = 1.0, 0.0, 0.0
        if design:
            # design 크기로 짠 그림을 이 칸에 맞춰 줄이고 가운데에 놓는다
            self.sc = min(w, h) / float(design)
            self.ox = (w - design * self.sc) / 2
            self.oy = (h - design * self.sc) / 2

    def P(self, x, y):
        return ((self.ox + x * self.sc) * PX, (self.oy + y * self.sc) * PX)

    def L(self, v):
        return v * self.sc * PX

    def poly(self, pts, fill, ink=True):
        if ink:
            self.line(list(pts) + [pts[0], pts[1]], O * 2, soft_ink(fill), ink=False)
        self.d.polygon([self.P(*p) for p in pts], fill=fill)

    def ell(self, cx, cy, rx, ry=None, fill=WHITE, ink=True):
        if ry is None:
            ry = rx
        if ink:
            self._ell(cx, cy, rx + O, ry + O, soft_ink(fill))
        self._ell(cx, cy, rx, ry, fill)

    def _ell(self, cx, cy, rx, ry, fill):
        x0, y0 = self.P(cx - rx, cy - ry)
        x1, y1 = self.P(cx + rx, cy + ry)
        self.d.ellipse([x0, y0, x1, y1], fill=fill)

    def chord(self, cx, cy, r, a0, a1, fill):
        x0, y0 = self.P(cx - r, cy - r)
        x1, y1 = self.P(cx + r, cy + r)
        self.d.chord([x0, y0, x1, y1], a0, a1, fill=fill)

    def rect(self, x0, y0, x1, y1, fill, r=0.0, ink=True):
        if ink:
            self._rect(x0 - O, y0 - O, x1 + O, y1 + O, soft_ink(fill), r + O if r else O * 0.6)
        self._rect(x0, y0, x1, y1, fill, r)

    def _rect(self, x0, y0, x1, y1, fill, r):
        a = self.P(x0, y0)
        b = self.P(x1, y1)
        if r > 0:
            self.d.rounded_rectangle([a[0], a[1], b[0], b[1]], radius=self.L(r), fill=fill)
        else:
            self.d.rectangle([a[0], a[1], b[0], b[1]], fill=fill)

    def line(self, pts, w, fill, ink=True):
        if ink:
            self._line(pts, w + O * 2, soft_ink(fill))
        self._line(pts, w, fill)

    def _line(self, pts, w, fill):
        q = [self.P(*p) for p in pts]
        width = max(1, int(round(self.L(w))))
        self.d.line(q, fill=fill, width=width, joint='curve')
        r = width / 2.0
        for x, y in q:
            self.d.ellipse([x - r, y - r, x + r, y + r], fill=fill)

    def arc(self, cx, cy, rx, ry, a0, a1, w, fill, ink=True):
        self.line(arc_pts(cx, cy, rx, ry, a0, a1), w, fill, ink)

    def done(self, halo=0.0, halo_color=WHITE):
        im = self.im
        if halo > 0:
            alpha = im.getchannel('A')
            r = halo * self.sc * PX
            grown = alpha.filter(ImageFilter.GaussianBlur(r * 0.6)).point(lambda a: 255 if a > 12 else 0)
            under = Image.new('RGBA', im.size, halo_color[:3] + (0,))
            under.putalpha(grown)
            if SOFT:
                # 아래쪽으로 살짝 내린 옅은 그림자
                dy = int(round(0.35 * self.sc * PX))
                sh = Image.new('L', im.size, 0)
                sh.paste(grown.point(lambda a: 70 if a else 0), (0, dy))
                sh = sh.filter(ImageFilter.GaussianBlur(0.12 * PX))
                shadow = Image.new('RGBA', im.size, (0, 0, 0, 0))
                shadow.putalpha(sh)
                shadow.alpha_composite(under)
                under = shadow
            under.alpha_composite(im)
            im = under
        return shrink(im)


def shrink(im):
    size = (im.width // SS, im.height // SS)
    return im.convert('RGBa').resize(size, Image.LANCZOS).convert('RGBA')


def arc_pts(cx, cy, rx, ry, a0, a1, n=24):
    out = []
    for i in range(n + 1):
        a = math.radians(a0 + (a1 - a0) * i / n)
        out.append((cx + rx * math.cos(a), cy + ry * math.sin(a)))
    return out


def quad(p0, p1, p2, n=12):
    out = []
    for i in range(n + 1):
        t = i / n
        out.append(((1 - t) ** 2 * p0[0] + 2 * t * (1 - t) * p1[0] + t * t * p2[0],
                    (1 - t) ** 2 * p0[1] + 2 * t * (1 - t) * p1[1] + t * t * p2[1]))
    return out


def rot(pts, cx, cy, deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return [(cx + (x - cx) * c - (y - cy) * s, cy + (x - cx) * s + (y - cy) * c) for x, y in pts]


def box(cx, cy, hl, hw, deg):
    return rot([(cx - hl, cy - hw), (cx + hl, cy - hw), (cx + hl, cy + hw), (cx - hl, cy + hw)], cx, cy, deg)


def gray(im, opacity=0.55):
    l = im.convert('LA')
    out = Image.merge('RGBA', (l.getchannel(0),) * 3 + (im.getchannel('A').point(lambda a: int(a * opacity)),))
    return out


# ---------------------------------------------------------------------------
# 도시 시설 (16×16 으로 짠다)
# ---------------------------------------------------------------------------
def i_trade(t):
    t.rect(8.6, 3.6, 13.8, 13.6, WOOD, 1.8)
    t.line([(8.6, 6.2), (13.8, 6.2)], 0.9, STEEL_D, ink=False)
    t.line([(8.6, 11), (13.8, 11)], 0.9, STEEL_D, ink=False)
    t.rect(2.2, 6.6, 9.4, 13.6, WOOD_L)
    t.line([(3.2, 7.6), (8.4, 12.6)], 1.0, WOOD_D, ink=False)
    t.line([(8.4, 7.6), (3.2, 12.6)], 1.0, WOOD_D, ink=False)


def i_tool(t):
    t.rect(6.7, 3.2, 9.3, 6.8, GLASS)
    t.ell(8, 10, 4.3, 4.3, GLASS)
    t.chord(8, 10, 3.6, 0, 180, GREEN)
    t.rect(6.3, 1.9, 9.7, 3.5, WOOD_L, 0.4)
    t.ell(6.3, 8.3, 0.8, 0.8, WHITE, ink=False)


def i_workshop(t):
    t.line([(3.6, 13.4), (10, 5.8)], 1.5, WOOD_L)
    t.poly(box(10.4, 5.2, 3.7, 1.8, 40), STEEL)
    t.line([rot([(7.6, 4.4)], 10.4, 5.2, 40)[0], rot([(13.2, 4.4)], 10.4, 5.2, 40)[0]], 0.6, STEEL_L, ink=False)


def i_person(t, body=BLUE, hair=WOOD_D):
    t.poly([(2.6, 14.2), (3.3, 10.8), (6, 9.3), (10, 9.3), (12.7, 10.8), (13.4, 14.2)], body)
    t.ell(8, 5.3, 3.2, 3.2, hair)
    t.ell(8, 6.1, 2.5, 2.4, SKIN, ink=False)


def i_ship(t, hull=WOOD, flag=None):
    t.line([(8, 2), (8, 10)], 0.7, WOOD_D)
    t.poly([(8.7, 2.6), (13.2, 8.8), (8.7, 8.8)], SAIL)
    t.poly([(7.3, 3.8), (7.3, 8.8), (3, 8.8)], SAIL_S)
    t.poly([(1.8, 10.2), (14.2, 10.2), (12.4, 13.7), (3.6, 13.7)], hull)
    t.line([(3.2, 11.5), (12.8, 11.5)], 0.6, GOLD, ink=False)
    if flag:
        t.poly([(8, 1.6), (11, 2.4), (8, 3.4)], flag, ink=False)


def i_shipwright(t):
    t.poly([(1.8, 9.6), (11.6, 9.6), (10.2, 13.6), (3.2, 13.6)], WOOD_L)
    for x in (4.2, 6.4, 8.6):
        t.line([(x, 10.2), (x + 0.3, 13)], 0.6, WOOD_D, ink=False)
    t.line([(8.4, 9), (12.2, 4.4)], 1.3, WOOD)
    t.poly(box(12.4, 3.9, 2.6, 1.4, 40), STEEL)


def i_cannon(t):
    t.poly([(1.8, 6.6), (11.6, 4.6), (12.4, 8.6), (2.4, 9.4)], STEEL_D)
    t.poly([(11.2, 4.2), (12.6, 3.9), (13.6, 8.8), (12.2, 9.1)], STEEL)
    t.rect(3.6, 9.4, 11, 12, WOOD)
    t.ell(8.6, 12, 2.2, 2.2, WOOD_D)
    t.ell(8.6, 12, 0.8, 0.8, GOLD, ink=False)


def i_armor(t):
    pts = [(3, 2.6), (13, 2.6), (13, 7.6)] + quad((13, 7.6), (12.4, 12), (8, 14.2)) + quad((8, 14.2), (3.6, 12), (3, 7.6))
    t.poly(pts, STEEL)
    t.line([(8, 3.4), (8, 13)], 0.8, STEEL_L, ink=False)
    t.line([(3.8, 6.8), (12.2, 6.8)], 0.8, STEEL_L, ink=False)
    for x, y in ((5, 4.4), (11, 4.4), (5.4, 9.6), (10.6, 9.6)):
        t.ell(x, y, 0.6, 0.6, STEEL_D, ink=False)


def i_sail(t):
    t.line([(8, 1.8), (8, 14.2)], 1.0, WOOD)
    t.poly([(3, 3.6), (13, 3.6)] + quad((13, 3.6), (13.6, 8.4), (12, 12.2)) + [(4, 12.2)] + quad((4, 12.2), (2.4, 8.4), (3, 3.6)), SAIL)
    t.line([(2.4, 3.3), (13.6, 3.3)], 1.1, WOOD)
    t.line([(5.4, 4.4), (5.6, 11.4)], 0.5, SAIL_S, ink=False)
    t.line([(10.6, 4.4), (10.4, 11.4)], 0.5, SAIL_S, ink=False)


def i_figurehead(t):
    t.poly([(1.6, 10.4), (6.6, 10.2), (6.8, 14.2), (1.6, 14.2)], WOOD)
    t.poly([(6.4, 9.6), (2, 5), (3.2, 10.6)], GOLD_D)
    t.line(quad((5, 13.4), (7, 8.4), (10.6, 6.2)), 2.4, GOLD)
    t.ell(11.4, 4.9, 2.1, 2.1, GOLD)
    t.ell(12, 4.6, 0.5, 0.5, INK, ink=False)


def i_peddler(t):
    t.line([(2.6, 13.6), (12.4, 3.4)], 1.1, WOOD_D)
    t.ell(10.2, 6.8, 3.7, 3.5, RED)
    t.poly([(6.6, 8.6), (8.6, 8.2), (8, 10.4)], RED_D)
    t.line([(8.4, 5.4), (11.6, 8.6)], 0.6, RED_D, ink=False)


def i_memo(t):
    t.rect(3, 2.2, 12, 13.8, BLUE, 1.0)
    t.rect(4.6, 3.8, 10.4, 12.2, PAPER, ink=False)
    for y in (5.6, 7.6, 9.6):
        t.line([(5.6, y), (9.4, y)], 0.6, STEEL, ink=False)
    t.line([(9.2, 13.2), (13.6, 6.6)], 1.5, GOLD)
    t.poly([(8.4, 14.4), (8.6, 12.6), (9.9, 13.4)], INK, ink=False)


def i_maid(t):
    t.poly([(2.2, 14.2), (2.8, 10.8), (5.2, 9.3), (8.8, 9.3), (11, 10.6), (11.6, 14.2)], RED)
    t.ell(7, 5.6, 3.5, 3.9, GOLD_D)
    t.ell(7, 6.1, 2.4, 2.4, SKIN, ink=False)
    t.rect(10.6, 8.6, 14, 13, GOLD, 0.5)
    t.rect(10.6, 8.6, 14, 9.8, WHITE, 0.5, ink=False)


def i_library(t):
    t.rect(3, 2.4, 13, 13.6, RED, 1.0)
    t.rect(11, 3.2, 12.4, 12.8, PAPER, ink=False)
    t.line([(4.8, 2.6), (4.8, 13.4)], 0.6, RED_D, ink=False)
    t.ell(7.9, 7, 1.7, 1.7, GOLD, ink=False)


def i_translator(t):
    t.poly([(3.6, 8), (6.4, 8), (3.4, 11)], BLUE)
    t.rect(1.8, 2.2, 10.6, 8.6, BLUE, 2.0)
    t.poly([(3.6, 8.2), (6.2, 8.2), (3.8, 10.2)], BLUE, ink=False)
    t.poly([(10.4, 12.4), (12.8, 12.4), (13, 14.6)], WHITE)
    t.rect(6.2, 7.4, 14.2, 12.8, WHITE, 2.0)
    t.poly([(10.6, 12.6), (12.6, 12.6), (12.7, 13.9)], WHITE, ink=False)
    for x in (4.2, 6.2, 8.2):
        t.ell(x, 5.4, 0.6, 0.6, WHITE, ink=False)
    t.line([(8, 10.1), (12.4, 10.1)], 0.7, STEEL, ink=False)


def i_trader(t):
    t.poly([(5.2, 3.6), (10.8, 3.6), (10, 6.4), (6, 6.4)], WOOD_L)
    t.ell(8, 10, 4.9, 4.3, WOOD_L)
    t.line([(5.8, 6.3), (10.2, 6.3)], 0.8, RED)
    t.ell(8, 10.2, 1.9, 1.9, GOLD)


def i_staff(t):
    t.arc(10.6, 9.2, 2.6, 2.6, -80, 80, 1.1, STEEL_L)
    t.rect(3.6, 5.2, 10.6, 13.6, GOLD, 1.0)
    for x, r in ((4.8, 1.7), (7.1, 2.0), (9.4, 1.7)):
        t.ell(x, 4.7, r, r, WHITE)
    for x, r in ((4.8, 1.7), (7.1, 2.0), (9.4, 1.7)):
        t.ell(x, 4.7, r, r, WHITE, ink=False)
    t.line([(5.6, 7.6), (5.6, 12)], 0.7, WHITE, ink=False)


def i_adjutant(t):
    t.poly([(1.8, 11.2)] + quad((1.8, 11.2), (3, 5), (8, 3.8)) + quad((8, 3.8), (13, 5), (14.2, 11.2)) + [(8, 12.8)], NAVY)
    t.line(quad((2.8, 10.8), (8, 8.6), (13.2, 10.8)), 0.9, GOLD, ink=False)
    t.ell(8, 6.4, 1.3, 1.3, GOLD, ink=False)


# ---------------------------------------------------------------------------
# 단추
# ---------------------------------------------------------------------------
def i_record(t):
    for x, y in ((2.8, 13.2), (4.6, 10.6), (7, 8.8)):
        t.ell(x, y, 0.9, 0.9, BLUE)
    t.ell(10.8, 5.4, 3.3, 3.3, RED)
    t.ell(9.8, 4.4, 0.9, 0.9, (255, 170, 160, 255), ink=False)


def i_share(t):
    t.arc(3.8, 12.2, 8.6, 8.6, -90, 0, 1.6, ORANGE)
    t.arc(3.8, 12.2, 5, 5, -90, 0, 1.6, ORANGE)
    t.ell(3.8, 12.2, 1.7, 1.7, ORANGE)


def i_pin(t, color=RED, dot=None):
    t.line([(8, 9), (8, 14.2)], 0.8, STEEL)
    t.ell(8, 6, 3.7, 3.7, color)
    t.ell(6.8, 4.8, 1.0, 1.0, dot or (255, 255, 255, 140), ink=False)


def i_eye(t):
    pts = quad((1.6, 8), (8, 1.6), (14.4, 8)) + quad((14.4, 8), (8, 14.4), (1.6, 8))
    t.poly(pts, WHITE)
    t.ell(8, 8, 2.8, 2.8, BLUE)
    t.ell(8, 8, 1.2, 1.2, INK, ink=False)
    t.ell(7, 7, 0.6, 0.6, WHITE, ink=False)


def bubble(t):
    t.poly([(4.4, 10.2), (8.2, 10.2), (4.4, 14.4)], WHITE)
    t.rect(1.8, 1.8, 14.2, 10.8, WHITE, 2.6)
    t.poly([(4.7, 10.4), (7.4, 10.4), (4.9, 13.2)], WHITE, ink=False)


def i_bubble1(t):
    bubble(t)
    t.line([(6.8, 5), (8.4, 3.8), (8.4, 9)], 1.2, INK, ink=False)


def i_bubble5(t):
    bubble(t)
    digit(t, 5, 5.6, 3.2, 0.72, 1.1)


def i_alert(t):
    bubble(t)
    t.line([(8, 3.6), (8, 6.8)], 1.5, RED, ink=False)
    t.ell(8, 8.9, 0.85, 0.85, RED, ink=False)


def i_myship(t):
    i_ship(t, BLUE, RED)


def i_heading(t):
    t.line([(6.4, 9.6), (11.6, 4.4)], 1.2, RED)
    t.poly([(13.6, 2.4), (13, 6.4), (9.6, 3)], RED)
    t.poly([(1.8, 10.6), (8.4, 10.6), (7.2, 13.8), (3, 13.8)], WOOD)


def i_globe(t):
    t.ell(8, 8, 6, 6, BLUE_L)
    t.ell(6, 6.2, 2.2, 1.8, GREEN, ink=False)
    t.ell(10.4, 10, 2.4, 2.0, GREEN, ink=False)
    t.ell(5.4, 10.6, 1.1, 1.0, GREEN, ink=False)
    t.arc(8, 8, 2.6, 6, 0, 360, 0.5, WHITE, ink=False)
    t.line([(2.2, 8), (13.8, 8)], 0.5, WHITE, ink=False)


def i_skull(t):
    t.rect(5.4, 9.4, 10.6, 13.6, BONE, 1.0)
    t.ell(8, 7, 5.2, 4.7, BONE)
    t.rect(5.6, 9.4, 10.4, 12, BONE, ink=False)
    t.ell(5.9, 7.4, 1.5, 1.5, INK, ink=False)
    t.ell(10.1, 7.4, 1.5, 1.5, INK, ink=False)
    t.poly([(8, 9), (7.3, 10.4), (8.7, 10.4)], INK, ink=False)
    for x in (7, 9):
        t.line([(x, 11.6), (x, 13.4)], 0.5, INK, ink=False)


def i_camera(t):
    t.rect(5.6, 3.2, 9.8, 6, STEEL_D, 0.6)
    t.rect(2, 5, 14, 12.8, STEEL_D, 1.4)
    t.ell(8, 8.9, 2.9, 2.9, WHITE)
    t.ell(8, 8.9, 1.7, 1.7, BLUE, ink=False)
    t.rect(11.2, 6.2, 12.8, 7.2, GOLD, ink=False)


def i_routes(t):
    pts = [(2.8, 12.6), (6, 6.4), (10, 9.8), (13.2, 3.6)]
    t.line(pts, 1.1, GOLD)
    for x, y in pts:
        t.ell(x, y, 1.5, 1.5, RED)


def i_mapview(t):
    pts = [(1.8, 3.6), (6.2, 2.2), (10.8, 3.6), (15.2, 2.2), (15.2, 12.8), (10.8, 14.2), (6.2, 12.8), (1.8, 14.2)]
    t.poly(pts, PAPER)
    t.line([(6.2, 2.6), (6.2, 12.6)], 0.5, STONE_S, ink=False)
    t.line([(10.8, 3.8), (10.8, 14)], 0.5, STONE_S, ink=False)
    t.ell(4, 7, 1.2, 1.6, GREEN, ink=False)
    t.line([(12.6, 12), (15.4, 15)], 1.4, WOOD)
    t.ell(10.4, 9.8, 3.3, 3.3, GLASS)


def i_webopen(t):
    i_globe(t)
    t.line([(10, 6), (13.8, 2.2)], 1.1, WHITE)
    t.poly([(14.8, 1.2), (14.6, 5), (11, 1.4)], WHITE)


def i_find(t):
    t.line([(10.4, 10.4), (13.8, 13.8)], 2.0, WOOD)
    t.ell(6.9, 6.9, 4.7, 4.7, STEEL_D, ink=False)
    t.ell(6.9, 6.9, 5.25, 5.25, INK, ink=False)
    t.ell(6.9, 6.9, 4.7, 4.7, STEEL, ink=False)
    t.ell(6.9, 6.9, 3.5, 3.5, GLASS, ink=False)
    t.arc(6.9, 6.9, 2.3, 2.3, 190, 260, 0.7, WHITE, ink=False)


# ---------------------------------------------------------------------------
# 메모, 재해
# ---------------------------------------------------------------------------
def i_shark(t):
    t.poly([(4.6, 11.4)] + quad((4.6, 11.4), (7, 5), (10.2, 2.4)) + quad((10.2, 2.4), (10.4, 7), (12.2, 11.4)), STEEL)
    t.line([(2.2, 12.6), (4.2, 11.6), (6.2, 12.6), (8.2, 11.6), (10.2, 12.6), (12.2, 11.6), (13.8, 12.6)], 1.4, BLUE)


def i_fire(t):
    pts = [(8, 1.8), (11.2, 6), (12.6, 9.6), (11.4, 12.8), (8, 14.2), (4.6, 12.8), (3.4, 9.6), (5, 6.4), (6.4, 8), (6.8, 4.6)]
    t.poly(pts, (236, 88, 40, 255))
    t.poly([(8, 7), (10, 10.4), (9.2, 13), (8, 13.4), (6.8, 13), (6, 10.6)], GOLD, ink=False)


def i_seaweed(t):
    for pts in ([(5, 14), (4, 11), (5.6, 8), (4.4, 5), (5.4, 2.6)],
                [(8, 14), (9, 10.6), (7.4, 7.4), (8.8, 4)],
                [(11.2, 14), (12, 11.4), (10.8, 9), (12, 6.4)]):
        t.line(pts, 1.5, GREEN)


def i_compass(t):
    t.ell(8, 8, 6, 6, GOLD_D)
    t.ell(8, 8, 4.7, 4.7, PAPER, ink=False)
    t.poly(rot([(8, 3.6), (9.4, 8), (6.6, 8)], 8, 8, 35), RED, ink=False)
    t.poly(rot([(8, 12.4), (9.4, 8), (6.6, 8)], 8, 8, 35), STEEL_D, ink=False)
    t.ell(8, 8, 0.8, 0.8, INK, ink=False)


def i_siren(t):
    t.poly([(7.4, 2.6), (12.6, 4.6), (12.6, 7.8), (7.4, 5.8)], PURPLE)
    t.line([(7.5, 3.2), (7.5, 11.4)], 1.2, PURPLE)
    t.ell(5.8, 11.6, 2.5, 2.0, PURPLE)


def i_hook(t):
    pts = [(9.8, 3.4), (9.8, 9.6)] + quad((9.8, 9.6), (9.6, 13), (7, 13)) + quad((7, 13), (4.6, 12.6), (4.8, 9.4))
    t.line(pts, 1.4, STEEL_L)
    t.poly([(3.6, 9.8), (4.8, 8), (6, 9.9)], STEEL_L)
    t.ell(9.8, 2.9, 1.2, 1.2, STEEL_L)
    t.ell(9.8, 2.9, 0.45, 0.45, INK, ink=False)


def i_sunfish(t):
    t.poly([(7.4, 4.8), (9.4, 1.8), (10.8, 5)], STEEL)
    t.poly([(7.4, 11.2), (9.4, 14.2), (10.8, 11)], STEEL)
    t.ell(8.2, 8, 4.9, 4.1, (160, 182, 204, 255))
    t.line([(12, 5.6), (12.8, 8), (12, 10.4)], 0.9, STEEL, ink=False)
    t.ell(5.8, 7.2, 0.8, 0.8, INK, ink=False)
    t.line([(3.6, 8.9), (4.8, 9.1)], 0.5, INK, ink=False)


def i_mappin(color, dot):
    def f(t):
        t.poly([(4.6, 8.4), (11.4, 8.4), (8, 14.2)], color)
        t.ell(8, 6.2, 4.3, 4.3, color)
        t.poly([(4.9, 8.2), (11.1, 8.2), (8, 13.4)], color, ink=False)
        t.ell(8, 6.2, 1.6, 1.6, dot, ink=False)
    return f


def i_goal(t):
    # 15×15. 깃대의 아래 끝이 (8, 13)
    t.line([(7.6, 1.8), (7.6, 13.2)], 0.9, WOOD_D)
    t.poly([(8.2, 1.9), (13.4, 4.4), (8.2, 7)], BLUE)
    t.ell(7.6, 13, 1.1, 0.7, WOOD_D, ink=False)


def i_storm(t):
    pts = ([(2, 13.4), (2, 9.4)] + quad((2, 9.4), (4.6, 3.2), (10, 3)) + quad((10, 3), (13.4, 3.6), (13.6, 7.4))
           + quad((13.6, 7.4), (11.6, 5.6), (9.8, 7.4)) + quad((9.8, 7.4), (9.4, 10.6), (14, 13.4)))
    t.poly(pts, BLUE)
    t.line(quad((3.4, 12.4), (4.6, 6.4), (9.4, 4.6)), 0.7, BLUE_L, ink=False)
    for x, y, r in ((12.4, 4.4, 0.9), (13.6, 6, 0.7), (11, 3.2, 0.7)):
        t.ell(x, y, r, r, WHITE, ink=False)


def snowflake(t, cx, cy, r, w, color, ink=True):
    for a in (90, 30, 150):
        p = rot([(cx - r, cy), (cx + r, cy)], cx, cy, a)
        t.line(p, w, color, ink)
    for a in range(0, 360, 60):
        base = [(cx + r * 0.62, cy), (cx + r * 0.92, cy - r * 0.3)]
        t.line(rot(base, cx, cy, a + 90), w * 0.8, color, ink)
        base = [(cx + r * 0.62, cy), (cx + r * 0.92, cy + r * 0.3)]
        t.line(rot(base, cx, cy, a + 90), w * 0.8, color, ink)
    if ink:
        snowflake(t, cx, cy, r, w, color, False)


def i_snow(t):
    snowflake(t, 8, 8, 5.6, 1.1, (150, 214, 255, 255))


def i_rat(t):
    t.line(quad((12.2, 10.8), (14.6, 9.4), (13.2, 5.6)), 0.7, (232, 160, 160, 255))
    t.ell(8.6, 10, 4.5, 3.1, STEEL)
    t.ell(5.4, 7.2, 1.4, 1.4, (232, 160, 160, 255))
    t.poly([(1.6, 10.6), (5, 7.6), (6.4, 11.6)], STEEL)
    t.ell(4.4, 9.6, 0.55, 0.55, INK, ink=False)


def i_monster(t):
    t.line(quad((4.4, 13.4), (3.4, 5.4), (8.4, 4)) + quad((8.4, 4), (12.6, 3.6), (12, 7.6)), 2.5, PURPLE)
    for x, y in ((5, 10.4), (5.6, 7.4), (8, 5.6)):
        t.ell(x, y, 0.6, 0.6, (226, 190, 250, 255), ink=False)
    t.line([(1.8, 13.4), (4, 12.4), (6.2, 13.4), (8.4, 12.4), (10.6, 13.4), (12.8, 12.4), (14.2, 13.2)], 1.3, BLUE)


def i_battle(t):
    for sx in (1, -1):
        def m(p):
            return [((8 + (x - 8) * sx), y) for x, y in p]
        t.line(m([(3, 2.6), (11.4, 11)]), 1.3, STEEL_L)
        t.line(m([(9.6, 12.6), (12.8, 9.4)]), 1.1, GOLD)
        t.line(m([(11.8, 11.4), (13.4, 13)]), 1.3, WOOD)


def i_treasure(t):
    t.rect(2.6, 3.8, 13.4, 9.4, WOOD_L, 2.6)
    t.rect(2.6, 8, 13.4, 13.6, WOOD)
    for x in (4.8, 11.2):
        t.line([(x, 4.4), (x, 13.2)], 0.9, GOLD, ink=False)
    t.line([(2.8, 8), (13.2, 8)], 0.6, INK, ink=False)
    t.ell(8, 8.4, 1.4, 1.4, GOLD)


def i_sun(t):
    for a in range(0, 360, 45):
        t.line(rot([(8, 1.6), (8, 3.2)], 8, 8, a), 1.0, GOLD)
    t.ell(8, 8, 3.4, 3.4, GOLD)


# ---------------------------------------------------------------------------
# 숫자 (6×9 로 짠다)
# ---------------------------------------------------------------------------
DIGITS = {
    1: [[(1.8, 2.6), (3.3, 1.1), (3.3, 7.9)]],
    2: [[(1.2, 2.7), (1.8, 1.4), (3, 1.1), (4.3, 1.5), (4.8, 2.8), (4.2, 4.2), (1.2, 7.9), (4.9, 7.9)]],
    3: [[(1.3, 1.9), (2.8, 1.1), (4.3, 1.5), (4.7, 2.8), (4, 3.9), (2.6, 4.3)],
        [(2.6, 4.3), (4.1, 4.8), (4.8, 6), (4.3, 7.4), (2.9, 7.9), (1.2, 7.2)]],
    4: [[(3.9, 7.9), (3.9, 1.1), (1.1, 5.8), (4.9, 5.8)]],
    5: [[(4.6, 1.1), (1.6, 1.1), (1.3, 4.2), (2.9, 3.7), (4.3, 4.2), (4.8, 5.6), (4.3, 7.2), (2.9, 7.9), (1.2, 7.3)]],
    6: [[(4.4, 1.3), (3, 1.1), (1.7, 2.2), (1.2, 4.5), (1.3, 6.4), (2.2, 7.6), (3.2, 7.9), (4.3, 7.3), (4.8, 6),
         (4.3, 4.7), (3.1, 4.2), (1.9, 4.6), (1.3, 5.6)]],
    7: [[(1.1, 1.1), (4.9, 1.1), (2.6, 7.9)]],
}
DIGITS[0] = [arc_pts(3, 4.5, 1.9, 3.4, 0, 360)]
DIGITS[8] = [arc_pts(3, 2.75, 1.5, 1.65, 0, 360), arc_pts(3, 6.1, 1.8, 1.8, 0, 360)]
DIGITS[9] = [[(6 - x, 9 - y) for x, y in DIGITS[6][0]]]


def digit(t, n, ox=0, oy=0, k=1.0, w=1.3, color=INK):
    for stroke in DIGITS[n]:
        t.line([(ox + x * k, oy + y * k) for x, y in stroke], w, color, ink=False)


# ---------------------------------------------------------------------------
# 깃발과 풍경 (24×16, 칸을 꽉 채운다)
# ---------------------------------------------------------------------------
def flag(fn):
    t = T(24, 16)
    fn(t)
    art = t.im
    mask = Image.new('L', art.size, 0)
    d = ImageDraw.Draw(mask)
    e = 0.75 * PX
    d.rounded_rectangle([e, e, art.width - e, art.height - e], radius=0.9 * PX, fill=255)
    out = Image.new('RGBA', art.size, CLEAR)
    ImageDraw.Draw(out).rounded_rectangle([0, 0, art.width - 1, art.height - 1], radius=1.5 * PX, fill=INK)
    out.paste(art, (0, 0), mask)
    return shrink(out)


def F(t, *a, **k):
    k['ink'] = False
    return a, k


def f_farm(t):
    t.rect(0, 0, 24, 16, (140, 200, 242, 255), ink=False)
    t.ell(19, 4.4, 2.0, 2.0, GOLD, ink=False)
    t.poly([(0, 8.4), (24, 7), (24, 16), (0, 16)], (120, 188, 84, 255), ink=False)
    for x in range(-6, 26, 4):
        t.line([(x + 5, 8), (x, 16)], 0.7, GREEN_D, ink=False)
    t.rect(4, 4.8, 8.6, 8.6, RED, ink=False)
    t.poly([(3.2, 5), (6.3, 2.6), (9.4, 5)], WOOD_D, ink=False)


def f_field(t):
    t.rect(0, 0, 24, 16, (196, 210, 238, 255), ink=False)
    t.poly([(0, 12), (6, 4), (10, 8.6), (15.4, 2.8), (24, 12)], (156, 114, 84, 255), ink=False)
    t.poly([(4.4, 6.2), (6, 4), (7.6, 5.8), (6, 6.6)], WHITE, ink=False)
    t.poly([(13.4, 5), (15.4, 2.8), (17.6, 5), (15.4, 5.8)], WHITE, ink=False)
    t.rect(0, 11.4, 24, 16, (206, 176, 116, 255), ink=False)


def f_sea(t):
    t.rect(0, 0, 24, 16, (176, 218, 246, 255), ink=False)
    t.rect(0, 6, 24, 16, (38, 98, 172, 255), ink=False)
    for x, y in ((3, 9), (12, 8.6), (7.6, 12.4), (16.4, 12)):
        t.line([(x, y), (x + 1.6, y - 1), (x + 3.2, y), (x + 4.8, y - 1)], 0.8, WHITE, ink=False)


def f_shore(t):
    t.rect(0, 0, 24, 16, (176, 218, 246, 255), ink=False)
    t.rect(0, 11, 24, 16, (38, 98, 172, 255), ink=False)
    t.poly([(0, 9.6), (24, 8.4), (24, 12), (14, 13.4), (0, 12.4)], (236, 216, 152, 255), ink=False)
    for x, y, r in ((4, 6.4, 3.4), (9.6, 5.4, 4), (15.4, 6.2, 3.6), (20.6, 6.6, 3.2)):
        t.ell(x, y, r, r * 0.9, GREEN_D if int(x) % 2 else GREEN, ink=False)


def f_blank(t):
    t.rect(0, 0, 24, 16, (250, 250, 250, 255), ink=False)
    t.rect(1.8, 1.8, 22.2, 14.2, (226, 228, 232, 255), ink=False)
    t.rect(2.6, 2.6, 21.4, 13.4, (250, 250, 250, 255), ink=False)


def f_england(t):
    t.rect(0, 0, 24, 16, WHITE, ink=False)
    t.rect(10.2, 0, 13.8, 16, (214, 40, 40, 255), ink=False)
    t.rect(0, 6.2, 24, 9.8, (214, 40, 40, 255), ink=False)


def f_spain(t):
    t.rect(0, 0, 24, 5.4, (214, 40, 40, 255), ink=False)
    t.rect(0, 5.4, 24, 10.6, WHITE, ink=False)
    t.rect(0, 10.6, 24, 16, GOLD, ink=False)
    t.ell(12, 8, 2.9, 3.2, GOLD_D, ink=False)
    t.ell(12, 8, 2.0, 2.3, (190, 40, 40, 255), ink=False)


def f_portugal(t):
    t.rect(0, 0, 24, 16, (30, 70, 180, 255), ink=False)
    t.rect(0, 0, 8.6, 16, (206, 40, 40, 255), ink=False)
    t.poly([(5.8, 4.2), (11.4, 4.2), (11.4, 9)] + quad((11.4, 9), (11, 11.6), (8.6, 12.4)) + quad((8.6, 12.4), (6.2, 11.6), (5.8, 9)), GOLD, ink=False)
    t.rect(7.4, 5.8, 9.8, 9.6, (30, 70, 180, 255), ink=False)
    t.ell(8.6, 7.7, 0.7, 0.7, WHITE, ink=False)


def f_netherlands(t):
    t.rect(0, 0, 24, 5.4, (244, 140, 30, 255), ink=False)
    t.rect(0, 5.4, 24, 10.6, WHITE, ink=False)
    t.rect(0, 10.6, 24, 16, (30, 70, 190, 255), ink=False)


def f_france(t):
    t.rect(0, 0, 24, 16, (26, 44, 120, 255), ink=False)
    t.rect(10.4, 0, 13.6, 16, WHITE, ink=False)
    t.rect(0, 6.4, 24, 9.6, WHITE, ink=False)
    t.poly([(12, 4.6), (15, 8), (12, 11.4), (9, 8)], GOLD, ink=False)
    t.poly([(12, 5.8), (13.9, 8), (12, 10.2), (10.1, 8)], (26, 44, 120, 255), ink=False)


def f_venice(t):
    t.rect(0, 0, 24, 16, (196, 36, 36, 255), ink=False)
    t.rect(1.6, 1.6, 22.4, 14.4, GOLD, ink=False)
    t.rect(2.4, 2.4, 21.6, 13.6, (196, 36, 36, 255), ink=False)
    # 날개 달린 사자
    t.poly([(8.6, 8), (11.6, 3.4), (13.6, 8)], GOLD_D, ink=False)
    t.ell(11.4, 9, 4.6, 2.2, GOLD, ink=False)
    t.ell(16.6, 7, 2.3, 2.3, GOLD, ink=False)
    for x in (8, 10.4, 13, 15):
        t.rect(x - 0.5, 9.6, x + 0.5, 12.6, GOLD, ink=False)
    t.line(quad((7, 8.6), (4.4, 7.4), (5, 4.8)), 0.8, GOLD, ink=False)


# 일곱 나라가 아닌 특수 국가(동맹항이 되지 않는 본거지)와 해적섬
def f_genoa(t):
    # 짙은 자주 바탕, 가운데에 붉은 십자의 흰 방패, 양옆에 금빛 그리핀(게임의 제노바 국기와 같은 구성)
    t.rect(0, 0, 24, 16, (104, 22, 26, 255), ink=False)
    for sx in (1, -1):
        def m(p):
            return [(12 + (x - 12) * sx, y) for x, y in p]
        t.poly(m([(3.2, 11.6), (4.2, 6.2), (6.4, 3.6), (8.6, 5.2), (7.6, 7.4), (9, 9.6), (7.4, 12.6), (4.8, 12.8)]), GOLD, ink=False)
        t.poly(m([(4.6, 8.6), (6.2, 6.4), (7, 8.4), (6.2, 10.6)]), GOLD_D, ink=False)
    t.poly([(8.6, 3), (15.4, 3), (15.4, 8.6)] + quad((15.4, 8.6), (15, 11.8), (12, 13.2)) + quad((12, 13.2), (9, 11.8), (8.6, 8.6)), WHITE, ink=False)
    t.rect(11.1, 3, 12.9, 12.8, (206, 30, 34, 255), ink=False)
    t.rect(8.6, 6.4, 15.4, 8.2, (206, 30, 34, 255), ink=False)


def f_russia(t):
    # 흰색·검정·자주 가로 줄에 금빛 쌍두 독수리(게임의 러시아 국기와 같은 구성)
    t.rect(0, 0, 24, 5.4, (250, 240, 226, 255), ink=False)
    t.rect(0, 5.4, 24, 10.6, (20, 20, 24, 255), ink=False)
    t.rect(0, 10.6, 24, 16, (172, 16, 150, 255), ink=False)
    t.ell(12, 8.6, 3.6, 4.2, GOLD, ink=False)
    for sx in (1, -1):
        t.poly([(12 + sx * 2.6, 6.4), (12 + sx * 7.4, 4.2), (12 + sx * 6.4, 9.6), (12 + sx * 3, 10.6)], GOLD, ink=False)
        t.ell(12 + sx * 1.9, 3.6, 1.5, 1.5, GOLD, ink=False)
        t.ell(12 + sx * 1.7, 7.2, 0.7, 0.8, (60, 44, 20, 255), ink=False)
    t.poly([(10.4, 12.2), (13.6, 12.2), (12, 14.6)], GOLD_D, ink=False)


def f_sweden(t):
    # 파란 바탕에 가운데 금 십자, 한가운데 문장, 네 칸에 작은 금 네모(게임의 스웨덴 국기와 같은 구성)
    t.rect(0, 0, 24, 16, (16, 104, 190, 255), ink=False)
    t.rect(10.2, 0, 13.8, 16, GOLD, ink=False)
    t.rect(0, 6.3, 24, 9.7, GOLD, ink=False)
    for x in (4.2, 19.8):
        for y in (2.6, 13.4):
            t.rect(x - 1.3, y - 1.1, x + 1.3, y + 1.1, GOLD, ink=False)
    t.poly([(8.4, 3.6), (15.6, 3.6), (15.6, 9)] + quad((15.6, 9), (15, 12), (12, 13.2)) + quad((12, 13.2), (9, 12), (8.4, 9)), (112, 86, 20, 255), ink=False)
    t.poly([(10, 5.2), (14, 5.2), (14, 9)] + quad((14, 9), (13.6, 10.8), (12, 11.6)) + quad((12, 11.6), (10.4, 10.8), (10, 9)), GOLD_D, ink=False)


def f_pirate(t):
    t.rect(0, 0, 24, 16, (34, 32, 36, 255), ink=False)
    t.line([(6.6, 4), (17.4, 12.6)], 1.3, WHITE, ink=False)
    t.line([(17.4, 4), (6.6, 12.6)], 1.3, WHITE, ink=False)
    t.ell(12, 6.8, 3.4, 3.2, WHITE, ink=False)
    t.rect(10.2, 8.6, 13.8, 11, WHITE, ink=False)
    t.ell(10.6, 6.8, 0.9, 1.0, (34, 32, 36, 255), ink=False)
    t.ell(13.4, 6.8, 0.9, 1.0, (34, 32, 36, 255), ink=False)


def f_ottoman(t):
    t.rect(0, 0, 24, 16, (22, 124, 62, 255), ink=False)
    t.ell(10.6, 8, 4.6, 4.6, WHITE, ink=False)
    t.ell(12.2, 8, 3.7, 3.7, (22, 124, 62, 255), ink=False)
    star = []
    for i in range(10):
        r = 2.2 if i % 2 == 0 else 0.9
        a = math.radians(-90 + i * 36)
        star.append((16.6 + r * math.cos(a), 8 + r * math.sin(a)))
    t.poly(star, WHITE, ink=False)


# ---------------------------------------------------------------------------
# 지도 위의 도시
# ---------------------------------------------------------------------------
ROOF = (214, 70, 52, 255)
ROOF_I = (52, 120, 204, 255)
DOOR = (96, 62, 40, 255)


def m_capital():
    t = T(24, 26)
    t.rect(15.2, 8, 21.4, 23.4, STONE_S)
    t.poly([(14.4, 8.4), (18.3, 1.8), (22.2, 8.4)], ROOF)
    t.rect(17.4, 11, 19.2, 13.8, DOOR, 0.8, ink=False)
    t.rect(2.6, 14.4, 16.6, 23.4, STONE)
    t.poly([(1.6, 14.8), (9.6, 7.6), (17.6, 14.8)], ROOF)
    t.rect(7.9, 17.6, 11.3, 23.4, DOOR, 1.6, ink=False)
    t.rect(7.9, 20, 11.3, 23.4, DOOR, ink=False)
    for x in (4.6, 13.6):
        t.rect(x - 0.8, 17, x + 0.8, 19.4, BLUE_D, ink=False)
    return t.done(0.8)


def m_capital_islam():
    t = T(22, 20)
    for x in (2.9, 19.1):
        t.rect(x - 1.2, 6.4, x + 1.2, 18.4, STONE_S)
        t.poly([(x - 1.7, 6.6), (x, 2), (x + 1.7, 6.6)], ROOF_I)
    t.line([(11, 2.4), (11, 5)], 0.6, GOLD)
    t.ell(11, 10.6, 5.6, 5.4, ROOF_I)
    t.rect(4.6, 10.8, 17.4, 18.4, STONE)
    t.rect(9.4, 13.4, 12.6, 18.4, DOOR, 1.6, ink=False)
    t.rect(9.4, 15.6, 12.6, 18.4, DOOR, ink=False)
    for x in (6.6, 15.4):
        t.rect(x - 0.7, 13.2, x + 0.7, 15.4, BLUE_D, 0.6, ink=False)
    return t.done(0.8)


def m_city(islam=False):
    t = T(14, 16)
    if islam:
        t.line([(7, 2), (7, 4)], 0.5, GOLD)
        t.ell(7, 8.2, 4.3, 4.6, ROOF_I)
        t.rect(2.6, 8.4, 11.4, 14.2, STONE)
        t.rect(5.9, 10.4, 8.1, 14.2, DOOR, 1.1, ink=False)
        t.rect(5.9, 12, 8.1, 14.2, DOOR, ink=False)
    else:
        t.rect(2.6, 8, 11.4, 14.2, STONE)
        t.poly([(1.6, 8.4), (7, 2.2), (12.4, 8.4)], ROOF)
        t.rect(5.9, 10.4, 8.1, 14.2, DOOR, ink=False)
    return t.done(0.75)


def m_town(islam=False):
    t = T(9, 11)
    global O
    keep = O
    O = 0.45
    if islam:
        t.ell(4.5, 5.6, 2.8, 3.0, ROOF_I)
        t.rect(1.8, 5.8, 7.2, 9.4, STONE)
        t.rect(3.8, 7, 5.2, 9.4, DOOR, 0.7, ink=False)
    else:
        t.rect(1.8, 5.6, 7.2, 9.4, STONE)
        t.poly([(1.3, 5.8), (4.5, 1.8), (7.7, 5.8)], ROOF)
        t.rect(3.8, 7, 5.2, 9.4, DOOR, ink=False)
    O = keep
    return t.done(0.5)


def m_symbol(size, color, rank):
    """도시 기호. rank 2 본거지(원 안의 별), 1 조합 도시(겹원), 0 도시(네모)
    상륙지 등이 동그란 점이므로 작은 도시는 네모로 구분한다
    작게 그리면 검은 테두리가 깨져 보이므로 흰 테두리와 옅은 그림자만 쓴다"""
    t = T(size, size)
    c = size / 2.0
    r = (c - 0.4) * 0.9
    SHADOW = (0, 0, 0, 110)
    # 색과 흰 테두리 사이에 같은 색의 진한 띠를 넣는다(m_dot 과 같다). 밝은 땅 위에서 윤곽이 선다
    edge = tuple(int(v * 0.55) for v in color[:3]) + (255,)
    if rank == 0:
        t.rect(c - r, c - r + r * 0.12, c + r, c + r + r * 0.12, SHADOW, r * 0.2, ink=False)
        t.rect(c - r, c - r, c + r, c + r, WHITE, r * 0.18, ink=False)
        e = r * 0.84
        t.rect(c - e, c - e, c + e, c + e, edge, e * 0.18, ink=False)
        q = r * 0.7
        t.rect(c - q, c - q, c + q, c + q, color, q * 0.18, ink=False)
    else:
        t.ell(c, c + r * 0.11, r * 1.08, r * 1.08, SHADOW, ink=False)
        t.ell(c, c, r, r, WHITE, ink=False)
        t.ell(c, c, r * 0.88, r * 0.88, edge, ink=False)
        if rank == 1:
            t.ell(c, c, r * 0.79, r * 0.79, color, ink=False)
            t.ell(c, c, r * 0.42, r * 0.42, WHITE, ink=False)
        else:
            t.ell(c, c, r * 0.8, r * 0.8, color, ink=False)
            pts = []
            for i in range(10):
                rr = r * 0.62 if i % 2 == 0 else r * 0.26
                a = math.radians(-90 + i * 36)
                pts.append((c + rr * math.cos(a), c + rr * math.sin(a)))
            t.poly(pts, WHITE, ink=False)
    return t.done()


def m_dot(size, color, is_circle, ink_w=0.6):
    """상륙지 등 장소의 점. 도시 기호(m_symbol)와 같은 방식: 흰 테두리와 옅은 그림자, 검은 테두리 없음"""
    t = T(size, size)
    c = size / 2.0
    r = (c - 0.3) * 0.92
    # 점은 작아서 색이 넓어야 눈에 띈다. 흰 테두리는 얇게 두고, 색과 흰 테두리 사이에 같은 색의 진한 띠를 넣는다
    # (밝은 땅 위에서는 흰 테두리만으로 윤곽이 서지 않는다)
    e = r * 0.84
    q = r * 0.66
    SHADOW = (0, 0, 0, 110)
    edge = tuple(int(v * 0.55) for v in color[:3]) + (255,)
    if max(color[:3]) - min(color[:3]) < 24:
        edge = (110, 110, 110, 255)         # 흰 점은 회색 띠
    if is_circle:
        t.ell(c, c + r * 0.1, r * 1.08, r * 1.08, SHADOW, ink=False)
        t.ell(c, c, r, r, WHITE, ink=False)
        t.ell(c, c, e, e, edge, ink=False)
        t.ell(c, c, q, q, color, ink=False)
    else:
        t.rect(c - r, c - r + r * 0.1, c + r, c + r + r * 0.1, SHADOW, r * 0.2, ink=False)
        t.rect(c - r, c - r, c + r, c + r, WHITE, r * 0.18, ink=False)
        t.rect(c - e, c - e, c + e, c + e, edge, e * 0.18, ink=False)
        t.rect(c - q, c - q, c + q, c + q, color, q * 0.18, ink=False)
    return t.done()


SHAPES = ('diamond', 'tri_down', 'tri_up', 'star', 'plus', 'x', 'flag', 'pin', 'arch')


def shape_points(kind, c, r):
    """게임 자료의 점 모양. 장소의 점(원)·도시(네모)와 겹치지 않는 모양만 쓴다"""
    def ring(n, start, rr=None):
        pts = []
        for i in range(n):
            a = math.radians(start + i * 360.0 / n)
            k = r if rr is None or i % 2 == 0 else rr
            pts.append((c + k * math.cos(a), c + k * math.sin(a)))
        return pts
    if kind == 'diamond':
        return ring(4, -90)
    if kind == 'tri_down':
        return [(x, y - r * 0.18) for x, y in ring(3, 90)]
    if kind == 'tri_up':
        return [(x, y + r * 0.18) for x, y in ring(3, -90)]
    if kind == 'star':
        return ring(10, -90, r * 0.52)
    if kind == 'x':
        w = r * 0.38
        k = r * 1.05
        plus = [(-w, -k), (w, -k), (w, -w), (k, -w), (k, w), (w, w), (w, k), (-w, k), (-w, w), (-k, w), (-k, -w), (-w, -w)]
        return [(c + (x - y) * 0.7071, c + (x + y) * 0.7071) for x, y in plus]
    if kind == 'flag':
        return [(c + x * r, c + y * r) for x, y in ((-.8, -1), (-.42, -1), (-.42, -.88), (.95, -.38), (-.42, .12), (-.42, 1), (-.8, 1))]
    if kind == 'pin':
        pts = [(c, c + r)]
        for i in range(13):
            a = math.radians(150 + i * 20)
            pts.append((c + r * .82 * math.cos(a), c - r * .22 + r * .82 * math.sin(a)))
        return pts
    if kind == 'arch':
        pts = [(c - r * .8, c + r * .92)]
        for i in range(10):
            a = math.radians(180 + i * 20)
            pts.append((c + r * .8 * math.cos(a), c - r * .12 + r * .8 * math.sin(a)))
        return pts + [(c + r * .8, c + r * .92)]
    w = r * 0.42                                # plus
    return [(c - w, c - r), (c + w, c - r), (c + w, c - w), (c + r, c - w), (c + r, c + w), (c + w, c + w),
            (c + w, c + r), (c - w, c + r), (c - w, c + w), (c - r, c + w), (c - r, c - w), (c - w, c - w)]


def m_shape(size, kind):
    """게임 자료의 점. 흰 그림 하나만 두고 앱이 그 위에 색을 입힌 것을 겹쳐 그린다(game_info.cs)
    흰 테두리 + 회색 띠 + 흰 속. 색을 입히면 띠가 진한 테두리가 된다"""
    t = T(size, size)
    c = size / 2.0
    r = (c - 0.25) * (1.0 if kind in ('diamond', 'star', 'tri_down', 'tri_up', 'x') else 0.92)
    for pts, fill in ((shape_points(kind, c, r), (0, 0, 0, 110)),):
        t.poly([(x, y + r * 0.1) for x, y in pts], fill, ink=False)
    t.poly(shape_points(kind, c, r), WHITE, ink=False)
    t.poly(shape_points(kind, c, r * 0.8), (110, 110, 110, 255), ink=False)
    t.poly(shape_points(kind, c, r * 0.58), WHITE, ink=False)
    return t.done()


def m_check(size):
    """끝낸 것에 붙이는 초록 체크. 흰 테두리를 둘러 어느 바탕에서도 보이게 한다"""
    t = T(size, size)
    c = size / 2.0
    pts = [(c - size * .30, c + size * .02), (c - size * .08, c + size * .24), (c + size * .32, c - size * .24)]
    t.line([(x, y + size * .05) for x, y in pts], size * .36, (0, 0, 0, 90), ink=False)
    t.line(pts, size * .36, WHITE, ink=False)
    t.line(pts, size * .19, (24, 160, 60, 255), ink=False)
    return t.done()


def m_myship():
    global O, SOFT
    SOFT = True
    t = T(12, 11)
    keep = O
    O = 0.5
    t.line([(6, 1.4), (6, 6.6)], 0.5, WOOD_D)
    t.poly([(6.6, 1.7), (10, 5.8), (6.6, 5.8)], WHITE)
    t.poly([(5.4, 2.6), (5.4, 5.8), (2.2, 5.8)], SAIL_S)
    t.poly([(1.6, 6.8), (10.4, 6.8), (9, 9.4), (3, 9.4)], WOOD)
    O = keep
    try:
        return t.done(0.5)
    finally:
        SOFT = False


def m_wind():
    t = T(10, 15)
    edge = (28, 76, 190, 255)
    pts = [(5, 1.6), (8.4, 13), (5, 10.4), (1.6, 13)]
    t.line(pts + [pts[0], pts[1]], 1.3, edge, ink=False)
    t.poly(pts, WHITE, ink=False)
    t.poly([(5, 1.6), (8.4, 13), (5, 10.4)], (176, 208, 255, 255), ink=False)
    return t.done()


def m_memo_wind(deg):
    t = T(12, 12)
    edge = (24, 44, 120, 255)
    pts = rot([(6, 1.6), (9.2, 10.2), (6, 8.2), (2.8, 10.2)], 6, 6, deg)
    t.line(pts + [pts[0], pts[1]], 1.2, edge, ink=False)
    t.poly(pts, (136, 176, 255, 255), ink=False)
    return t.done()


def m_cross():
    t = T(14, 14)
    c = 6.5
    for a in (0, 90, 180, 270):
        p = rot([(c + 2.2, c), (c + 5.6, c)], c, c, a)
        t.line(p, 0.8, WHITE)
    return t.done()


def m_triangle(color, edge):
    t = T(8, 8)
    pts = [(1.7, 1.5), (6.3, 4), (1.7, 6.5)]
    t.line(pts + [pts[0], pts[1]], 1.1, edge, ink=False)
    t.poly(pts, color, ink=False)
    return t.done()


def m_share_city():
    t = T(10, 10)
    t.ell(4.7, 5.0, 3.9, 3.9, (0, 0, 0, 70), ink=False)
    t.ell(4.7, 4.7, 3.6, 3.6, WHITE, ink=False)
    t.ell(4.7, 4.7, 2.3, 2.3, RED, ink=False)
    return t.done()


def m_days_dot():
    t = T(6, 6)
    t.ell(3, 3, 2.6, 2.6, WHITE, ink=False)
    t.ell(3, 3, 1.5, 1.5, INK, ink=False)
    return t.done()


def m_bubble(w, h, body_h, r, tail):
    t = T(w, h)
    cx = tail
    t.poly([(cx - 2.6, body_h - 0.4), (cx + 2.6, body_h - 0.4), (cx, h - 1)], WHITE)
    t.rect(1, 1, w - 1, body_h, WHITE, r)
    t.poly([(cx - 2.1, body_h - 0.6), (cx + 2.1, body_h - 0.6), (cx, h - 1.9)], WHITE, ink=False)
    return t.done()


def m_shadow(w, h):
    t = T(w, h)
    t.ell(w / 2.0, h / 2.0, w / 2.0 - 1.5, h / 2.0 - 2.5, (0, 0, 0, 255), ink=False)
    im = t.done()
    im.putalpha(im.getchannel('A').point(lambda a: int(a * 0.33)))
    return im


def m_glow():
    n = 40 * OUT_SCALE
    im = Image.new('RGBA', (n, n), (255, 255, 255, 0))
    px = im.load()
    c = (n - 1) / 2.0
    for y in range(n):
        for x in range(n):
            r = math.hypot(x - c, y - c) / OUT_SCALE
            v = max(0.0, min(1.0, (19.5 - r) / 11.0))
            v = v * v * (3 - 2 * v)
            px[x, y] = (255, 255, 255, int(255 * v))
    return im


def m_disc():
    t = T(40, 40)
    t.ell(20, 20, 18.6, 18.6, (150, 150, 150, 255), ink=False)
    t.ell(20, 20, 17.9, 17.9, WHITE, ink=False)
    return t.done()


def m_star():
    t = T(40, 40)
    pts = []
    for i in range(10):
        r = 18.4 if i % 2 == 0 else 7.6
        a = math.radians(-90 + i * 36)
        pts.append((20 + r * math.cos(a), 21 + r * math.sin(a)))
    t.line(pts + [pts[0], pts[1]], 1.4, (120, 120, 120, 255), ink=False)
    t.poly(pts, WHITE, ink=False)
    return t.done()


# ---------------------------------------------------------------------------
def icon(fn, w=16, h=16, halo=0.0, design=16, soft=False):
    global SOFT
    SOFT = soft
    try:
        t = T(w, h, design if (w, h) != (design, design) else None)
        fn(t)
        return t.done(halo)
    finally:
        SOFT = False


def build():
    atlas = Image.new('RGBA', (256 * OUT_SCALE, 256 * OUT_SCALE), CLEAR)
    names = []      # (이름, x, y, w, h) 미리보기용

    def put(name, x, y, im):
        atlas.paste(im, (x * OUT_SCALE, y * OUT_SCALE))
        names.append((name, x, y, im.width // OUT_SCALE, im.height // OUT_SCALE))

    # 깃발, 풍경
    flags = [('농장', f_farm), ('2차 필드', f_field), ('해역', f_sea), ('상륙지', f_shore), ('무소속', f_blank),
             ('잉글랜드', f_england), ('에스파니아', f_spain), ('포르투갈', f_portugal), ('네덜란드', f_netherlands),
             ('프랑스', f_france), ('베네치아', f_venice), ('오스만', f_ottoman)]
    for i, (name, fn) in enumerate(flags):
        put(name, 0, i * 16, flag(fn))
    # 특수 국가와 해적섬(왼쪽 줄에 자리가 없어 따로 둔다. icons.cs 의 country_12~15)
    for i, (name, fn) in enumerate([('제노바', f_genoa), ('러시아', f_russia), ('스웨덴', f_sweden), ('해적섬', f_pirate)]):
        put(name, 144 + i * 24, 144, flag(fn))

    # 시설: (이름, 그리기, 색판, 회색판)
    HALO = 0.7
    facilities = [
        ('교역소', i_trade, (24, 16), (24, 0)), ('도구점', i_tool, (40, 16), (40, 0)),
        ('공방', i_workshop, (56, 16), (56, 0)), ('인물', i_person, (72, 16), (72, 0)),
        ('배', i_ship, (88, 16), (88, 0)), ('조선공', i_shipwright, (144, 208), (160, 208)),
        ('대포', i_cannon, (104, 16), (104, 0)), ('추가 장갑', i_armor, (120, 16), (120, 0)),
        ('돛', i_sail, (136, 16), (136, 0)), ('선수상', i_figurehead, (152, 16), (152, 0)),
        ('행상인', i_peddler, (168, 16), (168, 0)), ('메모', i_memo, (184, 16), (184, 0)),
        ('주점 아가씨', i_maid, (24, 48), (24, 32)), ('서고', i_library, (40, 48), (40, 32)),
        ('번역가', i_translator, (200, 16), (200, 0)), ('무역상인', i_trader, (216, 16), (216, 0)),
        ('주점 종업원', i_staff, (144, 128), None), ('부관', i_adjutant, (168, 128), None),
        # 단추
        ('항로 기록', i_record, (56, 48), (56, 32)), ('항로 공유', i_share, (72, 48), (72, 32)),
        ('메모 표시', i_pin, (88, 48), (88, 32)), ('표시', i_eye, (104, 48), (104, 32)),
        ('날짜 말풍선', i_bubble1, (120, 48), (120, 32)), ('재해 알림', i_alert, (136, 48), (136, 32)),
        ('내 배', i_myship, (152, 48), (152, 32)), ('진행 방향선', i_heading, (168, 48), (168, 32)),
        ('@Web', i_globe, (216, 80), (216, 64)), ('위험 해역', i_skull, (232, 64), None),
        ('스크린샷', i_camera, (184, 32), None), ('항로도 목록', i_routes, (184, 48), None),
        ('5일 말풍선', i_bubble5, (200, 48), None), ('웹에서 열기', i_webopen, (168, 168), None),
        ('검색', i_find, (128, 144), None),
    ]
    for name, fn, pos, gray_pos in facilities:
        im = icon(fn, halo=HALO)
        put(name, pos[0], pos[1], im)
        if gray_pos:
            put(name + ' (회색)', gray_pos[0], gray_pos[1], gray(im))
    put('지도에서 보기', 232, 0, icon(i_mapview, 17, 17, HALO, design=17))

    # 지도 위의 도시
    # 도시 기호: 본거지(원 안의 별), 조합 도시(겹원), 도시(네모). 이슬람권은 파란색
    SYM_RED = (226, 60, 48, 255)
    for k, color in enumerate((SYM_RED, BLUE)):
        put('본거지', 232, 160 + k * 24, m_symbol(20, color, 2))
        put('조합 도시', 232, 208 + k * 20, m_symbol(15, color, 1))
        put('도시', 184 + k * 16, 96, m_symbol(11, color, 0))
    CYAN = (0, 224, 240, 255)
    LRED = (244, 60, 60, 255)
    put('상륙지', 240, 96, m_dot(10, CYAN, True, 0.7))
    put('2차 필드', 240, 112, m_dot(10, LRED, True, 0.7))
    put('교외', 240, 128, m_dot(8, CYAN, False, 0.7))
    put('빨간 사각형', 240, 144, m_dot(8, LRED, False, 0.7))
    colors = [[(255, 40, 40), (0, 230, 240), (255, 236, 30)],
              [(240, 50, 220), (40, 90, 240), (255, 160, 20)],
              [(255, 255, 255), (20, 140, 40), (150, 240, 30)]]
    for cx, col in zip((179, 187, 195), colors):
        for i, c in enumerate(col):
            put('표시', cx, 208 + i * 8, m_dot(6, c + (255,), False))
            put('표시', cx, 232 + i * 8, m_dot(6, c + (255,), True))
    # 게임 자료의 점 모양(흰색). icons.cs 의 map_shape_* 와 같은 순서
    for i, kind in enumerate(SHAPES):
        put('모양 ' + kind, 145 + (i % 4) * 8, 232 + (i // 4) * 8, m_shape(6, kind))
    put('체크', 145 + (len(SHAPES) % 4) * 8, 232 + (len(SHAPES) // 4) * 8, m_check(6))
    put('내 배(지도)', 216, 32, m_myship())
    put('풍향', 210, 223, m_wind())
    put('공유 배(도시)', 80, 160, m_share_city())
    put('십자', 24, 144, m_cross())
    put('삼각형', 40, 144, m_triangle((60, 60, 70, 255), WHITE))
    put('삼각형(선택)', 48, 144, m_triangle(ORANGE, INK))

    # 장소 강조
    put('빛', 25, 97, m_glow())
    put('원판', 66, 97, m_disc())
    put('별', 107, 97, m_star())

    # 말풍선, 숫자
    put('재해 말풍선', 152, 96, m_bubble(30, 34, 23.6, 5, 14.5))
    put('말풍선 그림자', 48, 168, m_shadow(30, 18))
    put('날짜 말풍선', 0, 192, m_bubble(18, 20, 14.6, 3, 8.5))
    put('날짜 말풍선(넓음)', 24, 192, m_bubble(26, 20, 14.6, 3, 12.5))
    put('날짜 그림자', 24, 160, m_shadow(23, 15))
    put('날짜 점', 32, 184, m_days_dot())
    for n in range(10):
        t = T(6, 9)
        digit(t, n)
        put(str(n), n * 8, 232, t.done())

    # 메모
    memo = [('상어', i_shark), ('화재', i_fire), ('해초', i_seaweed), ('사이렌', i_siren), ('자기장 이상', i_compass),
            ('어장', i_hook), ('개복치', i_sunfish),
            ('자유 선택 1', i_mappin((50, 50, 58, 255), WHITE)), ('자유 선택 2', i_mappin((250, 250, 250, 255), INK)),
            ('자유 선택 3', i_mappin(ORANGE, WHITE)), ('자유 선택 4', i_mappin(GREEN, WHITE))]
    for i, (name, fn) in enumerate(memo):
        put(name, 24 + i * 16, 64, icon(fn, halo=HALO, soft=True))
    put('목적지', 201, 65, icon(i_goal, 15, 15, HALO, design=15, soft=True))
    for i, (name, fn) in enumerate(memo[:5]):
        put(name + ' (Web)', 88 + i * 16, 168, icon(fn, 14, 14, HALO, soft=True))

    # 항해 중 재해 (말풍선 안)
    accidents = memo[:5] + [('폭풍', i_storm), ('눈보라', i_snow), ('쥐', i_rat), ('괴물', i_monster),
                            ('전투', i_battle), ('좋은 물건', i_treasure)]
    for i, (name, fn) in enumerate(accidents):
        put(name + ' (재해)', 24 + i * 16, 80, icon(fn, 16, 15, soft=True))

    # 풍향 (메모)
    for i, name in enumerate(['북서', '북', '북동', '동', '남동', '남', '남서', '서']):
        put('풍향 ' + name, 64 + i * 16, 192, m_memo_wind(-45 + i * 45))

    # 계절
    t = T(12, 12)
    snowflake(t, 6, 6, 4.4, 0.9, (150, 214, 255, 255))
    put('겨울', 208, 160, t.done())
    put('여름', 208, 176, icon(i_sun, 12, 12))
    return atlas, names


def preview(atlas, names, path):
    cols = 12
    cell_w, cell_h = 150, 150
    rows = (len(names) + cols - 1) // cols
    out = Image.new('RGB', (cols * cell_w, rows * cell_h * 2), (232, 232, 232))
    d = ImageDraw.Draw(out)
    d.rectangle([0, 0, out.width, rows * cell_h], fill=(42, 90, 148))
    for half in range(2):
        for i, (name, x, y, w, h) in enumerate(names):
            im = atlas.crop((x * OUT_SCALE, y * OUT_SCALE, (x + w) * OUT_SCALE, (y + h) * OUT_SCALE))
            px = (i % cols) * cell_w + 8
            py = (i // cols) * cell_h + half * rows * cell_h + 6
            small = im.convert('RGBa').resize((max(1, int(w * 1.5)), max(1, int(h * 1.5))), Image.LANCZOS).convert('RGBA')
            out.paste(small, (px, py), small)
            big = im
            if big.width > 100:
                big = big.resize((100, int(big.height * 100 / big.width)), Image.LANCZOS)
            out.paste(big, (px + 40, py), big)
            d.text((px, py + 122), '%d,%d' % (x, y), fill=(255, 255, 255) if half == 0 else (0, 0, 0))
    out.save(path)


def bitmaps(atlas, folder):
    """대화상자(메모 아이콘 설정, 동맹국 메뉴)가 쓰는 bmp 를 같은 그림으로 만든다"""
    def cell(x, y, w, h):
        return atlas.crop((x * OUT_SCALE, y * OUT_SCALE, (x + w) * OUT_SCALE, (y + h) * OUT_SCALE))

    def save(name, im, size, back):
        out = Image.new('RGBA', size, back)
        k = min(size[0] / im.width, size[1] / im.height)
        im = im.convert('RGBa').resize((int(im.width * k), int(im.height * k)), Image.LANCZOS).convert('RGBA')
        out.alpha_composite(im, ((size[0] - im.width) // 2, (size[1] - im.height) // 2))
        out.convert('RGB').save(os.path.join(folder, name + '.bmp'))

    back = (13, 111, 161, 255)
    for i in range(8):
        save('memo_icon%02d' % i, cell(64 + i * 16, 192, 12, 12), (48, 48), back)
    for i in range(11):
        save('memo_icon%02d' % (10 + i), cell(24 + i * 16, 64, 16, 16), (48, 48), back)
    save('memo_icon21', cell(201, 65, 15, 15), (48, 48), back)
    # 무소속, 잉글랜드 ~ 오스만 투르크
    save('country00', cell(0, 64, 24, 16), (48, 32), WHITE)
    for i in range(7):
        save('country%d' % i, cell(0, 80 + i * 16, 24, 16), (48, 32), WHITE)


def main():
    args = sys.argv[1:]
    preview_path = None
    if '--preview' in args:
        i = args.index('--preview')
        preview_path = args[i + 1]
        del args[i:i + 2]
    bitmap_dir = None
    if '--bitmaps' in args:
        i = args.index('--bitmaps')
        bitmap_dir = args[i + 1]
        del args[i:i + 2]
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    path = args[0] if args else os.path.join(root, 'gvtrademap_cs', 'map', 'gv_pics20.png')
    atlas, names = build()
    atlas.save(path)
    if bitmap_dir:
        bitmaps(atlas, bitmap_dir)
    if preview_path:
        preview(atlas, names, preview_path)
    print('ok', path, atlas.size, len(names))


if __name__ == '__main__':
    main()

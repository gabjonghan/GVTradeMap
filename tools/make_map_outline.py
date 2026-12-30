# -*- coding: utf-8 -*-
"""지도 그림에서 땅의 윤곽선을 따서 map/worldmap_outline.dat 을 만든다.

    python tools/make_map_outline.py [--check <png>]

앱은 이 파일이 있으면 지도 1(worldmap_r.png)을 그림 대신 윤곽선으로 그린다
(library_cs/directx/gv_path.cs, gvtrademap_cs/vector_map.cs). 어느 배율에서도
해안선이 또렷하고, 그림에 그어져 있던 해역 경계선·길은 나오지 않는다
(사용자 결정 2026-12-26: 지금 지도에서 외곽선을 따서 쓴다).

원본은 tools/map_src/worldmap_base.png 뿐이다(2026-12-31 에 worldmap_r.png 를 떼어 둔 것. 지도 1 의 그림을 바꿔도 외곽선이 달라지지 않게). 다른 판의 지도 그림은 쓰지 않는다.

만드는 법
  1. 픽셀을 바다 / 땅(초록, 황토, 하늘, 흰색의 네 색)으로 나눈다. 해안의 어두운 테두리는 땅이다.
  2. 땅과 바다의 경계를 픽셀 변을 따라 닫힌 선으로 만든다. 선의 색은 그 선에 닿은 땅 픽셀 가운데 가장 많은 색이다
     (땅 안의 길·점선이 다른 색으로 읽혀도 따로 나오지 않는다. 호수 같은 구멍도 둘레 땅의 색을 받는다). 지도는 좌우가 이어지므로 x 는 한 바퀴 돌려서 본다
     (이음매에 걸친 땅은 너비를 넘는 좌표로 이어 적는다. 극지방처럼 한 바퀴를 도는 띠는 닫히지 않는다).
  3. 계단을 펴고(변의 가운데 점 + 이동 평균) 점을 줄인다.

파일 형식(little endian)
  "GVOL" int32 판(1) int32 너비 int32 높이 int32 개수
  개수만큼: byte 색(1 초록, 2 황토, 3 하늘, 4 흰색) byte 띠(1 이면 한 바퀴 도는 열린 선) int32 점 수, 점 수만큼 int32 x*64, int32 y*64
"""
import os
import struct
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "tools", "map_src", "worldmap_base.png")
DST = os.path.join(ROOT, "gvtrademap_cs", "map", "worldmap_outline.dat")
LAND = os.path.join(ROOT, "gvtrademap_cs", "map", "worldmap_land.dat")

SEA, GREEN, TAN, SKY, WHITE = 0, 1, 2, 3, 4
SMOOTH = 1          # 이동 평균의 반쪽 너비(점). 2 는 만과 곶이 뭉개져 보였다(사용자 지적 2026-12-27)
TOLERANCE = 0.04    # 점을 줄일 때 허용하는 어긋남(픽셀)
MIN_HOLE = 12.0     # 땅 안의 물(구멍)은 이보다 작으면 버린다(픽셀²)
MIN_AREA = 3.0      # 이보다 작은 조각은 버린다(픽셀²)


def classify(im):
    """픽셀마다 종류를 정한다. 어두운 테두리·길·점선은 둘레의 땅 색을 따른다."""
    w, h = im.size
    px = im.tobytes()
    cls = bytearray(w * h)
    unknown = []
    for i in range(w * h):
        r, g, b = px[i * 3], px[i * 3 + 1], px[i * 3 + 2]
        if r < 90 and b > g + 25 and b > 120:
            c = SEA
        elif r > 215 and g > 215 and b > 215:
            c = WHITE
        elif b > g + 8 and r > 100:
            c = SKY
        elif r > g + 8 and g > b and r > 170:
            c = TAN
        elif g > r + 8 and g > b + 8 and g > 150:
            c = GREEN
        else:
            c = 255
            unknown.append(i)
        cls[i] = c
    # 정하지 못한 픽셀(테두리 등)은 가까운 땅 색으로 채운다. 끝까지 못 정하면 초록
    for _ in range(12):
        if not unknown:
            break
        rest, put = [], []
        for i in unknown:
            x, y = i % w, i // w
            found = 255
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                yy = y + dy
                if yy < 0 or yy >= h:
                    continue
                c = cls[yy * w + (x + dx) % w]
                if c != 255 and c != SEA:
                    found = c
                    break
            if found == 255:
                rest.append(i)
            else:
                put.append((i, found))
        for i, c in put:
            cls[i] = c
        unknown = rest
    for i in unknown:
        cls[i] = GREEN
    return cls


def trace(mask, w, h, cls):
    """mask(0/1)의 경계를 픽셀 변으로 따라간다. 안쪽이 왼쪽에 오도록 돈다.

    돌려주는 것은 (점 목록, 띠 여부). 점은 변의 가운데이고 x 는 이음매를 넘어 이어진다.
    """
    def at(x, y):
        if y < 0:
            y = 0           # 위아래 밖은 가장자리와 같다고 본다(가장자리에 경계를 만들지 않는다)
        elif y >= h:
            y = h - 1
        return mask[y * w + x % w]

    # 변: 시작 꼭짓점 -> 방향들. 방향 0 오른쪽, 1 아래, 2 왼쪽, 3 위
    edges = {}

    kinds = {}      # (꼭짓점, 방향) -> 그 변에 닿은 땅 픽셀의 색

    def add(x, y, d):
        edges.setdefault((x % w, y), []).append(d)
        kinds[(x % w, y, d)] = cls[row + cx]

    for y in range(h):
        row = y * w
        up = row - w if y > 0 else row
        dn = row + w if y < h - 1 else row
        for x in range(w):
            if not mask[row + x]:
                continue
            cx = x
            if y > 0 and not mask[up + x]:
                add(x + 1, y, 2)            # 위쪽 변: 오른쪽에서 왼쪽으로
            if y < h - 1 and not mask[dn + x]:
                add(x, y + 1, 0)            # 아래쪽 변
            if not mask[row + (x - 1) % w]:
                add(x, y, 1)                # 왼쪽 변: 위에서 아래로
            if not mask[row + (x + 1) % w]:
                add(x + 1, y + 1, 3)        # 오른쪽 변: 아래에서 위로
    step = ((1, 0), (0, 1), (-1, 0), (0, -1))
    loops = []
    while edges:
        (sx, sy), ds = next(iter(edges.items()))
        d = ds.pop()
        if not ds:
            del edges[(sx, sy)]
        x, y = sx, sy               # x 는 이음매를 넘어 이어 센다
        pts = []
        count = [0] * 5
        count[kinds[(sx, sy, d)]] += 1
        first = True
        d0 = d
        while True:
            dx, dy = step[d]
            pts.append((x + dx * 0.5, y + dy * 0.5))
            x += dx
            y += dy
            key = (x % w, y)
            if (key == (sx, sy)) and not first and key not in edges:
                break
            ds = edges.get(key)
            if not ds:
                break
            # 대각선으로 맞닿은 곳에서는 왼쪽으로 꺾는 변을 먼저 고른다(땅을 4방향으로만 잇는다)
            nd = None
            for cand in ((d + 3) % 4, d, (d + 1) % 4):
                if cand in ds:
                    nd = cand
                    break
            if nd is None:
                break
            if key == (sx, sy) and nd == d0 and False:
                break
            ds.remove(nd)
            if not ds:
                del edges[key]
            d = nd
            count[kinds[(key[0], key[1], d)]] += 1
            first = False
        is_band = (x != sx)         # 한 바퀴 돌아 제자리(같은 열)로 왔지만 좌표는 너비만큼 어긋난다
        loops.append((pts, is_band, count.index(max(count))))
    return loops


def smooth(pts, closed):
    n = len(pts)
    if n < 5:
        return pts
    out = []
    k = SMOOTH
    for i in range(n):
        sx = sy = 0.0
        cnt = 0
        for j in range(i - k, i + k + 1):
            if closed:
                p = pts[j % n]
                # 띠가 아닌 닫힌 선은 좌표가 이어져 있으므로 그대로 평균한다
            else:
                if j < 0 or j >= n:
                    continue
                p = pts[j]
            sx += p[0]
            sy += p[1]
            cnt += 1
        out.append((sx / cnt, sy / cnt))
    return out


def simplify(pts, tol):
    """Douglas-Peucker. 양 끝은 남긴다."""
    n = len(pts)
    if n < 3:
        return pts
    keep = [False] * n
    keep[0] = keep[-1] = True
    stack = [(0, n - 1)]
    while stack:
        a, b = stack.pop()
        if b <= a + 1:
            continue
        ax, ay = pts[a]
        bx, by = pts[b]
        dx, dy = bx - ax, by - ay
        ln = (dx * dx + dy * dy) ** 0.5
        best, bi = -1.0, -1
        for i in range(a + 1, b):
            px, py = pts[i]
            if ln < 1e-9:
                d = ((px - ax) ** 2 + (py - ay) ** 2) ** 0.5
            else:
                d = abs((px - ax) * dy - (py - ay) * dx) / ln
            if d > best:
                best, bi = d, i
        if best > tol:
            keep[bi] = True
            stack.append((a, bi))
            stack.append((bi, b))
    return [p for p, k in zip(pts, keep) if k]


def area(pts):
    s = 0.0
    n = len(pts)
    for i in range(n):
        x1, y1 = pts[i]
        x2, y2 = pts[(i + 1) % n]
        s += x1 * y2 - x2 * y1
    return abs(s) / 2


def build(cls, w, h):
    mask = bytes(1 if c != SEA else 0 for c in cls)
    out = []
    for pts, is_band, kind in trace(mask, w, h, cls):
        if is_band:
            # 한 바퀴 도는 선. 왼쪽 끝이 맨 앞에 오게 돌려 놓고 한 바퀴 뒤의 첫 점을 붙인다
            xs = [p[0] for p in pts]
            if xs[-1] < xs[0]:
                pts = pts[::-1]
            pts = smooth(pts + [(pts[0][0] + w, pts[0][1])], False)
            pts = simplify(pts, TOLERANCE)
        else:
            if area(pts) < MIN_AREA:
                continue
            # 땅 안의 작은 물 점은 버린다(지도 그림의 운하 표시 등. 수에즈 옆에 점 세 개로 보였다)
            signed = sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts)))
            if signed > 0 and area(pts) < MIN_HOLE:
                continue
            pts = smooth(pts, True)
            # 닫힌 선은 둘로 나눠 줄인다(양 끝이 고정되므로)
            half = len(pts) // 2
            a = simplify(pts[:half + 1], TOLERANCE)
            b = simplify(pts[half:] + [pts[0]], TOLERANCE)
            pts = a[:-1] + b[:-1]
            if len(pts) < 3:
                continue
        out.append((kind, 1 if is_band else 0, pts))
    return out


SEA_LINE = 5        # 해역 구분선(열린 선. 채우지 않는다)
REGIONS = os.path.join(ROOT, "gvtrademap_cs", "map", "worldmap_sea_regions.png")
SEA_MIN = 6         # 이보다 짧은 해역 구분선 토막은 버린다(해역 범위 그림의 픽셀)


def sea_lines(w, h):
    """해역 범위 그림(make_sea_regions.py. 픽셀 값이 해역 번호)에서 해역 사이의 경계를 선으로 딴다.
    지도의 해역 구분선은 가로·세로의 곧은 선이다(사용자 지적 2026-12-27: 구분선은 직선이어야 한다).
    그래서 경계를 가로 토막·세로 토막으로 모아 곧은 선분(점 둘)으로만 내보낸다.
    한 픽셀씩 어긋난 토막은 한 줄로 합치고, 짧은 토막(해안을 따라 생긴 계단)은 버린다.
    땅 위에도 선이 나오지만 앱이 땅을 나중에 칠해 가린다."""
    if not os.path.exists(REGIONS):
        return []
    im = Image.open(REGIONS).convert("L")
    rw, rh = im.size
    px = im.tobytes()

    def runs(vertical):
        """(줄 번호, 시작, 끝) 의 목록. 세로 선이면 줄 번호가 x, 시작·끝이 y"""
        cells = {}
        for y in range(rh):
            row = y * rw
            for x in range(rw):
                v = px[row + x]
                if vertical:
                    if px[row + (x + 1) % rw] != v:
                        cells.setdefault(x + 1, []).append(y)
                elif y + 1 < rh and px[row + rw + x] != v:
                    cells.setdefault(y + 1, []).append(x)
        out = []
        for line, vals in cells.items():
            vals.sort()
            a = b = vals[0]
            for v in vals[1:]:
                if v == b + 1:
                    b = v
                else:
                    out.append((line, a, b + 1))
                    a = b = v
            out.append((line, a, b + 1))
        return out

    def merge(rs):
        """이웃한 줄에서 이어지는 토막을 한 선으로 묶는다"""
        rs.sort()
        parent = list(range(len(rs)))

        def find(i):
            while parent[i] != i:
                parent[i] = parent[parent[i]]
                i = parent[i]
            return i

        by_line = {}
        for i, r in enumerate(rs):
            by_line.setdefault(r[0], []).append(i)
        for i, (line, a, b) in enumerate(rs):
            for j in by_line.get(line + 1, []):
                # 끝이 맞닿거나 한 칸 겹치면 같은 선이 한 픽셀 어긋난 것이다
                if rs[j][1] <= b + 1 and rs[j][2] >= a - 1 and (rs[j][1] >= b - 1 or rs[j][2] <= a + 1):
                    parent[find(i)] = find(j)
        groups = {}
        for i in range(len(rs)):
            groups.setdefault(find(i), []).append(rs[i])
        out = []
        for g in groups.values():
            lines = sorted(set(r[0] for r in g))
            if lines[-1] - lines[0] > 1:
                # 여러 줄에 걸친 것은 비스듬한 계단이다. 긴 토막만 따로 남긴다
                out += [(float(r[0]), r[1], r[2]) for r in g if r[2] - r[1] >= SEA_MIN]
                continue
            lo, hi = min(r[1] for r in g), max(r[2] for r in g)
            if hi - lo < SEA_MIN:
                continue
            weight = {}
            for r in g:
                weight[r[0]] = weight.get(r[0], 0) + r[2] - r[1]
            out.append((float(max(weight, key=lambda k: weight[k])), lo, hi))
        return out

    kx, ky = w / float(rw), h / float(rh)
    out = []
    for x, a, b in merge(runs(True)):
        out.append((SEA_LINE, 1, [(x * kx, a * ky), (x * kx, b * ky)]))
    for y, a, b in merge(runs(False)):
        out.append((SEA_LINE, 1, [(a * kx, y * ky), (b * kx, y * ky)]))
    return out


def arg(name, default):
    return sys.argv[sys.argv.index(name) + 1] if name in sys.argv else default


def main():
    global SMOOTH, TOLERANCE, DST
    SMOOTH = int(arg("--smooth", SMOOTH))
    TOLERANCE = float(arg("--tol", TOLERANCE))
    DST = arg("--out", DST)
    im = Image.open(SRC).convert("RGB")
    w, h = im.size
    print("읽음", w, h)
    cls = classify(im)
    polys = build(cls, w, h)
    for kind in (GREEN, TAN, SKY, WHITE):
        p = [q for q in polys if q[0] == kind]
        print("종류", kind, "선", len(p), "점", sum(len(q[2]) for q in p), "띠", sum(q[1] for q in p))
    # 땅인지 바다인지의 표(지도 그림의 픽셀마다 한 칸 = 측량 좌표 4, 칸마다 1 비트).
    # 앱이 도시 이름을 땅 쪽에 놓는 데와 추천 항로(route_planner)에 쓴다.
    # 2 픽셀에 한 칸이던 것을 추천 항로의 칸이 너무 크다는 사용자 지적(2026-12-27)으로 픽셀마다로 바꿨다
    lw, lh = w, h
    bits = bytearray((lw * lh + 7) // 8)
    for i in range(lw * lh):
        if cls[i] != SEA:
            bits[i >> 3] |= 1 << (i & 7)
    with open(LAND, "wb") as f:
        f.write(b"GVLM")
        f.write(struct.pack("<ii", lw, lh))
        f.write(bytes(bits))
    print("씀", LAND, os.path.getsize(LAND))
    sea = sea_lines(w, h)
    print("해역 구분선", len(sea), "점", sum(len(q[2]) for q in sea))
    polys = polys + sea
    with open(DST, "wb") as f:
        f.write(b"GVOL")
        f.write(struct.pack("<iiii", 1, w, h, len(polys)))
        for kind, band, pts in polys:
            f.write(struct.pack("<BBi", kind, band, len(pts)))
            f.write(struct.pack("<%di" % (len(pts) * 2), *[int(round(v * 64)) for p in pts for v in p]))
    print("씀", DST, os.path.getsize(DST))
    if "--out" not in sys.argv:
        import map_svg
        map_svg.outline()
    if "--check" in sys.argv:
        from PIL import ImageDraw
        path = sys.argv[sys.argv.index("--check") + 1]
        k = 2
        out = Image.new("RGB", (w // k, h // k), (39, 107, 164))
        d = ImageDraw.Draw(out)
        colors = {0: (60, 80, 60), 1: (164, 208, 150), 2: (236, 208, 160), 3: (140, 210, 240), 4: (240, 240, 240)}
        for kind, band, pts in sorted([q for q in polys if q[0] != SEA_LINE], key=lambda q: -area(q[2])):
            for off in (0, -w):
                q = [((x + off) / k, y / k) for x, y in pts]
                if band:
                    d.line(q, fill=(255, 0, 0), width=1)
                else:
                    # 구멍(시계 반대로 도는 선)은 바다색
                    s = sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts)))
                    d.polygon(q, fill=colors[kind] if s < 0 else (39, 107, 164), outline=(60, 80, 60))
        out.save(path)


if __name__ == "__main__":
    main()

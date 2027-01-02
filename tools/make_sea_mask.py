# -*- coding: utf-8 -*-
"""해역의 범위를 도형으로 만든다(해역 변동·늘 안전한 해역을 칠하는 마스크)

    python tools/make_sea_mask.py

읽는 것: map/worldmap_sea_regions.png(픽셀 값이 해역 번호), database/world/sea_regions.xml(번호의 이름).
        둘 다 tools/make_sea_regions.py 가 만든다. 그것을 다시 만들면 이것과 make_map_outline.py 도 다시 돌린다.
만드는 것: map/worldmap_sea_mask.dat
    "GVSM", int32 판(1), int32 너비, int32 높이, int32 해역 수
    해역마다: uint16 이름 길이, 이름(UTF-8), int32 고리 수, 고리마다 int32 점 수, 점마다 int32 x, int32 y
    좌표는 해역 범위 그림의 픽셀이다. 고리는 가로·세로 변으로만 된 닫힌 선이고, 바깥은 시계 방향, 구멍은 반대로 돈다.
    지도 이음매(x = 0)에 걸친 해역은 이음매에서 잘려 있다(앱이 좌우로 한 벌씩 더 그린다).
앱은 지도 1 을 윤곽선으로 그릴 때 해역의 색을 이 도형으로 칠한다(땅은 나중에 칠해 가린다). 사용자 요청 2026-12-27.
"""
import io
import os
import re
import struct

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "gvtrademap_cs", "map", "worldmap_sea_regions.png")
NAMES = os.path.join(ROOT, "gvtrademap_cs", "database", "world", "sea_regions.xml")
DST = os.path.join(ROOT, "gvtrademap_cs", "map", "worldmap_sea_mask.dat")


def main():
    im = Image.open(SRC).convert("L")
    w, h = im.size
    px = im.tobytes()
    xml = io.open(NAMES, encoding="utf-8-sig").read()
    names = {}
    for m in re.finditer(r"<sea\b[^>]*>", xml):
        i = re.search(r'\bid="(\d+)"', m.group(0))
        n = re.search(r'\bname="([^"]*)"', m.group(0))
        if i and n:
            names[int(i.group(1))] = n.group(1)

    # 해역마다 둘레의 변을 모은다(해역을 오른쪽에 두고 도는 방향)
    edges = {}
    for y in range(h):
        row = y * w
        for x in range(w):
            v = px[row + x]
            e = None
            if y == 0 or px[row - w + x] != v:
                e = edges.setdefault(v, {})
                e.setdefault((x, y), []).append((x + 1, y))
            if x == w - 1 or px[row + x + 1] != v:
                e = edges.setdefault(v, {})
                e.setdefault((x + 1, y), []).append((x + 1, y + 1))
            if y == h - 1 or px[row + w + x] != v:
                e = edges.setdefault(v, {})
                e.setdefault((x + 1, y + 1), []).append((x, y + 1))
            if x == 0 or px[row + x - 1] != v:
                e = edges.setdefault(v, {})
                e.setdefault((x, y + 1), []).append((x, y))

    out = []
    for v in sorted(edges):
        if v not in names:
            print("이름 없는 번호", v)
            continue
        e = edges[v]
        loops = []
        while e:
            start = next(iter(e))
            pts = [start]
            cur = start
            while True:
                nxt = e[cur].pop()
                if not e[cur]:
                    del e[cur]
                cur = nxt
                if cur == start:
                    break
                pts.append(cur)
            # 한 줄 위의 점은 뺀다
            q = []
            n = len(pts)
            for i in range(n):
                a, b, c = pts[i - 1], pts[i], pts[(i + 1) % n]
                if (b[0] - a[0]) * (c[1] - b[1]) - (b[1] - a[1]) * (c[0] - b[0]) != 0:
                    q.append(b)
            if len(q) >= 4:
                loops.append(q)
        out.append((names[v], loops))

    with open(DST, "wb") as f:
        f.write(b"GVSM")
        f.write(struct.pack("<iiii", 1, w, h, len(out)))
        for name, loops in out:
            b = name.encode("utf-8")
            f.write(struct.pack("<H", len(b)))
            f.write(b)
            f.write(struct.pack("<i", len(loops)))
            for q in loops:
                f.write(struct.pack("<i", len(q)))
                f.write(struct.pack("<%di" % (len(q) * 2), *[c for p in q for c in p]))
    print("해역", len(out), "고리", sum(len(l) for n, l in out), "점", sum(len(q) for n, l in out for q in l))
    print("씀", DST, os.path.getsize(DST))
    import map_svg
    map_svg.sea_mask()


if __name__ == "__main__":
    main()

# -*- coding: utf-8 -*-
"""앱의 외곽선·해역 마스크(.dat)를 SVG 로도 저장한다. 보거나 다른 프로그램에서 쓰기 위한 것이다.

    python tools/map_svg.py

읽는 것: gvtrademap_cs/map/worldmap_outline.dat, worldmap_sea_mask.dat (앱은 이 두 파일을 읽는다. SVG 는 읽지 않는다)
만드는 것: tools/map_src/worldmap_outline.svg   땅(색마다 한 묶음), 해역 구분선
           tools/map_src/worldmap_sea_mask.svg  해역마다 도형 하나(<title> 이 해역 이름)
make_map_outline.py 와 make_sea_mask.py 가 끝에 부르므로 따로 돌릴 일은 드물다.
"""
import io
import os
import struct
from xml.sax.saxutils import escape

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MAP = os.path.join(ROOT, "gvtrademap_cs", "map")
OUT = os.path.join(ROOT, "tools", "map_src")
LANDS = {1: ("green", "#aadca6"), 2: ("tan", "#ecd0a0"), 3: ("sky", "#8aceec"), 4: ("white", "#f0f0f0")}
SEA_LINE = 5


def num(v):
    return ("%.6f" % v).rstrip("0").rstrip(".") if isinstance(v, float) else str(v)


def path(pts, close):
    return "M" + "L".join(num(x) + " " + num(y) for x, y in pts) + ("Z" if close else "")


def write(name, w, h, body):
    f = os.path.join(OUT, name)
    text = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d">\n%s\n</svg>\n' % (w, h, "\n".join(body))
    io.open(f, "w", encoding="utf-8", newline="\n").write(text)
    print("씀", f, os.path.getsize(f))


def outline():
    b = open(os.path.join(MAP, "worldmap_outline.dat"), "rb").read()
    assert b[:4] == b"GVOL"
    _, w, h, count = struct.unpack_from("<iiii", b, 4)
    at, fills, lines = 20, dict((k, []) for k in LANDS), []
    for _ in range(count):
        kind, band, n = struct.unpack_from("<BBi", b, at)
        v = struct.unpack_from("<%di" % (n * 2), b, at + 6)
        at += 6 + n * 8
        pts = [(v[i] / 64.0, v[i + 1] / 64.0) for i in range(0, n * 2, 2)]
        if kind == SEA_LINE:
            lines.append(path(pts, False))
            continue
        if band:    # 지도를 한 바퀴 도는 띠(극지방)는 지도 끝까지 닫는다
            edge = 0.0 if sum(p[1] for p in pts) / n < h / 2.0 else float(h)
            pts = pts + [(pts[-1][0], edge), (pts[0][0], edge)]
        fills[kind].append(path(pts, True))
    assert at == len(b)
    # 이음매에 걸친 땅은 너비를 넘는 좌표로 적혀 있다. 좌우로 한 벌씩 더 놓는다
    body = ['<rect width="%d" height="%d" fill="#276ba4"/>' % (w, h),
            '<g id="sea_lines" fill="none" stroke="#5692c4"><path d="%s"/></g>' % "".join(lines),
            '<g id="land" fill-rule="nonzero" stroke="#3a4e38" stroke-width="0.6">']
    body += ['<path id="%s" fill="%s" d="%s"/>' % (n, c, "".join(fills[k])) for k, (n, c) in sorted(LANDS.items())]
    body += ["</g>", '<use href="#land" x="-%d"/><use href="#land" x="%d"/>' % (w, w)]
    write("worldmap_outline.svg", w, h, body)


def sea_mask():
    b = open(os.path.join(MAP, "worldmap_sea_mask.dat"), "rb").read()
    assert b[:4] == b"GVSM"
    _, w, h, count = struct.unpack_from("<iiii", b, 4)
    at, body = 20, ['<g fill-rule="evenodd" stroke="#ffffff" stroke-width="0.5">']
    for i in range(count):
        n = struct.unpack_from("<H", b, at)[0]
        name = b[at + 2:at + 2 + n].decode("utf-8")
        loops = struct.unpack_from("<i", b, at + 2 + n)[0]
        at += 6 + n
        d = []
        for _ in range(loops):
            k = struct.unpack_from("<i", b, at)[0]
            v = struct.unpack_from("<%di" % (k * 2), b, at + 4)
            at += 4 + k * 8
            d.append(path(list(zip(v[::2], v[1::2])), True))
        body.append('<path fill="hsl(%d,55%%,%d%%)" d="%s"><title>%s</title></path>' % (i * 137 % 360, 45 + i % 3 * 10, "".join(d), escape(name)))
    assert at == len(b)
    write("worldmap_sea_mask.svg", w, h, body + ["</g>"])


if __name__ == "__main__":
    outline()
    sea_mask()

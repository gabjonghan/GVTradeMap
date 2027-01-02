#!/usr/bin/env python3
"""지도 그림에 있는 것의 이름과 자리(지도 창의 이름, 필드에서 할 일의 자리)를 만든다.

쓰는 법: python tools/make_map_legend.py --write    (옵션이 없으면 결과만 보인다. 다시 돌려도 같다. 뒤에 make_field_steps.py 를 돌린다)

 1. 필드: tools/field_places.tsv(그림에 그려진 유적·건물. 손으로 적는다)를 world/field_objects.xml 의 <place> 로 넣는다.
    조사 지점(<object>)과 달리 게임의 측량 지도에는 나오지 않으므로 깃발과 짝짓지 않는다.
 2. 던전: 층마다의 그림(place/fieldmaps)에서 빨간 네모, 검은 점, 노란 화살표의 자리를 찾아 place/fieldmaps/marks.xml 에 적고,
    index.xml 의 제목 "(1/7)"을 층으로 바꾼다. 조이의 그림 차례는 층, 숨겨진 방이다.
    빨간 네모 = 보물상자(조이에 적힌 로마 지하유적 중계층의 상자 수 4, 5, 3 과 그림의 수가 같다).
    노란 화살표 = 들어온 자리, 검은 점 = 다음으로 가는 자리(둘은 그림의 모양으로 짐작한 것이다. 조이에 설명이 없다).
"""
import os
import re
import sys
import xml.etree.ElementTree as ET
from concurrent.futures import ThreadPoolExecutor

from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
DB = os.path.join(ROOT, "gvtrademap_cs", "database")
MAPS = os.path.join(DB, "place", "fieldmaps")
OBJECTS = os.path.join(DB, "world", "field_objects.xml")
INDEX = os.path.join(MAPS, "index.xml")


def read(path):
    return open(path, encoding="utf-8-sig", newline="").read().replace("\r\n", "\n").rstrip("\n").split("\n")


def blobs(w, h, hit):
    """이어진 점의 묶음: (넓이, x0, y0, x1, y1)"""
    seen, out = set(), []
    for p in hit:
        if p in seen:
            continue
        seen.add(p)
        todo, a = [p], []
        while todo:
            x, y = todo.pop()
            a.append((x, y))
            for q in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if q in hit and q not in seen:
                    seen.add(q)
                    todo.append(q)
        xs, ys = [x for x, _ in a], [y for _, y in a]
        out.append((len(a), min(xs), min(ys), max(xs), max(ys)))
    return out


def find(name):
    im = Image.open(os.path.join(MAPS, name)).convert("RGB")
    w, h = im.size
    px = im.load()
    red, black, yellow = set(), set(), set()
    for y in range(h):
        for x in range(w):
            r, g, b = px[x, y]
            if r > 110 and g < 75 and 22 <= b < 85 and r - g > 70:        # 주황 덩어리의 가장자리는 파랑이 0 이다
                red.add((x, y))
            elif r < 70 and g < 70 and b < 70:
                black.add((x, y))
            elif r > 200 and g > 190 and b < 110:
                yellow.add((x, y))
    # 검은 테두리 선은 빼고 둥근 점만: 사방 2 픽셀이 모두 검은 점만 남긴다
    core = {(x, y) for x, y in black if all((x + i, y + j) in black for i in (-2, 0, 2) for j in (-2, 0, 2))}
    out = []
    for kind, hit, least in (("chest", red, 40), ("next", core, 12), ("start", yellow, 40)):
        for n, x0, y0, x1, y1 in sorted(blobs(w, h, hit), key=lambda b: (b[2], b[1])):
            if n >= least and min(x1 - x0, y1 - y0) >= 4:
                out.append((kind, (x0 + x1) // 2, (y0 + y1) // 2))
    return out


def main():
    write = "--write" in sys.argv
    # 1. 필드의 유적·건물
    places = {}
    for line in open(os.path.join(ROOT, "tools", "field_places.tsv"), encoding="utf-8"):
        a = line.rstrip("\r\n").split("\t")
        if len(a) == 4 and not line.startswith("//"):
            places.setdefault(a[0], []).append(a[1:])
    lines, name, used = [], "", set()
    for l in read(OBJECTS):
        if "<place " in l:
            continue
        m = re.search('<field name="([^"]+)"', l)
        if m:
            name = m.group(1)
        if l.strip() == "</field>" and name in places:
            used.add(name)
            lines += ['    <place name=%s x="%s" y="%s" />' % (dblayout.attr(n), x, y) for n, x, y in places[name]]
        lines.append(l)
    print("필드의 유적·건물", sum(len(v) for v in places.values()), "곳. 없는 필드:", sorted(set(places) - used))
    if write:
        dblayout.write(OBJECTS, lines)
    # 2. 던전
    floors = {}
    for i in ET.parse(os.path.join(DB, "place", "place.xml")).getroot().iter("item"):
        m = re.match(r"(\d+)층 ~ (\d+)층", i.get("price") or "")
        if i.get("kind") == "던전" and m:
            floors[i.get("name")] = (int(m.group(1)), int(m.group(2)))
    lines, todo = [], []
    for l in read(INDEX):
        m = re.search(r'title="([^"]+?) \((\d+)/(\d+)\)"', l)
        if m and m.group(1) in floors:
            (a, b), k, n = floors[m.group(1)], int(m.group(2)), int(m.group(3))
            if n < b - a + 1:
                print("그림이 층보다 적다:", m.group(0))
            else:
                l = l.replace(m.group(0), 'title="%s %s"' % (m.group(1), "%d층" % (a + k - 1) if k <= b - a + 1 else "숨겨진 방 %d" % (k - (b - a + 1))))
        elif m:
            print("층을 모른다:", m.group(0))
        lines.append(l)
        m = re.search(r'title="([^"]+) (\d+층|숨겨진 방 \d+)".*?file="([^"]+)"', l)
        if m:
            todo.append((m.group(3), m.group(1) + " " + m.group(2)))
    if write:
        dblayout.write(INDEX, lines)
    out = ['<?xml version="1.0" encoding="utf-8"?>', "<!-- tools/make_map_legend.py 가 만든다(손으로 고치지 말 것) -->", "<map_marks>"]
    with ThreadPoolExecutor(4) as ex:
        found = list(ex.map(lambda t: find(t[0]), todo))
    for (fname, title), marks in zip(todo, found):
        n = {k: sum(1 for m in marks if m[0] == k) for k in ("chest", "next", "start")}
        if "-v" in sys.argv or n["next"] != 1 or n["chest"] == 0:
            print(title, fname, n)
        out.append('  <map file="%s">' % fname)
        out += ['    <mark kind="%s" x="%d" y="%d" />' % m for m in marks]
        out.append("  </map>")
    print("던전 그림", len(todo), "장, 자리", sum(len(m) for m in found))
    if write:
        dblayout.write(os.path.join(MAPS, "marks.xml"), out + ["</map_marks>"])


if __name__ == "__main__":
    main()

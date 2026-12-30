# -*- coding: utf-8 -*-
"""도시의 자리를 지도의 해안선 위로 맞춘다

    python tools/make_city_coast.py           # 바뀔 것만 본다
    python tools/make_city_coast.py --write   # world/worldinfos.xml 을 고친다

사용자 결정 2026-12-27: 도시의 기준 좌표는 "앱의 좌표와 조이의 좌표를 이은 선이 지도의 해안선과 만나는 점"이다.
앱의 좌표는 지도 그림의 도시 자리(대부분 땅), 조이의 좌표는 항구 앞 뱃자리(대부분 바다)라서 그 사이에 해안선이 있다.

읽는 것
  tools/city_pos_base.tsv   고치기 전의 앱 좌표(이름, x, y). 없으면 지금의 worldinfos.xml 에서 만든다.
                            다시 돌려도 같은 결과가 나오게 늘 이 값에서 시작한다.
  tools/_raw/joy/city/      조이 도시 상세 쪽의 "좌표"(git 에 넣지 않는다)
  tools/map_src/worldmap_base.png  해안선(make_map_outline.py 와 같은 방법으로 땅과 바다를 나눈다)
해안선에서 땅 쪽으로 INLAND(지도 1 픽셀)만큼 들여놓는다(땅 쪽에 조금 더 가깝게).
고치는 것: world/worldinfos.xml 의 info_type 이 City·Shore(상륙지) 인 장소의 <position>.
  조이에 좌표가 없는 곳(상륙지는 필드 상세 쪽을 아직 받지 않았다)은 지금 자리에서 가장 가까운 해안선으로 맞춘다.
  두 좌표가 같은 쪽(둘 다 땅이거나 둘 다 바다)이면 두 좌표의 가운데에서 가장 가까운 해안선으로 맞춘다.
  해안선이 가까이(10 픽셀 안)에 없으면 그대로 둔다. 조이에 좌표가 없는 도시도 그대로 둔다.
게임 자료의 점(discovery/*.xml)은 옮기지 않는다(끝냄 기록이 좌표로 적혀 있다).
"""
import glob
import io
import os
import re
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_map_outline as M

XML = os.path.join(ROOT, "gvtrademap_cs", "database", "world", "worldinfos.xml")
BASE = os.path.join(ROOT, "tools", "city_pos_base.tsv")
RAW = os.path.join(ROOT, "tools", "_raw", "joy", "city")
GW, GH = 16384, 8192
INLAND = 4      # 해안선에서 땅 쪽으로 들여놓는 거리(게임 좌표. 지도 1 픽셀). 사용자 결정 2026-12-27: 땅 쪽에 조금 더 가깝게
INFO = re.compile(r'(<info name="([^"]*)"[^>]*info_type="(?:City|Shore)"[^>]*>\s*<position x=")(-?\d+)(" y=")(-?\d+)(")')


def read_joy():
    names = {}
    for line in io.open(os.path.join(RAW, "list.tsv"), encoding="utf-8-sig"):
        c = line.rstrip("\n").split("\t")
        if len(c) > 3 and c[3].startswith("/dho/city/"):
            names[c[3].split("/")[-1]] = c[2].strip()
    out = {}
    for f in glob.glob(os.path.join(RAW, "pages", "*.txt")):
        n = names.get(os.path.basename(f)[:-4])
        m = re.search(r"좌표\t(\d+), *(\d+)", io.open(f, encoding="utf-8", errors="replace").read())
        if n and m:
            out[n] = (int(m.group(1)), int(m.group(2)))
    return out


def main():
    text = io.open(XML, encoding="utf-8-sig", newline="").read()
    now = dict((m.group(2), (int(m.group(3)), int(m.group(5)))) for m in INFO.finditer(text))
    if os.path.exists(BASE):
        base = {}
        for line in io.open(BASE, encoding="utf-8").read().split("\n"):
            c = line.split("\t")
            if len(c) == 3:
                base[c[0]] = (int(c[1]), int(c[2]))
        # 나중에 대상에 넣은 장소(상륙지)는 처음 볼 때의 좌표를 적어 둔다
        more = [n for n in now if n not in base]
        if more:
            for n in more:
                base[n] = now[n]
            io.open(BASE, "w", encoding="utf-8", newline="\n").write(
                "".join("%s\t%d\t%d\n" % (n, q[0], q[1]) for n, q in sorted(base.items())))
            print("더함", BASE, len(more))
    else:
        base = dict(now)
        io.open(BASE, "w", encoding="utf-8", newline="\n").write(
            "".join("%s\t%d\t%d\n" % (n, p[0], p[1]) for n, p in sorted(base.items())))
        print("만듦", BASE, len(base))
    joy = read_joy()
    im = Image.open(M.SRC).convert("RGB")
    w, h = im.size
    cls = M.classify(im)
    kx, ky = w / float(GW), h / float(GH)

    def land(gx, gy):
        py = min(h - 1, max(0, int(gy * ky)))
        return cls[py * w + int(gx * kx) % w] != M.SEA

    def nearest_coast(gx, gy):
        """그 자리에서 가장 가까운 땅·바다의 경계(픽셀 변의 가운데). 게임 좌표로 돌려준다"""
        px, py = gx * kx, gy * ky
        best = None
        for yy in range(int(py) - 10, int(py) + 11):
            if yy < 0 or yy >= h - 1:
                continue
            for xx in range(int(px) - 10, int(px) + 11):
                a = cls[yy * w + xx % w] != M.SEA
                for ex, ey, bx, by in ((xx + 1, yy, xx + 1.0, yy + 0.5), (xx, yy + 1, xx + 0.5, yy + 1.0)):
                    if (cls[ey * w + ex % w] != M.SEA) != a:
                        d = (bx - px) ** 2 + (by - py) ** 2
                        if best is None or d < best[0]:
                            # 땅 쪽 픽셀의 가운데로 가는 방향
                            lx, ly = (xx, yy) if a else (ex, ey)
                            best = (d, bx / kx, by / ky, lx + 0.5 - bx, ly + 0.5 - by)
        if best is None or best[0] > 100:
            return None
        n = (best[3] ** 2 + best[4] ** 2) ** 0.5
        return (best[1] + best[3] / n * INLAND, best[2] + best[4] / n * INLAND)

    new, cross, near, alone, keep = {}, 0, 0, 0, []
    for name, (ax, ay) in base.items():
        if name not in now:
            continue
        if name not in joy:
            # 조이에 좌표가 없는 곳(상륙지 등)은 지금 자리에서 가장 가까운 해안선으로
            p = nearest_coast(ax, ay)
            if p is None:
                keep.append(name)
            else:
                alone += 1
                new[name] = (int(round(p[0])) % GW, int(round(p[1])))
            continue
        jx, jy = joy[name]
        dx = (jx - ax + GW // 2) % GW - GW // 2      # 지도 좌우는 이어진다
        dy = jy - ay
        if land(ax, ay) != land(ax + dx, ay + dy):
            a_land = land(ax, ay)
            # 앱 쪽에서 조이 쪽으로 가다가 처음 바뀌는 곳을 찾고, 그 사이를 반씩 좁힌다
            steps = max(8, int(max(abs(dx), abs(dy))))
            lo = 0.0
            hi = 1.0
            for i in range(1, steps + 1):
                t = i / float(steps)
                if land(ax + dx * t, ay + dy * t) != a_land:
                    hi = t
                    break
                lo = t
            for _ in range(20):
                mid = (lo + hi) / 2
                if land(ax + dx * mid, ay + dy * mid) == a_land:
                    lo = mid
                else:
                    hi = mid
            # 만나는 점에서 땅 쪽 끝으로 조금 들여놓는다(땅 쪽 끝을 넘지 않고, 땅을 벗어나면 덜 들여놓는다)
            length = max(1e-6, (dx * dx + dy * dy) ** 0.5)
            edge = lo if a_land else hi
            t = edge
            for k in range(INLAND, 0, -1):
                c = edge + (-1 if a_land else 1) * k / length
                c = min(1.0, max(0.0, c))
                if land(ax + dx * c, ay + dy * c):
                    t = c
                    break
            p = (ax + dx * t, ay + dy * t)
            cross += 1
        else:
            p = nearest_coast(ax + dx / 2.0, ay + dy / 2.0)
            if p is None:
                keep.append(name)
                continue
            near += 1
        new[name] = (int(round(p[0])) % GW, int(round(p[1])))

    changes = [(n, now[n], p) for n, p in sorted(new.items()) if now[n] != p]
    for n, a, b in changes:
        print("%s: %d,%d -> %d,%d" % (n, a[0], a[1], b[0], b[1]))
    print("도시·상륙지 %d 곳: 선이 해안선과 만남 %d, 두 좌표의 가운데에서 가까운 해안선으로 %d, 조이 좌표 없이 가까운 해안선으로 %d, 해안선이 멀어 그대로 %d %s"
          % (len(now), cross, near, alone, len(keep), ", ".join(keep)))
    if not changes:
        print("바뀐 것 없음 (바꿀 것 0)")
        return
    if "--write" in sys.argv:
        def fix(m):
            p = new.get(m.group(2))
            if p is None:
                return m.group(0)
            return "%s%d%s%d%s" % (m.group(1), p[0], m.group(4), p[1], m.group(6))
        io.open(XML, "w", encoding="utf-8-sig", newline="").write(INFO.sub(fix, text))
        print("고침 %d 곳" % len(changes))
    else:
        print("바꿀 것 %d 곳 (--write 를 붙이면 고친다)" % len(changes))


main()

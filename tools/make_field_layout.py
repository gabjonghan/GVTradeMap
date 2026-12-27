# -*- coding: utf-8 -*-
"""물 건너에 놓인 교외·2차 필드를 들어가는 곳과 같은 땅 위로 옮긴다

    python tools/make_field_layout.py           # 바뀔 것만 본다
    python tools/make_field_layout.py --write   # world/worldinfos.xml 을 고친다

교외(OutsideCity)·2차 필드(Shore2)·농장(PF)은 바다에서 가는 곳이 아니라 게임 좌표가 없다. 지도에는 들어가는 곳
(도시·상륙지) 근처의 빈 땅에 놓아 선으로 잇는다. 원본 자료에는 들어가는 곳과 바다를 사이에 둔 것이 있었다
(간디아 서쪽이 크레타가 아니라 아나톨리아에 있었다. 사용자 지적 2026-12-27).
world/links.xml 의 path 연결을 따라, 들어가는 곳에서 그 장소까지 곧게 이은 선이 바다를 지나면
들어가는 곳 둘레의 같은 땅 위(멀리부터 60 → 8, 게임 좌표)에서 다른 장소와 가장 떨어진 자리로 옮긴다.
땅 위로 이어진 것은 건드리지 않는다. 다시 돌려도 같다(옮긴 뒤에는 바다를 지나지 않으므로).
make_city_coast.py 로 도시·상륙지를 옮긴 뒤에 돌린다.
"""
import io
import math
import os
import re
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_map_outline as M

XML = os.path.join(ROOT, "gvtrademap_cs", "database", "world", "worldinfos.xml")
LINKS = os.path.join(ROOT, "gvtrademap_cs", "database", "world", "links.xml")
GW = 16384
INFO = re.compile(r'(<info name="([^"]*)"[^>]*info_type="(\w+)"[^>]*>\s*<position x=")(-?\d+)(" y=")(-?\d+)(")')
RADII = (60, 50, 40, 32, 24, 18, 12, 8)
NEAR_MAX = 56       # 교외는 들어가는 도시에서 이보다 멀리 두지 않는다(게임 좌표. 지도 100% 에서 14 픽셀)
SEA_MAX = 6         # 선이 바다를 이만큼(게임 좌표) 넘게 지나면 물 건너로 본다(강·좁은 만은 봐준다)


def main():
    text = io.open(XML, encoding="utf-8-sig", newline="").read()
    info = dict((m.group(2), [m.group(3), int(m.group(4)), int(m.group(6))]) for m in INFO.finditer(text))
    links = re.findall(r'<link type="path" from="([^"]*)" to="([^"]*)"', io.open(LINKS, encoding="utf-8-sig").read())
    im = Image.open(M.SRC).convert("RGB")
    w, h = im.size
    cls = M.classify(im)

    def land(x, y):
        return cls[min(h - 1, max(0, int(y * h / 8192.0))) * w + int(x * w / float(GW)) % w] != M.SEA

    def sea_len(ax, ay, bx, by, skip):
        dx = (bx - ax + GW // 2) % GW - GW // 2
        dy = by - ay
        d = math.hypot(dx, dy)
        n = max(2, int(d / 2))
        return sum(1 for i in range(n + 1) if d * i / n >= skip and not land(ax + dx * i / n, ay + dy * i / n)) * d / n

    moved = {}
    for _ in range(4):          # 옮긴 곳에서 다시 들어가는 곳(교외 → 2차 필드)이 있어 몇 번 돈다
        changed = False
        for a, b in links:
            if a not in info or b not in info or info[b][0] not in ("OutsideCity", "Shore2", "PF"):
                continue
            ax, ay = info[a][1], info[a][2]
            bx, by = info[b][1], info[b][2]
            if land(bx, by) and sea_len(ax, ay, bx, by, 8) <= SEA_MAX:
                continue
            best = None
            for r in RADII:
                for k in range(24):
                    t = math.pi * 2 * k / 24
                    cx, cy = ax + r * math.cos(t), ay + r * math.sin(t)
                    # 자리 둘레가 모두 땅이고(해안선에서 한 픽셀은 안쪽) 거기까지 땅으로 이어져야 한다
                    if not all(land(cx + ox, cy + oy) for ox in (-5, 0, 5) for oy in (-5, 0, 5)):
                        continue
                    if sea_len(ax, ay, cx, cy, 6) > 0:
                        continue
                    near = min(math.hypot((v[1] - cx + GW // 2) % GW - GW // 2, v[2] - cy)
                               for n, v in info.items() if n != b and n != a)
                    score = min(near, 40.0)
                    if best is None or score > best[0]:
                        best = (score, cx, cy)
                if best is not None and best[0] >= min(20.0, r * 0.6):
                    break
            if best is None:
                print("자리 없음:", a, "->", b)
                continue
            p = (int(round(best[1])) % GW, int(round(best[2])))
            if p != (bx, by):
                print("%s (%s에서 들어감): %d,%d -> %d,%d" % (b, a, bx, by, p[0], p[1]))
                info[b][1], info[b][2] = p
                moved[b] = p
                changed = True
        if not changed:
            break
    # 교외는 도시 바로 곁이다. 이름이 "서쪽"·"북쪽"이라고 멀리 떨어뜨리지 않는다(사용자 지적 2026-12-27).
    # 들어가는 곳에서 NEAR_MAX 보다 멀면 같은 방향으로 당겨 놓는다(그 자리가 바다면 조금씩 멀리)
    for a, b in links:
        if a not in info or b not in info or info[b][0] != "OutsideCity":
            continue
        ax, ay, bx, by = info[a][1], info[a][2], info[b][1], info[b][2]
        dx = (bx - ax + GW // 2) % GW - GW // 2
        dy = by - ay
        d = math.hypot(dx, dy)
        if d <= NEAR_MAX + 1:
            continue
        r = NEAR_MAX
        while r < d:
            cx, cy = ax + dx * r / d, ay + dy * r / d
            if all(land(cx + ox, cy + oy) for ox in (-3, 0, 3) for oy in (-3, 0, 3)):
                p = (int(round(cx)) % GW, int(round(cy)))
                print("%s: %s 에서 %d -> %d" % (b, a, d, r))
                info[b][1], info[b][2] = p
                moved[b] = p
                break
            r += 8
    # 들어가는 순서대로 놓이게 한다: 도시 → 1차(교외) → 2차 필드. 2차 필드가 도시와 1차 사이에 놓였으면 둘의 자리를 바꾼다
    # (크레타섬 내륙이 간디아와 간디아 서쪽 사이에 있었다. 사용자 지적 2026-12-27)
    def dist(m, n):
        return math.hypot((info[m][1] - info[n][1] + GW // 2) % GW - GW // 2, info[m][2] - info[n][2])
    parent = dict((b, a) for a, b in links if a in info and b in info)
    for b, c in links:
        a = parent.get(b)
        if a is None or c not in info or b not in info or c == a:
            continue
        if info[b][0] not in ("OutsideCity", "Shore2", "PF") or info[c][0] not in ("OutsideCity", "Shore2", "PF"):
            continue
        if dist(a, c) < dist(a, b):
            print("순서 바꿈: %s -> %s -> %s" % (a, b, c))
            info[b][1], info[b][2], info[c][1], info[c][2] = info[c][1], info[c][2], info[b][1], info[b][2]
            moved[b] = (info[b][1], info[b][2])
            moved[c] = (info[c][1], info[c][2])
    if not moved:
        print("바뀐 것 없음 (바꿀 것 0)")
        return
    if "--write" in sys.argv:
        def fix(m):
            p = moved.get(m.group(2))
            if p is None:
                return m.group(0)
            return "%s%d%s%d%s" % (m.group(1), p[0], m.group(5), p[1], m.group(7))
        io.open(XML, "w", encoding="utf-8-sig", newline="").write(INFO.sub(fix, text))
        print("고침 %d 곳" % len(moved))
    else:
        print("바꿀 것 %d 곳 (--write 를 붙이면 고친다)" % len(moved))


main()

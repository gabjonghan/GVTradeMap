# -*- coding: utf-8 -*-
"""실제 자리가 있는 유적(2차 필드)을 그 자리 쪽으로 옮긴다

    python tools/make_ruin_layout.py           # 바뀔 것만 본다
    python tools/make_ruin_layout.py --write   # world/worldinfos.xml 을 고친다

2차 필드는 게임 좌표가 없어 들어가는 곳 근처에 어림으로 놓여 있었다. 실제 유적·지명이 있는 곳은
실제 경위도를 게임 좌표로 어림해(둘레 도시들의 실제 경위도와 게임 좌표로 국소 변환) 그쪽으로 놓는다
(사용자 요청 2026-12-27: 원래 위치가 있는 유적은 원 위치에 가깝게. 다만 들어가는 곳과의 거리를 생각해서).
  - 들어가는 곳(world/links.xml 의 path)에서 실제 자리 쪽으로 MIN~MAX(게임 좌표) 안에 둔다
  - 들어가는 곳에서 바다를 건너지 않고, 도시 → 교외 → 유적 순서로 멀어지고,
  - 땅 위여야 하고 다른 장소와 GAP 이상 떨어져야 한다. 안 되면 조금씩 돌려 가며 찾는다
경위도는 손으로 적은 어림값이다(출처: 일반 지리 지식. src="manual" 에 해당). 섬 안쪽·오지처럼 자리가 없는 곳은 넣지 않았다.
make_field_layout.py 뒤에 돌린다. 다시 돌려도 같다.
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
MIN, MAX, GAP = 44, 200, 36
INFO = re.compile(r'(<info name="([^"]*)"[^>]*info_type="(\w+)"[^>]*>\s*<position x=")(-?\d+)(" y=")(-?\d+)(")')

# 기준 도시의 실제 경도, 위도
REFS = {
    "암스테르담": (4.9, 52.37), "스톡홀름": (18.07, 59.33), "더블린": (-6.26, 53.35), "런던": (-0.12, 51.5),
    "낭트": (-1.55, 47.22), "리스본": (-9.14, 38.72), "나폴리": (14.25, 40.85), "아테네": (23.73, 37.98),
    "알렉산드리아": (29.92, 31.2), "이스탄불": (28.98, 41.01), "오데사": (30.73, 46.48), "카이로": (31.24, 30.04),
    "카파": (35.38, 45.03), "세바스토폴": (33.52, 44.6), "튀니스": (10.18, 36.8), "트리폴리": (13.19, 32.89),
    "트레비존드": (39.72, 41.0), "베이루트": (35.5, 33.89), "산토도밍고": (-69.9, 18.47), "베라크루스": (-96.13, 19.17),
    "메리다": (-89.62, 20.97), "리우데자네이루": (-43.2, -22.9), "부에노스아이레스": (-58.38, -34.6),
    "케이프타운": (18.42, -33.92), "소팔라": (34.73, -20.15), "몸바사": (39.67, -4.05), "마사와": (39.45, 15.61),
    "바스라": (47.78, 30.5), "호르무즈": (56.46, 27.06), "캘리컷": (75.78, 11.25), "캘커타": (88.36, 22.57),
    "퐁디셰리": (79.83, 11.93), "자카르타": (106.85, -6.2), "페구": (96.48, 17.33), "말라카": (102.25, 2.2),
    "지아딘": (106.7, 10.78), "핀자라": (115.9, -32.6), "파나마": (-79.52, 8.98), "리마": (-77.04, -12.05),
    "나가사키": (129.87, 32.75), "에도": (139.7, 35.68), "포항": (129.36, 36.02), "부산": (129.07, 35.18),
    "한양": (126.98, 37.57), "항주": (120.15, 30.27), "타코마": (-122.44, 47.25), "보스턴": (-71.06, 42.36),
}
# 유적·지명의 실제 경도, 위도(괄호는 기준으로 삼은 곳)
RUINS = {
    "솔즈베리 평원": (-1.83, 51.18),     # 스톤헨지
    "아발론": (-2.72, 51.15),            # 글래스턴베리
    "보인 계곡": (-6.48, 53.69),         # 뉴그레인지
    "카르낙": (-3.08, 47.58),
    "캄파니아 지방": (14.49, 40.75),     # 폼페이
    "마케도니아 지방": (22.32, 40.48),   # 베르기나
    "올림피아 지방": (21.63, 37.64),
    "포키스 지방": (22.5, 38.48),        # 델포이
    "비루사의 언덕": (10.32, 36.85),     # 카르타고
    "렙티스마그나 유적": (14.29, 32.64),
    # 히살리크 언덕(트로이)은 들어가는 곳 바로 곁의 바닷가라 make_field_layout 이 놓은 자리를 둔다
    "비블로스": (35.65, 34.12),
    "기자지방": (31.13, 29.98),
    "룩소르지방": (32.64, 25.69),
    "아스완 남부": (31.63, 22.34),       # 아부심벨
    "아나트리아 고원": (34.62, 40.02),   # 하투샤
    "코나라크 지방": (86.09, 19.89),
    "유카탄반도 내륙": (-88.57, 20.68),  # 치첸이트사
    "마야 저지대": (-92.05, 17.48),      # 팔렝케
    "테노치티틀란": (-99.13, 19.43),
    "코판 강 북쪽 해안": (-89.14, 14.84),
    "짐바브웨 내륙": (30.93, -20.27),
    "잠베지 강 중류": (25.86, -17.92),   # 빅토리아 폭포
    "이디오피아 북부": (38.72, 14.13),   # 악숨
    "쿠헤라흐마트": (52.89, 29.93),      # 페르세폴리스
    "신드 지방": (68.14, 27.33),         # 모헨조다로
    "우르 지방": (46.1, 30.96),
    "바빌론": (44.42, 32.54),
    "탄자울지방": (79.14, 10.79),
    "자바섬 오지": (110.2, -7.61),       # 보로부두르
    "시엠레아브 근교": (103.87, 13.41),  # 앙코르
    "파간지방": (94.86, 21.17),
    "쿠스코": (-71.97, -13.53),
    "마추픽추": (-72.55, -13.16),
    "오우미": (136.1, 35.3),
    "공주 북쪽": (127.12, 36.45),
    "아미산 동쪽": (103.33, 29.52),
    "황토고원": (109.0, 36.5),
    "제너두": (116.18, 42.36),
    "바이칼 호 주변": (107.0, 53.0),
    "나이아가라 강 유역": (-79.07, 43.08),
    "코카서스": (43.0, 42.5),
    "히말라야 산맥 주변": (86.9, 28.0),
}


def unwrap(x):
    return x - GW if x > GW // 2 else x


def solve3(a, b):
    # 3x3 연립방정식(가우스 소거)
    m = [row[:] + [v] for row, v in zip(a, b)]
    for i in range(3):
        p = max(range(i, 3), key=lambda r: abs(m[r][i]))
        m[i], m[p] = m[p], m[i]
        if abs(m[i][i]) < 1e-12:
            return None
        for r in range(3):
            if r != i:
                f = m[r][i] / m[i][i]
                m[r] = [u - f * v for u, v in zip(m[r], m[i])]
    return [m[i][3] / m[i][i] for i in range(3)]


def to_game(lon, lat, refs):
    # 가까운 기준 도시 6곳으로 국소 1차 변환(거리 역제곱 가중)
    near = sorted(refs, key=lambda r: (r[0] - lon) ** 2 + (r[1] - lat) ** 2)[:6]
    out = []
    for k in (2, 3):
        a = [[0.0] * 3 for _ in range(3)]
        b = [0.0] * 3
        for r in near:
            w = 1.0 / ((r[0] - lon) ** 2 + (r[1] - lat) ** 2 + 4.0)
            v = (r[0], r[1], 1.0)
            for i in range(3):
                b[i] += w * v[i] * r[k]
                for j in range(3):
                    a[i][j] += w * v[i] * v[j]
        c = solve3(a, b)
        if c is None:
            return None
        out.append(c[0] * lon + c[1] * lat + c[2])
    return out


def main():
    text = io.open(XML, encoding="utf-8-sig", newline="").read()
    info = dict((m.group(2), [m.group(3), int(m.group(4)), int(m.group(6))]) for m in INFO.finditer(text))
    links = re.findall(r'<link type="path" from="([^"]*)" to="([^"]*)"', io.open(LINKS, encoding="utf-8-sig").read())
    parent = dict((b, a) for a, b in links)
    refs = [(v[0], v[1], unwrap(info[n][1]), info[n][2]) for n, v in REFS.items() if n in info]
    im = Image.open(M.SRC).convert("RGB")
    w, h = im.size
    cls = M.classify(im)

    def land(x, y):
        return cls[min(h - 1, max(0, int(y * h / 8192.0))) * w + int(x * w / float(GW)) % w] != M.SEA

    def dist(ax, ay, bx, by):
        return math.hypot((bx - ax + GW // 2) % GW - GW // 2, by - ay)

    def sea_len(ax, ay, bx, by):
        dx = (bx - ax + GW // 2) % GW - GW // 2
        dy = by - ay
        d = math.hypot(dx, dy)
        n = max(2, int(d / 2))
        return sum(1 for i in range(n + 1) if d * i / n >= 8 and not land(ax + dx * i / n, ay + dy * i / n)) * d / n

    moved = {}
    for _ in range(6):
        changed = False
        for name in sorted(RUINS):
            if name not in info or name not in parent or parent[name] not in info:
                continue
            g = to_game(RUINS[name][0], RUINS[name][1], refs)
            if g is None:
                continue
            ax, ay = info[parent[name]][1], info[parent[name]][2]
            dx = (g[0] - ax + GW // 2) % GW - GW // 2
            dy = g[1] - ay
            d = math.hypot(dx, dy)
            if d < 1:
                continue
            want = max(MIN, min(MAX, d))
            base = math.atan2(dy, dx)
            best = None
            # 실제 자리 쪽에서 조금씩 돌리고 당겨 가며 빈 땅을 찾는다
            grand = info.get(parent.get(parent[name]))
            for turn in (0, 15, -15, 30, -30, 45, -45, 60, -60, 75, -75, 90, -90):
                for r in (want, want * 0.85, want * 0.7, want * 1.15, max(MIN, want * 0.55)):
                    t = base + math.radians(turn)
                    cx, cy = ax + r * math.cos(t), ay + r * math.sin(t)
                    if not all(land(cx + ox, cy + oy) for ox in (-4, 0, 4) for oy in (-4, 0, 4)):
                        continue
                    # 들어가는 곳에서 땅으로 이어져야 하고(make_field_layout 과 같은 기준), 도시 → 교외 → 유적 순서로 멀어져야 한다
                    if sea_len(ax, ay, cx, cy) > 6:
                        continue
                    if grand is not None and dist(grand[1], grand[2], cx, cy) < dist(grand[1], grand[2], ax, ay) + 16:
                        continue
                    if any(dist(cx, cy, v[1], v[2]) < GAP for n, v in info.items() if n != name and v[0] != "Sea"):
                        continue
                    best = (cx, cy)
                    break
                if best:
                    break
            if best is None:
                continue
            p = (int(round(best[0])) % GW, int(round(best[1])))
            if p != (info[name][1], info[name][2]):
                info[name][1], info[name][2] = p
                moved[name] = (p, parent[name], int(d))
                changed = True
        if not changed:
            break
    old = dict((m.group(2), (int(m.group(4)), int(m.group(6)))) for m in INFO.finditer(text))
    moved = dict((n, v) for n, v in moved.items() if old[n] != v[0])
    for n in sorted(moved):
        p, a, d = moved[n]
        print("%s (%s에서 들어감, 실제 자리까지 %d): %d,%d -> %d,%d  들어가는 곳에서 %d" % (
            n, a, d, old[n][0], old[n][1], p[0], p[1], dist(info[a][1], info[a][2], p[0], p[1])))
    if not moved:
        print("바뀐 것 없음 (바꿀 것 0)")
        return
    if "--write" in sys.argv:
        def fix(m):
            v = moved.get(m.group(2))
            if v is None:
                return m.group(0)
            return "%s%d%s%d%s" % (m.group(1), v[0][0], m.group(5), v[0][1], m.group(7))
        io.open(XML, "w", encoding="utf-8-sig", newline="").write(INFO.sub(fix, text))
        print("고침 %d 곳" % len(moved))
    else:
        print("바꿀 것 %d 곳 (--write 를 붙이면 고친다)" % len(moved))


main()

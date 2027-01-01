# -*- coding: utf-8 -*-
"""배가 입항하는 자리(world/ports.xml)를 만든다

    python tools/make_ports.py

world/worldinfos.xml 의 도시 좌표는 지도 그림에 맞춘 해안선 위의 점이라(make_city_coast.py) 배가 실제로 서는 자리와
측량 좌표로 10 까지 어긋난다. 항해 안내는 조이 도시 상세의 "좌표"(뱃자리)를 쓴다(사용자 지적 2027-01-01).
사용자의 항해 기록에서 출항 직후의 자리와 견주니 알렉산드리아·카이로·리스본이 1~3 안에서 맞았다.
지도에 그리는 자리는 바꾸지 않는다. 다시 돌려도 같다.
"""
import math
import os
import re
import sys
import xml.etree.ElementTree as ET
from xml.sax.saxutils import quoteattr

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout
from make_city_coast import read_joy

# 조이의 좌표가 게임 화면의 도시와 어긋난 곳. 화면에서 도시가 보인 방향과 들어간 자리로 구했다
# 살로니카: 40 앞에서 표시가 4도 왼쪽이었고 배는 (1041, 3113) 에서 들어갔다(사용자 지적 2027-01-01)
FIX = {"살로니카": (1041, 3113)}
# 바다에서 건물이 보이는 자리가 지도의 좌표와 어긋난 곳(HUD 의 기둥만 쓴다. 앱이 배우는 자리의 처음 값)
# 아테네: (1137, 3306) 에서 건물이 320도에 보였다. 지도의 좌표 (1084, 3252) 는 315도다(사용자 지적 2027-01-02).
# 본 방향이 하나뿐이라 그 선 위에서 지도의 좌표에 가장 가까운 점이다
SEEN = {"아테네": (1089, 3248)}
FAR = 60        # 이보다 멀면 다른 곳의 좌표로 보고 넣지 않는다


def main():
    joy = read_joy()
    out, far = [], []
    for i in ET.parse(os.path.join(dblayout.DB, "world", "worldinfos.xml")).getroot().iter("info"):
        name, p = i.get("name"), i.find("position")
        if name not in joy or p is None:
            continue
        x, y = FIX.get(name, joy[name])
        d = math.hypot((x - int(p.get("x")) + 8192) % 16384 - 8192, y - int(p.get("y")))
        if d > FAR:
            far.append("%s %.0f" % (name, d))
            continue
        out.append('  <port name=%s x="%d" y="%d"%s />' % (quoteattr(name), x, y, ' seen_x="%d" seen_y="%d"' % SEEN[name] if name in SEEN else ""))
    dblayout.write(os.path.join(dblayout.DB, "world", "ports.xml"), ['<?xml version="1.0" encoding="utf-8"?>', "<ports>"] + out + ["</ports>"])
    print("입항 자리 %d 곳, 너무 멀어 뺀 곳: %s" % (len(out), ", ".join(far) or "없음"))
    return 0


if __name__ == "__main__":
    sys.exit(main())

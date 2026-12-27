# -*- coding: utf-8 -*-
"""해역의 최대 속도 상승(%)을 조이의 해역 목록 값으로 맞춘다

    python tools/make_joy_sea_speed.py           # 바뀔 것만 본다
    python tools/make_joy_sea_speed.py --write   # world/worldinfos.xml 을 고친다

읽는 것: tools/_raw/joy/sea/list.tsv(조이 해역 목록의 "최대 속도 증가" 칸. git 에 넣지 않는다)
고치는 것: world/worldinfos.xml 의 해역 <sea_detail speedup_rate>. 값이 비었거나("?") 다르면 조이 값으로 바꾸고
    그 줄에 src="joy" at="수집한 날" 을 붙인다(사용자 결정 2026-12-27: 조이 기준). 다시 돌려도 같다.
    조이 목록에 없는 해역은 그대로 둔다.
"""
import io
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RAW = os.path.join(ROOT, "tools", "_raw", "joy", "sea", "list.tsv")
XML = os.path.join(ROOT, "gvtrademap_cs", "database", "world", "worldinfos.xml")
AT = "2026-12-26"


def main():
    joy = {}
    for line in io.open(RAW, encoding="utf-8-sig").read().replace("\r", "").split("\n"):
        c = line.split("\t")
        if len(c) > 9 and re.match(r"^\d+%$", c[9].strip()):
            joy[c[2].strip()] = c[9].strip()[:-1]
    text = io.open(XML, encoding="utf-8-sig", newline="").read()
    changes = []

    def fix(m):
        name = m.group(1)
        if name not in joy:
            return m.group(0)

        def detail(d):
            old = d.group(2)
            if old == joy[name]:
                return d.group(0)
            changes.append((name, old, joy[name]))
            rest = re.sub(r'\s+(src|at)="[^"]*"', "", d.group(3))
            return '%sspeedup_rate="%s"%s src="joy" at="%s">' % (d.group(1), joy[name], rest, AT)
        return re.sub(r'(<sea_detail\s+)speedup_rate="([^"]*)"([^>]*)>', detail, m.group(0), count=1)

    out = re.sub(r'<info name="([^"]*)"[^>]*info_type="Sea".*?</info>', fix, text, flags=re.S)
    for n, a, b in changes:
        print("%s: %s -> %s" % (n, a, b))
    if not changes:
        print("바뀐 것 없음 (바꿀 것 0)")
        return
    if "--write" in sys.argv:
        io.open(XML, "w", encoding="utf-8-sig", newline="").write(out)
        print("고침 %d 곳" % len(changes))
    else:
        print("바꿀 것 %d 곳 (--write 를 붙이면 고친다)" % len(changes))


main()

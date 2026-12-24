# -*- coding: utf-8 -*-
"""조이에서 모은 메모리얼 앨범 목록을 앱의 게임 자료로 만든다

    python tools/make_joy_memorial.py

읽는 것: tools/_raw/joy/memorialAlbum/list.tsv(목록: 쪽, 번호, 이름, 상세 주소, 항목, 보상품)
         (수집은 .claude/skills/joy-collect 의 절차대로. 원본은 git 에 넣지 않는다)
만드는 파일: discovery/19_메모리얼 앨범.xml
    앨범이 구역, 넣어야 하는 항목이 점(자리 없음)이다. 백과사전에서 항목마다 "끝냄"을 체크한다.
목록의 항목 칸은 길면 "…"로 잘려 있다(2쪽부터는 3개까지만 있다. 상세 쪽을 받으면 그것으로 바꿀 것). 잘린 앨범은 구역 이름에 "(일부)"를 붙이고 읽힌 항목만 넣는다.
손으로 고치지 말 것.
"""
import io
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

RAW = os.path.join(ROOT, "tools", "_raw", "joy", "memorialAlbum")
SRC = "대항해시대 조이 https://www.ssjoy.org/dho/memorialAlbum (2026-12 수집)"
FNAME = "19_메모리얼 앨범.xml"


def read_list():
    rows = []
    path = os.path.join(RAW, "list.tsv")
    for line in io.open(path, encoding="utf-8-sig").read().replace("\r", "").split("\n"):
        c = line.split("\t")
        if len(c) < 5 or not c[1].strip().isdigit():
            continue
        # 1쪽은 6칸(항목, 보상), 2쪽부터는 7칸(이름이 한 번 더 있고 항목은 3개까지만 있다)
        k = 5 if len(c) >= 7 else 4
        rows.append({"no": int(c[1]), "name": c[2].strip(), "items": c[k].strip(),
                     "reward": c[k + 1].strip() if len(c) > k + 1 else ""})
    rows.sort(key=lambda r: r["no"])
    return rows


def main():
    rows = read_list()
    if not rows:
        print("목록이 없습니다:", RAW)
        return 1
    cut = 0
    lines = [
        "메모리얼 앨범(항목을 모아 넣으면 보상을 받는 수집). 앨범마다 넣어야 하는 항목을 늘어놓았습니다. 모은 항목에 체크하세요. 지도에는 표시되지 않습니다.",
        "구역 이름의 화살표 뒤는 앨범을 완성했을 때의 보상입니다.",
        "출처: " + SRC,
    ]
    count = 0
    for r in rows:
        items = [s.strip() for s in r["items"].split(",") if s.strip()]
        is_cut = any("…" in s for s in items)
        items = [s for s in items if "…" not in s]
        if is_cut:
            cut += 1
        title = "%s%s%s" % (r["name"], " (일부)" if is_cut else "", " → " + r["reward"] if r["reward"] else "")
        lines.append("// " + title)
        # 같은 항목이 여러 번이면 그만큼 넣어야 한다
        order = []
        for s in items:
            if s not in order:
                order.append(s)
        for s in order:
            n = items.count(s)
            lines.append(s + (" (%d개)" % n if n > 1 else "") + "=-")
            count += 1
    path = dblayout.write_gameinfo_lines(FNAME, lines)
    print("앨범 %d 개, 항목 %d 개(항목 칸이 잘린 앨범 %d 개) -> %s" % (len(rows), count, cut, path))
    return 0


if __name__ == "__main__":
    sys.exit(main())

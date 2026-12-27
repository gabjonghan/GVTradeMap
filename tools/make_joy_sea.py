# -*- coding: utf-8 -*-
"""조이에서 모은 해역 상세 쪽에서 해상 NPC 를 뽑아 해역 창의 "인물" 쪽에 넣는다

    python tools/make_joy_sea.py

읽는 것: tools/_raw/joy/sea/list.tsv(목록), pages/<조이 번호>.txt(상세 쪽의 글)
         (수집은 .claude/skills/joy-collect 의 절차대로. 원본은 git 에 넣지 않는다)
만드는 파일: place/sea.xml (city.xml 과 같은 형식. 앱이 city.xml 뒤에 덧붙여 읽는다)
    해역마다 [인물] 묶음에 해상 NPC 를 한 줄씩 적는다. 내용(price)은 "함대 1척(기습), 4척(희귀)", kind 는 "해상 NPC"(앱이 이 값으로 인물 목록·백과사전에 넣는다).
    world/worldinfos.xml 에 없는 해역(이상한 바다 등)은 넣지 않고 이름을 출력한다.
손으로 고치지 말 것.
"""
import io
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

RAW = os.path.join(ROOT, "tools", "_raw", "joy", "sea")
SRC = "대항해시대 조이 https://www.ssjoy.org/dho/sea (2026-12 수집)"


def read_list():
    rows = []
    for line in io.open(os.path.join(RAW, "list.tsv"), encoding="utf-8-sig").read().replace("\r", "").split("\n"):
        c = line.split("\t")
        if len(c) < 4 or not c[1].strip().isdigit():
            continue
        m = re.search(r"/([0-9]+)$", c[3].strip())
        if m:
            rows.append((c[2].strip(), m.group(1)))
    return rows


def read_npcs(pid):
    """상세 쪽의 해상 NPC 표 -> [(이름, ["3척", "4척(희귀)"])] (쪽에 나온 순서)"""
    path = os.path.join(RAW, "pages", pid + ".txt")
    if not os.path.exists(path):
        return None
    lines = io.open(path, encoding="utf-8-sig").read().replace("\r", "").split("\n")
    on, order, info = False, [], {}
    for line in lines:
        c = [x.strip() for x in line.split("\t")]
        if c[0] == "함대 수" and "해상 NPC" in c:
            on = True
            continue
        if not on:
            continue
        if c[0] == "정보 등록" or len(c) < 3:
            break
        for name in [s.strip() for s in c[2].split(",") if s.strip()]:
            if name not in info:
                info[name] = []
                order.append(name)
            part = c[0] + "척" + ("(%s)" % c[1] if c[1] else "")
            if c[0] and part not in info[name]:
                info[name].append(part)
    return [(n, info[n]) for n in order]


def main():
    rows = read_list()
    if not rows:
        print("목록이 없습니다:", RAW)
        return 1
    world = io.open(dblayout.p("world", "worldinfos.xml"), encoding="utf-8-sig").read()
    known = set(re.findall(r'<info [^>]*?name="([^"]+)"', world)) or set(re.findall(r'name="([^"]+)"', world))
    A = dblayout.attr
    out = [dblayout.HEAD, "<cityinfo_root>", "  <!-- 해역의 해상 NPC. 출처: %s. tools/make_joy_sea.py 가 만든다 -->" % SRC]
    seas = npcs = 0
    skipped, nopage, empty = [], [], []
    for name, pid in sorted(rows):
        list_ = read_npcs(pid)
        if list_ is None:
            nopage.append(name)
            continue
        if name not in known:
            skipped.append(name)
            continue
        if not list_:
            empty.append(name)
            continue
        out.append("  <cityinfo name=%s>" % A(name))
        out.append('\t<group name="[인물]">')
        for n, fleets in list_:
            text = "함대 " + ", ".join(fleets) if fleets else ""
            out.append('\t  <item name=%s option="~" price=%s kind="해상 NPC" />' % (A(n), A(text)))
            npcs += 1
        out.append("\t</group>")
        out.append("  </cityinfo>")
        seas += 1
    out.append("</cityinfo_root>")
    path = dblayout.p("place", "sea.xml")
    dblayout.write(path, out)
    print("해역 %d 곳, 해상 NPC %d 줄 -> %s" % (seas, npcs, path))
    print("해상 NPC 표가 없는 해역 %d: %s" % (len(empty), ", ".join(empty)))
    print("지도에 없어 넣지 않은 해역 %d: %s" % (len(skipped), ", ".join(skipped)))
    if nopage:
        print("상세 쪽이 없는 해역 %d: %s" % (len(nopage), ", ".join(nopage)))
    return 0


if __name__ == "__main__":
    sys.exit(main())

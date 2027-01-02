# -*- coding: utf-8 -*-
"""퀘스트의 중간 목적지를 공략 글에서 뽑아 quest/quest_list.xml 의 줄에 via 로 적는다

    python tools/make_quest_route.py            무엇이 바뀌는지만 본다
    python tools/make_quest_route.py --write    파일을 고친다(다시 돌려도 같다)

quest/quest.xml 의 [공략] 은 "1. 알렉산드리아, 휴게소 주인" 처럼 들르는 곳을 차례로 적은 글이다.
줄마다 지도에 있는 장소 이름(world/worldinfos.xml: 도시, 상륙지, 해역 등)을 찾아 차례대로 모은다.
  - 쉼표 앞(장소를 적는 자리)에서 먼저 찾고, 없으면 줄 전체에서 찾는다(두 글자 이하의 이름은 쉼표 앞에서만 본다).
  - 같은 장소는 한 번만 적는다. 장소를 하나도 찾지 못한 퀘스트에는 via 를 두지 않는다.
앱은 이것을 백과사전의 "중간 목적지" 칸과 검색, 도시 창의 "경유 퀘스트" 칩에 쓴다.
quest_list.xml·quest.xml 을 새로 만들거나 고친 뒤(make_place_info.py, make_joy_quest.py, make_joy_quest_fix.py)에 돌린다.
"""
import io
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

A = dblayout.attr
SEP = u" → "


def place_names():
    s = io.open(dblayout.WORLDINFOS, encoding="utf-8-sig").read()
    return sorted(set(re.findall(r'<info name="([^"]+)"', s)), key=lambda x: (-len(x), x))


def find_places(text, names, min_len):
    """글에 나오는 장소 이름을 나온 차례대로. 긴 이름이 먼저 자리를 차지한다("동지중해" 안의 "지중해"를 따로 세지 않는다)"""
    found, used = [], [False] * len(text)
    for n in names:
        if len(n) < min_len:
            continue
        i = text.find(n)
        while i >= 0:
            if not any(used[i:i + len(n)]):
                found.append((i, n))
                for k in range(i, i + len(n)):
                    used[k] = True
            i = text.find(n, i + 1)
    return [n for _, n in sorted(found)]


def routes():
    """퀘스트 번호 -> [장소]"""
    names = place_names()
    s = io.open(dblayout.DETAIL_QUEST, encoding="utf-8-sig").read().replace("\r\n", "\n")
    out, n_step, n_hit = {}, 0, 0
    for m in re.finditer(r'<entry name="[^"]*" id="(\d+)"[^>]*>(.*?)</entry>', s, flags=re.S):
        g = re.search(u"\\[공략\\]\n(.*?)(?:\n\\[|\\Z)", m.group(2), flags=re.S)
        if not g:
            continue
        route = []
        for l in g.group(1).split("\n"):
            l = l.strip()
            if not re.match(r"\d+\.", l):
                continue
            n_step += 1
            head = re.sub(r"^\d+\.\s*", "", l).replace("&amp;", "&").replace("&lt;", "<").replace("&gt;", ">").replace("&quot;", '"')
            found = find_places(re.split(u"[,，]", head)[0], names, 1) or find_places(head, names, 3)
            if found:
                n_hit += 1
            for p in found:
                if p not in route:
                    route.append(p)
        if route:
            out[m.group(1)] = route
    return out, n_step, n_hit


def main():
    write = "--write" in sys.argv
    rt, n_step, n_hit = routes()
    raw = io.open(dblayout.QUEST_LIST, encoding="utf-8", newline="").read()
    n = [0]

    def fix(m):
        line = re.sub(r'\svia="[^"]*"', "", m.group(0))
        i = re.search(r'\sid="(\d+)"', line)
        if not i or i.group(1) not in rt:
            return line
        n[0] += 1
        return line[:i.start()] + " via=%s" % A(SEP.join(rt[i.group(1)])) + line[i.start():]
    new = re.sub(r"<item [^>]*/>", fix, raw)
    new = dblayout.put_legend(new.replace("\r\n", "\n"), dblayout.QUEST_LIST).replace("\n", "\r\n")
    print(u"공략의 단계 %d 가운데 장소를 찾은 것 %d, 중간 목적지가 있는 퀘스트 %d, 적은 줄 %d" % (n_step, n_hit, len(rt), n[0]))
    if new == raw:
        print(u"바뀐 것 없음")
    elif write:
        with io.open(dblayout.QUEST_LIST, "w", encoding="utf-8", newline="") as f:
            f.write(new)
        print(u"씀: " + dblayout.QUEST_LIST)
    else:
        print(u"--write 를 붙이면 파일을 고친다")
    return 0


if __name__ == "__main__":
    sys.exit(main())

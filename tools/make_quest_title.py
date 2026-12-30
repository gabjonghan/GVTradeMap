# -*- coding: utf-8 -*-
"""퀘스트를 끝내면 받는 호칭을 quest/quest_list.xml 의 title 칸에 적는다

    python tools/make_quest_title.py <dhoDatabase.sqlite3>            무엇이 바뀌는지만 본다
    python tools/make_quest_title.py <dhoDatabase.sqlite3> --write    파일을 고친다(다시 돌려도 같다)

출처: dhoSQL 의 quest.reward_title 과, 그 뒤에 새로 모은 조이 퀘스트 쪽(tools/_raw/joy/quest/pages)의 "호칭" 줄.
조이의 호칭 쪽은 퀘스트가 많으면 목록 대신 개수만 보여 준다. 그 개수와 견준 결과를 함께 찍는다.
시대 호칭 "때를 아는 자(…)"를 달면 그 시대의 물품을 살 수 있다(tools/make_era_goods.py).
quest_list.xml 을 새로 만든 뒤에는 다시 돌린다.
"""
import glob
import io
import os
import re
import sqlite3
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

RAW = os.path.join(os.path.dirname(os.path.abspath(__file__)), "_raw", "joy")


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    if len(args) != 1:
        print(__doc__)
        return 1
    titles = {str(i): " ".join(t.split()) for i, t in sqlite3.connect(args[0]).execute(
        "select id, reward_title from quest where reward_title is not null and reward_title != ''")}
    for path in glob.glob(os.path.join(RAW, "quest", "pages", "*.txt")):
        m = re.search(r"^호칭[ \t]+(.+?)[ \t]*$", io.open(path, encoding="utf-8").read(), re.M)
        if m:
            titles[os.path.basename(path)[:-4]] = m.group(1)
    raw = io.open(dblayout.QUEST_LIST, encoding="utf-8", newline="").read()
    used = {}

    def fix(m):
        line = re.sub(r'\stitle="[^"]*"', "", m.group(0))
        i = re.search(r'\sid="(\d+)"', line)
        if not i or i.group(1) not in titles:
            return line
        used[i.group(1)] = titles[i.group(1)]
        return line[:i.start()] + " title=%s" % dblayout.attr(titles[i.group(1)]) + line[i.start():]
    new = re.sub(r"<item [^>]*/>", fix, raw)
    new = dblayout.put_legend(new.replace("\r\n", "\n"), dblayout.QUEST_LIST).replace("\n", "\r\n")
    print("호칭을 주는 퀘스트 %d, 목록에 있는 것 %d" % (len(titles), len(used)))
    for path in sorted(glob.glob(os.path.join(RAW, "title", "pages", "*.txt"))):
        t = io.open(path, encoding="utf-8").read()
        name = re.search(r"^호칭(때를 아는 자.*?)\s*$", t, re.M)
        count = re.search(r"(\d+)개의 퀘스트 정보와", t)
        if name:
            print("  %-18s 목록 %3d, 조이가 적은 개수 %s" % (name.group(1), sum(1 for x in used.values() if name.group(1) in x.split(", ")), count.group(1) if count else "없음"))
    if new == raw:
        print("바뀐 것 없음")
    elif "--write" in sys.argv:
        with io.open(dblayout.QUEST_LIST, "w", encoding="utf-8", newline="") as f:
            f.write(new)
        print("씀: " + dblayout.QUEST_LIST)
    else:
        print("--write 를 붙이면 파일을 고친다")
    return 0


if __name__ == "__main__":
    sys.exit(main())

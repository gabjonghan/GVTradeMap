# -*- coding: utf-8 -*-
"""조이의 발견물 목록에만 있는 발견물을 discovery/discovery.xml(상세 글)에 넣는다

    python tools/make_joy_discovery.py            무엇이 바뀌는지만 본다
    python tools/make_joy_discovery.py --write    파일을 고친다(다시 돌려도 같다)

읽는 것: tools/_raw/joy/discovery/list.tsv
         (쪽, 번호, 이름, 상세 주소, 난이도, 발견물, 분류, 카드 포인트, 발견 방법, 발견 경험치, 카드 획득 경험치, 보고시 명성)
넣는 줄에는 src="joy" at="수집한 날" 을 붙인다. 글은 목록의 값으로 만든다(상세 쪽을 받으면 그것으로 바꿀 것).
번호가 이미 있는 발견물은 건드리지 않는다. make_details.py 로 파일을 새로 만들면 이 줄들이 사라지므로 뒤에 다시 돌린다.
"""
import io
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout
import make_joy_items as mi

A = dblayout.attr


def main():
    write = "--write" in sys.argv
    raw = io.open(dblayout.DETAIL_DISCOVERY, encoding="utf-8", newline="").read()      # 머리의 BOM 은 있는 그대로 둔다
    s = raw.replace("\r\n", "\n")
    s = re.sub(r'[ \t]*<entry\b[^>]*\ssrc="joy"[^>]*>.*?</entry>\n', "", s, flags=re.S)
    ids = set(re.findall(r'<entry name="[^"]*" id="(\d+)"', s))
    names = set(re.findall(r'<entry name="([^"]*)"', s))
    joy = list(mi.read_list("discovery"))
    if not joy:      # 원본이 없는데 쓰면 넣어 둔 줄이 모두 지워진다
        print(u"조이의 발견물 목록이 없다(tools/_raw/joy/discovery/list.tsv). 고치지 않는다")
        return 1
    lines = []
    for i, c, u, day in joy:
        name = c[u - 1]
        if i in ids or not name or A(name)[1:-1] in names:
            continue
        g = lambda k: mi.g(c, u + k)
        body = ["%s ★%s" % (g(3), g(1)) if g(1) else g(3)]
        for label, k in ((u"발견 방법", 5), (u"발견 경험", 6), (u"카드 포인트", 4), (u"카드 획득 경험", 7), (u"보고 명성", 8)):
            if g(k):
                body.append("%s: %s" % (label, g(k)))
        lines.append("  <entry name=%s id=%s src=\"joy\" at=%s>%s</entry>" % (A(name), A(i), A(day), dblayout.text("\n".join(body))))
    lines.sort()
    j = s.rindex("</details>")
    s = s[:j] + "".join(l + "\n" for l in lines) + s[j:]
    s = dblayout.put_legend(s, dblayout.DETAIL_DISCOVERY)
    print("넣는 발견물 %d 건" % len(lines))
    if s == raw.replace("\r\n", "\n"):
        print("바뀐 것 없음")
    elif write:
        with io.open(dblayout.DETAIL_DISCOVERY, "w", encoding="utf-8", newline="") as f:
            f.write(s.replace("\n", "\r\n"))
        print("씀: " + dblayout.DETAIL_DISCOVERY)
    else:
        print("--write 를 붙이면 파일을 고친다")
    return 0


if __name__ == "__main__":
    sys.exit(main())

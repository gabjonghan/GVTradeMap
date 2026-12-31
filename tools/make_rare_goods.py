# -*- coding: utf-8 -*-
"""희귀(희소) 교역품의 참고 표를 만들고, 아이템 자료의 빈 설명을 채운다

    python tools/make_rare_goods.py --write      (옵션이 없으면 건수만 본다. 다시 돌려도 같다)

읽는 것: tools/rare_goods.tsv (인벤 498/20870, 2024-08-27 의 목록 114건을 옮긴 것), item/items.xml, place/city.xml
만드는 것: guide/88_rare_goods.xml (분류가 구역, 교역품이 점. 끝냄을 적지 않는 참고 표)
고치는 것: item/items.xml 에서 설명이 빈 줄의 설명. 게임의 "희귀 교역 물품 정보" 창에는 이름이 없고 설명만 있어,
          설명이 비면 앱이 이름을 찾지 못한다(gvtrademap_cs_form.read_rare)
import_dhosql.py 로 items.xml 이나 city.xml 을 새로 만들면 다시 돌린다.
"""
import os
import re
import sys
import xml.etree.ElementTree as ET

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

A = dblayout.attr
FROM = {"shop": "교역소 판매", "gather": "낚시·채집·생산 등"}
# 글과 화면에서 확인한 값
NOTES = {
    "왕연어": "매각 100,000 (인벤 495/257624, 2026-01-24. 도시는 모름)",
    "크로브": "매각 72,600 (인벤 495/257624, 2026-01-24. 도시는 모름)",
    "피스타치오": "매각 41,600 (인벤 495/257624, 2026-01-24. 도시는 모름)",
    "육두구": "게임 화면에서는 희귀 교역품이 아니라 보통 교역품처럼 %가 나왔다(마르세이유, 2026-12-31)",
}


def main():
    is_write = "--write" in sys.argv
    here = os.path.dirname(os.path.abspath(__file__))
    rows = [l.rstrip("\n").split("\t") for l in open(os.path.join(here, "rare_goods.tsv"), encoding="utf-8") if not l.startswith("#")]
    path = dblayout.p("item", "items.xml")
    # 번호가 같은 다른 아이템이 있다(3033 은 토란과 테크닉). 번호와 이름을 함께 본다
    key = lambda no, name: (no, name.replace(" ", "").split("(")[0])
    names = {key(i.get("id"), i.get("name")): i.get("name") + i.get("sub", "") for i in ET.parse(path).getroot().iter("item")}
    shops = {}
    for city in ET.parse(dblayout.p("place", "city.xml")).getroot().iter("cityinfo"):
        for g in city.iter("group"):
            if g.get("name") != "[교역]":
                continue
            for i in g.iter("item"):
                if city.get("name") not in shops.setdefault(i.get("name"), []):
                    shops[i.get("name")].append(city.get("name"))
    raw = open(path, encoding="utf-8", newline="").read()
    filled, groups = 0, {}
    for no, kind, name, origin, text in rows:
        if key(no, name) not in names:
            print("번호와 이름이 맞지 않음:", no, name)
            continue
        name = names[key(no, name)]
        m = re.search(r'<item id="%s"([^>]* name="%s"[^>]*)></item>' % (no, re.escape(name)), raw)
        if m and text:
            # 이름·분류의 출처가 따로 적힌 줄은 그대로 두고 설명의 출처만 더한다
            tail = m.group(1) + (' text_src="inven" text_at="2024-08-27"' if ' src="' in m.group(1) else ' src="inven" at="2024-08-27"')
            raw = raw[:m.start()] + '<item id="%s"%s>%s</item>' % (no, tail, dblayout.text(text)) + raw[m.end():]
            filled += 1
        s = shops.get(name, [])
        note = FROM[origin] + (": " + ", ".join(s[:6]) + (" 외 %d곳" % (len(s) - 6) if len(s) > 6 else "") if s else "")
        groups.setdefault(kind, []).append((name, note, text + ("\n\n" + NOTES[name] if name in NOTES else "")))
    out = [dblayout.HEAD, '<gameinfo name="희귀 교역품" check="0">', "  <text>%s</text>" % dblayout.text(
        "교역소에서 파란 이름으로 나오고, 시세가 % 대신 \"보통가\", \"염가\" 같은 말로 나오는 교역품입니다(희소 교역품이라고도 합니다). 때를 잘 맞추면 아주 비싸게 팔립니다.\n"
        "내용은 얻는 방법과 파는 곳입니다. 더블클릭하면 파는 곳을 찾습니다.\n"
        "출처: 인벤 https://www.inven.co.kr/board/dho/498/20870 (2024-08-27). 파는 곳은 대항해시대 조이의 도시 자료")]
    for k, v in groups.items():
        out.append("  <group name=%s>" % A(k))
        out += ["    <point name=%s note=%s>%s</point>" % (A(n), A(t), dblayout.text(d)) for n, t, d in v]
        out.append("  </group>")
    out.append("</gameinfo>")
    print("희귀 교역품 %d건, 빈 설명을 채운 아이템 %d건" % (sum(map(len, groups.values())), filled))
    if is_write:
        dblayout.write(dblayout.p("guide", "88_rare_goods.xml"), out)
        open(path, "w", encoding="utf-8", newline="").write(raw)
    return 0


if __name__ == "__main__":
    sys.exit(main())

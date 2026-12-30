# -*- coding: utf-8 -*-
"""호칭별 시대 물품 표를 만든다: 어느 "때를 아는 자" 호칭을 달면 어느 도시에서 무엇을 살 수 있는가

    python tools/make_era_goods.py

시대가 걸린 물품은 월드 클락이 그 시대이거나, 그 시대의 호칭 "때를 아는 자(…)"를 달고 있으면 판다
(사용자 확인 2026-12-30. 조이의 호칭 설명도 "그 시기와 관련된 판매품을 볼 수 있다"이다).

읽는 것: place/city.xml 의 판매 줄 era(또는 investment 에 적힌 시대), item/items.xml 의 설명에 호칭이 적힌 아이템, guide/32_title.xml 의 호칭 이름
만드는 파일: guide/87_era_goods.xml (호칭이 구역, 물품이 점. 끝냄을 적지 않는 참고 표)
city.xml 을 고친 뒤에는 다시 돌린다. 손으로 고치지 말 것.
"""
import io
import os
import re
import sys
import xml.etree.ElementTree as ET

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

A = dblayout.attr


def eras(text):
    """"15세기 : 4, 5 / 16세기 : 1" -> [("15세기", "4"), ("15세기", "5"), ("16세기", "1")]. 기가 없으면 둘째가 "" """
    out = []
    for part in text.split("/"):
        part = part.strip()
        m = re.match(r"^(\d+세기)(.*)$", part)
        if not m:
            if part in ("기원전", "신화시대"):
                out.append((part, ""))
            else:
                print("시대를 알 수 없음:", text)
            continue
        periods = re.findall(r"\d+", m.group(2))
        out += [(m.group(1), p) for p in periods] or [(m.group(1), "")]
    return out


def main():
    titles = {}
    for p in ET.parse(dblayout.p("guide", "32_title.xml")).iter("point"):
        m = re.match(r"^때를 아는 자 ?\((.*)\)$", p.get("name"))
        if m:
            titles[m.group(1)] = p.get("name")
    groups = {t: {} for t in titles.values()}
    lines = 0

    def put(era_text, name, note):
        for c, k in eras(era_text):
            keys = [c + "-" + k] if k else [c] if c in titles else [x for x in titles if x.startswith(c + "-")]
            for key in keys:
                if key not in titles:
                    print("호칭이 없음:", key, name)
                    continue
                groups[titles[key]].setdefault(name, []).append(note)

    for city in ET.parse(dblayout.p("place", "city.xml")).getroot().iter("cityinfo"):
        for g in city.iter("group"):
            for i in g.iter("item"):
                era = i.get("era", "")
                if not era and "세기" in i.get("investment", ""):
                    era = i.get("investment")
                if not era:
                    continue
                lines += 1
                price = i.get("price", "")
                who = i.get("npc", "") or (price if i.get("option") else g.get("name").strip("[]"))
                put(era, i.get("name"), city.get("name") + " " + who + (" %s" % format(int(price), ",") if not i.get("option") and price.isdigit() and int(price) > 0 else ""))
    # 설명에만 호칭이 적힌 아이템("(17세기 3，4，5 호칭 착용시에만 구매 가능)", "17세기 4시기 호칭을 달고 있을 때 뜹니다")
    for i in ET.parse(dblayout.p("item", "items.xml")).getroot().iter("item"):
        t = (i.text or "").replace("，", ",")
        m = re.search(r"(\d+세기) ?([\d, ]+)(?:시기)? ?호칭", t)
        if m:
            lines += 1
            put(m.group(1) + " : " + m.group(2), i.get("name") + i.get("sub", ""), " ".join(t.split()))
    def order(t):
        m = re.search(r"(\d+)세기(?:-(\d))?", t)
        return (int(m.group(1)), int(m.group(2) or 0)) if m else (0, 0 if "신화" in t else 1)
    out = [dblayout.HEAD, '<gameinfo name="호칭별 시대 물품" check="0">', "  <text>%s</text>" % dblayout.text(
        "시대가 걸린 물품은 월드 클락이 그 시대이거나, 그 시대의 호칭 \"때를 아는 자\"를 달고 있으면 팝니다. \"15세기-1 호칭\"은 \"때를 아는 자(15세기-1)\"입니다. 내용은 파는 곳과 기본 가격입니다.\n"
        "출처: 대항해시대 조이 https://www.ssjoy.org/dho/title 과 도시 상세 (2026-12 수집)")]
    n = 0
    for t in sorted(groups, key=order):
        if not groups[t]:
            continue
        # 목록의 칸이 좁아 시대가 앞에 오게 쓴다: "때를 아는 자(15세기-1)" -> "15세기-1 호칭"
        out.append("  <group name=%s>" % A(re.search(r"\((.*)\)", t).group(1) + " 호칭"))
        for name in sorted(groups[t]):
            out.append("    <point name=%s note=%s />" % (A(name), A(" / ".join(dict.fromkeys(groups[t][name])))))
            n += 1
        out.append("  </group>")
    out.append("</gameinfo>")
    dblayout.write(dblayout.p("guide", "87_era_goods.xml"), out)
    print("시대가 걸린 줄 %d -> 호칭 %d, 물품 줄 %d. 물품이 없는 호칭: %s" % (lines, sum(1 for t in groups if groups[t]), n, ", ".join(t for t in sorted(groups, key=order) if not groups[t]) or "없음"))
    return 0


if __name__ == "__main__":
    sys.exit(main())

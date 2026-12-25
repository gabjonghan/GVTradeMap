# -*- coding: utf-8 -*-
# 조이의 도시 상세 쪽(tools/_raw/joy/city/pages)과 앱의 place/city.xml 판매 품목을 대조한다.
# 고치지 않고 차이만 적는다.
#   python tools/check_joy_city.py
# 결과: tools/_raw/joy/_report/city_sale.tsv (종류, 도시 번호, 도시, 묶음, 품목, 항목, 앱, 조이, 조이 수집 시각)
#
# 쪽의 "판매 아이템"은 판매자 탭이고 보이는 것은 첫 탭뿐이다. 나머지는 page.js 가 "숨은 표"로 붙여 두었고
# 판매자 이름이 없어 탭 이름의 순서로 맞춘다(머리줄이 "분류 아이템"으로 시작하는 표만).
import io
import os
import re
import sys
import xml.etree.ElementTree as ET

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

RAW = os.path.join(os.path.dirname(os.path.abspath(__file__)), "_raw", "joy")
NPC_GROUP = {
    "교역소주인": "[교역]", "도구점 주인": "[도구]", "대장장이": "[공방]", "대장장이 도제": "[공방]",
    "조선소주인": "[배]", "무기장인": "[대포]", "무기 장인": "[대포]", "제재소장인": "[추가장갑]",
    "돛제작자": "[돛]", "돛 제작자": "[돛]", "조각가": "[선수상]",
}
SALE_GROUPS = set(NPC_GROUP.values()) | {"[행상인]"}
nkey = lambda s: re.sub(u"[\\s()（）·,，♂♀]", "", s)
SUFFIX = re.compile(r"\((구입|금괴교환|교역품|식료품|머리|[^)]*구입[^)]*|대부호|시대 한정[^)]*)\)$")
num = lambda s: int(re.sub(r"[^\d]", "", s)) if re.sub(r"[^\d]", "", s or "") else None


def knum(s):
    """앱의 투자 표기(180k, 1500) -> 숫자"""
    s = (s or "").strip()
    if not s:
        return None
    return int(s[:-1]) * 1000 if s.endswith("k") else num(s)


def is_head(l):
    return "\t" in l and u"아이템" in l.split("\t") and u"분류" in l.split("\t")


def read_tables(ls):
    """줄 목록에서 머리줄에 '아이템' 칸이 있는 표를 모은다 -> [[(분류, 아이템, 발전도, 투자, 시대, 가격)]]"""
    tables, cur, head = [], None, None
    for l in ls:
        if is_head(l):
            head = [x.strip() for x in l.split("\t")]
            cur = []
            tables.append(cur)
        elif l.startswith("--- ") or "\t" not in l:
            cur = None
        elif cur is not None:
            a = [x.strip() for x in l.split("\t")]
            if len(a) == len(head) - 1 and head[0] == u"그룹":      # 묶음 칸이 위 줄과 합쳐진 줄
                a = [""] + a
            a += [""] * len(head)
            g = lambda n: a[head.index(n)] if n in head else ""
            # 값을 적는 칸이 '가격'이 아닌 표(금괴 교환 등)는 마지막 칸을 값으로 본다
            price = g(u"가격") if u"가격" in head else a[len(head) - 1]
            cur.append((g(u"분류"), g(u"아이템"), g(u"발전도"), g(u"투자"), g(u"시대"), price))
    return tables


def parse_page(path):
    """-> (수집 시각, {판매자: [(분류, 아이템, 발전도, 투자, 시대, 가격)]}, 문제)"""
    ls = io.open(path, encoding="utf-8-sig").read().split("\n")
    ls = [l.rstrip("\r") for l in ls]
    m = re.search(r"opened (\S+)", ls[0])
    at = m.group(1) if m else ""
    try:
        i = next(k for k, l in enumerate(ls) if l.strip() == u"판매 아이템")
    except StopIteration:
        return at, {}, ""
    # 보이는 부분은 "정보 등록" 까지다(그 뒤는 댓글이고 댓글에도 표가 붙어 있을 수 있다)
    e = next((k for k in range(i, len(ls)) if ls[k].startswith(u"정보 등록")), len(ls))
    h = next((k for k in range(e, len(ls)) if ls[k].startswith(u"=====숨은 표")), len(ls))
    tabs = []
    k = i + 1
    while k < e and not is_head(ls[k]):
        if ls[k].strip():
            tabs.append(ls[k].strip())
        k += 1
    # 탭 이름 뒤에 고른 탭(첫 탭) 이름이 한 번 더 나온다
    if len(tabs) >= 2 and tabs[-1].replace(" ", "") == tabs[0].replace(" ", ""):
        tabs = tabs[:-1]
    tables = read_tables(ls[k:e])[:1] + read_tables(ls[h:])
    bad = "" if len(tables) == len(tabs) else u"탭 %d 개, 표 %d 개" % (len(tabs), len(tables))
    return at, (dict(zip(tabs, tables)) if not bad else {}), bad


def app_sales():
    """-> {도시: {(묶음, 이름 키): [줄 속성]}}"""
    r = {}
    for c in ET.parse(dblayout.CITY).getroot().iter("cityinfo"):
        d = r.setdefault(c.get("name"), {})
        for g in c.iter("group"):
            if g.get("name") not in SALE_GROUPS:
                continue
            for it in g.iter("item"):
                if it.get("option") not in (None, "", "*"):
                    continue
                d.setdefault((g.get("name"), nkey(it.get("name"))), []).append(it.attrib)
    return r


def main():
    app = app_sales()
    out = [u"종류\t도시 번호\t도시\t묶음\t품목\t항목\t앱\t조이\t조이 수집 시각"]
    stat = {"같음": 0, "다름": 0, "조이에만": 0, "앱에만": 0}
    cities = nocity = 0
    notes = []
    lst = io.open(os.path.join(RAW, "city", "list.tsv"), encoding="utf-8-sig").read().split("\n")
    for l in lst:
        a = l.split("\t")
        if len(a) < 5:
            continue
        cid, city = a[3].rsplit("/", 1)[-1], a[4].strip()
        p = os.path.join(RAW, "city", "pages", cid + ".txt")
        if not os.path.exists(p):
            notes.append("쪽 없음: %s %s" % (cid, city))
            continue
        at, sellers, bad = parse_page(p)
        if bad:
            notes.append("%s %s: %s" % (cid, city, bad))
        cities += 1
        if city == u"길드 개척도시" and u"뉴네덜란드1" in app:     # 지도의 개척도시 자리 모두에 같은 내용을 넣는다. 하나로 견준다
            city = u"뉴네덜란드1"
        if city not in app:
            nocity += 1
            n = sum(len(v) for v in sellers.values())
            if n:
                notes.append("앱에 없는 도시: %s %s (조이 판매 품목 %d 줄)" % (cid, city, n))
        mine = dict(app.get(city, {}))
        alias = {}
        for (g0, k0), rs0 in mine.items():
            b0 = nkey(SUFFIX.sub("", rs0[0].get("name", "")))
            if b0 != k0:
                alias.setdefault((g0, b0), k0)
        seen = set()
        for npc, rows in sellers.items():
            g = NPC_GROUP.get(npc, "[행상인]")
            for kind, item, prog, inv, era, price in rows:
                key = nkey(item)
                if (g, key) not in mine:
                    # 입수 방법이 붙은 이름: 조이 "스웨덴 민족 의상(구입)♀" = 앱 "스웨덴 민족 의상", 앱 "드라이제 피스톨(구입)" = 조이 "드라이제 피스톨"
                    b = nkey(SUFFIX.sub("", re.sub(u"[♂♀]", "", item).strip()))
                    key = b if (g, b) in mine else alias.get((g, b), alias.get((g, key), key))
                if (g, key) not in mine:
                    stat["조이에만"] += 1
                    out.append("\t".join([u"조이에만", cid, city, g, item, npc, "", price, at]))
                    continue
                seen.add((g, key))
                rs = mine[(g, key)]
                jp = num(price)
                if g == "[교역]" and jp:
                    jp = int(round(jp / 1.143))
                best = None
                for r in rs:
                    d = []
                    ap = num(r.get("price", "")) if r.get("price", "-1") != "-1" else None
                    if ap != jp and jp is not None:        # 조이에 값이 없으면 견줄 수 없다
                        d.append((u"가격", r.get("price", ""), "%s (기본가 %s)" % (price, jp) if g == "[교역]" else price))
                    if knum(r.get("investment")) != num(inv):
                        d.append((u"투자", r.get("investment", ""), inv))
                    pa, pj = r.get("progress", ""), prog
                    if (num(pa), bool(pa)) != (num(pj), bool(pj)) and not (pa == u"필요" and pj):
                        d.append((u"발전도", pa, pj))
                    if re.sub(r"[\s/]", "", r.get("era", "")) != re.sub(r"[\s/]", "", era):
                        d.append((u"시대", r.get("era", ""), era))
                    if best is None or len(d) < len(best):
                        best = d
                if not best:
                    stat["같음"] += 1
                else:
                    stat["다름"] += 1
                    for f, x, y in best:
                        out.append("\t".join([u"다름", cid, city, g, item, f, x, y, at]))
        for (g, key), rs in mine.items():
            if (g, key) in seen:
                continue
            r = rs[0]
            # 조합 판매처(모험가조합 등)는 도시 쪽이 아니라 건물 쪽에 있다
            if re.match(u"(모험|상인|해양|종합)", r.get("npc", "")):
                continue
            stat["앱에만"] += 1
            out.append("\t".join([u"앱에만", cid, city, g, r.get("name", ""), r.get("npc", ""), r.get("price", ""), "", at]))
    rep = os.path.join(RAW, "_report")
    if not os.path.isdir(rep):
        os.makedirs(rep)
    io.open(os.path.join(rep, "city_sale.tsv"), "w", encoding="utf-8-sig", newline="\n").write("\n".join(out) + "\n")
    print("도시 쪽 %d (앱에 없는 도시 %d)" % (cities, nocity))
    print("판매 품목  같음 %(같음)d  다름 %(다름)d  조이에만 %(조이에만)d  앱에만 %(앱에만)d" % stat)
    for n in notes:
        print("  " + n)


if __name__ == "__main__":
    main()

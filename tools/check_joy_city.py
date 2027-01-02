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


PRIMARY = set(NPC_GROUP)      # 묶음의 기본 판매자. 앱의 줄에 npc 가 없으면 이들이다
SAME_NPC = {u"대장장이 도제": u"대장장이"}      # 같은 판매자로 치는 이름(사용자 결정 2026-12-25: 도제를 따로 적지 않는다)
gkey = lambda s: re.sub(u"[\\s()（）·,，]", "", s)


def keys(name):
    """이름을 견주는 세 단계: 그대로 / 입수 방법 꼬리표((구입) 등)를 뗀 것 / 성별 기호까지 뗀 것
    성별만 다른 품목(♂·♀)이 서로 다른 줄이므로 성별을 무시하는 것은 마지막에만 쓴다"""
    g = "".join(re.findall(u"[♂♀]", name))
    base = nkey(SUFFIX.sub("", re.sub(u"[♂♀]", "", name).strip()))
    return (gkey(name), base + g, base)


def joy_price(g, price):
    """교역소 가격은 조이 값(세금 포함)을 1.143 으로 나눈 기본가로 견준다"""
    p = num(price)
    if g == "[교역]" and p:
        p = int(round(p / 1.143))
    return p


def diff(d, g, row):
    """앱의 줄 d 와 조이의 줄 row(판매자, 분류, 아이템, 발전도, 투자, 시대, 가격) -> [(항목, 앱, 조이)]"""
    npc, kind, item, prog, inv, era, price = row
    r = []
    jp = joy_price(g, price)
    ap = num(d.get("price", "")) if d.get("price", "-1") != "-1" else None
    if ap != jp and jp is not None:        # 조이에 값이 없으면 견줄 수 없다
        r.append((u"가격", d.get("price", ""), "%s (기본가 %s)" % (price, jp) if g == "[교역]" else price))
    if knum(d.get("investment")) != num(inv):
        r.append((u"투자", d.get("investment", ""), inv))
    pa = d.get("progress", "")
    if (num(pa), bool(pa)) != (num(prog), bool(prog)) and not (pa == u"필요" and prog):
        r.append((u"발전도", pa, prog))
    if re.sub(r"[\s/]", "", d.get("era", "")) != re.sub(r"[\s/]", "", era):
        r.append((u"시대", d.get("era", ""), era))
    return r


def npc_ok(d, npc):
    """앱의 줄이 그 판매자의 것인가. npc 가 없는 줄은 묶음의 판매자 누구의 것일 수도 있다"""
    a = d.get("npc", "").replace(" ", "")
    return not a or a == npc.replace(" ", "")


def match(app, rows, g):
    """한 묶음에서 앱의 줄과 조이의 줄을 하나씩 짝짓는다 -> (짝 [(앱 번호, 조이 번호)], 앱에만 [번호], 조이에만 [번호])
    판매자가 같은 줄끼리만 짝짓는다(같은 이름을 판매자마다 다른 값으로 판다).
    이름이 정확히 같은 것부터, 그 안에서는 값까지 같은 것부터 짝지어 다른 줄의 짝을 빼앗지 않게 한다"""
    ak = [keys(d.get("name", "")) for d in app]
    rk = [keys(r[2]) for r in rows]
    fa, fr, pairs = set(range(len(app))), set(range(len(rows))), []
    for lv in range(3):
        for exact in (True, False):
            for ri in sorted(fr):
                for ai in sorted(fa):
                    if ak[ai][lv] == rk[ri][lv] and npc_ok(app[ai], rows[ri][0]) and not (exact and diff(app[ai], g, rows[ri])):
                        pairs.append((ai, ri))
                        fa.discard(ai)
                        fr.discard(ri)
                        break
    return sorted(pairs, key=lambda x: x[1]), sorted(fa), sorted(fr)


def merge_sellers(sellers):
    """같은 판매자로 치는 이름(SAME_NPC)의 표를 하나로 합친다. 도제의 줄은 대장장이에 없는 품목만 더한다
    (도제의 표는 발전도 칸이 빈 같은 품목이라 그대로 더하면 줄이 겹친다)"""
    r = dict((k, list(v)) for k, v in sellers.items())
    for alias, main in SAME_NPC.items():
        if alias in r:
            have = set(gkey(x[1]) for x in r.get(main, []))
            r.setdefault(main, []).extend(x for x in r.pop(alias) if gkey(x[1]) not in have)
    return r


def uniq(rows):
    r = []
    for x in rows:
        if x not in r:
            r.append(x)
    return r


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
    # 본문은 "정보 등록" 까지다(그 뒤는 댓글이고 댓글에도 표나 "판매 아이템" 이라는 줄이 있을 수 있다)
    e = next((k for k in range(len(ls)) if ls[k].startswith(u"정보 등록")), len(ls))
    try:
        i = next(k for k in range(e) if ls[k].strip() == u"판매 아이템")
    except StopIteration:
        return at, {}, ""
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
    """-> {도시: {묶음: [줄 속성]}}"""
    r = {}
    for c in ET.parse(dblayout.CITY).getroot().iter("cityinfo"):
        d = r.setdefault(c.get("name"), {})
        for g in c.iter("group"):
            if g.get("name") not in SALE_GROUPS:
                continue
            for it in g.iter("item"):
                if it.get("option") not in (None, "", "*"):
                    continue
                d.setdefault(g.get("name"), []).append(dict(it.attrib))
    return r


def is_guild_npc(d):
    """조합 판매처(모험가조합 등)는 도시 쪽이 아니라 건물 쪽에 있다"""
    return bool(re.match(u"(모험|상인|해양|종합)", d.get("npc", "")))


def main():
    app = app_sales()
    out = [u"종류\t도시 번호\t도시\t묶음\t품목\t항목\t앱\t조이\t조이 수집 시각"]
    stat = {"같음": 0, "다름": 0, "조이에만": 0, "앱에만": 0, "앱 중복": 0}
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
        if bad:        # 탭과 표가 맞지 않으면 어느 판매자의 표인지 모른다. 견주지 않는다
            notes.append("견주지 않음 %s %s: %s" % (cid, city, bad))
            continue
        cities += 1
        if city == u"길드 개척도시" and u"뉴네덜란드1" in app:     # 지도의 개척도시 자리 모두에 같은 내용을 넣는다. 하나로 견준다
            city = u"뉴네덜란드1"
        if city not in app:
            nocity += 1
            n = sum(len(v) for v in sellers.values())
            if n:
                notes.append("앱에 없는 도시: %s %s (조이 판매 품목 %d 줄)" % (cid, city, n))
        mine = app.get(city, {})
        joy = {}
        for npc, rows in merge_sellers(sellers).items():
            for r in rows:
                joy.setdefault(NPC_GROUP.get(npc, "[행상인]"), []).append((npc,) + tuple(r))
        for g in sorted(set(mine) | set(joy)):
            ds, rows = mine.get(g, []), uniq(joy.get(g, []))
            pairs, only_app, only_joy = match(ds, rows, g)
            for ai, ri in pairs:
                d = diff(ds[ai], g, rows[ri])
                stat["다름" if d else "같음"] += 1
                for f, x, y in d:
                    out.append("\t".join([u"다름", cid, city, g, rows[ri][2], f, x, y, at]))
            for ri in only_joy:
                stat["조이에만"] += 1
                out.append("\t".join([u"조이에만", cid, city, g, rows[ri][2], rows[ri][0], "", rows[ri][6], at]))
            for ai in only_app:
                d = ds[ai]
                if is_guild_npc(d) and not any(is_guild_npc({"npc": r[0]}) for r in rows):
                    continue
                stat["앱에만"] += 1
                out.append("\t".join([u"앱에만", cid, city, g, d.get("name", ""), d.get("npc", ""), d.get("price", ""), "", at]))
            # 출처 말고는 모두 같은 줄이 둘
            seen = []
            for d in ds:
                k = sorted((x, y) for x, y in d.items() if x not in ("src", "at"))
                if k in seen:
                    stat["앱 중복"] += 1
                    out.append("\t".join([u"앱 중복", cid, city, g, d.get("name", ""), d.get("npc", ""), d.get("price", ""), "", at]))
                seen.append(k)
    rep = os.path.join(RAW, "_report")
    if not os.path.isdir(rep):
        os.makedirs(rep)
    io.open(os.path.join(rep, "city_sale.tsv"), "w", encoding="utf-8-sig", newline="\n").write("\n".join(out) + "\n")
    print("도시 쪽 %d (앱에 없는 도시 %d)" % (cities, nocity))
    print("판매 품목  같음 %(같음)d  다름 %(다름)d  조이에만 %(조이에만)d  앱에만 %(앱에만)d  앱 중복 %(앱 중복)d" % stat)
    for n in notes:
        print("  " + n)


if __name__ == "__main__":
    main()

# -*- coding: utf-8 -*-
# 조이의 도시 상세 쪽(tools/_raw/joy/city/pages)의 판매 품목을 place/city.xml 에 반영한다.
#   python tools/make_joy_city.py            무엇이 바뀌는지만 본다
#   python tools/make_joy_city.py --write    파일을 고친다(다시 돌려도 같다)
#
# 규칙(사용자 결정 2026-12-25):
#   - 값이 다르면 조이 값으로 바꾼다. 조이 쪽 칸이 비어 있으면 지금 값을 그대로 둔다.
#   - 조이에만 있는 품목은 그 묶음 끝에 넣는다. 묶음이 없으면 만든다.
#   - 같은 도시·묶음에서 조이에만 있는 것 하나와 앱에만 있는 것 하나가 가격이 같고, 조이의 이름이 item/items.xml 에 없으면
#     이름이 바뀐 것으로 보고 이름만 바꾼다(items.xml 등의 이름은 따로 바꾸고 tools/item_renames.tsv 에 적는다).
#     조이의 이름이 이미 있는 아이템이면 다른 품목이므로 새로 넣는다.
#   - 앱에만 있는 품목은 지우지 않는다.
#   - 고치거나 넣은 줄에는 src="joy" at="수집한 날" 을 붙인다.
#   - 지도에 없는 도시(world/worldinfos.xml 에 없는 이름)는 넣지 않는다.
# 교역소 가격은 조이 값(세금 포함)을 1.143 으로 나눈 기본가로 적는다(import_dhosql.py 와 같다).
import datetime
import io
import os
import re
import sys
from xml.sax.saxutils import unescape

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout
import check_joy_city as cj

RAW = cj.RAW
ORDER = ["[교역]", "[도구]", "[공방]", "[인물]", "[배]", "[조선공]", "[대포]", "[추가장갑]", "[돛]", "[선수상]", "[행상인]", "[부관]", "[할 일]"]
ATTR = re.compile(r'([\w]+)="([^"]*)"')
ATTR_ORDER = ["name", "option", "price", "investment", "progress", "era", "kind", "npc", "note", "src", "at"]
UN = {"&quot;": '"', "&apos;": "'"}
num, knum, nkey = cj.num, cj.knum, cj.nkey


KINDS = {}


def kfmt(v):
    return "%dk" % (v // 1000) if v % 1000 == 0 else str(v)


def era_text(s):
    """조이의 시대 칸은 줄이 붙어 있다: "15세기 : 4, 516세기 : 1, 2" -> "15세기 : 4, 5 / 16세기 : 1, 2" """
    return " / ".join(x.strip() for x in re.split(r"(?<=.)(?=1\d세기)", s.strip()) if x.strip())


def date_of(at):
    """쪽 첫 줄의 연 시각(UTC) -> 한국 날짜"""
    try:
        t = datetime.datetime.strptime(at[:19], "%Y-%m-%dT%H:%M:%S") + datetime.timedelta(hours=9)
        return t.strftime("%Y-%m-%d")
    except ValueError:
        return at[:10]


def parse_item(line):
    return dict((k, unescape(v, UN)) for k, v in ATTR.findall(line))


def item_line(d):
    keys = [k for k in ATTR_ORDER if k in d] + [k for k in d if k not in ATTR_ORDER]
    return "\t  <item " + " ".join("%s=%s" % (k, dblayout.attr(d[k])) for k in keys) + " />"


def kind_map(lines):
    """앱의 분류 표기: "교역품식료품" -> "교역품 (식료품)" """
    r = {}
    for l in lines:
        m = re.search(r' kind="([^"]*)"', l)
        if m:
            k = unescape(m.group(1), UN)
            r.setdefault(re.sub(r"[\s()]", "", k), k)
    return r


def joy_cities():
    """-> {도시: (날짜, [(묶음, 판매자, 분류, 아이템, 발전도, 투자, 시대, 가격)])}"""
    r = {}
    for l in io.open(os.path.join(RAW, "city", "list.tsv"), encoding="utf-8-sig").read().split("\n"):
        a = l.split("\t")
        if len(a) < 5:
            continue
        p = os.path.join(RAW, "city", "pages", a[3].rsplit("/", 1)[-1] + ".txt")
        if not os.path.exists(p):
            continue
        at, sellers, bad = cj.parse_page(p)
        if bad:
            print("  건너뜀 %s: %s" % (a[4], bad))
            continue
        rows = []
        for npc, rs in sellers.items():
            g = cj.NPC_GROUP.get(npc, "[행상인]")
            for kind, item, prog, inv, era, price in rs:
                rows.append((g, npc, kind, item, prog, inv, era, price))
        r[a[4].strip()] = (date_of(at), rows)
    # 조이의 "길드 개척도시" 한 쪽이 지도의 개척도시 자리(뉴네덜란드1 등) 모두의 내용이다
    if GUILD in r:
        for n in guild_cities():
            r[n] = r[GUILD]
        del r[GUILD]
    return r


GUILD = u"길드 개척도시"


def guild_cities():
    t = io.open(dblayout.WORLDINFOS, encoding="utf-8-sig").read()
    return re.findall(r'<info name="([^"]+)"[^>]*info_type="GuildCity"', t)


def joy_price(g, price):
    p = num(price)
    if g == "[교역]" and p:
        p = int(round(p / 1.143))
    return p


def update(d, g, row, day):
    """줄 하나를 조이 값으로. 바뀐 칸 이름들을 돌려준다"""
    _, npc, kind, item, prog, inv, era, price = row
    ch = []
    jp = joy_price(g, price)
    ap = num(d.get("price", "")) if d.get("price", "-1") != "-1" else None
    if jp is not None and ap != jp:
        d["price"] = str(jp)
        ch.append("가격")
    ji = num(inv)
    if ji is not None and knum(d.get("investment")) != ji:
        d["investment"] = kfmt(ji)
        d.setdefault("option", "*")
        ch.append("투자")
    pa = d.get("progress", "")
    if prog and (num(pa) != num(prog) if num(prog) is not None else not pa):
        d["progress"] = prog
        ch.append("발전도")
    if era and re.sub(r"[\s/]", "", d.get("era", "")) != re.sub(r"[\s/]", "", era):
        d["era"] = era_text(era)
        ch.append("시대")
    # 분류: 앱에 있는 표기로 바꿀 수 있을 때만 견준다
    jk = KINDS.get(re.sub(r"[\s()]", "", kind))
    if jk and d.get("kind", "") != jk and not d.get("kind", "").startswith(jk + " ("):     # 앱 쪽이 더 자세하면 둔다
        d["kind"] = jk
        ch.append("분류")
    if ch:
        d["src"], d["at"] = "joy", day
    return ch


def new_item(g, row, day, kinds):
    _, npc, kind, item, prog, inv, era, price = row
    d = {"name": re.sub(r"\s*,\s*", "·", item)}
    if num(inv) is not None:
        d["option"] = "*"
    jp = joy_price(g, price)
    d["price"] = str(jp) if jp is not None else "-1"
    if num(inv) is not None:
        d["investment"] = kfmt(num(inv))
    if prog:
        d["progress"] = prog
    if era:
        d["era"] = era_text(era)
    if kind:
        d["kind"] = kinds.get(re.sub(r"[\s()]", "", kind), kind)
    if g == "[행상인]" or npc not in cj.NPC_GROUP:
        d["npc"] = npc
    d["src"], d["at"] = "joy", day
    return d


def main():
    write = "--write" in sys.argv
    raw = io.open(dblayout.CITY, encoding="utf-8-sig").read()
    lines = raw.replace("\r\n", "\n").split("\n")
    kinds = kind_map(lines)
    KINDS.update(kinds)
    # 이름을 바꾼 뒤에도 같은 판정이 나오도록, 바꾼 새 이름은 "있는 아이템"으로 치지 않는다
    renamed = set()
    rf = os.path.join(os.path.dirname(os.path.abspath(__file__)), "item_renames.tsv")
    for l in io.open(rf, encoding="utf-8"):
        a = l.rstrip("\n").split("\t")
        if len(a) == 2:
            renamed.add(nkey(a[1]))
    known = set(nkey(r["name"]) for r in dblayout.read_items()) - renamed
    joy = joy_cities()
    # 지도에는 있는데 파일에 없는 도시는 빈 칸을 만들어 둔다
    world = set(re.findall(r'<info name="([^"]+)"', io.open(dblayout.WORLDINFOS, encoding="utf-8-sig").read()))
    have = set(re.findall(r'<cityinfo name="([^"]+)">', raw))
    end = max(k for k, l in enumerate(lines) if "</cityinfo_root>" in l)
    for n in [n for n in joy if n in world and n not in have and joy[n][1]]:
        lines[end:end] = ['  <cityinfo name="%s">' % n, "  </cityinfo>"]
        end += 2
    log = []
    stat = {"고침": 0, "이름 바꿈": 0, "넣음": 0, "그대로 둔 앱에만": 0, "값이 엇갈려 둠": 0}
    out = []
    i = 0
    while i < len(lines):
        m = re.match(r'\s*<cityinfo name="([^"]+)">', lines[i])
        if not m or unescape(m.group(1), UN) not in joy:
            out.append(lines[i])
            i += 1
            continue
        city = unescape(m.group(1), UN)
        day, rows = joy.pop(city)
        e = next(k for k in range(i, len(lines)) if "</cityinfo>" in lines[k])
        head, block, tail = lines[i], lines[i + 1:e], lines[e]
        # 묶음별로 나눈다: [(이름, [줄])]
        groups = []
        for l in block:
            gm = re.match(r'\s*<group name="([^"]+)">', l)
            if gm:
                groups.append((gm.group(1), []))
            elif "</group>" in l:
                pass
            elif groups:
                groups[-1][1].append(l)
        gd = dict(groups)
        for g in sorted(set(r[0] for r in rows), key=ORDER.index):
            if g not in gd:
                pos = next((k for k, (n, _) in enumerate(groups) if n in ORDER and ORDER.index(n) > ORDER.index(g)), len(groups))
                groups.insert(pos, (g, []))
                gd[g] = groups[pos][1]
            ls = gd[g]
            items = [parse_item(l) if "<item " in l else None for l in ls]
            sale = [k for k, d in enumerate(items) if d is not None and d.get("option") in (None, "", "*")]
            by = {}
            for k in sale:
                by.setdefault(nkey(items[k]["name"]), []).append(k)
            alias = {}
            for k in sale:
                b = nkey(cj.SUFFIX.sub("", items[k]["name"]))
                alias.setdefault(b, nkey(items[k]["name"]))
            jrows = {}
            order = []
            for r in rows:
                if r[0] != g:
                    continue
                key = nkey(r[3])
                if key not in by:
                    b = nkey(cj.SUFFIX.sub("", re.sub(u"[♂♀]", "", r[3]).strip()))
                    key = b if b in by else alias.get(b, alias.get(key, key))
                if key not in jrows:
                    order.append(key)
                jrows.setdefault(key, []).append(r)
            seen = set()
            only_joy = []
            for key in order:
                rs = jrows[key]
                if key not in by:
                    only_joy.append(rs)
                    continue
                seen.add(key)
                # 판매자 둘이 같은 품목을 다른 값으로 팔면 어느 줄인지 알 수 없다
                vals = set((joy_price(g, r[7]), num(r[5]), r[4], r[6]) for r in rs)
                if len(vals) > 1 and len(by[key]) != len(rs):
                    stat["값이 엇갈려 둠"] += 1
                    log.append("\t".join(["엇갈림", city, g, rs[0][3], "", ""]))
                    continue
                for n, r in enumerate(rs):
                    k = by[key][min(n, len(by[key]) - 1)] if len(vals) > 1 else by[key][0]
                    before = dict(items[k])
                    ch = update(items[k], g, r, day)
                    if ch:
                        stat["고침"] += 1
                        for c in ch:
                            f = {"가격": "price", "투자": "investment", "발전도": "progress", "시대": "era", "분류": "kind"}[c]
                            log.append("\t".join(["고침", city, g, items[k]["name"], c, before.get(f, ""), items[k][f]]))
                    if len(vals) == 1:
                        break
            only_app = [k for key, ks in by.items() if key not in seen for k in ks]
            # 이름이 바뀐 것: 가격이 같은 한 쌍
            for rs in list(only_joy):
                jp = joy_price(g, rs[0][7])
                cand = [k for k in only_app if jp is not None and num(items[k].get("price", "")) == jp]
                same = [x for x in only_joy if joy_price(g, x[0][7]) == jp]
                if len(cand) == 1 and len(same) == 1 and nkey(rs[0][3]) not in known:
                    k = cand[0]
                    old = items[k]["name"]
                    items[k]["name"] = re.sub(r"\s*,\s*", "·", rs[0][3])
                    update(items[k], g, rs[0], day)
                    items[k]["src"], items[k]["at"] = "joy", day
                    only_app.remove(k)
                    only_joy.remove(rs)
                    stat["이름 바꿈"] += 1
                    log.append("\t".join(["이름 바꿈", city, g, old, "이름", old, items[k]["name"]]))
            for rs in only_joy:
                for r in rs[:1]:
                    d = new_item(g, r, day, kinds)
                    items.append(d)
                    ls.append("")
                    stat["넣음"] += 1
                    log.append("\t".join(["넣음", city, g, d["name"], r[1], "", d["price"]]))
            for k in only_app:
                if re.match(u"(모험|상인|해양|종합)", items[k].get("npc", "")):
                    continue
                stat["그대로 둔 앱에만"] += 1
                log.append("\t".join(["앱에만(둠)", city, g, items[k]["name"], items[k].get("npc", ""), items[k].get("price", ""), ""]))
            gd[g][:] = [item_line(d) if d is not None else l for d, l in zip(items, ls)]
        out.append(head)
        for n, ls in groups:
            if not ls:
                continue
            out.append('\t<group name="%s">' % n)
            out.extend(ls)
            out.append("\t</group>")
        out.append(tail)
        i = e + 1
    for city, (day, rows) in sorted(joy.items()):
        if rows:
            log.append("\t".join(["지도에 없는 도시", city, "", "판매 품목 %d 줄" % len(rows), "", "", ""]))
    rep = os.path.join(RAW, "_report")
    io.open(os.path.join(rep, "city_apply.tsv"), "w", encoding="utf-8-sig", newline="\n").write(
        "종류\t도시\t묶음\t품목\t항목\t앞\t뒤\n" + "\n".join(log) + "\n")
    print("  ".join("%s %d" % kv for kv in stat.items()))
    body = "\n".join(out)
    if body == raw.replace("\r\n", "\n"):
        print("바뀐 것 없음")
    elif write:
        body = dblayout.put_legend(body, dblayout.CITY).replace("\n", "\r\n")
        with io.open(dblayout.CITY, "w", encoding="utf-8-sig", newline="") as f:
            f.write(body)
        print("씀: " + dblayout.CITY)
    else:
        print("--write 를 붙이면 파일을 고친다")


if __name__ == "__main__":
    main()

# -*- coding: utf-8 -*-
"""조이의 목록(장비품, 선박, 레시피 책)에만 있는 아이템을 item/items.xml 에 넣고, 이름이 바뀐 것을 찾는다

    python tools/make_joy_items.py            무엇이 바뀌는지만 본다
    python tools/make_joy_items.py --write    items.xml 에 새 아이템을 넣는다(다시 돌려도 같다)

읽는 것: tools/_raw/joy/<equipment|ship|recipeBook>/list.tsv, listlog.tsv(쪽의 수집 시각)
쓰는 것: item/items.xml (새 줄에는 src="joy" at="수집한 날"), tools/_raw/joy/_report/items_apply.tsv

- name 은 게임 속 이름(목록의 이름 칸), sub 는 부기명(조이가 붙인 괄호·♂♀)이다(사용자 결정 2026-12-26: 실제 명칭과
  부기명을 따로 둔다). 앱은 둘을 붙여 한 이름으로 쓴다. 아래에서 "온전한 이름"은 name + sub 다.
- 번호(id)가 items.xml 에 없는 것만 넣는다. 이름은 조이의 온전한 이름(괄호·♂♀ 포함)이다. 게임에서는 이름이 같은
  아이템이 있고 조이가 괄호로 구분한다(사용자 확인 2026-12-26). 괄호까지 같은 이름의 줄이 이미 있으면 넣지 않고 보고서에 적는다.
- 분류: 장비품은 목록의 "분류" 칸에서(몸·머리·다리·팔 → "○ 장비품", 장신구, 그 밖은 "무기/도구"),
  선박은 ship/ship.xml 에 있으면 그 크기("대형갤리" 등), 없으면 "선박", 레시피 책은 "레시피".
- 설명은 목록에 있는 값으로 한 줄을 만든다(상세 쪽을 받으면 그것으로 바꿀 것).
- 이름이 바뀐 것(번호는 같고 이름이 다른 것)은 고치지 않고 보고서에만 적는다. 이름은 판매 목록·선박·레시피의
  이름과 맞물려 있어 하나씩 보고 바꾼다(tools/item_renames.tsv).
- 소비품은 목록을 다 받은 뒤에 넣는다.
import_dhosql.py --write 로 items.xml 을 새로 만들면 이 줄들이 사라지므로 뒤에 다시 돌린다.
"""
import datetime
import io
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

RAW = os.path.join(dblayout.ROOT, "tools", "_raw", "joy")
EQUIP = {u"몸": u"몸 장비품", u"머리": u"머리 장비품", u"다리": u"다리 장비품", u"팔": u"팔 장비품", u"장신구": u"장신구"}
bare = lambda s: re.sub(u"[\\s·,，♂♀&＆]", "", re.sub(u"[(（][^()（）]*[)）]", "", s))      # 괄호 안과 성별 기호를 뺀 이름
nkey = lambda s: re.sub(u"[\\s()（）·,，♂♀&＆]", "", s)


def read_list(kind):
    """-> [(번호, 칸들, 이름 칸의 자리, 수집한 날)]"""
    folder = os.path.join(RAW, kind)
    path = os.path.join(folder, "list.tsv")
    if not os.path.exists(path):
        return []
    day = datetime.datetime.fromtimestamp(os.path.getmtime(path)).strftime("%Y-%m-%d")
    pages = {}
    log = os.path.join(folder, "listlog.tsv")
    if os.path.exists(log):
        for line in io.open(log, encoding="utf-8-sig"):
            c = line.rstrip("\n").split("\t")
            if len(c) >= 2:
                pages[c[0].strip()] = c[1].strip()[:10]
    rows = []
    for line in io.open(path, encoding="utf-8-sig"):
        c = [x.strip() for x in line.rstrip("\n").split("\t")]
        u = [i for i, v in enumerate(c) if re.match(r"^/dho/[A-Za-z]+/[0-9]+$", v)]
        if u:
            rows.append((c[u[0]].rsplit("/", 1)[1], c, u[0], pages.get(c[0], day)))
    return rows


def g(c, i):
    return c[i] if i < len(c) else ""


def equipment(c, u):
    # 번호 | 장비품 | 분류 | 내구 | 공격 | 방어 | 복장 | 변장 | 사용효과 | 스킬 | 장비효과
    kind = g(c, u + 2)
    parts = [kind]
    for label, i in ((u"내구", 3), (u"공격", 4), (u"방어", 5), (u"복장", 6), (u"변장", 7)):
        if g(c, u + i):
            parts.append(label + " " + g(c, u + i))
    for i in (8, 9):
        if g(c, u + i):
            parts.append(g(c, u + i))
    return EQUIP.get(kind, u"무기/도구"), " / ".join(p for p in parts if p)


def ship(c, u):
    # 번호 | 선박 | 모험 Lv | 교역 Lv | 전투 Lv | 내구도 | 세로돛 | 가로돛 | 선회 | 내파 | 장갑 | 선실 | 창고
    labels = [u"모험", u"교역", u"전투", u"내구", u"세로돛", u"가로돛", u"선회", u"내파", u"장갑", u"선실", u"창고"]
    v = [g(c, u + 2 + i) for i in range(len(labels))]
    return u"선박", u"필요 레벨 %s/%s/%s / " % tuple(v[:3]) + " / ".join("%s %s" % (l, x) for l, x in zip(labels[3:], v[3:]) if x)


def recipe_book(c, u):
    # 번호 | 분류 | 레시피 책 | NPC   (이름 칸이 분류 뒤에 있다)
    return u"레시피", u" / ".join(x for x in (g(c, u + 1), g(c, u + 3)) if x)


def ship_sizes():
    """ship/ship.xml 의 글 첫 줄("전투용 대형2 갤리")에서 번호 -> 아이템 분류("대형갤리")"""
    import xml.etree.ElementTree as ET
    r = {}
    for e in ET.parse(dblayout.p("ship", "ship.xml")).getroot().iter("item"):
        m = re.match(u"\\S+ (소형|중소형|중형|중대형|대형)\\d* (갤리|범선)", (e.text or "").strip())
        if m:
            r[e.get("id")] = m.group(1) + m.group(2)
    return r


KINDS = [("equipment", equipment), ("ship", ship), ("recipeBook", recipe_book)]


def add_ships(write):
    """조이의 선박 목록에만 있는 배를 ship/ship.xml 에 넣는다(목록에 있는 성능만. 건조 일수·강화 한도는 상세 쪽에 있다)"""
    path = dblayout.p("ship", "ship.xml")
    raw = io.open(path, encoding="utf-8", newline="").read()
    s = raw.replace("\r\n", "\n")
    ids = set(re.findall(r'<item id="(\d+)"', s))
    names = set(re.findall(r'<item id="\d+" name="([^"]*)"', s))
    A = dblayout.attr
    lines = []
    for i, c, u, day in read_list("ship"):
        name = g(c, u + 1) or g(c, u - 1)
        if i in ids or not name or A(name)[1:-1] in names:
            continue
        v = [g(c, u + 2 + k) for k in range(11)]
        text = (u"필요 레벨: 모험 %s / 교역 %s / 전투 %s\n내구 %s · 세로돛 %s · 가로돛 %s\n선회 %s · 내파 %s · 장갑 %s\n선실 %s · 창고 %s" % tuple(v)).replace(",", "")
        lines.append("  <item id=%s name=%s src=\"joy\" at=%s short=%s>%s</item>" % (A(i), A(name), A(day), A("%s/%s/%s;" % tuple(v[:3])), dblayout.text(text)))
        names.add(A(name)[1:-1])
    print("ship.xml    넣음 %4d" % len(lines))
    if lines and write:
        j = s.rindex("</")
        s = dblayout.put_legend(s[:j] + "".join(l + "\n" for l in lines) + s[j:], path)
        with io.open(path, "w", encoding="utf-8", newline="") as f:
            f.write(s.replace("\n", "\r\n"))
        print("씀: " + path)


def split_names(rows, subs):
    """온전한 이름을 게임 속 이름(name)과 부기명(sub)으로 나눈다"""
    for r in rows:
        real = subs.get((r["id"], r["name"]))
        if real:
            r["sub"] = r["name"][len(real):]
            r["name"] = real


def main():
    write = "--write" in sys.argv
    add_ships(write)
    rows = dblayout.read_items()
    subs = {}
    for r in rows:      # 도구 안에서는 온전한 이름(name + sub)으로 다루고, 쓸 때 다시 나눈다
        if r.get("sub"):
            subs[(r["id"], r["name"] + r["sub"])] = r["name"]      # 조이 목록에 없는 줄의 부기명도 지킨다
        r["name"] += r.pop("sub", "")
    ids = set(r["id"] for r in rows)
    names = {}
    for r in rows:
        names.setdefault(r["name"], r)
    by_id = {}
    for r in rows:
        by_id.setdefault(r["id"], []).append(r)
    log, stat = [], {}
    sizes = ship_sizes()
    n_ren = apply_renames(rows, names)
    total = {}
    for turn in range(6):      # 이름을 고치면 비는 이름에 다른 아이템이 들어올 수 있다. 바뀌는 것이 없을 때까지 되풀이한다
        log = [l for l in log if l.split("\t")[0] in (u"넣음", u"이름 고침")]
        changed = run_lists(rows, ids, names, by_id, subs, sizes, log, stat)
        for k, v in stat.items():      # 넣음·고침은 더하고, 그대로 둔 수는 마지막 것
            t = total.get(k, [0, 0, 0])
            total[k] = [t[0] + v[0], t[1] + v[1], t[2] + v[2], v[3], v[4], v[5]]
        if not changed:
            break
    any_change = n_ren > 0
    for kind, _ in KINDS:
        add, fixed, retyped, same, ren = total[kind][0], total[kind][1], total[kind][2], total[kind][4], total[kind][5]
        any_change = any_change or add or fixed or retyped
        if retyped:
            print("%-11s 분류 고침 %4d" % (kind, retyped))
        print("%-11s 넣음 %4d  괄호만 다른 이름 고침 %3d  같은 이름이 있어 둠 %3d  이름 다름 %3d" % (kind, add, fixed, same, ren))
    sync_ship_names(rows, write)
    finish(rows, subs, log, any_change, write)


def run_lists(rows, ids, names, by_id, subs, sizes, log, stat):
    """조이 목록을 한 번 훑는다 -> 바뀐 것이 있는가"""
    changed = False
    for kind, make in KINDS:
        add = same = ren = fixed = retyped = 0
        for i, c, u, day in read_list(kind):
            # 이름은 조이의 온전한 이름이다: 게임에서 이름이 같은 아이템을 조이는 괄호·성별 기호로 구분한다
            # ("실크 미트라프(퀘스트)♂" / "실크 미트라프(유적 던전)♂"). 장비품·선박은 주소 뒤 칸, 레시피 책은 그다음 칸
            name = g(c, u + 1) if kind != "recipeBook" else g(c, u + 2)
            real = g(c, u - 1)      # 게임 속 이름(목록의 이름 칸). 온전한 이름이 이것으로 시작하면 나머지가 부기명이다
            name = re.sub(r"\s*,\s*", u"·", name)      # 이름에 쉼표를 쓰지 않는다
            real = re.sub(r"\s*,\s*", u"·", real)
            if name and real and name != real and name.startswith(real):
                subs[(i, name)] = real
            olds = by_id.get(i, [])
            # 부위를 몰라 "무기/도구"로 들어가 있던 장비품은 조이의 분류로 고친다
            if kind == "equipment" and len(olds) == 1 and olds[0]["type"] == u"무기/도구" and g(c, u + 2) in EQUIP:
                olds[0]["type"] = EQUIP[g(c, u + 2)]
                retyped += 1
            if not name or name.startswith(u"※"):
                continue
            if i in ids:
                # 번호는 같은데 이름이 다르다: 보고만 한다
                if any(r["name"] == name for r in olds):
                    continue
                # 괄호·성별 기호만 다르면 조이의 온전한 이름으로 고친다(다른 파일은 괄호를 무시하고 찾으므로 그대로 둔다)
                if len(olds) == 1 and bare(olds[0]["name"]) == bare(name) and name not in names:
                    log.append("\t".join([u"이름 고침", kind, i, olds[0]["name"], name, day]))
                    if names.get(olds[0]["name"]) is olds[0]:      # 옛 이름은 비운다(그 이름의 새 아이템이 들어올 수 있다)
                        del names[olds[0]["name"]]
                        for x in rows:
                            if x["name"] == olds[0]["name"] and x is not olds[0]:
                                names[x["name"]] = x
                                break
                    names[name] = olds[0]
                    olds[0]["name"] = name
                    olds[0]["src"], olds[0]["at"] = "joy", day
                    fixed += 1
                elif all(bare(r["name"]) != bare(name) for r in olds):
                    ren += 1
                    log.append("\t".join([u"이름 다름", kind, i, olds[0]["name"], name, day]))
                continue
            if name in names:      # 괄호까지 같은 이름이 이미 있다(게임에서도 조이에서도 구분되지 않는다)
                same += 1
                r = names[name]
                log.append("\t".join([u"같은 이름이 있음", kind, i, "%s (id %s, %s)" % (r["name"], r["id"], r["status"]), name, day]))
                continue
            typ, desc = make(c, u)
            if kind == "ship":
                typ = sizes.get(i, typ)
            r = {"id": i, "status": u"등록", "type": typ, "name": name, "desc": re.sub(r"\s*,\s*", u" · ", re.sub(r"(?<=\d),(?=\d{3})", "", desc)), "src": "joy", "at": day}
            rows.append(r)
            ids.add(i)
            by_id.setdefault(i, []).append(r)
            names[name] = r
            add += 1
            log.append("\t".join([u"넣음", kind, i, "", name, day]))
        stat[kind] = (add, fixed, retyped, 0, same, ren)
        changed = changed or bool(add or fixed or retyped)
    return changed


def finish(rows, subs, log, any_change, write):
    rep = os.path.join(RAW, "_report")
    with io.open(os.path.join(rep, "items_apply.tsv"), "w", encoding="utf-8-sig", newline="\n") as f:
        f.write(u"종류\t분류\t번호\t앱\t조이\t수집한 날\n" + "\n".join(log) + "\n")
    split_names(rows, subs)
    key = lambda r: tuple(sorted((k, v) for k, v in r.items() if v))
    if not any_change and [key(r) for r in rows] == [key(r) for r in dblayout.read_items()]:
        print("넣을 것 없음")
    elif write:
        dblayout.write_items(rows)
        print("씀: " + dblayout.ITEMS)
    else:
        print("--write 를 붙이면 파일을 고친다")


RENAMES = os.path.join(dblayout.ROOT, "tools", "joy_renames.tsv")
TODAY = datetime.date.today().isoformat()
SHIP_TYPE = re.compile(u"(범선|갤리)$|^선박$")


def read_renames():
    """tools/joy_renames.tsv -> [(옛 이름, 새 이름)]. 사람이 정한 이름 바꿈이다(조이 등록 이름을 따른 것)
    item_renames.tsv 는 지금까지의 모든 이름 바꿈 기록이라(옛 방향의 것도 있다) 다시 적용하는 데 쓰지 않는다"""
    r = []
    if os.path.exists(RENAMES):
        for l in io.open(RENAMES, encoding="utf-8-sig"):
            c = l.rstrip("\r\n").split("\t")
            if len(c) >= 2 and c[0] and c[1] and c[0] != c[1] and not c[0].startswith("#"):
                r.append((c[0], c[1]))
    return r


def apply_renames(rows, names):
    """joy_renames.tsv 의 이름 바꿈을 items.xml 에 적용한다(dhoSQL 로 새로 만들면 옛 이름으로 돌아가므로)
    새 이름의 줄이 이미 있고 이 줄이 미등록이면 지운다(같은 아이템의 임시 줄이다)"""
    n, drop = 0, []
    for old, new in read_renames():
        for r in rows:
            if r["name"] != old:
                continue
            same = [x for x in rows if x["name"] == new and x is not r]
            if same and r["status"] != u"등록":
                drop.append(r)
            else:
                r["name"] = new
                r["src"], r["at"] = "joy", r.get("at") if r.get("src") == "joy" else TODAY
                names.setdefault(new, r)
            if names.get(old) is r:
                del names[old]
            n += 1
    for r in drop:
        rows[:] = [x for x in rows if x is not r]
    if n:
        print(u"joy_renames.tsv 의 이름 바꿈 %d (지운 미등록 줄 %d)" % (n, len(drop)))
    return n


def sync_ship_names(rows, write):
    """ship/ship.xml 의 이름을 번호가 같은 배의 아이템 이름과 같게 한다(앱은 이름으로 성능을 찾는다)"""
    path = dblayout.p("ship", "ship.xml")
    raw = io.open(path, encoding="utf-8", newline="").read()
    full = {}
    for r in rows:
        if SHIP_TYPE.search(r["type"]):
            full.setdefault(r["id"], r["name"])
    A = dblayout.attr
    n = [0]

    def fix(m):
        new = full.get(m.group(1))
        if not new or A(new) == m.group(2):
            return m.group(0)
        n[0] += 1
        return '<item id="%s" name=%s' % (m.group(1), A(new))
    s = re.sub(r'<item id="(\d+)" name=("[^"]*")', fix, raw)
    if n[0]:
        print(u"ship.xml    이름 맞춤 %d" % n[0])
        if write:
            with io.open(path, "w", encoding="utf-8", newline="") as f:
                f.write(s)
    return n[0]
    return 0


if __name__ == "__main__":
    sys.exit(main())

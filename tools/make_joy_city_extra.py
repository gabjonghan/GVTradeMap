# -*- coding: utf-8 -*-
# 조이의 도시 상세 쪽(tools/_raw/joy/city/pages)에서 판매 품목 말고의 것(보상, 낚시, 인물, 시설, 문화·언어)을 반영한다.
#   python tools/make_joy_city_extra.py            무엇이 바뀌는지만 본다(건수와 예)
#   python tools/make_joy_city_extra.py --write    파일을 고친다(다시 돌려도 같다)
# 판매 품목은 make_joy_city.py 가 한다. import_dhosql.py --write 로 city.xml 을 새로 만들면 이 반영이 사라지므로
# make_joy_city.py 뒤에 다시 돌린다.
#
# 출처: 대항해시대 조이(ssjoy.org)의 도시 상세 쪽. 받아 둔 글만 읽고 접속하지 않는다.
#   쪽의 구역: 기본(분류, 문화, 언어, 시설 …) / 보상 / 수집 아이템(낚시) / 연결된 장소 / 도시 인물 / 생산(고정 레시피 책) / 판매 아이템
# 고치는 파일: place/city.xml 의 [할 일]·[인물]·[조선공], world/worldinfos.xml 의 city_detail(bar_flags, cultural_sphere, lang1·lang2)
# 기록: tools/_raw/joy/_report/city_extra_apply.tsv
#
# 규칙(사용자 결정 2026-12-27: 조이에만 있는 것은 채우고 인물 이름은 조이 표기로 바꾼다):
#   [할 일]  조이에만 있는 투자·거래 보상을 넣는다. 낚시는 랭크 단위로 견주어 조이에만 있는 랭크·물고기를 넣는다.
#            금액이 다른 것은 고치지 않는다.
#   [인물]   스킬(option s)·우대 보고(h)는 "도시 인물" 표, 레시피(%)는 "고정 레시피 책" 표와 견준다(price 가 인물 이름).
#            이름이 같은 줄끼리 짝짓고, 인물 이름이 다르면 조이 표기로 바꾼다(그 도시의 같은 인물 줄 모두. "모험조합" →
#            "모험가 조합 마스터" 포함). 조이에만 있는 줄은 묶음 끝에 넣는다. 스킬 이름의 띄어쓰기는 조이 표기가
#            item/items.xml 에 있을 때만 바꾼다. 레시피 책 이름은 items.xml 에 있는 표기로 적는다(쉼표는 "，").
#            고정 레시피 책 표가 수집되지 않은 쪽(연동 제한)은 레시피를 견주지 않는다.
#   [조선공] 조이에 조선소(시설 칸, 판매 탭의 조선소주인, 생산의 일반 건조)나 레시피의 조선공이 있는데 묶음이 비었으면 넣는다.
#   시설     bar_flags: 시설 칸에 "의뢰 중개인"이 있으면 1(주점), 판매 탭에 "번역가"가 있으면 4 를 켠다(끄지는 않는다).
#   문화·언어  앱의 값이 비었을 때만 조이 값을 넣는다. city_detail 이 없는 장소(지도에서 도시가 아닌 곳)는 넣지 않는다.
#   - 앱에만 있는 것은 지우지 않는다. 값이 다른 것(금액, 분류, 좌표, 문화, 언어)은 고치지 않는다.
#   - 조이의 "길드 개척도시" 한 쪽은 지도의 개척도시 자리 모두에 같은 내용으로 넣는다(make_joy_city.py 와 같다).
#   - 지도에 없는 도시는 넣지 않는다. 부관은 여기서 넣지 않는다(부관 상세를 모은 뒤에 따로).
#   - 고치거나 넣은 줄에는 src="joy" at="쪽을 수집한 날" 을 붙인다.
import collections
import io
import os
import re
import sys
import xml.etree.ElementTree as ET
from xml.sax.saxutils import unescape

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout
import check_joy_city as cj
import make_joy_city as mj

RAW = cj.RAW
SECTIONS = [u"보상", u"수집 아이템", u"연결된 장소", u"도시 인물", u"생산", u"목적지", u"판매 아이템"]
ORDER = mj.ORDER
ws = lambda s: re.sub(r"\s+", "", s or "")
cm = lambda s: (s or "").replace(u"，", ",").strip()
ckey = lambda s: re.sub(u"[\\s,，·・]", "", s or "")
num = cj.num
split = lambda s: [x.strip() for x in re.split(r",\s*", s or "") if x.strip()]
KIND_OPT = {u"스킬": "s", u"우대 보고": "h", u"레시피": "%"}
OPT_KIND = dict((v, k) for k, v in KIND_OPT.items())
GUILD_NPC = {u"모험조합": u"모험가조합마스터", u"상인조합": u"상인조합마스터", u"해양조합": u"해양조합마스터"}
CULT = {u"이베리아": "Iberian", u"이탈리아/남프랑스": "ItalySouthFrance", u"중남미 동해안": "EastLatinAmerica", u"서아프리카": "WestAfrica",
        u"중남미 서해안": "WestLatinAmerica", u"동남아시아": "SoutheastAsia", u"동아프리카": "EastAfrica", u"북유럽": "NorthEurope", u"인도": "India",
        u"인도차이나": "Indochina", u"아랍": "Arab", u"브리튼 섬": "Britain", u"카리브 해": "Caribbean", u"오세아니아": "Oceania", u"북아프리카": "NorthAfrica",
        u"페르시아": "Persia", u"프랑스 북부": "NorthFrance", u"화남": "China", u"네덜란드": "Netherlands", u"터키": "Turkey", u"북미 동해안": "EastNorthAmerica",
        u"발칸": "Balkan", u"북미 서해안": "WestNorthAmerica", u"조선": "Korea", u"대서양": "Atlantic", u"일본": "Japan", u"독일": "Germany", u"대만 섬": "Taiwan",
        u"서아시아": "NearEast", u"러시아": "Russia"}


# ---------------------------------------------------------------- 조이 쪽 읽기
def read_page(path):
    """쪽 하나 -> {at, basic{칸: 값}, sec{구역: [줄]}, hidden[[줄]]}. 본문은 "정보 등록" 앞까지다(뒤는 수정 내력과 댓글)"""
    ls = [l.rstrip("\r") for l in io.open(path, encoding="utf-8-sig").read().split("\n")]
    m = re.search(r"opened (\S+)", ls[0])
    e = next((k for k in range(len(ls)) if ls[k].startswith(u"정보 등록")), len(ls))
    h = next((k for k in range(e, len(ls)) if ls[k].startswith(u"=====숨은 표")), None)
    s = next((k for k in range(1, len(ls)) if ls[k].startswith("https://www.ssjoy.org/dho/city/")), -1)
    sec, cur = {"": []}, ""
    for l in ls[s + 2:e]:
        if l.strip() in SECTIONS and l != l.strip():      # 구역 제목 줄은 뒤에 빈칸이나 탭이 붙어 있다
            cur = l.strip()
            sec.setdefault(cur, [])
        else:
            sec[cur].append(l)
    hidden = []
    for l in (ls[h + 1:] if h is not None else []):
        if l.startswith("--- "):
            hidden.append([])
        elif hidden:
            hidden[-1].append(l)
    basic = {}
    for l in sec[""]:
        x = l.split("\t")
        for i in range(0, len(x) - 1, 2):
            if x[i]:
                basic[x[i]] = x[i + 1].strip()
    return {"at": mj.date_of(m.group(1)) if m else "", "basic": basic, "sec": sec, "hidden": hidden}


def joy_rewards(d):
    """-> 보상 [(종류, 금액, 보상)], 낚시 {랭크: [물고기]}"""
    r = []
    for l in d["sec"].get(u"보상", []):
        x = [v.strip() for v in l.split("\t")]
        if len(x) == 3 and x[0] in (u"투자", u"거래"):
            r.append((x[0], x[1], x[2]))
    fish, tab, rank = collections.OrderedDict(), "", ""
    for l in d["sec"].get(u"수집 아이템", []):
        x = [v.strip() for v in l.split("\t")]
        if len(x) == 1 and x[0]:
            tab = x[0]
        elif len(x) == 3 and x[0] != u"랭크":
            rank = x[0]
            if tab == u"낚시":
                fish.setdefault(rank, []).extend(split(x[2]))
        elif len(x) == 2 and tab == u"낚시" and rank:      # 랭크 칸이 위 줄과 합쳐진 줄
            fish.setdefault(rank, []).extend(split(x[1]))
    return r, fish


def joy_people(d):
    """도시 인물 표 -> [(종류, 이름, 인물)] (스킬, 우대 보고)"""
    r = []
    for l in d["sec"].get(u"도시 인물", []):
        x = [v.strip() for v in l.split("\t")]
        if len(x) == 4 and x[0] != u"도시 인물":
            r += [(u"우대 보고", v, x[0]) for v in split(x[1])] + [(u"스킬", v, x[0]) for v in split(x[2])]
    return r


def joy_recipes(d):
    """고정 레시피 책 -> ([(책, 인물)], 상태). 상태: 탭 없음 / 읽음 / 표 없음(탭은 있는데 표가 수집되지 않았다)"""
    ls = d["sec"].get(u"생산", [])
    tabs = []
    for l in ls:
        if "\t" in l:
            break
        if l.strip():
            tabs.append(l.strip())
    if u"고정 레시피 책" not in tabs:
        return [], u"탭 없음"

    def take(lines):
        on, r = False, []
        for l in lines:
            x = [v.strip() for v in l.split("\t")]
            if x[:2] == [u"레시피 책", u"NPC"]:
                on = True
            elif on and len(x) >= 2:
                r.append((x[0], x[1]))
            elif on:
                break
        return on, r
    for t in [ls] + d["hidden"]:
        on, r = take(t)
        if on:
            return r, u"읽음"
    return [], u"표 없음"


def joy_facility(d, recipes):
    """-> (시설 칸 [값], 판매 탭 [이름], 조선소 표시 [말])"""
    fac = split(d["basic"].get(u"시설", ""))
    tabs = []
    for l in d["sec"].get(u"판매 아이템", []):
        if "\t" in l:
            break
        if l.strip():
            tabs.append(ws(l.strip()))
    prod = [l.strip() for l in d["sec"].get(u"생산", []) if "\t" not in l and l.strip()]
    yard = ([u"시설"] if u"조선소" in fac else []) + ([u"판매 탭"] if u"조선소주인" in tabs else []) + ([u"일반 건조"] if u"일반 건조" in prod else [])
    npc = [u"레시피의 조선공"] if any(ws(r[1]) == u"조선공" for r in recipes) else []
    return fac, tabs, yard, npc


def joy_cities():
    """-> {앱의 장소 이름: 쪽}. 길드 개척도시는 지도의 개척도시 자리 모두로 편다"""
    r = collections.OrderedDict()
    for l in io.open(os.path.join(RAW, "city", "list.tsv"), encoding="utf-8-sig").read().split("\n"):
        a = l.split("\t")
        if len(a) < 5:
            continue
        p = os.path.join(RAW, "city", "pages", a[3].rsplit("/", 1)[-1] + ".txt")
        if os.path.exists(p):
            r[a[4].strip()] = read_page(p)
    if mj.GUILD in r:
        d = r.pop(mj.GUILD)
        for n in mj.guild_cities():
            r[n] = d
    return r


# ---------------------------------------------------------------- 견주기
def cmp_name(a, j):
    if cm(a) == cm(j):
        return u"같음"
    return u"띄어쓰기만" if ckey(a) == ckey(j) else u"다름"


def cmp_npc(a, j):
    if a == j:
        return u"같음"
    if ws(a) == ws(j):
        return u"띄어쓰기만"
    return u"조합 표기" if GUILD_NPC.get(ws(a)) == ws(j) else u"다름"


def match_people(A, J):
    """앱의 줄 A [(종류, 이름, 인물)] 과 조이의 줄 J 를 하나씩 짝짓는다 -> [(조이 번호, 앱 번호, 이름 비교, 인물 비교)]
    이름과 인물이 모두 같은 것 -> 이름이 같은 것 -> 이름이 띄어쓰기만 다른 것 순으로 짝지어 다른 줄의 짝을 빼앗지 않게 한다"""
    fa, pairs, done = set(range(len(A))), [], set()
    for lv in range(4):
        for ji, (k, n, p) in enumerate(J):
            if ji in done:
                continue
            for ai in sorted(fa):
                ak, an, ap = A[ai]
                if ak != k:
                    continue
                nm, pm = cmp_name(an, n), cmp_npc(ap, p)
                if (lv == 0 and nm == u"같음" and pm != u"다름") or (lv == 1 and nm == u"같음") or \
                   (lv == 2 and nm == u"띄어쓰기만" and pm != u"다름") or (lv == 3 and nm == u"띄어쓰기만"):
                    pairs.append((ji, ai, nm, pm))
                    fa.discard(ai)
                    done.add(ji)
                    break
    return pairs


def app_fish(price):
    return collections.OrderedDict((m.group(1), split(m.group(2))) for m in re.finditer(r"(\d+) - (.*?)(?= \d+ - |$)", price or ""))


def fish_text(f):
    return " ".join("%s - %s" % (k, ", ".join(f[k])) for k in sorted(f, key=lambda x: (num(x) is None, num(x), x)))


class Names(object):
    """item/items.xml·recipebook.xml 의 이름"""
    def __init__(self):
        self.exact, self.by_key = set(), {}
        for r in dblayout.read_items():
            for n in (r["name"], r["name"] + r.get("sub", "")):
                self.exact.add(n)
                self.by_key.setdefault(ckey(n), [])
                if n not in self.by_key[ckey(n)]:
                    self.by_key[ckey(n)].append(n)
        self.books = set(ckey(e.get("name", "")) for e in ET.parse(dblayout.RECIPEBOOK).getroot().iter("item"))

    def recipe(self, joy):
        """조이의 레시피 책 이름 -> (앱에 적을 이름, 아이템 목록에 있는가)"""
        if joy in self.exact:
            return joy, True
        c = self.by_key.get(ckey(joy), [])
        if len(c) == 1:
            return c[0], True
        return re.sub(r"\s*,\s*", u"， ", joy) if not c else c[0], bool(c) or ckey(joy) in self.books


# ---------------------------------------------------------------- city.xml
def split_groups(block):
    groups = []
    for l in block:
        gm = re.match(r'\s*<group name="([^"]+)">', l)
        if gm:
            groups.append((gm.group(1), []))
        elif "</group>" not in l and groups:
            groups[-1][1].append(l)
    return groups


def group_of(groups, g):
    for n, ls in groups:
        if n == g:
            return ls
    pos = next((k for k, (n, _) in enumerate(groups) if n in ORDER and ORDER.index(n) > ORDER.index(g)), len(groups))
    groups.insert(pos, (g, []))
    return groups[pos][1]


def do_city(city, d, groups, extra, names, log, stat, notes):
    """한 도시의 묶음을 고친다. extra = manual/extra.xml 에 있는 그 도시의 줄 {묶음: [속성]} (있는지 볼 때만 쓴다)"""
    day = d["at"]
    stamp = lambda x: x.update({"src": "joy", "at": day})
    items = lambda g: [mj.parse_item(l) if "<item " in l else None for l in dict(groups).get(g, [])]
    add = lambda kind, what, name, before, after: (log.append("\t".join([kind, city, what, name, before, after, day])), stat.update([kind + " " + what]))

    # ---- [할 일]: 보상, 낚시
    rewards, fish = joy_rewards(d)
    todo = [x for x in items(u"[할 일]") if x] + extra.get(u"[할 일]", [])
    ar = [t for t in todo if t.get("kind") in (u"투자", u"거래")]
    used, new = set(), []
    for kind, amt, rew in rewards:
        cand = [i for i, t in enumerate(ar) if i not in used and t.get("kind") == kind]
        pick = next((i for i in cand if ws(cm(ar[i].get("price"))) == ws(rew)), None)
        if pick is None:
            pick = next((i for i in cand if num(ar[i].get("name")) == num(amt)), None)
        if pick is None and len(cand) == 1 and sum(1 for k in rewards if k[0] == kind) == 1:
            pick = cand[0]        # 금액도 보상도 다른 한 쌍: 값이 다른 것이므로 건드리지 않는다
        if pick is not None:
            used.add(pick)
        elif num(amt) is not None:
            new.append({"name": "%s %s" % (kind, "{:,}".format(num(amt))), "option": "~", "price": rew, "kind": kind, "src": "joy", "at": day})
            add(u"넣음", kind + u" 보상", new[-1]["name"], "", rew)
    if new:
        ls = group_of(groups, u"[할 일]")
        its = [mj.parse_item(l) if "<item " in l else None for l in ls]
        pos = max([k + 1 for k, t in enumerate(its) if t and t.get("kind") in (u"투자", u"거래")] or [0])
        ls[pos:pos] = [mj.item_line(t) for t in new]
    if fish:
        ls = group_of(groups, u"[할 일]")
        k = next((k for k, l in enumerate(ls) if "<item " in l and mj.parse_item(l).get("kind") == u"낚시"), None)
        in_extra = any(t.get("kind") == u"낚시" for t in extra.get(u"[할 일]", []))
        if k is None and not in_extra:
            t = {"name": u"낚시", "option": "~", "price": fish_text(fish), "kind": u"낚시", "src": "joy", "at": day}
            ls.append(mj.item_line(t))
            for r in fish:
                add(u"넣음", u"낚시 랭크", u"랭크 " + r, "", ", ".join(fish[r]))
        elif k is not None:
            t = mj.parse_item(ls[k])
            af = app_fish(t.get("price"))
            ch = False
            for r, js in fish.items():
                have = set(ws(x) for x in af.get(r, []))
                more = [x for x in js if ws(x) not in have]
                if not more:
                    continue
                jk = set(ws(x) for x in js)
                before = ", ".join(af.get(r, []))
                af[r] = js + [x for x in af.get(r, []) if ws(x) not in jk]      # 조이의 순서 + 앱에만 있는 것
                add(u"넣음", u"낚시 랭크" if not before else u"낚시 물고기", u"랭크 " + r, before, ", ".join(more))
                ch = True
            if ch:
                t["price"] = fish_text(af)
                stamp(t)
                ls[k] = mj.item_line(t)

    # ---- [인물]: 스킬, 우대 보고, 레시피
    recipes, state = joy_recipes(d)
    if state == u"표 없음":
        notes[u"고정 레시피 책 표가 없는 쪽"].add(city)
    J = []
    for x in joy_people(d) + [(u"레시피", b, n) for b, n in recipes]:
        if x not in J:
            J.append(x)
    if J:
        ls = group_of(groups, u"[인물]")
        its = [mj.parse_item(l) if "<item " in l else None for l in ls]
        idx = [k for k, t in enumerate(its) if t and t.get("option") in OPT_KIND]
        A = [(OPT_KIND[its[k]["option"]], its[k].get("name", ""), its[k].get("price", "")) for k in idx]
        pairs = match_people(A, J)
        people = set(p for k, n, p in J if k != u"레시피")
        rename = {}
        for ji, ai, nm, pm in pairs:
            t = its[idx[ai]]
            k, n, p = J[ji]
            if pm != u"같음" and k == u"레시피" and t["price"] in people:
                # 조이의 두 표가 같은 인물을 다르게 적었다(제임스 왕자 / 제임스왕자). 도시 인물 표의 이름을 따른다
                notes[u"조이의 레시피 표와 도시 인물 표에서 이름이 다른 인물(도시 인물 표를 따름)"].add("%s: %s / %s" % (city, t["price"], p))
            elif pm != u"같음":
                rename.setdefault(t["price"], set()).add(p)
            if nm == u"띄어쓰기만" and k == u"스킬" and ws(t["name"]) == ws(n):
                if n in names.exact:
                    add(u"고침", u"스킬 이름", t["name"], t["name"], n)
                    t["name"] = n
                    stamp(t)
                    ls[idx[ai]] = mj.item_line(t)
                else:
                    notes[u"조이 표기가 아이템 목록에 없어 두는 스킬 이름"].add("%s → %s" % (t["name"], n))
        for old, news in sorted(rename.items()):
            if len(news) != 1:
                notes[u"조이 이름이 둘 이상이라 두는 인물"].add("%s: %s → %s" % (city, old, " / ".join(sorted(news))))
                continue
            p = list(news)[0]
            what = u"인물 이름(조합 표기)" if cmp_npc(old, p) == u"조합 표기" else (u"인물 이름(띄어쓰기)" if ws(old) == ws(p) else u"인물 이름")
            for k in idx:
                if its[k].get("price") == old:
                    its[k]["price"] = p
                    stamp(its[k])
                    ls[k] = mj.item_line(its[k])
                    add(u"고침", what, its[k]["name"], old, p)
        done = set(x[0] for x in pairs)
        for ji, (k, n, p) in enumerate(J):
            if ji in done:
                continue
            name = n
            if k == u"레시피":
                name, known = names.recipe(n)
                if not known:
                    notes[u"아이템 목록에 없는 레시피 책"].add(n)
            if k == u"레시피":       # 레시피 표의 인물이 도시 인물 표의 인물과 띄어쓰기만 다르면 그 이름으로 적는다
                p = next((q for q in sorted(people) if ws(q) == ws(p)), p)
            ls.append(mj.item_line({"name": name, "option": KIND_OPT[k], "price": p, "src": "joy", "at": day}))
            add(u"넣음", k, name, "", p)

    # ---- [조선공]
    fac, tabs, yard, npc = joy_facility(d, recipes)
    if (yard or npc) and not [x for x in items(u"[조선공]") if x] and not extra.get(u"[조선공]"):
        t = {"name": u"조선공", "option": "~"}
        if yard:
            t["price"] = u"조선소"
        stamp(t)
        group_of(groups, u"[조선공]").append(mj.item_line(t))
        add(u"넣음", u"조선공", u"조선공", "", u"조이: " + ", ".join(yard + npc))


def load_extra():
    r = {}
    if os.path.exists(dblayout.EXTRA):
        for c in ET.parse(dblayout.EXTRA).getroot().iter("cityinfo"):
            for g in c.iter("group"):
                r.setdefault(c.get("name"), {}).setdefault(g.get("name"), []).extend(dict(it.attrib) for it in g.iter("item"))
    return r


def make_city(joy, world, names, log, stat, notes):
    raw = io.open(dblayout.CITY, encoding="utf-8-sig").read().replace("\r\n", "\n")
    lines = raw.split("\n")
    extra = load_extra()
    have = set(unescape(x, mj.UN) for x in re.findall(r'<cityinfo name="([^"]+)">', raw))
    end = max(k for k, l in enumerate(lines) if "</cityinfo_root>" in l)
    added = []
    for n in [n for n in joy if n in world and n not in have]:      # 지도에는 있는데 파일에 없는 도시
        added.append('  <cityinfo name=%s>' % dblayout.attr(n))
        lines[end:end] = [added[-1], "  </cityinfo>"]
        end += 2
    out, i = [], 0
    while i < len(lines):
        m = re.match(r'\s*<cityinfo name="([^"]+)">', lines[i])
        city = unescape(m.group(1), mj.UN) if m else None
        if city not in joy or city not in world:
            out.append(lines[i])
            i += 1
            continue
        e = next(k for k in range(i, len(lines)) if "</cityinfo>" in lines[k])
        groups = split_groups(lines[i + 1:e])
        before = [(n, list(ls)) for n, ls in groups]
        do_city(city, joy[city], groups, extra.get(city, {}), names, log, stat, notes)
        if groups == before:        # 바뀐 것이 없는 도시는 글을 그대로 둔다
            out.extend(lines[i:e + 1])
        else:
            out.append(lines[i])
            for n, ls in groups:
                if ls:
                    out.extend(['\t<group name="%s">' % n] + ls + ["\t</group>"])
            out.append(lines[e])
        i = e + 1
    body = "\n".join(out)
    for a in added:       # 넣을 것이 없어 빈 채로 남은 새 도시 칸은 뺀다(전부터 있던 빈 칸은 둔다)
        body = body.replace(a + "\n  </cityinfo>\n", "")
    return raw, body


# ---------------------------------------------------------------- worldinfos.xml
def set_attr(line, key, val, before=None):
    """요소 한 줄의 속성을 바꾸거나 넣는다(before 속성 앞, 없으면 끝)"""
    if re.search(r' %s="[^"]*"' % key, line):
        return re.sub(r' %s="[^"]*"' % key, lambda m: " %s=%s" % (key, dblayout.attr(val)), line)
    if before and re.search(r' %s="' % before, line):
        return re.sub(r'( %s=")' % before, lambda m: " %s=%s%s" % (key, dblayout.attr(val), m.group(1)), line, count=1)
    return re.sub(r"\s*/>", lambda m: " %s=%s />" % (key, dblayout.attr(val)), line, count=1)


def make_world(joy, names, log, stat, notes):
    raw = io.open(dblayout.WORLDINFOS, encoding="utf-8-sig", newline="").read()
    nl = "\r\n" if "\r\n" in raw else "\n"
    lines = raw.replace("\r\n", "\n").split("\n")
    city = None
    seen = set()
    for i, l in enumerate(lines):
        m = re.match(r'\s*<info name="([^"]+)"', l)
        if m:
            city = unescape(m.group(1), mj.UN)
        if "<city_detail " not in l or city not in joy:
            continue
        seen.add(city)
        d = joy[city]
        day = d["at"]
        a = dict(ET.fromstring(l.strip()).attrib)
        add = lambda what, before, after: (log.append("\t".join([u"고침", city, what, "", before, after, day])), stat.update([u"고침 " + what]))
        new = l
        fac, tabs, yard, npc = joy_facility(d, [])
        flags = int(a.get("bar_flags", "0") or "0")
        f2 = flags | (1 if u"의뢰 중개인" in fac else 0) | (4 if u"번역가" in tabs else 0)
        if f2 != flags:
            new = set_attr(new, "bar_flags", str(f2))
            for bit, what in ((1, u"주점 표시(의뢰 중개인)"), (4, u"번역가 표시")):
                if (f2 ^ flags) & bit:
                    add(what, str(flags), str(f2))
        jc = CULT.get(d["basic"].get(u"문화", ""))
        if jc and a.get("cultural_sphere", "Unknown") in ("", "Unknown"):
            new = set_attr(new, "cultural_sphere", jc, "has_name_image")
            add(u"문화", a.get("cultural_sphere", ""), "%s (%s)" % (jc, d["basic"][u"문화"]))
        jl = split(d["basic"].get(u"언어", ""))
        al = [x for x in (a.get("lang1", ""), a.get("lang2", "")) if x]
        if jl and not al:
            if len(jl) > 2:
                notes[u"언어가 셋 이상이라 두는 도시"].add("%s: %s" % (city, ", ".join(jl)))
            else:
                new = set_attr(new, "lang1", jl[0], "bar_flags")
                if len(jl) == 2:
                    new = set_attr(new, "lang2", jl[1], "bar_flags")
                add(u"언어", "", ", ".join(jl))
        else:       # 띄어쓰기만 다른 언어 이름은 조이 표기가 아이템(스킬) 목록에 있을 때만 바꾼다
            for key in ("lang1", "lang2"):
                v = a.get(key, "")
                j = next((x for x in jl if x != v and ws(x) == ws(v)), None)
                if j and j in names.exact:
                    new = set_attr(new, key, j)
                    add(u"언어 이름(띄어쓰기)", v, j)
                elif j:
                    notes[u"조이 표기가 아이템 목록에 없어 두는 언어 이름"].add("%s → %s" % (v, j))
        if new != l:
            new = set_attr(set_attr(new, "src", "joy"), "at", day)
            lines[i] = new
    for c, d in joy.items():      # city_detail 이 없는 장소(지도에서 도시가 아닌 곳)에는 문화·언어를 넣을 자리가 없다
        if c not in seen and (d["basic"].get(u"문화") or d["basic"].get(u"언어")) and re.search(r'<info name=%s[ >]' % re.escape(dblayout.attr(c)), raw):
            notes[u"city_detail 이 없어 문화·언어를 넣지 못한 장소"].add("%s (문화 %s / 언어 %s)" % (c, d["basic"].get(u"문화", "-"), d["basic"].get(u"언어", "-") or "-"))
    return raw, "\n".join(lines), nl


def main():
    write = "--write" in sys.argv
    joy = joy_cities()
    world = set(unescape(x, mj.UN) for x in re.findall(r'<info name="([^"]+)"', io.open(dblayout.WORLDINFOS, encoding="utf-8-sig").read()))
    names = Names()
    log, stat, notes = [], collections.Counter(), collections.defaultdict(set)
    for n in joy:
        if n not in world:
            notes[u"지도에 없는 도시(넣지 않음)"].add(n)
    craw, cbody = make_city(joy, world, names, log, stat, notes)
    wraw, wbody, wnl = make_world(joy, names, log, stat, notes)
    rep = os.path.join(RAW, "_report")
    if not os.path.isdir(rep):
        os.makedirs(rep)
    if log:        # 바꿀 것이 없을 때는 지난 기록을 그대로 둔다
        io.open(os.path.join(rep, "city_extra_apply.tsv"), "w", encoding="utf-8-sig", newline="\n").write(
            u"종류\t도시\t항목\t이름\t앞\t뒤\t조이 수집한 날\n" + "\n".join(log) + "\n")
    print(u"조이 도시 쪽 %d (개척도시를 편 뒤의 장소 수)" % len(joy))
    for k in sorted(stat):
        ex = [l.split("\t") for l in log if l.startswith(k.replace(" ", "\t", 1).split("\t")[0] + "\t") and l.split("\t")[2] == k.split(" ", 1)[1]][:3]
        print(u"  %-28s %4d   예: %s" % (k, stat[k], " | ".join("%s %s %s→%s" % (x[1], x[3], x[4], x[5]) for x in ex)))
    for k in sorted(notes):
        v = sorted(notes[k])
        print(u"  * %s %d: %s" % (k, len(v), ", ".join(v[:60])))
    n = 0
    if cbody != craw:
        n += 1
        if write:
            body = dblayout.put_legend(cbody, dblayout.CITY).replace("\n", "\r\n")
            with io.open(dblayout.CITY, "w", encoding="utf-8-sig", newline="") as f:
                f.write(body)
            print(u"씀: " + dblayout.CITY)
    if wbody != wraw.replace("\r\n", "\n"):
        n += 1
        if write:
            body = dblayout.put_legend(wbody, dblayout.WORLDINFOS).replace("\n", wnl)
            with io.open(dblayout.WORLDINFOS, "w", encoding="utf-8-sig", newline="") as f:
                f.write(body)
            print(u"씀: " + dblayout.WORLDINFOS)
    if not n:
        print(u"바뀐 것 없음 (바꿀 것 0)")
    elif not write:
        print(u"--write 를 붙이면 파일을 고친다")


if __name__ == "__main__":
    main()

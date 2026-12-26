#!/usr/bin/env python3
"""장소의 던전·유적·진입 퀘스트·재조사 보상(database/placeinfos.xml)을 dhoSQL 에서 만든다.

  python tools/make_place_info.py <dhoDatabase.sqlite3>

출처: dhoSQL(https://github.com/dhosql/dhoSQL) 의 dungeon, field, quest 표.
DB 파일은 저장소의 sql/input.sql 을 sqlite3 로 읽어 만든다(저장소에는 넣지 않는다).

cityinfos.xml 과 같은 형식이고 [할 일] 그룹만 있다. 앱은 cityinfos.xml 을 읽은 뒤 이 파일의 항목을 덧붙인다
(import_dhosql.py 가 만드는 cityinfos.xml 은 건드리지 않는다).
던전과 유적은 지도에 있는 장소 가운데 입구를 거슬러 올라가 처음 만나는 곳에 붙인다
(기자 피라미드 → 기자피라미드 유적 내부 → 기자지방).
"""
import io, json, os, re, sqlite3, sys
from xml.sax.saxutils import quoteattr

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

SRC = "dhoSQL(오프라인 조이) https://github.com/dhosql/dhoSQL"
MAX = 240          # 한 항목의 글자 수. 넘치면 줄인다


def flat(s, limit=MAX):
    s = re.sub(r"\s*\n\s*", ", ", (s or "").strip())
    s = re.sub(r"\s+", " ", s)
    return s if len(s) <= limit else s[:limit - 1].rstrip(" ,") + "…"


# 퀘스트 종류의 짧은 이름(목록의 구분 칸이 좁다)
QUEST_KIND = {"항해자 양성학교": "학교", "이민자 유치": "이민", "애완동물": "펫", "트레져 헌트": "트헌"}


GROUP_FILES = {"[할 일]": dblayout.PLACE, "[서고 지도]": dblayout.LIBRARY_MAPS, "[퀘스트]": dblayout.QUEST_LIST}


def split_out(lines):
    """cityinfos 형식의 줄들을 그룹별 파일로 나눠 쓴다(앱은 셋을 차례로 덧붙여 읽는다)"""
    for group, path in GROUP_FILES.items():
        out, city, keep, has = [], None, False, False
        for l in lines:
            t = l.strip()
            if t.startswith("<cityinfo "):
                city, has = l, False
            elif t.startswith("<group "):
                keep = ('name="%s"' % group) in t
                if keep:
                    if not has:
                        out.append(city)
                        has = True
                    out.append(l)
            elif t == "</group>":
                if keep:
                    out.append(l)
                keep = False
            elif t == "</cityinfo>":
                if has:
                    out.append(l)
            elif t.startswith("<item "):
                if keep:
                    out.append(l)
            else:
                out.append(l)      # 머리말, 뿌리 요소
        dblayout.write(path, out)


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    out = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8", errors="replace")
    c = sqlite3.connect("file:%s?mode=ro" % sys.argv[1].replace("\\", "/"), uri=True)
    q = lambda s, a=(): list(c.execute(s, a))
    xml = open(dblayout.WORLDINFOS, encoding="utf-8-sig").read()
    world = [m.group(1) for m in re.finditer(r'<info name="([^"]+)" [^>]*info_type="(?!Sea)\w+"', xml)]
    # 장소의 게임 좌표(지도에 점을 찍을 자리)
    pos = dict((m.group(1), (m.group(2), m.group(3))) for m in
               re.finditer(r'<info name="([^"]+)"[^>]*>\s*<position x="(-?\d+)" y="(-?\d+)"', xml))
    in_world = set(world)

    fields = {}
    for name, ftype, entrance in q("select name,field_type,entrance from field"):
        fields.setdefault(name, (ftype, entrance))
    quests = dict((str(i), n) for i, n in q("select id,name from quest"))

    def owner(name):
        """지도에 있는 장소가 나올 때까지 입구를 거슬러 올라간다"""
        seen = set()
        while name and name not in in_world and name not in seen:
            seen.add(name)
            name = fields.get(name, (None, None))[1]
        return name if name in in_world else None

    todo, skipped = {}, []
    # [서고 지도]·[퀘스트] 그룹: 장소 -> 행
    extra = {"[서고 지도]": {}, "[퀘스트]": {}}
    ad = dict((str(i), re.sub(r"^.*?\]\s*", "", n)) for i, n in q("select id,name from allData"))
    # allData 에 없는 번호(스킬, 장비 등)는 items.xml 의 이름으로 채운다(번호가 dhoSQL 번호다)
    for k, v in dblayout.item_names().items():
        ad.setdefault(k, v)

    def ids(v):
        return [ad[i] for i in re.findall(r"\d+", str(v or "")) if i in ad]

    def pairs(v):
        """{"번호": 값} 을 '이름 값' 목록으로"""
        try:
            d = json.loads(v) if v else {}
        except ValueError:
            return []
        return ["%s %s" % (ad[k], d[k]) for k in d if k in ad] if isinstance(d, dict) else []

    def put(group, place, name, text, kind, page=None):
        rows = extra[group].setdefault(place, [])
        if not any(r[:3] == (name, text, kind) for r in rows):
            rows.append((name, text, kind, page))

    # 받는 도시가 없는 퀘스트(트레져 헌트, 추구)는 목적지의 자리에 점으로 찍는다(게임 자료)
    special = {"트레져 헌트": {}, "추구": {}}

    unknown = {}
    # 퀘스트: 받는 도시의 [퀘스트]
    for (qid, name, series, diff, cat, loc, dest, disc, skills, money, items) in q(
            "select id,name,series,difficulty,category,location,destination,discovery,skills,reward_money,reward_items from quest order by series,difficulty,name"):
        parts = []
        if diff not in (None, ""):
            parts.append("★%s" % diff)
        # 구분 칸: 특별한 종류(칙명, 전직, 밀칙 등)면 그 이름, 아니면 계열(모험·상인·해양·공통)
        kind = series or "퀘스트"
        if cat and cat != "일반":
            kind = QUEST_KIND.get(cat.split(" (")[0], cat.split(" (")[0])
            parts.append((series + " · " if series else "") + cat)
        sk = pairs(skills)
        if sk:
            parts.append(", ".join(sk))
        if ids(dest):
            parts.append("→ " + ", ".join(ids(dest)))
        if ids(disc):
            parts.append("발견물: " + ", ".join(ids(disc)))
        rw = []
        if money:
            rw.append("{:,}".format(int(money)) if str(money).isdigit() else str(money))
        rw += pairs(items)
        if rw:
            parts.append("보수: " + ", ".join(rw))
        if cat in special:
            place = None
            for d in ids(dest):
                place = owner(d) or (d if d in in_world else None)
                if place:
                    break
            label = name + " (" + ", ".join(x for x in (("★%s" % diff) if diff not in (None, "") else "", series or "", ", ".join(sk)) if x) + ")"
            if ids(disc):
                label += " 발견물: " + ", ".join(ids(disc))
            special[cat].setdefault(place if place in pos else None, []).append(flat(label, 90).replace("=", ":"))
        for city in [x.strip() for x in (loc or "").split(",") if x.strip()]:
            if city in in_world:
                put("[퀘스트]", city, name, flat(" / ".join(parts), 160), kind, qid)
            else:
                unknown[city] = unknown.get(city, 0) + 1
    # 서고 지도: 그 서고가 있는 도시의 [서고 지도] (2026-12 에 cityinfos.xml 의 [할 일] 에서 옮겼다)
    for tid, name, skill, cat, lib, dest, disc in q("select id,name,required_skill,category,library,destination,discovery from treasuremap order by name"):
        if cat != "서고" or not lib:
            continue
        dname = (ids(dest) or [""])[0]
        dn = (ids(disc) or [""])[0]
        for city in [x.strip() for x in lib.split(",")]:
            if city in in_world:
                put("[서고 지도]", city, name, flat("%s → %s%s" % (skill or "", dname, " (" + dn + ")" if dn else ""), 160), "서고", tid)
            else:
                unknown[city] = unknown.get(city, 0) + 1

    def add(place, name, text, kind):
        todo.setdefault(place, []).append((name, text, kind))

    # 진입 퀘스트, 재조사 보상
    for name, ftype, quest, reward in q("select name,field_type,flag_quest,field_resurvey_compensation from field"):
        if name not in in_world:
            continue
        if quest:
            add(name, "진입 퀘스트", flat(quest), "퀘스트")
        if reward:
            add(name, "재조사 보상", flat(reward), "재조사")
    # 유적 내부
    for name, (ftype, entrance) in sorted(fields.items()):
        if ftype != "유적 내부":
            continue
        place = owner(entrance)
        if place is None:
            skipped.append("유적 %s <- %s" % (name, entrance))
            continue
        add(place, name, "유적 내부" + ("" if entrance == place else " / 입구: " + entrance), "유적")
    # 던전
    for (name, add_name, floor, rank, entrance, pre, etc, d_boss, d_hidden, box, hidden, boss, done) in q(
            "select name,additional_name,floor,rank,entrance,preceding,etc,discovery_boss_completed,discovery_hidden_room_box,"
            "regular_floor_box,hidden_room_box,boss_box,boss_completed from dungeon order by id"):
        place = owner(entrance)
        if place is None:
            skipped.append("던전 %s <- %s" % (name, entrance))
            continue
        parts = [floor or "", "던전 랭크 %s" % rank if rank else ""]
        if add_name:
            parts.append(add_name)
        if entrance != place:
            parts.append("입구: " + entrance)
        pre_names = [quests[i] for i in re.findall(r"\d+", pre or "") if i in quests]
        if pre_names:
            parts.append("선행: " + ", ".join(pre_names))
        if etc:
            parts.append("조건: " + flat(etc, 60))
        disc = [d for d in (d_boss, d_hidden) if d]
        if disc:
            parts.append("발견물: " + ", ".join(flat(d, 60) for d in disc))
        for label, v in (("상자", box), ("숨겨진 방", hidden), ("보스 상자", boss), ("보스 격파", done)):
            if v:
                parts.append("%s: %s" % (label, flat(v, 150)))
        add(place, name, " / ".join(p for p in parts if p), "던전")

    lines = ['<?xml version="1.0" encoding="UTF-8"?>', "<cityinfo_root>",
             "  <!-- 장소의 던전·유적·진입 퀘스트·재조사 보상. tools/make_place_info.py 가 만든다(손으로 고치지 말 것). 출처: %s -->" % SRC]
    n = 0
    for place in world:
        groups = [("[할 일]", todo.get(place))] + [(g, extra[g].get(place)) for g in ("[서고 지도]", "[퀘스트]")]
        if not any(rows for g, rows in groups):
            continue
        lines.append("  <cityinfo name=%s>" % quoteattr(place))
        for g, rows in groups:
            if not rows:
                continue
            lines.append('\t<group name="%s">' % g)
            for row in rows:
                name, text, kind = row[:3]
                page = (' id="%s"' % row[3]) if len(row) > 3 and row[3] else ""
                lines.append("\t  <item name=%s option=\"~\" price=%s kind=%s%s />" % (quoteattr(name), quoteattr(text), quoteattr(kind), page))
                n += 1
            lines.append("\t</group>")
        lines.append("  </cityinfo>")
    lines.append("</cityinfo_root>")
    # 그룹마다 파일을 나눈다: 던전·보상은 place/, 서고 지도는 discovery/, 퀘스트는 quest/
    split_out(lines)
    # 지도에 찍는 좌표 자료(게임 자료 창·표시 메뉴에서 켜고 끈다). 장소의 자리에 찍힌다
    GAMEINFO = (("13_재조사 보상.txt", "재조사", "육지 조사를 끝낸 뒤 다시 조사하면 받는 보상. 장소의 자리에 표시합니다."),
                ("14_진입 퀘스트.txt", "퀘스트", "그 장소에 들어가려면 먼저 끝내야 하는 퀘스트. 장소의 자리에 표시합니다."),
                ("15_던전.txt", "던전", "던전의 입구가 있는 장소. 층수·랭크·보상은 장소를 누르고 \"할 일\"에서 봅니다."))
    for fname, kind, text in GAMEINFO:
        lines = [text, "// 출처: " + SRC, ""]
        count = 0
        for place in world:
            rows = [r for r in todo.get(place, []) if r[2] == kind]
            if not rows or place not in pos:
                continue
            lines.append("// " + place)
            for name, body, _ in rows:
                label = body if kind != "던전" else name + " (" + ", ".join(body.split(" / ")[:2]) + ")"
                label = flat(label, 70).replace("=", ":")
                lines.append("%s=%s,%s" % (label, pos[place][0], pos[place][1]))
                count += 1
        dblayout.write_gameinfo_lines(fname, lines)
        out.write("%s %d 곳\n" % (fname, count))
    # 트레져 헌트·추구: 목적지의 자리에. 목적지를 모르는 것은 좌표 없이(이름=-) 목록에만 나온다
    for fname, cat, text in (("16_트레져 헌트.txt", "트레져 헌트", "트레져 헌트 퀘스트. 렐릭 피스로 얻은 정보로 받으며, 지도의 점은 목적지입니다."),
                             ("17_추구.txt", "추구", "추구 퀘스트(발견물을 더 조사하는 퀘스트). 지도의 점은 목적지입니다.")):
        lines2 = [text, "// 출처: " + SRC, ""]
        for place in world:
            if place in special[cat]:
                lines2.append("// " + place)
                lines2 += ["%s=%s,%s" % (x, pos[place][0], pos[place][1]) for x in special[cat][place]]
        if None in special[cat]:
            lines2.append("// 목적지 미상")
            lines2 += ["%s=-" % x for x in special[cat][None]]
        dblayout.write_gameinfo_lines(fname, lines2)
        out.write("%s %d 건 (목적지 미상 %d)\n" % (fname, sum(len(v) for v in special[cat].values()), len(special[cat].get(None, []))))
    # 레거시로 찾는 발견물: 위치 자료가 없어 좌표 없이 테마별로 적는다
    legacy = {}
    for name, cat, diff, loc in q("select name,category,difficulty,discovery_location from discovery where discovery_method='레거시' order by discovery_location,name"):
        legacy.setdefault((re.findall(r"\d+", loc or "") or ["?"])[0], []).append("%s [%s] ★%s" % (name, cat or "", diff if diff is not None else "?"))
    lines2 = ["레거시(테마를 완성하면 얻는 단서로 찾는 발견물). dhoSQL 에 테마 이름과 위치가 없어 테마의 조이 번호로 묶었습니다. 지도에는 표시되지 않습니다.", "// 출처: " + SRC, ""]
    for k, (theme, names) in enumerate(sorted(legacy.items())):
        lines2.append("// 레거시 테마 %d (조이 번호 %s)" % (k + 1, theme))
        lines2 += ["%s=-" % n.replace("=", ":") for n in names]
    dblayout.write_gameinfo_lines("18_레거시.txt", lines2)
    out.write("18_레거시.txt %d 건, 테마 %d\n" % (sum(len(v) for v in legacy.values()), len(legacy)))
    for g in sorted(extra):
        out.write("%s 장소 %d 곳, 항목 %d 개\n" % (g, len(extra[g]), sum(len(v) for v in extra[g].values())))
    if unknown:
        out.write("지도에 없는 도시 이름: %s\n" % ", ".join("%s(%d)" % kv for kv in sorted(unknown.items(), key=lambda kv: -kv[1])[:25]))
    kinds = {}
    for rows in todo.values():
        for r in rows:
            kinds[r[2]] = kinds.get(r[2], 0) + 1
    out.write("장소 %d 곳, 항목 %d 개 %s\n" % (len(todo), n, kinds))
    for s in skipped:
        out.write("지도에 없는 곳: %s\n" % s)
    out.flush()


if __name__ == "__main__":
    main()

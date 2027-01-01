#!/usr/bin/env python3
"""장소 사이의 육로 연결(database/place_links.txt)을 dhoSQL 에서 만든다.

  python tools/make_links.py <dhoDatabase.sqlite3>
  python tools/make_links.py --sql <input.sql>      (- 이면 표준 입력)
  python tools/make_links.py --gates                (DB 없이 지금 파일의 넘어가는 자리만 다시 넣는다)

넘어가는 자리(gate_at, gate_by)는 손으로 적은 tools/link_gates.tsv 에서 넣는다.

출처: dhoSQL(https://github.com/dhosql/dhoSQL)
  field 표의 entrance  도시 외곽·2차 필드로 들어가는 곳
  city 표의 "입구"     내륙 도시로 들어가는 곳

출력 한 줄: 종류,들어가는 곳,장소
  path  걸어서 들어가는 곳(도시 → 교외 → 2차 필드, 상륙지 → 2차 필드, 교외 → 내륙 도시). 실선
  road  도시와 도시를 잇는 육로(마르세이유-파리, 보스턴-오마하 등). 점선

dhoSQL 은 내륙 도시의 입구를 하나만 적는다. 지도 그림(worldmap_r.png)에 점선으로 그려져 있는데
dhoSQL 에 없는 길은 EXTRA 에 적어 보탠다.

worldinfos.xml 에 없는 이름은 건너뛰고 알려 준다. 대상(카라반)·운하는 dhoSQL 에 자료가 없어 넣지 않는다.
"""
import io, os, re, sqlite3, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout
WORLD = dblayout.WORLDINFOS
OUT = dblayout.LINKS
FIELD_TYPES = ("도시 외곽", "2차 필드")
# 지도 그림에 점선으로 그려진 도시 사이의 길 가운데 dhoSQL 에 없는 것 (들어가는 곳, 장소)
EXTRA = [("칼레", "파리"), ("런던", "옥스포드"), ("운대산", "서안"), ("서안", "사마르칸드"),
         ("베네치아", "피렌체"), ("샌프란시스코", "새크라멘토")]    # 서안·사마르칸드는 조이의 "입구"(2026-12-25)


def open_db(args):
    if args and args[0] == "--sql":
        f = sys.stdin.buffer if args[1] == "-" else open(args[1], "rb")
        text = f.read().decode("utf-8", errors="replace")
        db = sqlite3.connect(":memory:")
        for name in ("city", "field"):
            db.execute(re.search(r'CREATE TABLE "%s" \(.*?\);' % name, text, re.S).group(0))
            for m in re.finditer(r'^INSERT INTO "?%s"?[^\n]*?VALUES ?\(.*?\);\s*$' % name, text, re.S | re.M):
                db.execute(m.group(0))
        return db
    return sqlite3.connect("file:%s?mode=ro" % args[0].replace("\\", "/"), uri=True)


def put_gates(lines):
    """path 줄에 gate_at, gate_by 를 넣는다. 짝이 없는 줄은 알려 준다"""
    gates = {}
    for l in open(os.path.join(ROOT, "tools", "link_gates.tsv"), encoding="utf-8"):
        c = l.rstrip("\r\n").split("\t")
        if len(c) >= 4 and not l.startswith("#"):
            gates[(dblayout.attr(c[0]), dblayout.attr(c[1]))] = c[2:4]
    res, left = [], set(gates)
    for l in lines:
        m = re.match(r'  <link type="path" from=("[^"]*") to=("[^"]*")', l)
        if m and m.groups() in gates:
            left.discard(m.groups())
            at, by = gates[m.groups()]
            l = m.group(0) + " gate_at=" + dblayout.attr(at) + (" gate_by=" + dblayout.attr(by) if by else "") + " />"
        res.append(l)
    for a, b in sorted(left):
        print("links.xml 에 없는 짝:", a, b)
    print("넘어가는 자리 %d 곳" % (len(gates) - len(left)))
    return res


def main():
    if sys.argv[1:] == ["--gates"]:
        dblayout.write(OUT, put_gates(open(OUT, encoding="utf-8").read().split("\n")[:-1]))
        return
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    out = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8", errors="replace")
    db = open_db(sys.argv[1:])
    xml = open(WORLD, encoding="utf-8").read()
    types = dict(re.findall(r'<info name="([^"]+)"[^>]*info_type="(\w+)"', xml))

    links, skipped = [], []
    rows = [(n, e) for n, t, e in db.execute("select name,field_type,entrance from field") if t in FIELD_TYPES and e]
    rows += [(n, e) for n, e in db.execute('select name,"입구" from city where "입구" is not null and "입구" <> \'\'')]
    rows += [(n, e) for e, n in EXTRA]
    for name, entrance in rows:
        if name not in types or entrance not in types:
            skipped.append("%s <- %s" % (name, entrance))
            continue
        is_city = lambda n: types[n] in ("City", "GuildCity", "InlandCity")
        kind = "road" if (is_city(name) and is_city(entrance)) else "path"
        if (kind, entrance, name) not in links:
            links.append((kind, entrance, name))
    links.sort(key=lambda l: (l[0], l[1], l[2]))

    lines = [dblayout.HEAD, "<!-- 장소 사이의 육로 연결. tools/make_links.py 가 dhoSQL 에서 만든다(손으로 고치지 말 것) -->",
             "<!-- type: path = 걸어서 들어가는 곳(실선, from 이 들어가는 곳), road = 도시 사이의 육로(점선) -->", "<links>"]
    lines += ["  <link type=%s from=%s to=%s />" % tuple(dblayout.attr(x) for x in l) for l in links]
    lines.append("</links>")
    dblayout.write(OUT, put_gates(lines))
    out.write("연결 %d 개 (path %d, road %d)\n" % (len(links), sum(l[0] == "path" for l in links), sum(l[0] == "road" for l in links)))
    for s in skipped:
        out.write("worldinfos.xml 에 없음: %s\n" % s)
    linked = set(l[2] for l in links)
    for n, t in types.items():
        if t in ("Shore2", "OutsideCity", "InlandCity") and n not in linked:
            out.write("연결 자료 없음: %s (%s)\n" % (n, t))
    out.flush()


if __name__ == "__main__":
    main()

#!/usr/bin/env python3
"""필드·던전 지도 그림(database/fieldmaps)을 만든다.

  python tools/make_field_maps.py <dhoDatabase.sqlite3> <pages.json|pages.tsv> [--download]

그림은 대항해시대 조이(https://www.ssjoy.org/dho)의 필드·던전 페이지에 실린 것이다.
조이는 운영자 허락 조건에 따라 크롬을 직접 조종해 시간당 100쪽 미만으로만 본다. 그래서 이 스크립트는
조이에 접속하지 않고, 크롬으로 페이지를 열어 모은 목록(pages.json)을 받는다:

  { "<번호>": { "t": 제목, "p": "field"|"dungeon", "m": [[그림 주소, 너비, 높이, 지도 출처], ...] }, ... }

번호는 dhoSQL 의 field.id / dungeon.id 이고 조이의 페이지 번호다. --download 를 주면 아직 없는 그림을
그림이 올라가 있는 곳(imgur)에서 받는다. 그림마다 페이지에 적힌 "지도 출처"를 index.xml 에 남기고 앱이 함께 보여 준다.
(그림은 제3자가 만든 것이다. 사용자 결정 2026-12: 받아서 출처를 표시한다.)

index.xml: <map place title file source />
던전·유적 내부는 입구를 거슬러 올라가 지도에 있는 장소에 붙인다(make_place_info.py 와 같다).
"""
import io, json, os, re, sqlite3, sys, time, urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout
OUT = dblayout.FIELDMAPS
HOSTS = ("i.imgur.com",)
EXTS = (".jpg", ".jpeg", ".png", ".gif")
MAGIC = {b"\xff\xd8\xff": ".jpg", b"\x89PNG": ".png", b"GIF8": ".gif"}


def load_pages(path):
    """json 이거나, 한 줄에 '번호<TAB>종류<TAB>주소|너비|높이|출처;주소|...' 인 tsv"""
    if path.lower().endswith(".json"):
        return json.load(open(path, encoding="utf-8"))
    pages = {}
    for line in open(path, encoding="utf-8-sig"):
        s = line.rstrip("\r\n").split("\t")
        if len(s) < 2 or not s[0].isdigit():
            continue
        maps = []
        for m in (s[2].split(";") if len(s) > 2 and s[2] else []):
            v = m.split("|")
            maps.append([v[0], v[1], v[2], "|".join(v[3:])])
        pages[s[0]] = {"p": s[1], "m": maps}
    return pages


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    if len(args) < 2:
        sys.exit(__doc__)
    out = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8", errors="replace")
    c = sqlite3.connect("file:%s?mode=ro" % args[0].replace("\\", "/"), uri=True)
    pages = load_pages(args[1])
    xml = open(dblayout.WORLDINFOS, encoding="utf-8-sig").read()
    world = [m.group(1) for m in re.finditer(r'<info name="([^"]+)" [^>]*info_type="(?!Sea)\w+"', xml)]
    in_world = set(world)
    fields = {}
    for i, name, ftype, entrance in c.execute("select id,name,field_type,entrance from field order by id"):
        fields.setdefault(name, (ftype, entrance, int(i)))
    dungeons = [(int(i), n, e) for i, n, e in c.execute("select id,name,entrance from dungeon order by id")]

    def owner(name):
        seen = set()
        while name and name not in in_world and name not in seen:
            seen.add(name)
            name = fields.get(name, (None, None))[1]
        return name if name in in_world else None

    # (장소, 제목, 번호) 를 보여 줄 순서대로: 필드 자신 → 유적 내부 → 던전
    entries = []
    for name, (ftype, entrance, i) in fields.items():
        if ftype in ("상륙지", "도시 외곽", "2차 필드") and name in in_world:
            entries.append((name, 0, i, name))
    for name, (ftype, entrance, i) in fields.items():
        if ftype == "유적 내부" and owner(entrance):
            entries.append((owner(entrance), 1, i, name))
    for i, name, entrance in dungeons:
        if owner(entrance):
            entries.append((owner(entrance), 2, i, name))
    order = dict((n, k) for k, n in enumerate(world))
    entries.sort(key=lambda e: (order[e[0]], e[1], e[2]))

    os.makedirs(OUT, exist_ok=True)
    lines, missing, nopage, got = [], [], [], 0
    xml_lines = []
    for place, _, i, title in entries:
        page = pages.get(str(i))
        if page is None:
            nopage.append("%d %s" % (i, title))
            continue
        maps = page["m"]
        for k, (url, w, h, source) in enumerate(maps):
            host, _, path = url.partition("/")
            ext = os.path.splitext(path)[1].lower()
            if host not in HOSTS or ext not in EXTS or not re.fullmatch(r"[A-Za-z0-9]+\.[a-z]+", path):
                missing.append("%s (받지 않는 주소 %s)" % (title, url))
                continue
            fname = "%d_%d%s" % (i, k + 1, ".jpg" if ext == ".jpeg" else ext)
            full = os.path.join(OUT, fname)
            if not os.path.exists(full) and "--download" in sys.argv:
                req = urllib.request.Request("https://" + url, headers={"User-Agent": "Mozilla/5.0"})
                data = urllib.request.urlopen(req, timeout=30).read(8 * 1024 * 1024)
                # 그림 파일인지 머리 바이트로 확인한다
                if not any(data.startswith(m) for m in MAGIC):
                    missing.append("%s (그림이 아님 %s)" % (title, url))
                    continue
                with open(full, "wb") as f:
                    f.write(data)
                got += 1
                time.sleep(1.0)
            if not os.path.exists(full):
                missing.append("%s (파일 없음 %s)" % (title, fname))
                continue
            t = title if len(maps) == 1 else "%s (%d/%d)" % (title, k + 1, len(maps))
            lines.append("\t".join((place, t, fname, source.replace("\t", " "))))
            xml_lines.append("  <map place=%s title=%s file=%s source=%s />" % tuple(dblayout.attr(x) for x in (place, t, fname, source)))
    head = ["// 필드·던전 지도 그림. tools/make_field_maps.py 가 만든다(손으로 고치지 말 것)",
            "// 그림: 대항해시대 조이(https://www.ssjoy.org/dho)의 필드·던전 페이지에 실린 것. 4열이 페이지에 적힌 지도 출처",
            "// 장소\t제목\t파일\t지도 출처"]
    dblayout.write(os.path.join(OUT, "index.xml"),
                   [dblayout.HEAD, "<!-- 필드·던전 지도 그림. tools/make_field_maps.py 가 만든다(손으로 고치지 말 것) -->",
                    "<!-- 그림: 대항해시대 조이(https://www.ssjoy.org/dho)의 필드·던전 페이지에 실린 것. source 가 페이지에 적힌 지도 출처 -->",
                    "<maps>"] + xml_lines + ["</maps>"])
    used = set(l.split("\t")[2] for l in lines)
    stale = [f for f in os.listdir(OUT) if f != "index.xml" and f not in used]
    sources = {}
    for l in lines:
        s = l.split("\t")[3] or "(표시 없음)"
        sources[s] = sources.get(s, 0) + 1
    out.write("그림 %d 장, 장소 %d 곳, 새로 받음 %d. 출처별 %s\n" % (len(lines), len(set(l.split("\t")[0] for l in lines)), got, sources))
    out.write("아직 페이지를 보지 않음 %d: %s\n" % (len(nopage), ", ".join(nopage[:12])))
    for m in missing:
        out.write("빠짐: %s\n" % m)
    if stale:
        out.write("쓰지 않는 파일: %s\n" % ", ".join(stale))
    out.flush()


if __name__ == "__main__":
    main()

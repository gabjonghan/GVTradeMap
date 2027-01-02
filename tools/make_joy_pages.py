#!/usr/bin/env python3
"""장소의 대항해시대 조이 페이지 번호(database/world/joy_pages.xml)를 만든다.

  python tools/make_joy_pages.py <dhoDatabase.sqlite3>

도시 창의 "조이" 단추가 이 번호로 조이의 그 장소 페이지를 연다(gvo_def.URL_ITEM + 번호).

출처
  도시·필드  dhoSQL(https://github.com/dhosql/dhoSQL)의 city.id, field.id (조이의 페이지 번호와 같다)
  해역       조이의 해역 목록(tools/_raw/joy/sea/list.tsv. 수집한 PC 에만 있다. 없으면 지금 파일의 해역 줄을 그대로 둔다)

worldinfos.xml 에 있는 이름만 넣는다.
"""
import os, re, sqlite3, sys
from xml.sax.saxutils import quoteattr

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

OUT = os.path.join(os.path.dirname(dblayout.WORLDINFOS), "joy_pages.xml")
RAW_SEA = os.path.join(os.path.dirname(os.path.abspath(__file__)), "_raw", "joy", "sea", "list.tsv")


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    world = open(dblayout.WORLDINFOS, encoding="utf-8-sig").read()
    names = set(re.findall(r'<info name="([^"]+)"', world))
    con = sqlite3.connect(sys.argv[1])
    pages = {}          # 이름 -> (종류, 번호)
    for kind, sql in (("field", "select id, name from field"), ("city", "select id, name from city")):
        for id_, name in con.execute(sql):
            if name in names:
                pages[name] = (kind, int(id_))
    seas = {}
    if os.path.exists(RAW_SEA):
        for line in open(RAW_SEA, encoding="utf-8"):
            col = line.rstrip("\n").split("\t")
            m = re.search(r"/sea/(\d+)", col[3]) if len(col) > 3 else None
            if m and col[2] in names:
                seas[col[2]] = int(m.group(1))
    elif os.path.exists(OUT):
        for m in re.finditer(r'<page name="([^"]+)" kind="sea" id="(\d+)"', open(OUT, encoding="utf-8-sig").read()):
            seas[m.group(1)] = int(m.group(2))
    for name, id_ in seas.items():
        pages.setdefault(name, ("sea", id_))
    lines = ['<?xml version="1.0" encoding="utf-8"?>', "<pages>"]
    for name in sorted(pages):
        lines.append("\t<page name=%s kind=\"%s\" id=\"%d\" />" % (quoteattr(name), pages[name][0], pages[name][1]))
    lines.append("</pages>")
    with open(OUT, "w", encoding="utf-8-sig", newline="") as f:
        f.write("\r\n".join(lines) + "\r\n")
    count = {}
    for kind, _ in pages.values():
        count[kind] = count.get(kind, 0) + 1
    print("%s: %d 곳 %s (worldinfos %d 곳)" % (os.path.relpath(OUT), len(pages), count, len(names)))


if __name__ == "__main__":
    main()

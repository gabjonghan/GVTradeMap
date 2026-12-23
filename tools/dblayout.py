# -*- coding: utf-8 -*-
"""자료 파일의 자리와 형식(2026-12 에 계층 구조 + XML 로 정리)

tools 의 스크립트는 경로를 여기서 가져다 쓴다. 앱 쪽 경로는 gvtrademap_cs/def.cs 에 있고 둘이 같아야 한다.

    database/
      world/      worldinfos.xml  sea_regions.xml  links.xml  domaininfo.xml  webicons.txt
      place/      city.xml(도시별 판매 품목·인물)  place.xml(던전·유적·재조사 보상)  fieldmaps/
      discovery/  NN_이름.xml(지도의 점: 침몰선, 낚시, 보물지도 …)  library_maps.xml(도시 서고의 지도)
                  discovery.xml  treasuremap.xml(상세 글)
      quest/      quest_list.xml(도시별 퀘스트 목록)  quest.xml(상세 글: 의뢰 내용·공략)
      item/       items.xml  itemtype.xml  recipebook.xml
      ship/       ship.xml  shipparts.xml
      guide/      NN_이름.xml(글로 된 자료: 부관, 이벤트 …)
      manual/     extra.xml(손으로 적는 자료)

webicons.txt 만 텍스트다(서버에서 받는 파일과 같은 형식이어야 한다).
"""
import io
import os
import re
from xml.sax.saxutils import escape, quoteattr

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DB = os.path.join(ROOT, "gvtrademap_cs", "database")


def p(*a):
    return os.path.join(DB, *a)


WORLDINFOS = p("world", "worldinfos.xml")
SEA_REGIONS = p("world", "sea_regions.xml")
LINKS = p("world", "links.xml")
CITY = p("place", "city.xml")
PLACE = p("place", "place.xml")
FIELDMAPS = p("place", "fieldmaps")
DISCOVERY_DIR = p("discovery")
GUIDE_DIR = p("guide")
LIBRARY_MAPS = p("discovery", "library_maps.xml")
DETAIL_DISCOVERY = p("discovery", "discovery.xml")
DETAIL_TREASUREMAP = p("discovery", "treasuremap.xml")
QUEST_LIST = p("quest", "quest_list.xml")
DETAIL_QUEST = p("quest", "quest.xml")
ITEMS = p("item", "items.xml")
RECIPEBOOK = p("item", "recipebook.xml")
SHIP = p("ship", "ship.xml")
EXTRA = p("manual", "extra.xml")

HEAD = '<?xml version="1.0" encoding="utf-8"?>'


def text(s):
    """XML 본문으로. XML 에 쓸 수 없는 제어 문자는 뺀다"""
    return escape(re.sub(r"[\x00-\x08\x0b\x0c\x0e-\x1f]", "", s))


def attr(s):
    return quoteattr(re.sub(r"[\x00-\x08\x0b\x0c\x0e-\x1f]", "", str(s)))


def write(path, lines):
    """UTF-8(BOM 없음) + CRLF 로 쓴다"""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    body = "\n".join(lines).replace("\r\n", "\n").replace("\n", "\r\n") + "\r\n"
    with io.open(path, "w", encoding="utf-8", newline="") as f:
        f.write(body)


# ---------------------------------------------------------------- 아이템
def read_items():
    """items.xml 을 [{id,status,type,name,desc}] 로. desc 의 줄바꿈은 쉼표로 돌려준다(옛 item_db.txt 와 같은 값)"""
    import xml.etree.ElementTree as ET
    rows = []
    for e in ET.parse(ITEMS).getroot().iter("item"):
        rows.append({"id": e.get("id", "0"), "status": e.get("status", ""), "type": e.get("type", ""),
                     "name": e.get("name", ""), "desc": (e.text or "").replace("\r", "").replace("\n", ",")})
    return rows


def write_items(rows):
    out = [HEAD, "<!-- 아이템. 상태 '등록' 은 tools/import_dhosql.py 가 dhoSQL 에서 만든다(손으로 고치지 말 것). '미등록' 은 손으로 고친다. 설명의 줄바꿈이 그대로 줄바꿈이다 -->", "<items>"]
    for r in rows:
        out.append("  <item id=%s status=%s type=%s name=%s>%s</item>" % (
            attr(r["id"]), attr(r["status"]), attr(r["type"]), attr(r["name"]), text(r["desc"].replace(",", "\n"))))
    out.append("</items>")
    write(ITEMS, out)


def item_names():
    """번호 -> 이름"""
    return dict((r["id"], r["name"]) for r in read_items() if r["id"] != "0")


# ---------------------------------------------------------------- 게임 자료(지도의 점, 글 자료)
def write_gameinfo(path, name, text_lines, groups, source=None):
    """groups: [(구역명, [(이름, x, y) 또는 (이름, None, None)])]"""
    out = [HEAD, "<gameinfo name=%s>" % attr(name)]
    body = "\n".join(text_lines).strip()
    if body:
        out.append("  <text>%s</text>" % text(body))
    for g, pts in groups:
        if not pts:
            continue
        out.append("  <group name=%s>" % attr(g))
        for n, x, y in pts:
            if x is None:
                out.append("    <point name=%s />" % attr(n))
            else:
                out.append("    <point name=%s x=\"%d\" y=\"%d\" />" % (attr(n), x, y))
        out.append("  </group>")
    out.append("</gameinfo>")
    write(path, out)


def write_gameinfo_lines(fname, lines):
    """옛 텍스트 형식의 줄들(이름=x,y / 이름=- / // 구역 / 설명문)로 NN_이름.xml 을 쓴다
    좌표가 있는 분류는 discovery/, 글만 있는 분류는 guide/ 에 둔다"""
    texts, groups = parse_gameinfo_lines(lines)
    base = os.path.splitext(fname)[0]
    path = os.path.join(DISCOVERY_DIR if groups else GUIDE_DIR, base + ".xml")
    write_gameinfo(path, re.sub(r"^[0-9]+_", "", base), texts, groups)
    return path


def parse_gameinfo_txt(path):
    return parse_gameinfo_lines(io.open(path, encoding="utf-8-sig").read().replace("\r", "").split("\n"))


def parse_gameinfo_lines(lines):
    """옛 gameinfo/*.txt 의 줄들을 (글 줄들, groups) 로. 앱의 옛 읽기 규칙과 같다"""
    group = ""
    texts, groups = [], []
    for line in lines:
        m = re.match(r"^(.*?)=\s*([0-9]+)\s*[,.]\s*([0-9]+)\s*$", line)
        if m:
            pt = (m.group(1).strip(), int(m.group(2)), int(m.group(3)))
        elif not line.startswith("//") and line.rstrip().endswith("=-"):
            pt = (line[:line.rindex("=-")].strip(), None, None)
        elif line.startswith("//"):
            title = line[2:].strip()
            if title.startswith("출처"):
                texts.append(title)
            else:
                group = title
            continue
        else:
            texts.append(line)
            continue
        if not groups or groups[-1][0] != group:
            groups.append((group, []))
        groups[-1][1].append(pt)
    return texts, groups


# ---------------------------------------------------------------- 상세 글
def write_details(path, kind, entries):
    """entries: [(이름, 번호, 글)]"""
    out = [HEAD, "<!-- 관리 창의 상세 정보. tools/make_details.py 가 만든다(손으로 고치지 말 것) -->", "<details kind=%s>" % attr(kind)]
    for name, page, body in entries:
        out.append("  <entry name=%s id=%s>%s</entry>" % (attr(name), attr(page), text(body.strip())))
    out.append("</details>")
    write(path, out)

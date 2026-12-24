# -*- coding: utf-8 -*-
"""조이에서 모은 새 퀘스트(dhoSQL 에 없는 것)를 앱의 자료로 만든다

    python tools/make_joy_quest.py

읽는 것: tools/_raw/joy/quest/new.tsv(목록에서 dhoSQL 에 없는 줄), pages/<번호>.txt(상세 쪽의 글)
         (수집은 .claude/skills/joy-collect 의 절차대로. 원본은 git 에 넣지 않는다)
만드는 파일:
    quest/quest_list_new.xml   받는 도시의 [퀘스트] 목록(quest_list.xml 뒤에 덧붙여 읽는다)
    quest/quest_new.xml        상세 글(의뢰 내용, 필요·보상, 공략, 진행)
    discovery/16_트레져 헌트_추가.xml, 17_추구_추가.xml   받는 도시가 없는 퀘스트(목적지의 점)
dhoSQL 로 만드는 파일(make_place_info.py, make_details.py)은 건드리지 않는다. 손으로 고치지 말 것.
"""
import io
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

RAW = os.path.join(ROOT, "tools", "_raw", "joy", "quest")
SRC = "대항해시대 조이 https://www.ssjoy.org/dho/quest (2026-12 수집)"
LIST_NEW = os.path.join(os.path.dirname(dblayout.QUEST_LIST), "quest_list_new.xml")
DETAIL_NEW = os.path.join(os.path.dirname(dblayout.DETAIL_QUEST), "quest_new.xml")
LABELS = ("특징", "의뢰 장소", "기한", "목적지", "발견물")
POINT_FILES = {"트레져 헌트": ("16_트레져 헌트_추가.xml", "트레져 헌트"), "추구": ("17_추구_추가.xml", "추구")}


def flat(s, limit):
    s = re.sub(r"\s+", " ", (s or "").strip())
    return s if len(s) <= limit else s[:limit - 1].rstrip(" ,") + "…"


def parse_page(text):
    """상세 쪽의 글을 칸으로 나눈다"""
    body = text.split("\n---\n", 1)[1]
    body = body.split("\n정보 등록 ", 1)[0]
    lines = body.split("\n")
    # 첫 줄은 주소, 둘째 줄은 "퀘스트<이름>"
    i = next(k for k, l in enumerate(lines) if l.startswith("퀘스트"))
    r = {"name": lines[i][3:].strip()}
    rest = "\n".join(lines[i + 1:])
    r["request"], rest = rest.split("\n분류 ", 1)
    head, rest = rest.split("\n필요\n", 1)
    m = re.match(r"\[(.+?)\]\s*(.*?)\s*난이도", head)
    r["series"], r["category"] = m.group(1), m.group(2)
    # "의뢰 장소 케이프타운 목적지 동아시아 동부 (5742, 3420)" 처럼 한 줄에 여러 칸이 있다
    flds = re.split(r"(?:^|\s)(%s)\s" % "|".join(LABELS), " ".join(head.split("\n")[1:]))
    for k in range(1, len(flds) - 1, 2):
        r[flds[k]] = flds[k + 1].strip()
    if "\n공략 " in "\n" + rest:
        need, rest = ("\n" + rest).split("\n공략 ", 1)
    else:
        need, rest = rest, ""
    guide, _, progress = rest.partition("\n진행 ")
    need = [l for l in need.strip().split("\n") if l.strip() != "종류 내용"]
    r["need"] = "\n".join(need).strip()
    m = re.search(r"^스킬 (.+)$", r["need"], re.M)
    r["skills"] = m.group(1).strip() if m else ""
    m = re.search(r"보상금 : ([\d,]+)", r["need"])
    r["money"] = m.group(1) if m else ""
    m = re.search(r"^아이템 (.+)$", r["need"].split("\n보상\n", 1)[-1], re.M)
    r["items"] = m.group(1).strip() if m else ""
    # 공략 안의 지도 단추 글자(×, +, -)는 뺀다. 좌표와 "지도 출처" 줄은 남긴다
    r["guide"] = "\n".join(l for l in guide.strip().split("\n") if l.strip() not in ("×", "+", "-"))
    r["progress"] = progress.strip()
    r["request"] = r["request"].strip()
    return r


def main():
    xml = io.open(dblayout.WORLDINFOS, encoding="utf-8").read()
    pos = dict((m.group(1), (m.group(2), m.group(3))) for m in
               re.finditer(r'<info name="([^"]+)"[^>]*>\s*<position x="(-?\d+)" y="(-?\d+)"', xml))
    world = re.findall(r'<info name="([^"]+)"', xml)
    rows = [l.split("\t") for l in io.open(os.path.join(RAW, "new.tsv"), encoding="utf-8").read().splitlines() if l.strip()]
    by_city, details, points, unknown = {}, [], {}, {}
    for no, series, diff, name, url, cities, _skills, list_dest, _disc in [x[:9] for x in rows]:
        qid = url.rsplit("/", 1)[1]
        p = parse_page(io.open(os.path.join(RAW, "pages", qid + ".txt"), encoding="utf-8").read().replace("\r", ""))
        if p["name"] != name:
            raise SystemExit("이름이 다르다: %s / %s" % (name, p["name"]))
        cat = p["category"]
        # 상세 쪽의 목적지는 여러 곳이 이어 적혀 있다. 목록의 것(마지막 목적지)을 쓴다
        dest = list_dest.strip() or re.sub(r"\s*\(\d+, \d+\)$", "", p.get("목적지", ""))
        disc = re.sub(r"^\[.+?\]\s*\d*\s*", "", p.get("발견물", ""))
        kind = series if cat == "일반" else ("트헌" if cat == "트레져 헌트" else cat)
        parts = ["★" + diff]
        if cat != "일반":
            parts.append(series + " · " + cat)
        if p["skills"]:
            parts.append(p["skills"])
        if dest:
            parts.append("→ " + dest)
        if disc:
            parts.append("발견물: " + disc)
        rw = [x for x in (p["money"], p["items"]) if x]
        if rw:
            parts.append("보수: " + ", ".join(rw))
        for city in [x.strip() for x in p.get("의뢰 장소", "").split(",") if x.strip()]:
            if city in pos or city in world:
                by_city.setdefault(city, []).append((name, flat(" / ".join(parts), 160), kind, qid))
            else:
                unknown[city] = unknown.get(city, 0) + 1
        if cat in POINT_FILES:
            label = "%s (%s)" % (name, ", ".join(x for x in ("★" + diff, series, p["skills"]) if x))
            if disc:
                label += " 발견물: " + disc
            points.setdefault(cat, {}).setdefault(dest if dest in pos else None, []).append(flat(label, 90))
        head = ["★%s %s%s" % (diff, series, "" if cat == "일반" else " · " + cat)]
        for lab, key in (("받는 곳", "의뢰 장소"), ("목적지", "목적지"), ("발견물", "발견물"), ("특징", "특징"), ("기한", "기한")):
            if p.get(key):
                head.append("%s: %s" % (lab, p[key]))
        text = "\n".join(head)
        for title, key in (("의뢰 내용", "request"), ("필요·보상", "need"), ("공략", "guide"), ("진행", "progress")):
            if p[key]:
                text += "\n\n[%s]\n%s" % (title, p[key])
        details.append((name, qid, text))

    out = [dblayout.HEAD, "<cityinfo_root>",
           "  <!-- dhoSQL 에 없는 새 퀘스트. tools/make_joy_quest.py 가 만든다(손으로 고치지 말 것). 출처: %s -->" % SRC]
    for city in world:
        if city not in by_city:
            continue
        out.append("  <cityinfo name=%s>" % dblayout.attr(city))
        out.append("\t<group name=\"[퀘스트]\">")
        for name, body, kind, qid in by_city[city]:
            out.append("\t  <item name=%s option=\"~\" price=%s kind=%s id=%s />" % (dblayout.attr(name), dblayout.attr(body), dblayout.attr(kind), dblayout.attr(qid)))
        out.append("\t</group>")
        out.append("  </cityinfo>")
    out.append("</cityinfo_root>")
    dblayout.write(LIST_NEW, out)
    dblayout.write_details(DETAIL_NEW, "퀘스트", details)
    for cat, (fname, cname) in POINT_FILES.items():
        groups = []
        got = points.get(cat, {})
        for place in world:
            if place in got:
                groups.append((place, [(x, int(pos[place][0]), int(pos[place][1])) for x in got[place]]))
        if None in got:
            groups.append(("목적지 미상", [(x, None, None) for x in got[None]]))
        path = os.path.join(dblayout.DISCOVERY_DIR, fname)
        if groups:
            dblayout.write_gameinfo(path, cname, ["조이에서 새로 모은 %s 퀘스트. 지도의 점은 목적지입니다." % cname, "출처: " + SRC], groups)
        elif os.path.exists(path):
            os.remove(path)
        print("%s %d 건 (목적지 미상 %d)" % (fname, sum(len(v) for v in got.values()), len(got.get(None, []))))
    print("퀘스트 %d 건, 목록 %d 줄(도시 %d 곳), 상세 %d 건" % (len(rows), sum(len(v) for v in by_city.values()), len(by_city), len(details)))
    if unknown:
        print("지도에 없는 받는 곳:", unknown)
    return 0


if __name__ == "__main__":
    sys.exit(main())

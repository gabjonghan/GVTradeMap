# -*- coding: utf-8 -*-
"""조이에서 모은 새 퀘스트(dhoSQL 에 없는 것)를 앱의 자료로 만든다

    python tools/make_joy_quest.py

읽는 것: tools/_raw/joy/quest/new.tsv(목록에서 dhoSQL 에 없는 줄), pages/<번호>.txt(상세 쪽의 글)
         (수집은 .claude/skills/joy-collect 의 절차대로. 원본은 git 에 넣지 않는다)
끼워 넣는 파일(따로 파일을 만들지 않고 dhoSQL 로 만든 파일에 합친다. 사용자 결정 2026-12-25):
    quest/quest_list.xml       받는 도시의 [퀘스트] 목록
    quest/quest.xml            상세 글(의뢰 내용, 필요·보상, 공략, 진행)
    discovery/16_treasure_hunt.xml, 17_pursuit.xml   받는 도시가 없는 퀘스트(목적지의 점)
끼워 넣은 줄에는 src="joy" 와 at="수집한 날"을 붙인다. 다시 돌리면 src="joy" 인 줄을 지우고 새로 넣으므로 몇 번 돌려도 같다.
make_place_info.py·make_details.py 가 그 파일들을 새로 만들면 조이의 줄이 사라지므로 이 도구를 뒤에 다시 돌린다.
원본(조이에서 받은 그대로)은 tools/_raw/joy/quest/ 에 따로 둔다.
"""
import datetime
import io
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

RAW = os.path.join(ROOT, "tools", "_raw", "joy", "quest")
SRC = "대항해시대 조이 https://www.ssjoy.org/dho/quest (2026-12 수집)"
MARK = 'src="joy"'
LABELS = ("특징", "의뢰 장소", "기한", "목적지", "발견물")
POINT_FILES = {"트레져 헌트": ("16_트레져 헌트", "트레져 헌트"), "추구": ("17_추구", "추구")}


def read(path):
    return io.open(path, encoding="utf-8", newline="").read().replace("\r\n", "\n")


def save(path, s):
    if s is None:      # 넣을 자리를 찾지 못했다. 파일을 열기 전에 멈춘다(열고 나서 실패하면 파일이 비워진다)
        raise SystemExit("넣을 자리를 찾지 못함: " + path)
    body = dblayout.put_legend(s, path).replace("\n", "\r\n")
    with io.open(path, "w", encoding="utf-8", newline="") as f:
        f.write(body)


def strip_joy(s, ids=None):
    """앞서 끼워 넣은 줄(src="joy")과 그것만 있던 빈 묶음을 지운다
    ids 를 주면 그 번호의 줄만 지운다(make_joy_quest_fix.py 가 고친 줄에도 src="joy" 가 붙어 있다)"""
    def drop(m):
        i = re.search(r'\sid="(\d+)"', m.group(0).split(">", 1)[0])
        return "" if ids is None or (i and i.group(1) in ids) else m.group(0)
    s = re.sub(r'[ \t]*<(?:item|point)\b[^>]*\ssrc="joy"[^>]*/>\n', drop, s)
    s = re.sub(r'[ \t]*<entry\b[^>]*\ssrc="joy"[^>]*>.*?</entry>\n', drop, s, flags=re.S)
    s = re.sub(r'[ \t]*<group name="[^"]*">\n[ \t]*</group>\n', "", s)
    s = re.sub(r'[ \t]*<cityinfo name="[^"]*">\n[ \t]*</cityinfo>\n', "", s)
    return s


def insert_before(s, start, close, lines):
    """start 로 시작하는 묶음의 첫 close 줄 앞에 lines 를 넣는다. 묶음이 없으면 None"""
    i = s.find(start)
    if i < 0:
        return None
    j = s.index(close, i)
    return s[:j] + "".join(l + "\n" for l in lines) + s[j:]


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
        page = io.open(os.path.join(RAW, "pages", qid + ".txt"), encoding="utf-8").read().replace("\r", "")
        p = parse_page(page)
        # 수집한 날: 쪽의 첫 줄 "주소<탭>opened 2026-12-24 11:19:24 …", 없으면 파일의 시각
        m = re.search(r"opened (\d{4}-\d\d-\d\d)", page.split("\n", 1)[0])
        at = m.group(1) if m else datetime.date.fromtimestamp(os.path.getmtime(os.path.join(RAW, "pages", qid + ".txt"))).isoformat()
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
                by_city.setdefault(city, []).append((name, flat(" / ".join(parts), 160), kind, qid, at))
            else:
                unknown[city] = unknown.get(city, 0) + 1
        if cat in POINT_FILES:
            label = "%s (%s)" % (name, ", ".join(x for x in ("★" + diff, series, p["skills"]) if x))
            if disc:
                label += " 발견물: " + disc
            points.setdefault(cat, {}).setdefault(dest if dest in pos else None, []).append((flat(label, 90), at))
        head = ["★%s %s%s" % (diff, series, "" if cat == "일반" else " · " + cat)]
        for lab, key in (("받는 곳", "의뢰 장소"), ("목적지", "목적지"), ("발견물", "발견물"), ("특징", "특징"), ("기한", "기한")):
            if p.get(key):
                head.append("%s: %s" % (lab, p[key]))
        text = "\n".join(head)
        for title, key in (("의뢰 내용", "request"), ("필요·보상", "need"), ("공략", "guide"), ("진행", "progress")):
            if p[key]:
                text += "\n\n[%s]\n%s" % (title, p[key])
        details.append((name, qid, text, at))

    A = dblayout.attr
    # 퀘스트 목록: 그 도시의 [퀘스트] 묶음 끝에 넣고, 도시가 없으면 파일 끝에 묶음을 만든다
    new_ids = set(x[4].rsplit("/", 1)[1] for x in rows)
    s = strip_joy(read(dblayout.QUEST_LIST), new_ids)
    for city in world:
        if city not in by_city:
            continue
        lines = ["\t  <item name=%s option=\"~\" price=%s kind=%s id=%s %s at=%s />" % (A(name), A(body), A(kind), A(qid), MARK, A(at))
                 for name, body, kind, qid, at in by_city[city]]
        r = insert_before(s, "  <cityinfo name=%s>\n\t<group name=\"[퀘스트]\">\n" % A(city), "\t</group>\n", lines)
        if r is None:
            r = insert_before(s, "<cityinfo_root", "</cityinfo_root>",      # 뿌리에는 src·at 이 붙어 있다
                              ["  <cityinfo name=%s>" % A(city), "\t<group name=\"[퀘스트]\">"] + lines + ["\t</group>", "  </cityinfo>"])
        s = r
    save(dblayout.QUEST_LIST, s)
    # 상세 글
    s = strip_joy(read(dblayout.DETAIL_QUEST), new_ids)
    s = insert_before(s, "<details", "</details>", ["  <entry name=%s id=%s %s at=%s>%s</entry>" % (A(name), A(qid), MARK, A(at), dblayout.text(text.strip()))
                                                   for name, qid, text, at in details])
    save(dblayout.DETAIL_QUEST, s)
    # 받는 도시가 없는 퀘스트: 목적지의 점
    for cat, (base, cname) in POINT_FILES.items():
        path = os.path.join(dblayout.DISCOVERY_DIR, dblayout.gameinfo_file(base) + ".xml")
        s = strip_joy(read(path))
        got = points.get(cat, {})
        for place in world + [None]:
            if place not in got:
                continue
            if place is None:
                g, lines = "목적지 미상", ["    <point name=%s %s at=%s />" % (A(x), MARK, A(at)) for x, at in got[None]]
            else:
                g, lines = place, ["    <point name=%s x=\"%d\" y=\"%d\" %s at=%s />" % (A(x), int(pos[place][0]), int(pos[place][1]), MARK, A(at)) for x, at in got[place]]
            r = insert_before(s, "  <group name=%s>\n" % A(g), "  </group>\n", lines)
            if r is None:
                r = insert_before(s, "<gameinfo", "</gameinfo>", ["  <group name=%s>" % A(g)] + lines + ["  </group>"])
            s = r
        save(path, s)
        print("%s %d 건 (목적지 미상 %d)" % (base, sum(len(v) for v in got.values()), len(got.get(None, []))))
    print("퀘스트 %d 건, 목록 %d 줄(도시 %d 곳), 상세 %d 건" % (len(rows), sum(len(v) for v in by_city.values()), len(by_city), len(details)))
    if unknown:
        print("지도에 없는 받는 곳:", unknown)
    return 0


if __name__ == "__main__":
    sys.exit(main())

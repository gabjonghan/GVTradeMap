# -*- coding: utf-8 -*-
"""조이에서 모은 레거시·렐릭 자료를 앱의 게임 자료(발견물)로 만든다

    python tools/make_joy_legacy.py

읽는 것(tools/_raw/joy/. 수집은 .claude/skills/joy-collect 의 절차대로. 원본은 git 에 넣지 않는다):
    legacyTheme/list.tsv, pages/   테마 13 개(선행 발견물, 설명)
    legacy/list.tsv, pages/        레거시 91 건(테마, 위치, 목적지, 보상, 발자취, 그 테마의 레거시 피스 표)
    legacyClue/list.tsv            레거시 피스 목록(이름, 테마, 얻는 방법)
    treasureHuntTheme/list.tsv     트레져 헌트 테마(랭크, 시대)
    relic/list.tsv, pages/         렐릭 49 건(테마, 설명, 렐릭 피스와 퀘스트)
만드는 파일:
    discovery/18_legacy.xml        테마가 구역, 레거시가 점(자리 없음). note = 위치·목적지·보상, 본문 = 발자취
    discovery/20_legacy_piece.xml  테마가 구역, 레거시 피스가 점. note = 얻는 방법
    discovery/21_relic.xml         트레져 헌트 테마가 구역, 렐릭이 점. 본문 = 설명과 렐릭 피스(랭크, 이름, 퀘스트)
    manual/renames.xml             18_legacy 의 옛 이름("이름 [분류] ★n")을 새 이름으로 옮기는 줄
모두 끝냄을 체크하는 목록이고 지도에는 표시되지 않는다. 렐릭의 "모험기"(게임 속 글)는 넣지 않는다.
손으로 고치지 말 것.
"""
import io
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

RAW = os.path.join(ROOT, "tools", "_raw", "joy")
SRC = "대항해시대 조이 https://www.ssjoy.org/dho/%s (2026-12 수집)"
A = dblayout.attr


def read_list(cat):
    rows = []
    for line in io.open(os.path.join(RAW, cat, "list.tsv"), encoding="utf-8-sig").read().replace("\r", "").split("\n"):
        c = [x.strip() for x in line.split("\t")]
        if len(c) < 4 or not c[1].isdigit():
            continue
        m = re.search(r"/([0-9]+)$", c[3])
        rows.append({"no": int(c[1]), "name": c[2], "id": m.group(1) if m else "", "c": c})
    rows.sort(key=lambda r: r["no"])
    return rows


def read_page(cat, pid):
    path = os.path.join(RAW, cat, "pages", pid + ".txt")
    if not os.path.exists(path):
        return None
    return io.open(path, encoding="utf-8-sig").read().replace("\r", "").split("\n")


def body_start(lines, cat, pid):
    """본문의 첫 줄(주소 줄 다음의 제목 줄) 번호"""
    url = "/dho/%s/%s" % (cat, pid)
    for k, l in enumerate(lines):
        if k > 0 and l.strip().endswith(url):
            return k + 1
    return -1


def cells(line):
    return [x.strip() for x in line.split("\t")]


def after(c, key):
    return c[c.index(key) + 1] if key in c and len(c) > c.index(key) + 1 else ""


def parse_legacy(pid, known=None):
    """-> {steps, theme, pos, dest, disc, sofia, item, pieces[(이름, 방법, 상세)]}"""
    lines = read_page("legacy", pid)
    if lines is None:
        return None
    k = body_start(lines, "legacy", pid)
    if k < 0:
        return None
    r = {"steps": [], "pieces": [], "theme": "", "pos": "", "dest": "", "disc": "", "sofia": "", "item": ""}
    mode = "steps"
    last = None
    for line in lines[k + 1:]:
        c = cells(line)
        if c[0] == "정보 등록":
            break
        if c[0] == "테마":
            r["theme"], r["pos"] = after(c, "테마"), after(c, "위치")
            mode = ""
        elif c[0] == "목적지":
            r["dest"], r["disc"] = re.sub(r"\s+", " ", after(c, "목적지")), after(c, "발견물")
        elif c[0] == "소피아" and len(c) > 1:
            r["sofia"] = c[1]
        elif c[0] == "아이템" and len(c) > 1 and mode != "pieces":
            r["item"] = c[1]
        elif c[0] == "레거시 피스" and "획득 방법" in c:
            mode = "pieces"
        elif mode == "steps":
            if line.strip():
                r["steps"].append(line.strip())
        elif mode == "pieces":
            if len(c) >= 3 and c[0] and (known is None or c[0] in known):
                last = [c[0], c[1], c[2]]
                r["pieces"].append(last)
            elif last is not None and line.strip():
                last[2] += " " + line.strip()     # 상세 글이 여러 줄인 것
    return r


def parse_theme_text(pid):
    """레거시 테마 쪽(옛 방식으로 받아 칸이 공백으로 붙어 있다)에서 설명 글만"""
    lines = read_page("legacyTheme", pid)
    if lines is None:
        return ""
    for k, l in enumerate(lines):
        if l.startswith("레거시 테마") and l.strip() != "레거시 테마":
            for t in lines[k + 1:k + 5]:
                if t.strip() and not t.startswith("필요"):
                    return t.strip().strip('"')
    return ""


def old_legacy_names():
    path = dblayout.p("discovery", "18_legacy.xml")
    if not os.path.exists(path):
        return []
    return [n.replace("&amp;", "&").replace("&quot;", '"') for n in re.findall(r'<point name="([^"]+)"', io.open(path, encoding="utf-8-sig").read())]


def write_gameinfo(base, name, text, groups):
    """groups: [(구역 속성 [(k, v)], [(이름, note, 본문)])]"""
    out = [dblayout.HEAD, "<gameinfo name=%s>" % A(name), "  <text>%s</text>" % dblayout.text("\n".join(text))]
    n = 0
    for g, pts in groups:
        if not pts:
            continue
        out.append("  <group " + " ".join("%s=%s" % (k, A(v)) for k, v in g if v) + ">")
        for pn, note, body in pts:
            head = "    <point name=%s%s" % (A(pn), " note=%s" % A(note) if note else "")
            out.append(head + (">%s</point>" % dblayout.text(body) if body else " />"))
            n += 1
        out.append("  </group>")
    out.append("</gameinfo>")
    path = dblayout.p("discovery", dblayout.gameinfo_file(base) + ".xml")
    dblayout.write(path, out)
    return n, path


def make_legacy():
    themes = read_list("legacyTheme")
    legs = read_list("legacy")
    old = old_legacy_names()
    by_theme, pieces, bad = {}, {}, []
    # 피스의 이름·테마·얻는 방법은 목록(legacyClue)이 기준이고, 상세 글은 레거시 쪽의 표에 있는 것만 덧붙인다
    # (레거시 쪽에 피스 표가 없는 테마가 있다)
    clues = read_list("legacyClue")            # 쪽, 번호, 이름, 주소, 이름, 테마, 획득 방법
    known = set(c["name"] for c in clues)
    detail = {}
    for r in legs:
        c = r["c"]       # 쪽, 번호, 이름, 주소, 이름, 테마, 위치, 목적지, 소피아, 아이템
        d = parse_legacy(r["id"], known) or {}
        if not d:
            bad.append(r["name"])
        theme = d.get("theme") or (c[5] if len(c) > 5 else "")
        dest = d.get("dest") or (c[7] if len(c) > 7 else "")
        note = " / ".join(x for x in [
            d.get("disc", ""), "위치 " + (d.get("pos") or c[6]) if (d.get("pos") or len(c) > 6) else "",
            "목적지 " + dest if dest else "",
            "소피아 " + (d.get("sofia") or c[8]) if (d.get("sofia") or len(c) > 8) else "",
            "보상 " + (d.get("item") or (c[9] if len(c) > 9 else "")) if (d.get("item") or len(c) > 9) else ""] if x)
        by_theme.setdefault(theme, []).append((r["name"], note, "\n".join(d.get("steps", []))))
        for p in d.get("pieces", []):
            detail.setdefault((theme, p[0]), p)
    for c in clues:
        theme = c["c"][5] if len(c["c"]) > 5 else ""
        how = c["c"][6] if len(c["c"]) > 6 else ""
        d = detail.get((theme, c["name"]))
        lst = pieces.setdefault(theme, [])
        if c["name"] not in [x[0] for x in lst]:
            lst.append([c["name"], (d[1] if d else "") or how, d[2] if d else ""])
    nodetail = sum(1 for t in pieces for x in pieces[t] if not x[2])
    order = [t["name"] for t in themes] + sorted(t for t in by_theme if t not in [x["name"] for x in themes])
    info = dict((t["name"], t) for t in themes)
    g1, g2 = [], []
    for t in order:
        th = info.get(t)
        about = parse_theme_text(th["id"]) if th else ""
        need = th["c"][4] if th and len(th["c"]) > 4 else ""
        attrs = [("name", t), ("note", " / ".join(x for x in ["선행 " + need if need else "", about] if x)), ("id", th["id"] if th else "")]
        g1.append((attrs, by_theme.get(t, [])))
        g2.append(([("name", t), ("id", th["id"] if th else "")],
                   [(p[0], " : ".join(x for x in [p[1], re.sub(r"\s+", " ", p[2])] if x), "") for p in pieces.get(t, [])]))
    n1, path1 = write_gameinfo("18_레거시", "레거시", [
        "레거시(테마의 레거시 피스를 모아 조합하면 찾을 수 있는 발견물). 테마별로 늘어놓았습니다. 찾은 것에 체크하세요. 지도에는 표시되지 않습니다.",
        "내용 칸에 발견물의 종류·테마 판에서의 위치·목적지·보상이 있고, 상세 칸에 발자취(찾아가는 순서)가 있습니다.",
        "출처: " + SRC % "legacy"], g1)
    n2, path2 = write_gameinfo("20_레거시 피스", "레거시 피스", [
        "레거시 피스(레거시를 찾기 위해 모으는 단서). 테마별로 늘어놓았습니다. 모은 것에 체크하세요. 지도에는 표시되지 않습니다.",
        "내용 칸은 얻는 방법입니다.",
        "출처: " + SRC % "legacy"], g2)
    # 옛 이름 "이름 [분류] ★n" -> 새 이름
    names = set(r["name"] for r in legs)
    pairs, lost = [], []
    for o in old:
        base = re.sub(r"\s*\[[^\]]*\]\s*★.*$", "", o)
        if base in names:
            pairs.append(("레거시", o, base))
        elif o not in names:
            lost.append(o)
    added = dblayout.add_done_renames(pairs, "2026-12-26")
    print("레거시 %d 건(테마 %d) -> %s" % (n1, len([g for g in g1 if g[1]]), path1))
    print("레거시 피스 %d 건(목록 %d 줄. 얻는 방법의 상세 글이 없는 것 %d) -> %s" % (n2, len(clues), nodetail, path2))
    print("끝냄 기록을 옮기는 줄 %d 개 추가, 옛 이름 가운데 짝이 없는 것 %d: %s" % (added, len(lost), ", ".join(lost)))
    if bad:
        print("상세 쪽을 읽지 못한 레거시 %d: %s" % (len(bad), ", ".join(bad)))
    seen, dup = {}, []
    for t in order:
        for p in pieces.get(t, []):
            if p[0] in seen and seen[p[0]] != t:
                dup.append(p[0])
            seen[p[0]] = t
    if dup:
        print("여러 테마에 같은 이름으로 나오는 피스(체크가 함께 바뀐다) %d: %s" % (len(dup), ", ".join(dup)))


def parse_relic(pid):
    """-> (설명, 테마, [(랭크, 피스, 퀘스트)])"""
    lines = read_page("relic", pid)
    if lines is None:
        return None
    k = body_start(lines, "relic", pid)
    if k < 0:
        return None
    about, theme, rows, mode = [], "", [], "about"
    for line in lines[k + 1:]:
        c = cells(line)
        if c[0] in ("정보 등록", "모험기"):
            break
        if c[0] == "테마":
            theme = after(c, "테마")
            mode = ""
        elif c[0] == "랭크" and "렐릭 피스" in c:
            mode = "rows"
        elif mode == "about":
            if line.strip():
                about.append(line.strip())
        elif mode == "rows" and len(c) >= 2 and c[0].isdigit():
            rows.append((c[0], c[1], c[2] if len(c) > 2 else ""))
    return " ".join(about), theme, rows


def make_relic():
    themes = read_list("treasureHuntTheme")   # 쪽, 번호, 이름, 주소, 랭크, 이름, 시대, 역사적 사건, 렐릭
    relics = read_list("relic")               # 쪽, 번호, 이름, 주소, 이름, 테마
    by_theme, bad = {}, []
    for r in relics:
        d = parse_relic(r["id"])
        if not d or not d[2]:
            bad.append(r["name"])
        about, theme, rows = d if d else ("", "", [])
        theme = theme or (r["c"][5] if len(r["c"]) > 5 else "")
        quests = [x for x in rows if x[2]]
        note = "렐릭 피스 %d개" % len(rows) + (" / 퀘스트 %d개" % len(quests) if quests else "") if rows else ""
        body = [about] if about else []
        if rows:
            body += ["", "[렐릭 피스]"] + ["%s. %s%s" % (a, b, " - 퀘스트: " + q if q else "") for a, b, q in rows]
        by_theme.setdefault(theme, []).append((r["name"], note, "\n".join(body).strip()))
    groups = []
    names = [t["name"] for t in themes]
    for t in sorted(themes, key=lambda x: (int(x["c"][4]) if x["c"][4].isdigit() else 99, x["no"])):
        c = t["c"]
        note = " / ".join(x for x in ["랭크 " + c[4] if c[4] else "", "시대 " + c[6] if len(c) > 6 and c[6] else "",
                                       "역사적 사건 " + c[7] if len(c) > 7 and c[7] else ""] if x)
        groups.append(([("name", t["name"]), ("note", note), ("id", t["id"])], by_theme.get(t["name"], [])))
    for t in sorted(x for x in by_theme if x not in names):
        groups.append(([("name", t or "테마 미상")], by_theme[t]))
    n, path = write_gameinfo("21_렐릭", "렐릭", [
        "렐릭(트레져 헌트 테마의 렐릭 피스를 모아 찾는 보물). 테마별로 늘어놓았습니다. 찾은 것에 체크하세요. 지도에는 표시되지 않습니다.",
        "상세 칸에 렐릭 피스(랭크 순)와 피스를 얻는 퀘스트가 있습니다.",
        "출처: " + SRC % "relic"], groups)
    print("렐릭 %d 건(테마 %d, 렐릭이 없는 테마 %d) -> %s" % (n, len([g for g in groups if g[1]]), len([g for g in groups if not g[1]]), path))
    if bad:
        print("렐릭 피스 표를 읽지 못한 렐릭 %d: %s" % (len(bad), ", ".join(bad)))


def main():
    make_legacy()
    make_relic()
    return 0


if __name__ == "__main__":
    sys.exit(main())

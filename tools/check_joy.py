# -*- coding: utf-8 -*-
"""앱의 자료(dhoSQL 기준)가 지금의 조이와 맞는지, 받아 둔 조이 목록으로 대조한다

    python tools/check_joy.py <dhoDatabase.sqlite3> [분류 ...]

읽는 것: tools/_raw/joy/<분류>/list.tsv(조이 목록. 수집은 .claude/skills/joy-collect 절차대로)
         listlog.tsv(쪽 번호<탭>저장 시각)가 있으면 그 시각, 없으면 list.tsv 의 파일 시각을 수집 시각으로 쓴다
쓰는 것: tools/_raw/joy/_report/<분류>.tsv   종류, 번호, 이름, 항목, 앱(dhoSQL), 조이, 조이 수집 시각
         tools/_raw/joy/_report/summary.tsv  분류별 건수(같음, 다름, 조이에만, 앱에만)와 수집 시각의 범위
아무것도 고치지 않는다. 무엇을 갱신할지는 이 보고서를 보고 정한다(사용자 결정 2026-12-25:
언제 수집한 것인지를 함께 남겨 그것으로 갱신 여부를 정한다).
"""
import datetime
import io
import os
import re
import sqlite3
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RAW = os.path.join(ROOT, "tools", "_raw", "joy")
OUT = os.path.join(RAW, "_report")


def norm(s):
    return re.sub(r"\s+", "", str(s if s is not None else "")).replace("　", "")


def full_name(row, name="name", extra="additional_name"):
    keys = row.keys()
    n = row[name] or ""
    e = row[extra] if extra in keys else None
    return n + ("(" + e + ")" if e else "")


class names_of:
    """번호 → 이름(dhoSQL 의 allData). '[123, 456]' 같은 값을 이름으로 푼다"""

    def __init__(self, con):
        # allData 의 이름은 "필드 - [필드] 런던 교회" 꼴이다. 앞의 분류 표시는 뗀다
        self.map = dict((str(r[0]), re.sub(r"^.*? - \[.*?\] ", "", r[1] or "")) for r in con.execute("select id, name from allData"))
        for table in ("city", "field", "dungeon"):
            for r in con.execute('select id, name from "%s"' % table):
                self.map.setdefault(str(r[0]), r[1])

    def __call__(self, value):
        """이름들. 풀지 못한 번호(해역 등 dhoSQL 에 표가 없는 것)가 있으면 None"""
        ids = re.findall(r"[0-9]+", str(value or ""))
        if any(i not in self.map for i in ids):
            return None
        return ", ".join(self.map[i] for i in ids)


# 분류: (dhoSQL 표, 이름 칸의 자리, [(항목 이름, 목록의 칸 자리, dhoSQL 값 → 글)])
# 목록의 칸 자리는 list.tsv 의 0 부터 센 칸이고, 상세 주소가 있는 칸은 저절로 찾는다
def quest_fields(names):
    return [
        ("이름", 4, lambda r: full_name(r)),
        ("계열", 2, lambda r: r["series"] or r["type"]),
        ("난이도", 3, lambda r: r["difficulty"]),
        ("의뢰 장소", 6, lambda r: r["location"]),
        ("목적지", 8, lambda r: names(r["destination"])),
        ("발견물", 9, lambda r: names(r["discovery"])),
    ]


CONFIG = {
    "quest": ("quest", quest_fields),
    # 아래는 이름만 대조한다(칸의 뜻은 목록을 받은 뒤 head.txt 를 보고 넣는다)
    "tradeGoods": ("tradegoods", None),
    "equipment": ("equipment", None),
    "consumable": ("consumable", None),
    "ship": ("ship", None),
    "recipeBook": ("recipebook", None),
    "recipe": ("recipe", None),
    "discovery": ("discovery", None),
    "treasureMap": ("treasuremap", None),
    "city": ("city", None),
    "field": ("field", None),
    "dungeon": ("dungeon", None),
}


def read_list(kind):
    """[(번호, 칸들, 수집 시각)]"""
    folder = os.path.join(RAW, kind)
    path = os.path.join(folder, "list.tsv")
    if not os.path.exists(path):
        return None
    stamp = datetime.datetime.fromtimestamp(os.path.getmtime(path)).strftime("%Y-%m-%dT%H:%M:%S")
    pages = {}
    log = os.path.join(folder, "listlog.tsv")
    if os.path.exists(log):
        for line in io.open(log, encoding="utf-8-sig"):
            c = line.rstrip("\n").split("\t")
            if len(c) >= 2:
                pages[c[0].strip()] = c[1].strip()
    rows = []
    for line in io.open(path, encoding="utf-8-sig"):
        c = line.rstrip("\n").split("\t")
        url = [i for i, v in enumerate(c) if re.search(r"^/dho/[A-Za-z]+/[0-9]+$", v.strip())]
        if not url:
            continue
        rows.append((re.search(r"([0-9]+)$", c[url[0]].strip()).group(1), c, pages.get(c[0].strip(), stamp), url[0]))
    return rows


def check(con, kind, names):
    table, fields = CONFIG[kind]
    rows = read_list(kind)
    if rows is None:
        return None
    con.row_factory = sqlite3.Row
    db = dict((str(r["id"]), r) for r in con.execute('select * from "%s"' % table))
    out, seen = [], set()
    count = {"같음": 0, "다름": 0, "조이에만": 0, "앱에만": 0}
    for i, c, at, url in rows:
        seen.add(i)
        # 이름은 상세 주소 바로 앞 칸이다
        joy_name = c[url - 1].strip() if url > 0 else ""
        if i not in db:
            count["조이에만"] += 1
            out.append(("조이에만", i, joy_name, "", "", joy_name, at))
            continue
        r = db[i]
        checks = fields(names) if fields else [("이름", url - 1, lambda r: full_name(r) if "additional_name" in r.keys() else r["name"])]
        differ = False
        for label, col, get in checks:
            a = get(r)
            if a is None:
                continue        # 대조할 수 없는 값(번호를 이름으로 풀지 못함)
            b = c[col].strip() if col < len(c) else ""
            # 목록은 "런던 교회(왕궁 앞)" 처럼 덧붙여 적기도 한다
            if label in ("목적지", "발견물") and norm(a) and norm(b).startswith(norm(a)):
                continue
            # 덧붙은 이름이 없는 쪽의 이름만 같아도 같은 것으로 본다
            if norm(a) == norm(b) or (label == "이름" and norm(r["name"]) == norm(b)):
                continue
            differ = True
            out.append(("다름", i, joy_name, label, str(a if a is not None else ""), b, at))
        count["다름" if differ else "같음"] += 1
    for i, r in db.items():
        if i not in seen:
            count["앱에만"] += 1
            out.append(("앱에만", i, r["name"], "", r["name"], "", ""))
    if not os.path.isdir(OUT):
        os.makedirs(OUT)
    with io.open(os.path.join(OUT, kind + ".tsv"), "w", encoding="utf-8-sig", newline="\n") as f:
        f.write(u"종류\t번호\t이름\t항목\t앱(dhoSQL)\t조이\t조이 수집 시각\n")
        for o in out:
            f.write(u"\t".join(x.replace("\t", " ").replace("\n", " ") for x in o) + u"\n")
    stamps = sorted(set(at for _, _, at, _ in rows))
    return count, len(rows), len(db), (stamps[0], stamps[-1]) if stamps else ("", "")


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 1
    con = sqlite3.connect(sys.argv[1])
    names = names_of(con)
    kinds = sys.argv[2:] or sorted(CONFIG)
    lines = [u"분류\t조이 건수\t앱 건수\t같음\t다름\t조이에만\t앱에만\t수집 시각(처음)\t수집 시각(끝)"]
    for kind in kinds:
        res = check(con, kind, names)
        if res is None:
            print("%-12s 목록 없음" % kind)
            continue
        count, n_joy, n_db, (first, last) = res
        print("%-12s 조이 %5d 앱 %5d  같음 %5d 다름 %4d 조이에만 %4d 앱에만 %4d  수집 %s ~ %s"
              % (kind, n_joy, n_db, count["같음"], count["다름"], count["조이에만"], count["앱에만"], first, last))
        lines.append(u"%s\t%d\t%d\t%d\t%d\t%d\t%d\t%s\t%s" % (kind, n_joy, n_db, count["같음"], count["다름"],
                                                             count["조이에만"], count["앱에만"], first, last))
    if not os.path.isdir(OUT):
        os.makedirs(OUT)
    with io.open(os.path.join(OUT, "summary.tsv"), "w", encoding="utf-8-sig", newline="\n") as f:
        f.write(u"\n".join(lines) + u"\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())

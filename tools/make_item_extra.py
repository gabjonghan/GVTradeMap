# -*- coding: utf-8 -*-
"""배의 성능과 레시피 책의 내용(database/item_extra.txt)을 dhoSQL 에서 만든다.

    python tools/make_item_extra.py <dhoDatabase.sqlite3>

앱은 아이템 툴팁의 설명 아래에 이 내용을 덧붙인다(번호는 item_db.txt 의 ID = dhoSQL 번호).
형식: ID<탭>이름<탭>줄1|줄2|...<탭>목록 칸1;목록 칸2   (UTF-8 BOM, 손으로 고치지 말 것)
배의 목록 칸은 필요 레벨(모험/교역/전투)과 건조 일수다.
출처: dhoSQL(오프라인 조이) https://github.com/dhosql/dhoSQL
"""
import io
import json
import os
import sqlite3
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

RECIPE_MAX = 14     # 책 하나에 적는 레시피 수


def clean(s):
    return str(s).replace("\t", " ").replace("|", "/").replace("\r", " ").replace("\n", " ").strip()


def jlist(s, fmt):
    try:
        v = json.loads(s) if s else []
    except ValueError:
        return ""
    return ", ".join(fmt(x) for x in v if isinstance(x, dict) and x.get("name"))


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    db = sqlite3.connect(sys.argv[1])
    db.row_factory = sqlite3.Row
    rows = []

    def plus(r, k):
        v = r[k + "+"]
        return "%s(+%s)" % (r[k], v) if v not in (None, "", 0) else str(r[k])

    for r in db.execute("select * from ship order by id"):
        lines = []
        head = " ".join(str(x) for x in (r["type"], r["size"], r["category"]) if x)
        if head:
            lines.append(head)
        lv = [("모험", r["lv_adventure"]), ("교역", r["lv_trade"]), ("전투", r["lv_battle"])]
        lv = ["%s %s" % (n, v) for n, v in lv if v not in (None, "")]
        if lv:
            lines.append("필요 레벨: " + " / ".join(lv))
        if r["내구도"] not in (None, ""):
            lines.append("내구 %s · 세로돛 %s · 가로돛 %s · 조력 %s" % (plus(r, "내구도"), plus(r, "세로돛"), plus(r, "가로돛"), plus(r, "조력")))
            lines.append("선회 %s · 내파 %s · 장갑 %s" % (plus(r, "선회"), plus(r, "내파"), plus(r, "장갑")))
            lines.append("선실 %s (필요 선원 %s) · 포실 %s · 창고 %s" % (plus(r, "선실"), r["필요 선원"], plus(r, "포실"), plus(r, "창고")))
        slot = [(n, r[n]) for n in ("보조돛", "선수상", "문장", "특수장비", "추가장갑", "선측포", "선수포", "선미포")]
        slot = ["%s %s" % (n, v) for n, v in slot if v not in (None, "", 0)]
        if slot:
            lines.append("장비 칸: " + ", ".join(slot))
        # 조선
        lines.append("[조선]")
        etc = []
        if r["default_material"]:
            etc.append("기본 재질 " + str(r["default_material"]))
        if r["shipbuilding"] not in (None, ""):
            etc.append("조선 랭크 " + str(r["shipbuilding"]))
        if r["dry_days"] not in (None, ""):
            etc.append("건조 %s 일" % r["dry_days"])
        if etc:
            lines.append(" · ".join(etc))
        up = []
        if r["기본 강화"] not in (None, ""):
            up.append("강화 %s 회" % r["기본 강화"])
        if r["재강화"] not in (None, ""):
            up.append("재강화 %s 회" % r["재강화"])
        if up:
            lines.append(" · ".join(up) + " (괄호 안 +값은 강화로 올릴 수 있는 한도)")
        if r["field51"]:
            lines.append("건조할 수 있는 곳: " + " / ".join(x.strip() for x in str(r["field51"]).split("\n")))
        cond = []
        if r["city_progress"]:
            cond.append("도시 발전도 " + str(r["city_progress"]))
        if r["city_invest"]:
            cond.append("투자 " + str(r["city_invest"]))
        if cond:
            lines.append("건조 조건: " + " / ".join(cond))
        if lines[-1] == "[조선]":
            lines.pop()
        short = "%s/%s/%s;%s" % (r["lv_adventure"] if r["lv_adventure"] is not None else "-", r["lv_trade"] if r["lv_trade"] is not None else "-",
                                 r["lv_battle"] if r["lv_battle"] is not None else "-", ("%s" % r["dry_days"]) if r["dry_days"] not in (None, "") else "")
        if lines:
            rows.append((r["id"], r["name"], lines, short))

    n_ship = len(rows)
    recipes = {}
    for r in db.execute("select * from recipe order by id"):
        recipes.setdefault(r["recipe_book_id"], []).append(r)
    for b in db.execute("select * from recipebook order by id"):
        rs = recipes.get(b["id"], [])
        if not rs:
            continue
        lines = ["레시피 %d 개" % len(rs)]
        for r in rs[:RECIPE_MAX]:
            skill = jlist(r["required_Skill"], lambda x: "%s %s" % (x["name"], x.get("value", "")))
            ing = jlist(r["ingredients"], lambda x: "%s %s" % (x["name"], x.get("value", "")))
            out = jlist(r["success"], lambda x: "%s %s" % (x["name"], x.get("value", "")))
            t = "· " + (out or str(r["name"]))
            if ing:
                t += " ← " + ing
            if skill:
                t += " [" + skill.strip() + "]"
            lines.append(t)
        if len(rs) > RECIPE_MAX:
            lines.append("… 외 %d 개 (조이의 아이템 페이지에서 볼 수 있습니다)" % (len(rs) - RECIPE_MAX))
        rows.append((b["id"], b["name"], lines, ""))

    # 배는 ship/ship.xml, 레시피 책은 item/recipebook.xml
    size = 0
    for path, part, note in ((dblayout.SHIP, rows[:n_ship], "배의 성능과 조선 정보"), (dblayout.RECIPEBOOK, rows[n_ship:], "레시피 책의 내용")):
        out = [dblayout.HEAD, "<!-- %s. tools/make_item_extra.py 가 만든다(손으로 고치지 말 것). 출처: dhoSQL(오프라인 조이) https://github.com/dhosql/dhoSQL -->" % note,
               "<!-- short 는 목록의 칸에 쓰는 짧은 값(배: 필요 레벨;건조 일수) -->", "<extras>"]
        for i, name, lines, short in part:
            out.append("  <item id=%s name=%s%s>%s</item>" % (dblayout.attr(i), dblayout.attr(clean(name)),
                       (" short=" + dblayout.attr(short)) if short else "", dblayout.text("\n".join(clean(x) for x in lines))))
        out.append("</extras>")
        dblayout.write(path, out)
        size += os.path.getsize(path)
    sys.stdout.write("배 %d, 레시피 책 %d (%d KB)\n" % (n_ship, len(rows) - n_ship, size // 1024))


if __name__ == "__main__":
    main()

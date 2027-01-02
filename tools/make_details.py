# -*- coding: utf-8 -*-
"""관리 창의 상세 정보 칸에 보일 글을 만든다

    python tools/make_details.py <dhoDatabase.sqlite3>

dhoSQL 의 quest(의뢰 내용, 공략, 진행), treasuremap(공략), discovery(설명, 발견 방법)에서 만든다.
만드는 파일: quest/quest.xml, discovery/treasuremap.xml, discovery/discovery.xml
형식: <details kind="종류"><entry name="이름" id="조이 번호">글</entry>…</details>
앱은 이름으로 찾는다(game_details.cs). 손으로 고치지 말 것.
"""
import io
import json
import os
import re
import sqlite3
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

SRC = "dhoSQL(오프라인 조이) https://github.com/dhosql/dhoSQL"
JOY = "https://www.ssjoy.org/dho/?document_srl="


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 1
    con = sqlite3.connect(sys.argv[1])
    q = con.execute
    ad = dict((str(i), re.sub(r"^.*?\]\s*", "", n)) for i, n in q("select id,name from allData"))
    # allData 에 없는 번호(스킬, 장비 등)는 items.xml 의 이름으로 채운다(번호가 dhoSQL 번호다)
    for k, v in dblayout.item_names().items():
        ad.setdefault(k, v)

    def names(v):
        return [ad[x] for x in re.findall(r"\d+", str(v or "")) if x in ad]

    def skills(v):
        try:
            d = json.loads(v or "{}")
        except ValueError:
            return ""
        # 스킬 이름은 dhoSQL 에 없는 번호가 많다. 이름을 아는 것만 적는다
        return ", ".join("%s %s" % (ad[str(k)], r) for k, r in d.items() if str(k) in ad)

    def items(v):
        try:
            d = json.loads(v or "{}")
        except ValueError:
            return str(v or "")
        return ", ".join("%s %s" % (ad[str(k)], n) for k, n in d.items() if str(k) in ad)

    def clean(s):
        # 줄 머리의 @ 는 항목의 시작으로 읽히므로 피한다
        return str(s or "").replace("\\,", ",").replace("\r", "").strip()

    out = {"퀘스트": [], "지도": [], "발견물": []}

    def rec(kind, name, page, lines):
        body = [l for l in lines if l is not None] + ["조이에서 보기: %s%s" % (JOY, page)]
        out[kind].append((name.replace("\t", " "), page, "\n".join(body)))

    def field(label, v):
        v = str(v if v is not None else "").strip()
        return ("%s: %s" % (label, v)) if v and v != "0" else None

    def block(label, v):
        v = clean(v)
        return ("\n[%s]\n%s" % (label, v)) if v else None

    con.row_factory = sqlite3.Row
    n = [0, 0, 0]
    for r in con.execute("select * from quest order by name"):
        head = "★%s %s" % (r["difficulty"], r["series"] or "")
        if r["category"] and r["category"] != "일반":
            head += " · " + r["category"]
        rec("퀘스트", r["name"], r["id"], [
            head.strip(),
            field("받는 곳", r["location"]),
            field("목적지", ", ".join(names(r["destination"]))),
            field("발견물", ", ".join(names(r["discovery"]))),
            field("필요 스킬", skills(r["skills"])),
            field("추가 스킬", skills(r["additional_skills"])),
            field("선행 발견물·퀘스트", ", ".join(names(r["preceding_discovery_quest"]))),
            field("앞 연속 퀘스트", ", ".join(names(r["previous_continuous_quest_id"]))),
            field("필요 아이템", items(r["required_items"]) if str(r["required_items"] or "").startswith("{") else r["required_items"]),
            field("기한", r["deadline"]),
            field("시대", r["era"]),
            field("국적", r["nationality"]),
            field("직업", r["occupation"]),
            field("입항 허가", r["port_permission"]),
            field("그 밖의 조건", r["other"]),
            field("보수", ", ".join(x for x in (("%s 두캇" % format(r["reward_money"], ",")) if r["reward_money"] else "", items(r["reward_items"])) if x)),
            field("보고 경험·명성", "%s / %s" % (r["report_experience"], r["report_reputation"]) if r["report_experience"] else ""),
            block("의뢰 내용", r["description"]),
            block("공략", r["guide"]),
            block("진행", r["progress"]),
        ])
        n[0] += 1
    for r in con.execute("select * from treasuremap order by name"):
        rec("지도", r["name"], r["id"], [
            field("종류", r["category"]),
            field("필요 스킬", r["required_skill"]),
            field("학문", r["academic_field"]),
            field("서고", r["library"]),
            field("목적지", ", ".join(names(r["destination"]))),
            field("발견물", ", ".join(names(r["discovery"]))),
            field("선행", ", ".join(names(r["preceding"]))),
            field("보상", ", ".join(x for x in (("%s 두캇" % format(r["reward_dukat"], ",")) if r["reward_dukat"] else "", str(r["reward_item"] or "")) if x)),
            block("설명", r["description"]),
            block("공략", r["strategy"]),
        ])
        n[1] += 1
    for r in con.execute("select * from discovery order by name"):
        rec("발견물", r["name"], r["id"], [
            "%s ★%s" % (r["category"] or "", r["difficulty"]),
            field("발견 방법", r["discovery_method"]),
            field("얻는 곳", ", ".join(names(r["discovery_location"]))),
            field("필요 랭크", r["discovery_rank"]),
            field("좌표", r["coordinates"]),
            field("시대", r["era"]),
            field("시간대", r["time_period"]),
            field("날씨", r["weather"]),
            field("발견 경험", r["discovery_experience"]),
            field("카드 포인트", r["card_points"]),
            block("설명", r["description"]),
            block("덧붙임", r["additional_description"]),
        ])
        n[2] += 1

    size = 0
    for kind, path in (("퀘스트", dblayout.DETAIL_QUEST), ("지도", dblayout.DETAIL_TREASUREMAP), ("발견물", dblayout.DETAIL_DISCOVERY)):
        dblayout.write_details(path, kind, out[kind])
        size += os.path.getsize(path)
    print("퀘스트 %d, 지도 %d, 발견물 %d (%.1f MB)" % (n[0], n[1], n[2], size / 1e6))
    return 0


if __name__ == "__main__":
    sys.exit(main())

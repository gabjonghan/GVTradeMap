# -*- coding: utf-8 -*-
"""조이에서 모은 메모리얼 앨범 목록을 앱의 게임 자료로 만든다

    python tools/make_joy_memorial.py

읽는 것: tools/_raw/joy/memorialAlbum/list.tsv(목록: 쪽, 번호, 이름, 상세 주소, 항목, 보상품)
         pages/<조이 번호>.txt(상세 쪽의 글. 있으면 이것의 항목·보상·보상 NPC 를 쓴다)
         (수집은 .claude/skills/joy-collect 의 절차대로. 원본은 git 에 넣지 않는다)
만드는 파일: discovery/19_memorial_album.xml
    앨범이 구역, 넣어야 하는 항목이 점(자리 없음)이다. 백과사전에서 항목마다 "끝냄"을 체크한다.
    구역의 이름은 앨범(콜렉션) 이름만이고, 완성 보상은 구역의 속성에 따로 적는다(사용자 요청 2026-12-26):
    reward 보상 아이템, npc 보상을 주는 사람, place 그 사람이 있는 곳, kind 앨범의 분류, note 앨범 설명, id 조이 번호.
    항목의 note 는 상세 쪽의 "부연 설명"(얻는 곳)이다.
목록의 항목 칸은 길면 "…"로 잘려 있다(2쪽부터는 3개까지만 있다). 상세 쪽이 없는 앨범만 목록의 항목을 쓰고, 잘렸으면 구역 이름에 "(일부)"를 붙인다.
손으로 고치지 말 것.
"""
import io
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

RAW = os.path.join(ROOT, "tools", "_raw", "joy", "memorialAlbum")
SRC = "대항해시대 조이 https://www.ssjoy.org/dho/memorialAlbum (2026-12 수집)"
FNAME = "19_메모리얼 앨범.xml"


def read_list():
    rows = []
    path = os.path.join(RAW, "list.tsv")
    for line in io.open(path, encoding="utf-8-sig").read().replace("\r", "").split("\n"):
        c = line.split("\t")
        if len(c) < 5 or not c[1].strip().isdigit():
            continue
        # 1쪽은 6칸(항목, 보상), 2쪽부터는 7칸(이름이 한 번 더 있고 항목은 3개까지만 있다)
        k = 5 if len(c) >= 7 else 4
        rows.append({"no": int(c[1]), "name": c[2].strip(), "url": c[3].strip(), "items": c[k].strip(),
                     "reward": c[k + 1].strip() if len(c) > k + 1 else ""})
    rows.sort(key=lambda r: r["no"])
    return rows


def read_page(url):
    """상세 쪽에서 (항목들, 보상품, 보상 NPC, {항목: 부연 설명}, 분류, 앨범 설명). 쪽이 없거나 항목 표를 찾지 못하면 None"""
    m = re.search(r"/([0-9]+)$", url)
    path = os.path.join(RAW, "pages", m.group(1) + ".txt") if m else ""
    if not m or not os.path.exists(path):
        return None
    lines = io.open(path, encoding="utf-8-sig").read().replace("\r", "").split("\n")
    items, reward, npc, on = [], "", "", False
    notes, kind, about = {}, "", ""
    for k, line in enumerate(lines):
        c = [x.strip() for x in line.split("\t")]
        if c[0].startswith("메모리얼 앨범") and len(c) == 1 and c[0] != "메모리얼 앨범" and not about and not kind:
            # 제목 줄 다음의 글이 앨범 설명이다("분류" 줄 앞까지)
            for l in lines[k + 1:k + 6]:
                if l.startswith("분류"):
                    break
                if l.strip() and not about:
                    about = l.strip()
        if c[0] == "분류" and "보상 NPC" in c:
            kind = c[1] if len(c) > 1 and c[1] != "보상 NPC" else ""
            npc = c[c.index("보상 NPC") + 1] if len(c) > c.index("보상 NPC") + 1 else ""
        elif c[0] == "보상품" and len(c) > 1:
            reward = c[1]
        elif c[0] == "아이템" and len(c) > 1 and c[1] == "부연 설명":
            on = True
        elif c[0] == "정보 등록":
            break
        elif on and c[0]:
            items.append(c[0])
            if len(c) > 1 and c[1]:
                notes.setdefault(c[0], c[1])
    if not on or not items:
        return None
    return items, reward, npc, notes, kind, about


def main():
    rows = read_list()
    if not rows:
        print("목록이 없습니다:", RAW)
        return 1
    cut = 0
    text = [
        "메모리얼 앨범(항목을 모아 넣으면 보상을 받는 수집). 앨범마다 넣어야 하는 항목을 늘어놓았습니다. 모은 항목에 체크하세요. 지도에는 표시되지 않습니다.",
        "분류 칸은 앨범 이름, 장소 칸은 앨범을 완성했을 때 보상을 주는 사람이 있는 곳입니다. 내용 칸에 보상과 항목을 얻는 곳이 있습니다.",
        "출처: " + SRC,
    ]
    A = dblayout.attr
    lines = ['<?xml version="1.0" encoding="utf-8"?>', "<gameinfo name=%s>" % A(u"메모리얼 앨범"), "  <text>%s</text>" % dblayout.text("\n".join(text))]
    count = 0
    for r in rows:
        page = read_page(r["url"])
        npc, notes, kind, about = "", {}, "", ""
        if page:
            items, reward, npc, notes, kind, about = page
            reward = reward or r["reward"]
            is_cut = False
        else:
            items = [s.strip() for s in r["items"].split(",") if s.strip()]
            is_cut = any("…" in s for s in items)
            items = [s for s in items if "…" not in s]
            reward = r["reward"]
        if is_cut:
            cut += 1
        # "롯사나 (이스탄불)" -> 사람, 곳
        m = re.match(r"^(.*?)\s*\(([^()]*)\)\s*$", npc)
        who, where = (m.group(1), m.group(2)) if m else (npc, "")
        pid = re.search(r"/([0-9]+)$", r["url"])
        g = [("name", r["name"] + (" (일부)" if is_cut else "")), ("reward", reward), ("npc", who), ("place", where),
             ("kind", kind), ("note", about), ("id", pid.group(1) if pid else "")]
        lines.append("  <group " + " ".join("%s=%s" % (k, A(v)) for k, v in g if v) + ">")
        # 같은 항목이 여러 번이면 그만큼 넣어야 한다
        order = []
        for s in items:
            if s not in order:
                order.append(s)
        for s in order:
            n = items.count(s)
            lines.append("    <point name=%s%s />" % (A(s + (" (%d개)" % n if n > 1 else "")), " note=%s" % A(notes[s]) if notes.get(s) else ""))
            count += 1
        lines.append("  </group>")
    lines.append("</gameinfo>")
    path = dblayout.p("discovery", dblayout.gameinfo_file(FNAME[:-4]) + ".xml")
    dblayout.write(path, lines)
    print("앨범 %d 개, 항목 %d 개(항목 칸이 잘린 앨범 %d 개) -> %s" % (len(rows), count, cut, path))
    return 0


if __name__ == "__main__":
    sys.exit(main())

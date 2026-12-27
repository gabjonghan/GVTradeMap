# -*- coding: utf-8 -*-
"""조이에서 모은 목록(직업, 호칭, 대포, 정기선 …)을 백과사전의 참고 표로 만든다

    python tools/make_joy_lists.py

읽는 것(tools/_raw/joy/<분류>/. 수집은 .claude/skills/joy-collect 의 절차대로. 원본은 git 에 넣지 않는다):
    head.txt    목록의 머리줄(칸 이름)
    list.tsv    목록(쪽, 번호, 이름, 상세 주소, 머리줄의 둘째 칸부터)
    pages/      상세 쪽의 글(있으면 본문으로 넣는다. "정보 등록" 줄 앞까지)
만드는 파일: guide/NN_<영문>.xml (아래 LISTS). 끝냄을 적지 않는 표(check="0")이고 지도에는 나오지 않는다.
    분류마다 한 파일, 줄마다 점 하나. note = "칸 이름: 값 / …", 본문 = 상세 쪽의 글.
    목록에 "분류" 칸이 있으면 그것으로 구역을 나눈다(도시 이름으로는 나누지 않는다. 구역이 장소 이름이면 앱이 그 장소의 것으로 본다).
    백과사전의 어느 묶음에 놓일지는 <gameinfo menu>(dblayout.GAMEINFO_MENUS 에 여기서 더한다).
첫 쪽(20 줄)만 받은 분류와, 이미 items.xml 에 반영한 목록(장비품·소비품·선박·교역품·레시피)은 넣지 않는다.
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

LISTS = dblayout.JOY_LISTS      # (조이 분류, 파일, 화면 이름, 묶음). 표는 dblayout 에 있다(put_legend 도 묶음·출처를 알아야 한다)

A = dblayout.attr


def read_head(cat):
    path = os.path.join(RAW, cat, "head.txt")
    if not os.path.exists(path):
        return []
    m = re.search(r"머리줄 '(.*?)' 에서", io.open(path, encoding="utf-8-sig").read())
    return [x.strip() for x in m.group(1).split("|")] if m else []


def read_rows(cat):
    rows = []
    for line in io.open(os.path.join(RAW, cat, "list.tsv"), encoding="utf-8-sig").read().replace("\r", "").split("\n"):
        c = [x.strip() for x in line.split("\t")]
        if len(c) < 4 or not c[0].isdigit() or not c[3].startswith("/dho/"):
            continue
        m = re.search(r"/([0-9]+)$", c[3])
        rows.append({"no": int(c[1]) if c[1].isdigit() else 0, "name": c[2], "id": m.group(1) if m else "", "rest": c[4:]})
    return rows


def read_body(cat, pid):
    """상세 쪽의 글(제목 줄 다음부터 "정보 등록" 앞까지). 없으면 ''"""
    path = os.path.join(RAW, cat, "pages", pid + ".txt")
    if not pid or not os.path.exists(path):
        return ""
    lines = io.open(path, encoding="utf-8-sig").read().replace("\r", "").split("\n")
    url = "/dho/%s/%s" % (cat, pid)
    start = -1
    for k, l in enumerate(lines):
        if k > 0 and l.strip().endswith(url):
            start = k            # 옛 방식으로 받은 쪽은 머리에 "URL: …" 줄이 한 번 더 있다. 마지막 것이 본문의 주소 줄이다
    if start < 0:
        return ""
    out = []
    for l in lines[start + 2:]:
        c = [x.strip() for x in l.split("\t")]
        if c[0].startswith("정보 등록"):
            break
        t = "  ".join(x for x in c if x)
        if t or (out and out[-1]):
            out.append(t)
    while out and not out[-1]:
        out.pop()
    return "\n".join(out)


def make(cat, fname, title, menu):
    head = read_head(cat)
    rows = read_rows(cat)
    if not rows:
        print("%-22s 목록이 없습니다" % cat)
        return 0
    # 칸 이름: 새로 받은 목록은 머리줄의 둘째 칸부터(이름 칸 포함), 옛 방식으로 받은 목록은 번호·이름 칸을 뺀 나머지다
    name_col = [h for h in head if h in ("역사적 사건", "가나돌")]
    name_col = name_col[0] if name_col else (head[1] if len(head) > 1 else "")
    new_labels = head[1:]
    old_labels = [h for h in head if h != name_col]            # 작위처럼 번호 칸이 없는 목록
    old_labels2 = [h for h in head[1:] if h != name_col]

    # 어느 방식인지는 분류마다 한 번 정한다(이름 칸의 값이 이름과 조금 다른 줄이 있다)
    is_new = sum(1 for r in rows if r["name"] in r["rest"]) * 2 > len(rows)

    def labels_of(r):
        rest = r["rest"]
        if is_new:
            return new_labels if len(rest) == len(new_labels) else None
        for l in (old_labels2, old_labels):
            if len(rest) == len(l):
                return l
        return new_labels if len(rest) == len(new_labels) else None
    bodies = 0
    groups, order = {}, []
    odd = 0
    for r in sorted(rows, key=lambda x: (x["no"], x["name"])):
        rest = r["rest"]
        labels = labels_of(r)
        ok = labels is not None
        if not ok:
            odd += 1
        parts, group = [], ""
        for k, v in enumerate(rest):
            label = labels[k] if ok else ""
            if not v or v == r["name"] or (is_new and label == name_col):
                continue
            if label == "분류":
                group = v
                continue
            parts.append("%s: %s" % (label, v) if label else v)
        body = read_body(cat, r["id"])
        if body:
            bodies += 1
        if group not in groups:
            groups[group] = []
            order.append(group)
        groups[group].append((r["name"], " / ".join(parts), body))
    text = [
        "%s 목록입니다. 끝냄을 적지 않는 참고 표이고 지도에는 표시되지 않습니다. 내용 칸은 조이 목록의 칸 그대로입니다." % title,
        "출처: 대항해시대 조이 https://www.ssjoy.org/dho/%s (2026-12 수집)" % cat,
    ]
    out = [dblayout.HEAD, '<gameinfo name=%s check="0">' % A(title), "  <text>%s</text>" % dblayout.text("\n".join(text))]
    n = 0
    for g in sorted(order) if len(order) > 1 else order:
        out.append("  <group name=%s>" % A(g or title))
        for name, note, body in groups[g]:
            head_ = "    <point name=%s%s" % (A(name), " note=%s" % A(note) if note else "")
            out.append(head_ + (">%s</point>" % dblayout.text(body) if body else " />"))
            n += 1
        out.append("  </group>")
    out.append("</gameinfo>")
    dblayout.write(dblayout.p("guide", fname + ".xml"), out)
    pages = os.path.join(RAW, cat, "pages")
    have = len(os.listdir(pages)) if os.path.isdir(pages) else 0
    print("%-22s %-12s %4d 줄, 구역 %2d, 상세 글 %3d(받은 쪽 %d)%s -> guide/%s.xml" % (
        cat, title, n, len(order), bodies, have, ", 칸 수가 머리줄과 다른 줄 %d" % odd if odd else "", fname))
    return n


def main():
    total = 0
    for cat, fname, title, menu in LISTS:
        total += make(cat, fname, title, menu)
    print("모두 %d 줄, 파일 %d 개" % (total, len(LISTS)))
    return 0


if __name__ == "__main__":
    sys.exit(main())

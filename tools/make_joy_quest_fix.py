# -*- coding: utf-8 -*-
"""조이의 퀘스트 목록과 다른 값을 quest/quest_list.xml, quest/quest.xml 에 반영한다

    python tools/check_joy.py <dhoDatabase.sqlite3> quest     먼저 대조 보고서를 만든다
    python tools/make_joy_quest_fix.py                         무엇이 바뀌는지만 본다
    python tools/make_joy_quest_fix.py --write                 파일을 고친다(다시 돌려도 같다)

읽는 것: tools/_raw/joy/_report/quest.tsv 의 "다름" 줄(번호, 항목, 조이 값)
고치는 것(퀘스트 번호로 줄을 찾는다):
  이름     목록의 name, 상세 글의 name
  난이도   목록 글 맨 앞의 ★N, 상세 글 첫 줄의 ★N
  계열     목록의 kind (모험·상인·해양일 때만)
  목적지   목록 글의 "→ 곳" (없으면 넣는다)
  발견물   목록 글의 "발견물: 이름" (없으면 넣는다)
  의뢰 장소  조이에 있는 도시에만 줄을 둔다(없는 도시의 줄은 지우고 새 도시에는 줄을 베껴 넣는다. 지도에 없는 도시는 건너뛴다)
조이 칸이 비어 있으면 지금 값을 둔다. 전각 숫자·띄어쓰기만 다른 것은 고치지 않는다(발견물 이름은 다른 파일의 이름과 맞물려 있다).
고친 줄에는 src="joy" at="수집한 날" 을 붙인다.
make_place_info.py·make_details.py 로 두 파일을 새로 만들면 사라지므로 뒤에 make_joy_quest.py 와 이것을 다시 돌린다.
"""
import io
import os
import re
import sys
import unicodedata
import xml.etree.ElementTree as ET

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

RAW = os.path.join(dblayout.ROOT, "tools", "_raw", "joy")
A = dblayout.attr
ORDER = ["name", "option", "price", "kind", "id", "src", "at"]
loose = lambda s: re.sub(r"[\s()]", "", unicodedata.normalize("NFKC", s or ""))


def read_report():
    """-> {번호: {항목: 조이 값}}, 수집한 날"""
    r, day = {}, ""
    for line in io.open(os.path.join(RAW, "_report", "quest.tsv"), encoding="utf-8-sig"):
        c = line.rstrip("\n").split("\t")
        if len(c) >= 7 and c[0] == u"다름":
            r.setdefault(c[1], {})[c[3]] = (c[4], c[5])
            day = c[6][:10]
    return r, day


def item_line(d):
    keys = [k for k in ORDER if k in d] + [k for k in d if k not in ORDER]
    return "\t  <item " + " ".join("%s=%s" % (k, A(d[k])) for k in keys) + " />"


def fix_body(body, ch):
    parts = body.split(" / ")
    if u"난이도" in ch and parts and parts[0].startswith(u"★"):
        parts[0] = u"★" + ch[u"난이도"][1]
    for label, head in ((u"목적지", u"→ "), (u"발견물", u"발견물: ")):
        if label not in ch or not ch[label][1] or loose(ch[label][0]) == loose(ch[label][1]):
            continue
        new = head + ch[label][1]
        k = [i for i, x in enumerate(parts) if x.startswith(head)]
        if k:
            parts[k[0]] = new
        else:
            # 순서: ★ / 종류 / 스킬 / → 목적지 / 발견물: / 보수:
            stop = (u"발견물: ", u"보수: ") if label == u"목적지" else (u"보수: ",)
            at = next((i for i, x in enumerate(parts) if x.startswith(stop)), len(parts))
            parts.insert(at, new)
    return " / ".join(parts)


def main():
    write = "--write" in sys.argv
    rep, day = read_report()
    world = set(re.findall(r'<info name="([^"]+)"', io.open(dblayout.WORLDINFOS, encoding="utf-8-sig").read()))
    raw = io.open(dblayout.QUEST_LIST, encoding="utf-8", newline="").read()
    lines = raw.replace("\r\n", "\n").split("\n")
    n_fix = n_add = n_del = 0
    renamed = []
    # 1) 줄 고치기. 번호 -> [(도시, 줄 번호)]
    city, where = None, {}
    for k, l in enumerate(lines):
        m = re.match(r'\s*<cityinfo name="([^"]+)"', l)
        if m:
            city = m.group(1)
        m = re.search(r'\sid="(\d+)"', l) if "<item " in l else None
        if not m or m.group(1) not in rep:
            continue
        ch = rep[m.group(1)]
        d = dict(ET.fromstring(l.strip()).attrib)
        before = dict(d)
        if u"이름" in ch and ch[u"이름"][1]:
            if d.get("name") != ch[u"이름"][1]:
                renamed.append((u"퀘스트", d.get("name", ""), ch[u"이름"][1]))      # 끝냄 기록을 옮기도록 적어 둔다
            d["name"] = ch[u"이름"][1]
        if u"계열" in ch and d.get("kind") in (u"모험", u"상인", u"해양") and ch[u"계열"][1] in (u"모험", u"상인", u"해양"):
            d["kind"] = ch[u"계열"][1]
        d["price"] = fix_body(d.get("price", ""), ch)
        if dict((x, y) for x, y in d.items() if x not in ("src", "at")) != dict((x, y) for x, y in before.items() if x not in ("src", "at")):
            d["src"], d["at"] = "joy", day
            lines[k] = item_line(d)
            n_fix += 1
        where.setdefault(m.group(1), []).append((city, k))
    # 2) 의뢰 장소: 조이의 도시에만 둔다
    drop, add = set(), {}
    for qid, ch in rep.items():
        if u"의뢰 장소" not in ch or not ch[u"의뢰 장소"][1] or qid not in where:
            continue
        want = [x.strip() for x in ch[u"의뢰 장소"][1].split(",") if x.strip()]
        have = dict(where[qid])
        for c, k in where[qid]:
            if c not in want:
                drop.add(k)
                n_del += 1
        d = dict(ET.fromstring(lines[where[qid][0][1]].strip()).attrib)
        d["src"], d["at"] = "joy", day
        for c in want:
            if c not in have and c in world:
                add.setdefault(c, []).append(item_line(d))
                n_add += 1
    out, city = [], None
    for k, l in enumerate(lines):
        m = re.match(r'\s*<cityinfo name="([^"]+)"', l)
        if m:
            city = m.group(1)
        if k in drop:
            continue
        if "</group>" in l and city in add and out and re.search(r'<group name="\[퀘스트\]">|<item ', out[-1]) and in_quest(out):
            out.extend(add.pop(city))
        if "</cityinfo_root>" in l:
            for c in sorted(add):
                out.extend(['  <cityinfo name=%s>' % A(c), '\t<group name="[퀘스트]">'] + add[c] + ["\t</group>", "  </cityinfo>"])
            add = {}
        out.append(l)
    body = "\n".join(out)
    body = re.sub(r'[ \t]*<group name="[^"]*">\n[ \t]*</group>\n', "", body)
    # 3) 상세 글: 이름과 첫 줄의 난이도
    raw2 = io.open(dblayout.DETAIL_QUEST, encoding="utf-8", newline="").read()
    s2 = raw2.replace("\r\n", "\n")
    n_det = [0]

    def entry(m):
        qid = m.group(2)
        ch = rep.get(qid)
        if not ch:
            return m.group(0)
        name, first = m.group(1), m.group(4)
        if u"이름" in ch and ch[u"이름"][1]:
            name = A(ch[u"이름"][1])[1:-1]
        if u"난이도" in ch:
            first = re.sub(u"^★\\d+", u"★" + ch[u"난이도"][1], first)
        if name == m.group(1) and first == m.group(4):
            return m.group(0)
        n_det[0] += 1
        return '  <entry name="%s" id="%s" src="joy" at="%s">%s' % (name, qid, day, first)

    s2 = re.sub(r'  <entry name="([^"]*)" id="(\d+)"( src="joy" at="[^"]*")?>([^\n]*)', entry, s2)
    print("목록: 고친 줄 %d, 넣은 줄 %d, 지운 줄 %d / 상세 글: 고친 항목 %d" % (n_fix, n_add, n_del, n_det[0]))
    changed = [(dblayout.QUEST_LIST, raw, body), (dblayout.DETAIL_QUEST, raw2, s2)]
    if all(a.replace("\r\n", "\n") == b for _, a, b in changed):
        print("바뀐 것 없음")
    elif write:
        for path, a, b in changed:
            if a.replace("\r\n", "\n") != b:
                with io.open(path, "w", encoding="utf-8", newline="") as f:
                    f.write(dblayout.put_legend(b, path).replace("\n", "\r\n"))
                print("씀: " + path)
        dblayout.add_done_renames(renamed, day)
    else:
        print("--write 를 붙이면 파일을 고친다")
    return 0


def in_quest(out):
    """지금 닫히는 묶음이 [퀘스트] 인가"""
    for l in reversed(out):
        m = re.search(r'<group name="([^"]+)">', l)
        if m:
            return m.group(1) == u"[퀘스트]"
    return False


if __name__ == "__main__":
    sys.exit(main())

#!/usr/bin/env python3
"""필드에서 할 일의 추정 자리(world/field_steps.xml)를 만든다.

쓰는 법: python tools/make_field_steps.py --write    (옵션이 없으면 건수와 결과만 보인다. 다시 돌려도 같다)

공략(quest.xml, discovery/treasuremap.xml)의 글에 "큰바위로부터 동으로 43m"나 그 필드에 하나뿐인 바위가 있으면 앱이 스스로 찾으므로 넣지 않는다.
그 밖의 것을 여기서 정한다(사용자 요청 2027-01-02: 기준이 되는 것을 미리 판단해 넣는다).
 1. tools/field_steps.tsv: 글을 읽고 손으로(LLM) 판단한 것. 필드<탭>퀘스트 번호<탭>자리<탭>글의 일부(같은 번호가 둘일 때)
    자리: #2 = field_objects.xml 의 그 필드 2번째(0부터) 것, #2N = 거기서 북쪽 곁, #2+9,34 = 거기서 동 9m 남 34m(게임이 알려 준 것),
          $중앙 유적 = field_places.tsv 의 그 필드 것, $중앙 유적W = 거기서 서쪽 곁, @200,150 = 필드 지도의 좌표, NW = 그쪽 구석, NW- = 그쪽 중간쯤, C = 가운데, x = 정하지 않는다
 2. 나머지는 글의 말로 정한다: "북서쪽 구석", "9시 방향", "입구에서 동쪽"
사람을 만나거나 토벌하는 일처럼 글에 자리가 없는 것은 넣지 않는다.
"""
import os
import re
import sys
import xml.etree.ElementTree as ET

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
DB = os.path.join(ROOT, "gvtrademap_cs", "database")
OUT = os.path.join(DB, "world", "field_steps.xml")
# gvo_field_spots.OBJECTS 와 같다
OBJECTS = re.compile("큰바위|뾰족한?바위|겹바위|기울어진바위|뒤집힌바위|평면바위|거대고[목복]|거대삼나무|거목|고목|삼나무|붉은꽃|빨간꽃|하[얀양]꽃|흰꽃|폐허|오아시스|늪|대형선인장|사람모양의?선인장|포유류의?뼈|사람의?뼈|십자가?의?묘|야영터|오두막|거대한얼음")
METERS = re.compile("(동|서|남|북)(쪽)?으?로?(약)?[0-9]+([mM미.,]|$)")
DIR = {"동": (1, 0), "서": (-1, 0), "남": (0, 1), "북": (0, -1)}
ENG = {"E": (1, 0), "W": (-1, 0), "S": (0, 1), "N": (0, -1)}
# 글에 방향이 있어도 필드 안의 자리가 아닌 것
NOT_HERE = re.compile("앞바다|해상|근해|함대|좌표|[0-9]{3,5}[.,] ?[0-9]{4}|선박|선단|해전")
KILL = re.compile("토벌|쓰러|물리|격퇴|이기면|이긴다|잡으면|퇴치|처치|격파")


def norm(o):
    for a, b in (("뾰족한", "뾰족"), ("거대고복", "거대고목"), ("빨간", "붉은"), ("하양", "하얀"), ("흰", "하얀"), ("의", ""), ("십자가", "십자")):
        o = o.replace(a, b)
    return "거대고목" if o == "고목" else o


def point(d, far):
    """필드 지도(400x305)에서 그 방향의 자리. 대각선은 구석이다. 땅 밖이면 앱이 가장 가까운 땅으로 옮긴다"""
    return 200 + d[0] * 185 * far, 153 + d[1] * 140 * far


def add(a, b):
    return max(-1, min(1, a[0] + b[0])), max(-1, min(1, a[1] + b[1]))


def direction(t):
    """글의 방향과 얼마나 먼지. 없으면 None"""
    import math
    t = t.replace("에서", ",")        # "입구에서 동쪽"을 서동쪽으로 읽지 않게
    m = re.search(r"(?<![0-9])(1[0-2]|[1-9])시", t)
    if m:
        a = int(m.group(1)) * math.pi / 6
        return (round(math.sin(a), 2), round(-math.cos(a), 2)), True
    m = list(re.finditer("(?:정)?([동서남북]{2}|[동서남북])(?:쪽|단|방향)|최(북)단|(북북서)", t))
    if not m:
        return None
    d = (0, 0)
    for c in "".join(x or "" for x in m[0].groups()):
        d = add(d, DIR[c])
    return d, False


def hint(text):
    """보물지도의 설명에서 필요한 스킬의 줄을 뺀 것. treasure_maps.GetHint 와 같아야 한다"""
    m = re.search(r"\[설명\]\n(.*?)(?:\n\[|\Z)", text, re.S)
    lines = [x.strip().rstrip(".,") for x in m.group(1).split("\n")] if m else []
    return ", ".join(x for x in lines if x and not re.search(r"랭크 ?\d|^조이에서 보기", x))


def main():
    fields, places = {}, {}
    for f in ET.parse(os.path.join(DB, "world", "field_objects.xml")).getroot().iter("field"):
        fields[f.get("name")] = [(o.get("name"), o.get("type") == "exit", int(o.get("x")), int(o.get("y"))) for o in f.iter("object")]
        places[f.get("name")] = {o.get("name"): (int(o.get("x")), int(o.get("y"))) for o in f.iter("place")}
    manual, used = {}, set()
    for line in open(os.path.join(ROOT, "tools", "field_steps.tsv"), encoding="utf-8"):
        line = line.rstrip("\r\n")
        if not line or line.startswith("//"):
            continue
        a = line.split("\t") + [""]
        manual.setdefault((a[0], a[1]), []).append((a[2], a[3]))
    out, seen = [], set()
    maps = set()
    entries = list(ET.parse(os.path.join(DB, "quest", "quest.xml")).getroot().iter("entry"))
    for e in ET.parse(os.path.join(DB, "discovery", "treasuremap.xml")).getroot().iter("entry"):
        # 공략이 없는 보물지도는 게임에 나오는 설명으로(voyage_plan.FromQuest 와 같다)
        text, h = e.text or "", hint(e.text or "")
        to = re.search(r"^목적지: (.*)$", text, re.M)
        if "[공략]" not in text and h and to:
            e.text = "[공략]\n1. " + to.group(1).strip() + ", " + h
            maps.add(e)
        elif "[공략]" in text and to:
            # 번호 없이 적은 공략은 목적지에서 할 일이다(treasure_maps.GetGuide). 앱은 그 줄 그대로 찾는다
            m = re.search(r"\[공략\]\n(.*?)(?=\n\[|\Z)", text, re.S)
            lines = [x.strip() for x in m.group(1).split("\n") if x.strip() and not x.strip().startswith("조이에서 보기")] if m else []
            if lines and not any(re.match(r"\d+\.\s", x) for x in lines):
                e.text = "[공략]\n" + to.group(1).strip() + ", " + " / ".join(re.sub(r"^\d+\.(?=\D)", "", x) for x in lines)
        entries.append(e)
    for e in entries:
        on = False
        for line in (e.text or "").split("\n"):
            line = line.strip()
            if line.startswith("["):
                on = line.startswith("[공략]")
                continue
            if not on or not line:
                continue
            t = re.sub(r"^\d+\.\s*", "", line)
            f = max((k for k in fields if t.startswith(k)), key=len, default=None)
            if f is None:
                continue
            step = t[len(f):].lstrip(", .:-")
            if len(step) < 2 or (f, step) in seen:
                continue
            at, why = None, ""
            for place, part in manual.get((f, e.get("id")), []):
                if part in step:
                    at, why = place, "판단"
                    used.add((f, e.get("id"), place, part))
                    break
            if at == "x":
                continue
            objs = fields[f]
            gate = next(((o[2], o[3]) for o in objs if o[1] and o[0] == "입구"), None)
            east = south = None
            kind = "near"
            if at is None:
                # "아테네 북서쪽 나가서 남쪽 큰나무"의 앞은 필드의 이름이다
                s = step.replace(f, "").replace(" ", "")
                here = [o for o in objs if not o[1] and norm(o[0].replace(" ", "")) in [norm(m) for m in OBJECTS.findall(s)]]
                if METERS.search(s) or here or NOT_HERE.search(step) or KILL.search(step) or "유적" in s or "던전" in s or "2차필드" in s or "진입오브젝트" in s:
                    continue
                # "아테네문의 바깥쪽(북서쪽), 남동쪽 구석"의 앞은 어느 필드인지를 말한 것이다
                if e in maps:
                    s = re.sub(r"^[^,]*(바깥쪽|문밖|상륙(?!지)|에있는|에서|기록|지도)[^,]*(,|$)", "", s)
                s = s.replace("문에서나와", "입구에서")
                d = direction(s)
                if re.search("(입구|출구|출입구|상륙지)", s) and gate:
                    dx, dy = d[0] if d else (0, 0)
                    at, why = (gate[0] + dx * 45, gate[1] + dy * 45), "입구"
                elif d and re.search("구석|끝|시|지점|최북단|남단", s):
                    at, why = point(d[0], 0.85), "구석"
                elif d and not re.search("통해", s):
                    at, why = point(d[0], 0.6), "방향"
                elif re.search("중앙|가운데", s):
                    at, why = (200, 153), "가운데"
                else:
                    continue
            elif at[0] == "#":
                m = re.match(r"#(\d+)([NSEW]*)(?:\+(-?\d+),(-?\d+))?$", at)
                o = objs[int(m.group(1))]
                d = (0, 0)
                for c in m.group(2):
                    d = add(d, ENG[c])
                at = (o[2] + d[0] * 20, o[3] + d[1] * 20)
                if m.group(3):
                    east, south, kind = m.group(3), m.group(4), "told"
            elif at[0] == "$":
                n = at[1:].rstrip("NSEW")
                d = (0, 0)
                for c in at[1 + len(n):]:
                    d = add(d, ENG[c])
                at = places[f][n]
                at = (at[0] + d[0] * 20, at[1] + d[1] * 20)
            elif at[0] == "@":
                at = tuple(int(v) for v in at[1:].split(","))
            elif at == "C":
                at = (200, 153)
            else:
                d = (0, 0)
                for c in at.rstrip("-"):
                    d = add(d, ENG[c])
                at = point(d, 0.6 if at.endswith("-") else 0.85)
            seen.add((f, step))
            r = {"field": f, "quest": e.get("id"), "x": str(int(round(at[0]))), "y": str(int(round(at[1]))), "kind": kind, "text": step}
            if east is not None:
                r["east"], r["south"] = east, south
            out.append((r, why))
    for k, v in manual.items():
        for place, part in v:
            if place != "x" and (k[0], k[1], place, part) not in used:
                print("쓰이지 않은 줄:", k, place, part)
    count = {}
    for r, why in out:
        count[why] = count.get(why, 0) + 1
        if "-v" in sys.argv:
            print(why, r["field"], r["x"] + "," + r["y"], r["quest"], r["text"][:70])
    print(len(out), "건", count)
    if "--write" in sys.argv:
        lines = ['<?xml version="1.0" encoding="utf-8"?>', "<!-- tools/make_field_steps.py 가 만든다(손으로 고치지 말 것) -->", "<field_steps>"]
        for r, _ in sorted(out, key=lambda x: (x[0]["field"], x[0]["text"])):
            lines.append("  <step " + " ".join("%s=%s" % (k, dblayout.attr(v)) for k, v in r.items()) + " />")
        dblayout.write(OUT, lines + ["</field_steps>"])
        print("->", os.path.normpath(OUT))


if __name__ == "__main__":
    main()

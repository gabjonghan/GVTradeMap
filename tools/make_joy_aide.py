# -*- coding: utf-8 -*-
# 조이의 부관 상세 쪽(tools/_raw/joy/aide/pages)으로 도시의 [부관] 묶음을 맞춘다.
#   python tools/make_joy_aide.py            무엇이 바뀌는지만 본다(건수와 예)
#   python tools/make_joy_aide.py --write    place/city.xml 을 고친다(다시 돌려도 같다)
# import_dhosql.py --write 로 city.xml 을 새로 만들면 이 반영이 사라지므로 make_joy_city_extra.py 뒤에 다시 돌린다.
#
# 출처: 대항해시대 조이(ssjoy.org)의 부관 상세 쪽. 받아 둔 글만 읽고 접속하지 않는다.
# 기록: tools/_raw/joy/_report/aide_apply.tsv
#
# 규칙(사용자 결정 2026-12-27: 조이에만 있는 것은 채우고 이름은 조이 표기로. 최종 기준은 조이):
#   - 부관을 "고용 도시"마다 그 도시의 [부관] 묶음에 넣는다. 이름이 같은 줄(띄어쓰기 무시)이 있으면 내용을 조이 값으로 바꾼다.
#   - 내용: "직업 X / 보조 (모험·교역·전투 스킬) / 언어 … / 부관 … / 부관선장 …". 스킬 이름은 조이의 순서 그대로.
#   - 앱에만 있는 부관 줄은 지우지 않는다. 지도에 없는 도시는 넣지 않는다(출력에 적는다).
#   - 고치거나 넣은 줄에는 src="joy" at="쪽을 수집한 날" 을 붙인다.
import glob
import io
import os
import re
import sys
from xml.sax.saxutils import unescape

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout
import check_joy_city as cj
import make_joy_city as mj
import make_joy_city_extra as mx

RAW = os.path.join(os.path.dirname(os.path.abspath(__file__)), "_raw", "joy", "aide")
REPORT = os.path.join(RAW, "..", "_report", "aide_apply.tsv")
CATS = [u"모험", u"교역", u"전투", u"언어", u"부관", u"부관선장"]
ws = lambda s: re.sub(r"\s+", "", s or "")


def read_aide(path):
    t = io.open(path, encoding="utf-8").read().replace("\r\n", "\n")
    if u"사이트 안내" not in t:
        return None
    at = re.search(r"opened (\d{4}-\d\d-\d\d)", t.split("\n", 1)[0])
    m = re.search(u"\n부관([^\n\t]+)\n", t)        # 이름과 표 사이에 설명 글이 있는 쪽도 있다
    k = t.find(u"\n분류\t", m.end() - 1) if m else -1
    if k < 0:
        return None
    body = t[k + 1:]
    body = body[:body.find(u"\n정보 등록")]
    d = {"name": m.group(1).strip(), "at": at.group(1) if at else "unknown", "skills": dict((c, []) for c in CATS)}
    head, _, table = body.partition(u"\n분류\t스킬\t")
    for l in head.split("\n"):
        c = l.split("\t")
        for k in range(0, len(c) - 1, 2):
            if c[k].strip():
                d[c[k].strip()] = c[k + 1].strip()
    cat = None
    for l in table.split("\n")[1:]:
        c = [x.strip() for x in l.split("\t")]
        if len(c) >= 6 and c[0] in CATS:
            cat, c = c[0], c[1:]
        if cat and len(c) >= 5 and c[0]:
            d["skills"][cat].append(c[0])
    return d


def text_of(d):
    s = d["skills"]
    parts = [u"직업 " + d.get(u"직업", "")]
    base = s[u"모험"] + s[u"교역"] + s[u"전투"]
    for label, v in ((u"보조", base), (u"언어", s[u"언어"]), (u"부관", s[u"부관"]), (u"부관선장", s[u"부관선장"])):
        if v:
            parts.append(label + " " + ", ".join(v))
    return " / ".join(parts)


def main():
    write = "--write" in sys.argv
    aides, bad = [], []
    for p in sorted(glob.glob(os.path.join(RAW, "pages", "*.txt"))):
        d = read_aide(p)
        (aides if d else bad).append(d or os.path.basename(p))
    world = set(unescape(x, mj.UN) for x in re.findall(r'<info name="([^"]+)"', io.open(dblayout.WORLDINFOS, encoding="utf-8-sig").read()))
    by_city, nocity, offmap = {}, [], {}
    for d in aides:
        cities = [x.strip() for x in re.split(r",\s*", d.get(u"고용 도시", "")) if x.strip()]
        if not cities:
            nocity.append(d["name"])
        for c in cities:
            if c in world:
                by_city.setdefault(c, []).append(d)
            else:
                offmap.setdefault(c, []).append(d["name"])

    raw = io.open(dblayout.CITY, encoding="utf-8-sig").read().replace("\r\n", "\n")
    lines = raw.split("\n")
    have = set(unescape(x, mj.UN) for x in re.findall(r'<cityinfo name="([^"]+)">', raw))
    end = max(k for k, l in enumerate(lines) if "</cityinfo_root>" in l)
    for n in sorted(c for c in by_city if c not in have):
        lines[end:end] = ['  <cityinfo name=%s>' % dblayout.attr(n), "  </cityinfo>"]
        end += 2
    log, stat, out, i = [], {u"넣음": 0, u"고침": 0, u"같음": 0}, [], 0
    while i < len(lines):
        m = re.match(r'\s*<cityinfo name="([^"]+)">', lines[i])
        city = unescape(m.group(1), mj.UN) if m else None
        if city not in by_city:
            out.append(lines[i])
            i += 1
            continue
        e = next(k for k in range(i, len(lines)) if "</cityinfo>" in lines[k])
        groups = mx.split_groups(lines[i + 1:e])
        before = [(n, list(ls)) for n, ls in groups]
        ls = mx.group_of(groups, u"[부관]")
        for d in by_city[city]:
            new = {"name": d["name"], "option": "~", "price": text_of(d), "src": "joy", "at": d["at"]}
            k = next((k for k, l in enumerate(ls) if ws(unescape((re.search(r' name="([^"]*)"', l) or [0, ""])[1], mj.UN)) == ws(d["name"])), None)
            if k is None:
                ls.append(mj.item_line(new))
                stat[u"넣음"] += 1
                log.append((city, d["name"], u"넣음", "", new["price"]))
                continue
            old = unescape((re.search(r' price="([^"]*)"', ls[k]) or [0, ""])[1].replace("&amp;", "&"), mj.UN)
            if old == new["price"] and ' name=%s ' % dblayout.attr(d["name"]) in ls[k]:
                stat[u"같음"] += 1
                continue
            ls[k] = mj.item_line(new)
            stat[u"고침"] += 1
            log.append((city, d["name"], u"고침", old, new["price"]))
        if groups == before:
            out.extend(lines[i:e + 1])
        else:
            out.append(lines[i])
            for n, g in groups:
                if g:
                    out.extend(['\t<group name="%s">' % n] + g + ["\t</group>"])
            out.append(lines[e])
        i = e + 1
    body = "\n".join(out)

    print(u"부관 쪽 %d(읽지 못한 쪽 %d), 고용 도시가 있는 도시 %d 곳" % (len(aides), len(bad), len(by_city)))
    print(u"  넣음 %(넣음)d, 고침 %(고침)d, 같음 %(같음)d" % stat)
    if bad:
        print(u"  읽지 못한 쪽: " + ", ".join(bad))
    if nocity:
        print(u"  고용 도시가 없는 부관 %d: %s" % (len(nocity), ", ".join(nocity)))
    for c in sorted(offmap):
        print(u"  지도에 없는 도시 %s: %s" % (c, ", ".join(offmap[c])))
    for r in log[:6]:
        print(u"  예) %s %s %s\n      전: %s\n      후: %s" % r)
    if os.path.isdir(os.path.dirname(REPORT)):
        with io.open(REPORT, "w", encoding="utf-8-sig", newline="") as f:
            f.write(u"도시\t부관\t한 일\t전\t후\r\n")
            for r in log:
                f.write("\t".join(r) + "\r\n")
    if write and body != raw:
        body = dblayout.put_legend(body, dblayout.CITY).replace("\n", "\r\n")
        with io.open(dblayout.CITY, "w", encoding="utf-8-sig", newline="") as f:
            f.write(body)
        print(u"씀: " + dblayout.CITY)
    elif write:
        print(u"바뀐 것 없음")


if __name__ == "__main__":
    main()

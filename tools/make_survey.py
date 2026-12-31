# -*- coding: utf-8 -*-
"""해역조사의 인식 지점과 육지조사의 필드를 앱의 게임 자료로 만든다

    python tools/make_survey.py

읽는 것(손으로 고칠 수 있다):
    tools/survey_sea.tsv    해역 / 필수·선택 / 차례 / x / y (측량 좌표)
    tools/survey_land.tsv   필드 / 들어가는 곳 / 여는 조건 / 재조사로 받는 지도(;로 나눔)
만드는 파일:
    discovery/06_sea_survey.xml    해역이 구역, 인식 지점이 점
    discovery/05_land_survey.xml   지역이 구역, 필드가 점(자리는 world/worldinfos.xml). 본문에 가는 길(world/links.xml)

출처와 뽑은 방법(2026-12-31):
    해역조사: 인벤 498/21174(2024-12-05)와 498/15160(2015-03-15)의 지도 그림. 4096x2048 이고 이 앱의 지도 1 과 자리가 같아
        그림의 한 픽셀이 측량 좌표 4 다(그래서 ±4 쯤의 오차가 있다). 붉은 네모가 필수, 초록 네모가 선택이고 차례는 주황 선을
        따른다. 필수 420곳 가운데 408곳은 두 그림에 같은 자리로 있고, 나머지는 글자에 가려 한쪽에만 보였다.
        직접 항해하며 찍었다는 498/14477(2014-06-09)과도 몇 해역을 견줘 같은 자리였다. 게임에서 재 보지는 않았다.
    해역마다 완성에 든 행동: 인벤 498/17923(2019-08-10. 한 사람의 기록)
    육지조사: 인벤 498/19585(2022-10-22)의 목록, 여는 차례는 인벤 초보자 가이드 2597/2420
손으로 고치지 말 것(위의 tsv 를 고친다).
"""
import io
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout

A = dblayout.attr
T = dblayout.text


def read(name):
    for line in io.open(os.path.join(ROOT, "tools", name), encoding="utf-8").read().replace("\r", "").split("\n"):
        if line and not line.startswith("#"):
            yield line.split("\t")


def write(path, name, texts, groups):
    """groups: [(구역, [(이름, x, y, 한 줄 설명, 본문)])]"""
    out = [dblayout.HEAD, "<gameinfo name=%s>" % A(name), "  <text>%s</text>" % T("\n".join(texts))]
    for g, pts in groups:
        out.append("  <group name=%s>" % A(g))
        for n, x, y, note, body in pts:
            out.append('    <point name=%s x="%d" y="%d" note=%s>%s</point>' % (A(n), x, y, A(note), T(body)))
        out.append("  </group>")
    out.append("</gameinfo>")
    dblayout.write(path, out)


def sea():
    seas = {}
    for name, kind, i, x, y in read("survey_sea.tsv"):
        seas.setdefault(name, {"필수": [], "선택": []})[kind].append((int(x), int(y)))
    known = set(re.findall(r'<info name="([^"]*)"[^>]*info_type="Sea"', io.open(dblayout.WORLDINFOS, encoding="utf-8-sig").read()))
    print("해역", len(seas), "이름이 다른 해역", [n for n in seas if n not in known])
    groups = []
    for name in sorted(seas):
        must, opt = seas[name]["필수"], seas[name]["선택"]
        pts = []
        for i, (x, y) in enumerate(must):
            body = "%s의 필수 지점 %d / %d%s\n" % (name, i + 1, len(must), " (여기부터)" if i == 0 else "")
            body += "차례: " + " → ".join("%d,%d" % p for p in must)
            if opt:
                body += "\n모자랄 때의 선택 지점: " + ", ".join("%d,%d" % p for p in opt)
            pts.append(("%s %d" % (name, i + 1), x, y, "필수 %d/%d" % (i + 1, len(must)), body))
        for i, (x, y) in enumerate(opt):
            pts.append(("%s 선택%s" % (name, "" if len(opt) == 1 else " %d" % (i + 1)), x, y, "선택",
                        "%s의 선택 지점. 필수 지점을 마친 뒤 완성도가 모자랄 때 인식합니다" % name))
        groups.append((name, pts))
    write(os.path.join(dblayout.DISCOVERY_DIR, "06_sea_survey.xml"), "해역조사", [
        "암스테르담의 메르카토르에게 \"해역 조사\"를 받아 시작합니다(처음은 북해). 항해도(M)의 \"변경\"에서 해역을 고르고 \"조사\"를 누릅니다.",
        "1번 지점부터 차례대로 근처에서 인식합니다. 필수 지점을 모두 마치고 모자란 완성도는 낚시, 선택 지점, 교역소 흑자 거래, NPC 격침, 항해일수, 퀘스트로 채웁니다.",
        "완성하면 항해도를 열어 경험치를 받습니다. 조사 도중에 다른 해역을 고르면 하던 것이 사라집니다.",
        "지도장인 직업과 지도장인 학술협회가 있으면 완성도가 더 오릅니다.",
        "",
        "북극 쪽은 차례로 열립니다(한 단계를 마치고 메르카토르에게 보고):",
        "북해 → 극북대서양(아이슬란드·덴마크·로포텐·노르웨이 해저분지, 프람 해협) → 유럽 극북(서·동 바렌츠해, 북 노르웨이해, 백해) → 서·동 카라해, 라프테프 해 → 코텔니 섬 앞바다, 동 시베리아해, 추크치 해",
        "",
        "한 줄을 고르고 \"이 해역의 조사로 항해 계획 만들기\"를 누르면 지점을 차례대로 잇는 항로가 나옵니다.",
        "좌표는 지도 그림에서 옮긴 것이라 4 쯤 어긋날 수 있습니다.",
        "출처: 인벤 498/21174, 498/15160, 2597/2421, 498/14503"], groups)
    print("해역조사 지점", sum(len(p) for _, p in groups), "필수", sum(len(s["필수"]) for s in seas.values()))


OPEN = {"100+이벤트": 100, "20+이벤트": 20, "70+이벤트": 70, "90+이벤트": 90, "120+이벤트": 120, "40+이벤트": 40}


def land():
    world = io.open(dblayout.WORLDINFOS, encoding="utf-8-sig").read()
    pos = {n: (k, int(x) % 16384, int(y)) for n, k, x, y in
           re.findall(r'<info name="([^"]*)"[^>]*info_type="(\w+)"[^>]*>\s*<position x="(-?\d+)" y="(-?\d+)"', world)}
    links = re.findall(r'<link type="path" from="([^"]*)" to="([^"]*)"', io.open(dblayout.LINKS, encoding="utf-8-sig").read())
    back = {}
    for a, b in links:
        back.setdefault(b, []).append(a)

    def way(n):
        """배를 대는 곳부터 걸어가는 길"""
        path = [n]
        while pos[path[0]][0] not in ("City", "Shore") and back.get(path[0]) and len(path) < 5:
            path.insert(0, back[path[0]][0])
        return path

    regions = sea_regions(pos)
    groups = {}
    bad = []
    for r in read("survey_land.tsv"):
        name, gate, cond, maps = (r + ["", "", ""])[:4]
        if name not in pos:
            bad.append(name)
            continue
        p = way(name)
        if gate and gate not in p:
            bad.append((name, "표의 입구", gate, "길", p))
        note = []
        body = ["가는 길: " + ("바로 상륙" if len(p) == 1 else " → ".join(p) + (" (%s에 배를 대고 걸어서)" % p[0]))]
        if cond in OPEN:
            note.append("%d곳 뒤" % OPEN[cond])
            body.append("여는 조건: 육지조사 %d곳을 마치고 옥스포드의 대학교수와 이야기" % OPEN[cond])
        elif cond == "발견물 필수":
            note.append("발견물 필요")
            body.append("필수 행동에 발견물이 들어 있음(그 필드에서 할 수 있는 퀘스트나 지도를 준비)")
        elif cond:
            bad.append((name, cond))
        if maps:
            note.append("재조사 지도 %d" % len(maps.split(";")))
            body.append("재조사로 받는 지도: " + ", ".join(re.sub(r"_(\d+)R$", r"(\1랭크)", m).replace("_", " ") for m in maps.split(";")))
        if len(p) > 1:
            note.insert(0, p[0])
        k, x, y = pos[name]
        groups.setdefault(regions(x, y), []).append((name, x, y, " · ".join(note), "\n".join(body)))
    print("육지조사 필드", sum(len(v) for v in groups.values()), "확인할 것", bad)
    write(os.path.join(dblayout.DISCOVERY_DIR, "05_land_survey.xml"), "육지조사", [
        "옥스포드의 대학교수에게 \"육지 조사\"를 받아 시작합니다. 먼저 북해의 해역조사를 마치고 크노소스 궁전을 발견해야 합니다. 처음은 간디아 서쪽과 크레타섬 내륙입니다.",
        "좌표가 아니라 넓이로 잽니다: 세 곳에서 인식해 제시된 넓이보다 큰 삼각형을 그립니다. 나머지는 채집, 육상 NPC 와의 전투, 발견물입니다.",
        "완성 뒤 다시 조사(재조사)하면 보상과 지도를 받습니다. 재조사는 끝날 때마다 대학교수나 서고 학자에게 보고합니다.",
        "",
        "마친 수에 따라 열리는 곳: 20 서시베리아 평원 / 40 코카서스 / 70 사하라, 잠베지 강 중류 / 90 파라과이 강 상류, 아마존 오지 / 100 록키 지방, 나이아가라 강 유역 / 120 시베리아 지방, 우스튜르트 고원, 히말라야 산맥 주변, 바이칼 호 주변",
        "",
        "출처: 인벤 498/19585, 2597/2420, 2597/2397"], sorted(groups.items()))


def sea_regions(pos):
    """앞바다의 이름으로 묶는다: 필드의 자리에서 가장 가까운 해역"""
    seas = [(n, x, y) for n, (k, x, y) in pos.items() if k == "Sea"]
    from PIL import Image
    im = Image.open(os.path.join(ROOT, "gvtrademap_cs", "map", "worldmap_sea_regions.png"))
    names = {int(a): n for a, n in re.findall(r'(?:id|index)="(\d+)"[^>]*name="([^"]+)"', io.open(dblayout.SEA_REGIONS, encoding="utf-8-sig").read())}
    return lambda x, y: names[im.getpixel((x * im.width // 16384 % im.width, y * im.height // 8192))] + " 쪽"


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    sea()
    land()

# 항상 안전한 해역의 마스크 그림(map/worldmap_safe_mask.png)을 만든다
#   usage: python tools/make_safe_mask.py [--preview <png>]
#
# 해역의 범위는 데이터에 없으므로 지도 그림(tools/map_src/worldmap_base.png)에 그려진 해역 경계선을 읽어서 구한다:
# 바다에서 경계선과 육지를 벽으로 삼고, worldinfos.xml 의 해역 위치에서 번져 나가 닿는 곳이 그 해역이다.
# 결과는 worldmap_mask.png 와 같은 크기(4792x2396)이고 흰색이 항상 안전한 바다다(sea_area.cs 가 읽는다).
#
# 어느 해역이 항상 안전한지의 출처(인벤 게시글, 한국 서버 사용자 글):
#   https://www.inven.co.kr/board/dho/498/18990 (2021) "안전해역은 기본적으로 유럽 (흑해 제외) 전역 + ..."
#   https://www.inven.co.kr/board/dho/2597/185 (2011) 흑해, 카나리아 앞바다, 북대서양은 늘 위험해역
# 두 글 모두 해역 이름을 다 적지는 않았다. 아래 목록에서 노르웨이 해, 발트해, 마데이라 앞바다는 확인이 덜 된 것이다
# (발트해는 2011 년 글에서는 위험해역). 북동대서양, 아이슬란드 해저분지, 래브라도 해는 유럽 밖으로 보고 넣지 않았다.
import os, re, sys
from collections import deque
from PIL import Image

SAFE = ['노르웨이 해', '유틀란드 반도 앞바다', '북해', '발트해', '브리튼 섬 남부', '브리튼 섬 북부', '비스케이만',
        '리스본 앞바다', '마데이라 앞바다', '지브롤터 해협', '발레아레스제도 앞바다', '리그리아 해', '티레니아 해',
        '이오니아 해', '아드리아 해', '동 지중해']
# 경계선 없이 좁은 물길로 이어진 곳을 막는다. 지도 그림(너비 4096) 좌표의 사각형 (x0, y0, x1, y1)
BLOCK = [(288, 680, 500, 778),      # 마르마라 해와 흑해
         (300, 895, 500, 1010)]     # 수에즈 남쪽(홍해)
MASK_SIZE = (4792, 2396)

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MAP = os.path.join(ROOT, 'gvtrademap_cs', 'map')


def main():
    src = Image.open(os.path.join(ROOT, 'tools', 'map_src', 'worldmap_base.png')).convert('RGB')
    W, H = src.size
    X0, X1, Y0, Y1 = 3300, W + 800, 150, 1150       # 유럽 둘레. 지도 이음매를 넘는 창
    w, h = X1 - X0, Y1 - Y0
    win = Image.new('RGB', (w, h))
    win.paste(src.crop((X0, Y0, W, Y1)), (0, 0))
    win.paste(src.crop((0, Y0, X1 - W, Y1)), (W - X0, 0))
    px = win.load()

    def to_win(x):
        return x - X0 if x >= X0 else x + W - X0

    sea = [[False] * w for _ in range(h)]
    light = [[False] * w for _ in range(h)]
    for y in range(h):
        for x in range(w):
            r, g, b = px[x, y]
            if b > r + 60 and b > g + 20:
                sea[y][x] = True
                light[y][x] = r >= 50           # 경계선의 색. 바다의 잡음 점에도 같은 색이 있다
    # 경계선: 3픽셀 굵기의 곧은 선. 밝은 점이 K 칸 넘게 이어진 줄만 선으로 본다
    K = 21
    line = [[False] * w for _ in range(h)]
    for y in range(1, h - 1):
        run = 0
        for x in range(w):
            run = run + 1 if (light[y][x] or light[y - 1][x] or light[y + 1][x]) else 0
            if run >= K:
                for i in range(x - run + 1, x + 1):
                    line[y][i] = True
    for x in range(1, w - 1):
        run = 0
        for y in range(h):
            run = run + 1 if (light[y][x] or light[y][x - 1] or light[y][x + 1]) else 0
            if run >= K:
                for i in range(y - run + 1, y + 1):
                    line[i][x] = True
    blocked = [[False] * w for _ in range(h)]
    for x0, y0, x1, y1 in BLOCK:
        for y in range(y0 - Y0, y1 - Y0):
            for x in range(to_win(x0), to_win(x1)):
                blocked[y][x] = True
    free = [[sea[y][x] and not line[y][x] and not blocked[y][x] for x in range(w)] for y in range(h)]

    xml = open(os.path.join(ROOT, 'gvtrademap_cs', 'database', 'world', 'worldinfos.xml'), encoding='utf-8-sig').read()
    seas = dict((n, (int(x), int(y))) for n, x, y in
                re.findall(r'<info name="([^"]+)"[^>]*info_type="Sea"[^>]*>\s*<position x="(-?\d+)" y="(-?\d+)" />', xml))
    res = [[False] * w for _ in range(h)]
    for name in SAFE:
        gx, gy = seas[name]
        wx, wy = to_win(gx * W // 16384), gy * H // 8192 - Y0
        start = None
        for rad in range(12):
            for dy in range(-rad, rad + 1):
                for dx in range(-rad, rad + 1):
                    if 0 <= wx + dx < w and 0 <= wy + dy < h and free[wy + dy][wx + dx]:
                        start = (wx + dx, wy + dy)
                        break
                if start:
                    break
            if start:
                break
        if not start:
            raise SystemExit('해역의 시작점을 찾지 못했습니다: ' + name)
        if res[start[1]][start[0]]:
            print('%-12s 앞의 해역과 같은 영역' % name)
            continue
        q = deque([start])
        res[start[1]][start[0]] = True
        n = 0
        while q:
            cx, cy = q.popleft()
            n += 1
            for nx, ny in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
                if not (0 <= nx < w and 0 <= ny < h):
                    raise SystemExit('영역이 창 밖으로 샜습니다(경계선을 읽지 못함): ' + name)
                if free[ny][nx] and not res[ny][nx]:
                    res[ny][nx] = True
                    q.append((nx, ny))
        print('%-12s %d 픽셀' % (name, n))
    # 경계선이 있던 자리를 메운다(안전한 해역끼리 맞닿은 선). 바깥쪽으로도 선의 절반만큼 번진다
    for _ in range(3):
        grow = []
        for y in range(1, h - 1):
            for x in range(1, w - 1):
                if not res[y][x] and sea[y][x] and not blocked[y][x] and (res[y][x - 1] or res[y][x + 1] or res[y - 1][x] or res[y + 1][x]):
                    grow.append((x, y))
        for x, y in grow:
            res[y][x] = True

    m = Image.new('L', (w, h), 0)
    mp = m.load()
    for y in range(h):
        for x in range(w):
            if res[y][x]:
                mp[x, y] = 255
    if '--preview' in sys.argv:
        vis = win.copy()
        vis.paste((0, 210, 90), (0, 0), m.point(lambda a: a // 2))
        vis.save(sys.argv[sys.argv.index('--preview') + 1])

    # 지도 그림 크기의 마스크로 옮긴 뒤 마스크 크기로 늘린다
    full = Image.new('L', (W, H), 0)
    full.paste(m.crop((0, 0, W - X0, h)), (X0, Y0))
    full.paste(m.crop((W - X0, 0, w, h)), (0, Y0))
    full = full.resize(MASK_SIZE, Image.NEAREST)
    box = full.getbbox()
    out = os.path.join(MAP, 'worldmap_safe_mask.png')
    full.convert('RGB').save(out, optimize=True)
    print('ok', out, os.path.getsize(out), '바이트')
    # sea_area.cs 에 적을 범위(이음매의 서쪽과 동쪽)
    half = MASK_SIZE[0] // 2
    b = full.crop((half, 0, MASK_SIZE[0], MASK_SIZE[1])).getbbox()
    print('서쪽 범위', (b[0] + half, b[1], b[2] + half, b[3]))
    print('동쪽 범위', full.crop((0, 0, half, MASK_SIZE[1])).getbbox())

if __name__ == '__main__':
    main()

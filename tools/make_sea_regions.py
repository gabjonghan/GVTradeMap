# 해역의 범위 그림(map/worldmap_sea_regions.png)과 이름표(database/sea_regions.txt)를 만든다
#   usage: python tools/make_sea_regions.py [--preview <png>]
#
# 해역의 범위는 데이터에 없으므로 지도 그림(tools/map_src/worldmap_base.png)에 그려진 해역 경계선을 읽어서 구한다
# (make_safe_mask.py 와 같은 방법을 지도 전체에 쓴다):
#   1. 바다에서 경계선과 육지를 벽으로 삼고, worldinfos.xml 의 모든 해역 위치에서 한꺼번에 번져 나간다.
#      경계선이 끊긴 곳으로 이어진 해역끼리는 먼저 닿은 쪽이 차지한다(가까운 쪽).
#   2. 남은 곳(경계선, 육지, 닿지 못한 물)은 가장 가까운 해역으로 채운다. 그래서 바닷가의 점도 해역을 얻는다.
# 그림은 지도의 절반 크기(2048x1024)이고 픽셀 값이 해역 번호(1 부터, 0 은 없음)다. 번호의 이름은 sea_regions.txt.
# 앱은 게임 자료의 점(침몰선 등)이 어느 해역에 속하는지 볼 때 쓴다(game_info.cs).
import os, re, sys
from collections import deque
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MAP = os.path.join(ROOT, 'gvtrademap_cs', 'map')
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout
K = 21      # 이보다 길게 이어진 밝은 줄만 경계선으로 본다


def main():
    src = Image.open(os.path.join(ROOT, 'tools', 'map_src', 'worldmap_base.png')).convert('RGB')
    W, H = src.size
    data = src.tobytes()
    N = W * H
    sea = bytearray(N)
    light = bytearray(N)
    for i in range(N):
        r, g, b = data[i * 3], data[i * 3 + 1], data[i * 3 + 2]
        if b > r + 60 and b > g + 20:
            sea[i] = 1
            if r >= 50:
                light[i] = 1
    line = bytearray(N)
    for y in range(1, H - 1):
        run = 0
        o = y * W
        for x in range(W):
            i = o + x
            run = run + 1 if (light[i] or light[i - W] or light[i + W]) else 0
            if run >= K:
                for j in range(i - run + 1, i + 1):
                    line[j] = 1
    for x in range(1, W - 1):
        run = 0
        for y in range(H):
            i = y * W + x
            run = run + 1 if (light[i] or light[i - 1] or light[i + 1]) else 0
            if run >= K:
                for j in range(y - run + 1, y + 1):
                    line[j * W + x] = 1
    free = bytearray(N)
    for i in range(N):
        free[i] = 1 if (sea[i] and not line[i]) else 0

    xml = open(dblayout.WORLDINFOS, encoding='utf-8-sig').read()
    seas = re.findall(r'<info name="([^"]+)"[^>]*info_type="Sea"[^>]*>\s*<position x="(-?\d+)" y="(-?\d+)" />', xml)
    if len(seas) > 254:
        raise SystemExit('해역이 너무 많습니다')
    label = bytearray(N)
    q = deque()
    for k, (name, gx, gy) in enumerate(seas):
        wx, wy = int(gx) * W // 16384, int(gy) * H // 8192
        start = None
        for rad in range(40):
            for dy in range(-rad, rad + 1):
                for dx in range(-rad, rad + 1):
                    x, y = (wx + dx) % W, wy + dy
                    if 0 <= y < H and free[y * W + x] and not label[y * W + x]:
                        start = y * W + x
                        break
                if start is not None:
                    break
            if start is not None:
                break
        if start is None:
            print('시작점 없음(가장 가까운 해역으로 채워진다):', name)
            continue
        label[start] = k + 1
        q.append(start)

    def spread(passable):
        while q:
            i = q.popleft()
            v = label[i]
            x = i % W
            for j in (i - 1 if x else i + W - 1, i + 1 if x < W - 1 else i - W + 1, i - W, i + W):     # 지도 좌우는 이어진다
                if 0 <= j < N and not label[j] and (passable is None or passable[j]):
                    label[j] = v
                    q.append(j)

    spread(free)
    count = [0] * (len(seas) + 1)
    for i in range(N):
        count[label[i]] += 1
    print('경계선 안쪽에서 정해진 픽셀 %d, 남은 픽셀 %d' % (N - count[0], count[0]))
    # 남은 곳은 가장 가까운 해역으로
    for i in range(N):
        if label[i]:
            x = i % W
            for j in (i - 1 if x else i + W - 1, i + 1 if x < W - 1 else i - W + 1, i - W, i + W):
                if 0 <= j < N and not label[j]:
                    q.append(i)
                    break
    spread(None)

    small = [(seas[k][0], count[k + 1]) for k in range(len(seas)) if count[k + 1] < 800]
    if small:
        print('범위가 아주 작은 해역(경계선을 못 읽었거나 위치가 육지):', ', '.join('%s(%d)' % s for s in small))
    full = Image.frombytes('L', (W, H), bytes(label))
    out = os.path.join(MAP, 'worldmap_sea_regions.png')
    full.resize((W // 2, H // 2), Image.NEAREST).save(out, optimize=True)
    dblayout.write(dblayout.SEA_REGIONS,
                   [dblayout.HEAD, '<!-- 해역 번호와 이름. tools/make_sea_regions.py 가 만든다(손으로 고치지 말 것). 그림은 map/worldmap_sea_regions.png -->', '<seas>']
                   + ['  <sea id="%d" name=%s />' % (k + 1, dblayout.attr(name)) for k, (name, gx, gy) in enumerate(seas)] + ['</seas>'])
    print('ok', out, os.path.getsize(out), '바이트, 해역', len(seas))
    if '--preview' in sys.argv:
        pal = []
        for k in range(256):
            pal += [(k * 97) % 200 + 40, (k * 57) % 200 + 40, (k * 31) % 200 + 40]
        vis = full.copy()
        vis.putpalette(pal)
        vis = Image.blend(src, vis.convert('RGB'), 0.55)
        vis.resize((W // 2, H // 2)).save(sys.argv[sys.argv.index('--preview') + 1])


if __name__ == '__main__':
    main()

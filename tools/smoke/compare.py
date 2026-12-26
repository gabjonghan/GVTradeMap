# scenes.ps1 로 찍은 두 폴더를 비교한다(Pillow 필요).
#   python tools/smoke/compare.py <기준 폴더> <새 폴더> [--out <폴더>] [--strict] [--check-seam]
# diff% = 어느 한 색이라도 TOLERANCE 보다 크게 다른 픽셀의 비율. 기준을 넘는 장면이 있으면 종료 코드 1.
# side_<장면>.png 는 왼쪽부터 기준, 새 화면, 다른 곳(빨강). 글꼴이 바뀌는 단계에서는 이 그림을 사람이 보고 판정한다.
import argparse, glob, os, sys
from PIL import Image, ImageChops

TOLERANCE = 24
# 그리기 계층을 바꿨을 때의 기준값(%). 글꼴이 달라지는 만큼 허용한다
LIMIT = {"world": 8.0, "zoomout": 8.0}
LIMIT_DEFAULT = 12.0
STRICT = 0.01           # 그리기 코드가 그대로일 때(작업 2~4)의 기준값(%). 같은 빌드는 0%이고, 목록의 낱말 하나가 바뀌면 0.02% 쯤 된다


def diff_mask(a, b):
    r, g, bl = ImageChops.difference(a, b).split()
    worst = ImageChops.lighter(ImageChops.lighter(r, g), bl)
    return worst.point(lambda v: 255 if v > TOLERANCE else 0)


def seam_gaps(im):
    """지도 좌우 이음매(화면 가운데) 양쪽 40px 안에서 위아래로 끊긴 검은 세로줄의 x 를 얻는다"""
    cx, h = im.width // 2, im.height
    gaps = []
    for x in range(cx - 40, cx + 41):
        col = im.crop((x, 0, x + 1, h)).convert("L").tobytes()
        if sum(v < 8 for v in col) > h * 0.5:
            gaps.append(x)
    return gaps


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("base")
    ap.add_argument("new")
    ap.add_argument("--out")
    ap.add_argument("--strict", action="store_true", help="모든 장면에 %.2f%%%% 기준을 쓴다" % STRICT)
    ap.add_argument("--check-seam", action="store_true", help="seam 장면에 타일 틈이 없는지 확인한다")
    a = ap.parse_args()
    if a.out:
        os.makedirs(a.out, exist_ok=True)
    names = sorted(os.path.basename(p)[:-4] for p in glob.glob(os.path.join(a.base, "*.png")))
    if not names:
        sys.exit("기준 화면이 없습니다: " + a.base)
    bad = False
    for n in names:
        path = os.path.join(a.new, n + ".png")
        if not os.path.exists(path):
            print("%-14s 새 화면 없음" % n)
            bad = True
            continue
        x, y = Image.open(os.path.join(a.base, n + ".png")).convert("RGB"), Image.open(path).convert("RGB")
        if x.size != y.size:
            print("%-14s 크기가 다름 %s %s" % (n, x.size, y.size))
            bad = True
            continue
        m = diff_mask(x, y)
        pct = 100.0 * m.histogram()[255] / (x.width * x.height)
        limit = STRICT if a.strict else LIMIT.get(n, LIMIT_DEFAULT)
        ok = pct <= limit
        bad |= not ok
        print("%-14s diff %6.3f%%  기준 %5.2f%%  %s" % (n, pct, limit, "ok" if ok else "초과"))
        if a.out:
            side = Image.new("RGB", (x.width * 3, x.height))
            side.paste(x, (0, 0))
            side.paste(y, (x.width, 0))
            dim = Image.blend(x, Image.new("RGB", x.size, "white"), 0.7)
            dim.paste((220, 0, 0), (0, 0), m)
            side.paste(dim, (x.width * 2, 0))
            side.save(os.path.join(a.out, "side_%s.png" % n))
    if a.check_seam:
        g = seam_gaps(Image.open(os.path.join(a.new, "seam.png")).convert("RGB"))
        print("이음매", "틈 있음 x=%s" % g if g else "ok")
        bad |= bool(g)
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()

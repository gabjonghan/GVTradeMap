# -*- coding: utf-8 -*-
"""항해 기록(temp\\sail_log.txt)에서 변침할 때 잃은 시간을 잰다.

쓰는 법:
    python tools/analyze_sail_log.py <교역MAP 폴더>\\temp\\sail_log.txt

앱은 게임 화면에서 읽은 자리와 방향을 "시각(ms) x y 방향 일수"로 적는다(myship_info.write_sail_log).
방향이 MIN_TURN 도 넘게 바뀐 곳을 변침으로 보고,
    잃은 시간 = 변침 앞뒤 구간에 걸린 시간 - (변침 전 거리 / 변침 전 속도 + 변침 후 거리 / 변침 후 속도)
로 잰다. 속도는 변침 앞·뒤 STEADY 초 동안 곧게 간 구간의 평균이다(바람을 받는 각도가 달라져 앞뒤 속도가 다르다).
거리는 측량 좌표 그대로다. 결과는 각도 구간별 평균과 낱낱의 변침이다.

화면 인식 간격이 1초면 한 번의 측정 오차가 1초쯤이라 여러 번 모아 평균을 봐야 한다.
설정 창의 인식 간격을 짧게 두면 더 정확하다.
"""
import io
import math
import sys

MIN_TURN = 8        # 이 각도(도) 넘게 바뀌면 변침
STEADY = 8.0        # 앞뒤 속도를 재는 구간(초)
WINDOW = 25.0       # 변침 뒤에 손실을 보는 구간(초)
GAP = 5.0           # 기록이 이만큼(초) 끊기면 다른 항해
W = 16384


def load(path):
    runs, cur, last = [], [], None
    for line in io.open(path, encoding="utf-8", errors="replace"):
        c = line.split("\t")
        if len(c) < 4:
            continue
        try:
            t, x, y, a = int(c[0]) / 1000.0, int(c[1]), int(c[2]), float(c[3])
        except ValueError:
            continue
        if last is not None and (t - last > GAP or t < last):
            if len(cur) > 10:
                runs.append(cur)
            cur = []
        cur.append((t, x, y, a))
        last = t
    if len(cur) > 10:
        runs.append(cur)
    return runs


def dist(p, q):
    dx = q[1] - p[1]
    if dx > W / 2:
        dx -= W
    if dx < -W / 2:
        dx += W
    return math.hypot(dx, q[2] - p[2])


def adiff(a, b):
    d = (b - a + 180) % 360 - 180
    return d


def path_len(run, i, j):
    return sum(dist(run[k], run[k + 1]) for k in range(i, j))


def index_at(run, t, lo):
    while lo < len(run) - 1 and run[lo][0] < t:
        lo += 1
    return lo


def analyze(run):
    out = []
    i = 1
    n = len(run)
    while i < n:
        if run[i][3] < 0 or run[i - 1][3] < 0 or abs(adiff(run[i - 1][3], run[i][3])) < 1:
            i += 1
            continue
        # 방향이 바뀌기 시작한 곳. 다 돌 때까지 따라간다
        s = i - 1
        e = i
        while e + 1 < n and run[e + 1][3] >= 0 and abs(adiff(run[e][3], run[e + 1][3])) >= 1 and run[e + 1][0] - run[s][0] < 20:
            e += 1
        ang = adiff(run[s][3], run[e][3])
        i = e + 1
        if abs(ang) < MIN_TURN:
            continue
        t0, t1 = run[s][0], run[e][0]
        a = index_at(run, t0 - STEADY, 0)
        b = index_at(run, t1 + WINDOW, e)
        c = index_at(run, t1 + WINDOW - STEADY, e)
        if run[s][0] - run[a][0] < STEADY * 0.7 or run[b][0] - t1 < WINDOW * 0.9:
            continue
        # 앞뒤 구간에서 방향이 또 바뀌었으면 버린다
        if any(abs(adiff(run[k][3], run[s][3])) > 2 for k in range(a, s + 1)):
            continue
        if any(abs(adiff(run[k][3], run[e][3])) > 2 for k in range(e, b + 1)):
            continue
        v0 = path_len(run, a, s) / (run[s][0] - run[a][0])
        v1 = path_len(run, c, b) / (run[b][0] - run[c][0])
        if v0 < 1 or v1 < 1:
            continue
        m = (s + e) // 2
        need = path_len(run, s, m) / v0 + path_len(run, m, b) / v1
        loss = (run[b][0] - t0) - need
        out.append((abs(ang), loss, v0, v1, t1 - t0, run[s][1], run[s][2]))
    return out


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return
    runs = load(sys.argv[1])
    turns = []
    for r in runs:
        turns += analyze(r)
    lines = ["항해 %d 번, 변침 %d 번" % (len(runs), len(turns)), "", "각도\t횟수\t잃은 시간 평균(초)\t가운데값(초)"]
    for lo, hi in ((8, 20), (20, 45), (45, 90), (90, 135), (135, 181)):
        g = sorted(t[1] for t in turns if lo <= t[0] < hi)
        if g:
            lines.append("%d~%d도\t%d\t%.1f\t%.1f" % (lo, hi, len(g), sum(g) / len(g), g[len(g) // 2]))
    lines += ["", "각도\t잃은 시간(초)\t앞 속도\t뒤 속도\t도는 데 걸린 시간(초)\t자리"]
    for t in turns:
        lines.append("%.0f\t%.1f\t%.2f\t%.2f\t%.1f\t%d,%d" % t)
    sys.stdout.buffer.write(("\n".join(lines) + "\n").encode("utf-8"))


if __name__ == "__main__":
    main()

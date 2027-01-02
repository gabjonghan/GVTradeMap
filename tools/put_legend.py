# -*- coding: utf-8 -*-
"""database/ 의 XML 파일 머리에 칸 이름(영문)의 한글 뜻을 주석으로 넣는다

    python tools/put_legend.py

뜻은 tools/dblayout.py 의 LEGENDS 에 있다. 몇 번 돌려도 같다. 파일의 BOM 과 줄바꿈은 그대로 둔다.
dblayout.write 로 쓰는 도구는 저절로 넣는다. 그 밖의 방법으로 쓴 파일이 있을 때 돌린다.
"""
import io
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout


def apply(path):
    raw = io.open(path, encoding="utf-8", newline="").read()
    crlf = "\r\n" in raw
    new = dblayout.put_legend(raw.replace("\r\n", "\n"), path)
    if crlf:
        new = new.replace("\n", "\r\n")
    if new != raw:
        with io.open(path, "w", encoding="utf-8", newline="") as f:
            f.write(new)
    return new != raw


def main():
    n = 0
    for d, _, fs in os.walk(dblayout.DB):
        for f in sorted(fs):
            if f.lower().endswith(".xml") and apply(os.path.join(d, f)):
                n += 1
                print(os.path.relpath(os.path.join(d, f), dblayout.DB))
    print("고친 파일 %d 개" % n)
    return 0


if __name__ == "__main__":
    sys.exit(main())

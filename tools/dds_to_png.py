# 아이콘 그림(dds)을 그리기 계층이 읽는 png 로 바꾼다(Pillow 필요).
# usage: python tools/dds_to_png.py <입력.dds> <출력.png>
import sys
from PIL import Image

im = Image.open(sys.argv[1]).convert("RGBA")
im.save(sys.argv[2], optimize=True)
assert Image.open(sys.argv[2]).convert("RGBA").tobytes() == im.tobytes()
print(sys.argv[2], im.size)

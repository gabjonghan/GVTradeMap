# tools/deps.json 에 고정한 NuGet 패키지를 받아 필요한 파일만 tools/_deps 에 둔다.
#   python tools/fetch_deps.py            내려받고 SHA256 을 확인한다. 다르면 종료 코드 1
#   python tools/fetch_deps.py --print-hash   버전을 바꿀 때 새 SHA256 을 출력한다(파일은 만들지 않는다)
# 결과: tools/_deps/*.dll (exe 옆에 그대로 두면 되는 관리·네이티브 DLL)
import concurrent.futures, hashlib, io, json, os, shutil, sys, urllib.request, zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "_deps")


def download(p):
    i = p["id"].lower()
    url = "https://api.nuget.org/v3-flatcontainer/%s/%s/%s.%s.nupkg" % (i, p["version"], i, p["version"])
    with urllib.request.urlopen(url, timeout=120) as r:
        return p, r.read()


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    with open(os.path.join(HERE, "deps.json"), encoding="utf-8") as f:
        packages = json.load(f)["packages"]
    # 이미 같은 목록으로 받아 두었으면 다시 받지 않는다
    stamp = os.path.join(OUT, "stamp.json")
    print_hash = "--print-hash" in sys.argv
    if not print_hash and os.path.exists(stamp):
        with open(stamp, encoding="utf-8") as f:
            if json.load(f) == packages and all(os.path.exists(os.path.join(OUT, os.path.basename(x))) for p in packages for x in p["files"]):
                print("이미 받음")
                return 0
    files, bad = {}, False
    with concurrent.futures.ThreadPoolExecutor(4) as ex:
        for p, data in ex.map(download, packages):
            h = hashlib.sha256(data).hexdigest()
            if print_hash:
                print(p["id"], p["version"], h)
                continue
            if h != p["sha256"]:
                print("SHA256 이 다름:", p["id"], p["version"], h)
                bad = True
                continue
            with zipfile.ZipFile(io.BytesIO(data)) as z:
                for x in p["files"]:
                    files[os.path.basename(x)] = z.read(x)
            print(p["id"], p["version"], "ok")
    if bad:
        return 1
    if not print_hash:
        # 모두 확인된 뒤에만 바꿔 놓는다
        shutil.rmtree(OUT, ignore_errors=True)
        os.makedirs(OUT)
        for n, b in files.items():
            with open(os.path.join(OUT, n), "wb") as f:
                f.write(b)
        with open(stamp, "w", encoding="utf-8") as f:
            json.dump(packages, f)
    return 0


if __name__ == "__main__":
    sys.exit(main())

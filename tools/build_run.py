import glob, os, re, shutil, subprocess, sys
# VS/SDK 없이 리소스까지 묶어 실행 가능한 앱을 만든다. csproj 와 같은 exe + DLL 구성이다.
# usage: python tools/build_run.py <출력 폴더>   (출력 폴더의 gvtrademap_cs.exe 를 그 폴더를 작업 폴더로 실행)
#        python tools/build_run.py <출력 폴더> --tests   (라이브러리와 tests/render_tests 만 빌드해 실행. 종료 코드 = 실패 수)
#        python tools/build_run.py <출력 폴더> --release   (배포본. 최적화하고, csproj 가 복사하는 파일만 넣어 <출력 폴더>.zip 도 만든다. 출력 폴더는 없거나 비어 있어야 한다)
R = os.path.dirname(os.path.dirname(os.path.abspath(__file__))).replace("\\", "/")
O = os.path.abspath(sys.argv[1]).replace("\\", "/")
TESTS = "--tests" in sys.argv
RELEASE = "--release" in sys.argv
OBJ = O + (".obj" if RELEASE else "/obj")      # 배포본에는 중간 파일이 섞이지 않게 한다
if RELEASE:
    assert not os.path.exists(O) or not os.listdir(O), "출력 폴더가 비어 있지 않습니다: " + O
    os.makedirs(O, exist_ok=True)
os.makedirs(OBJ, exist_ok=True)
FW = "C:/Windows/Microsoft.NET/Framework/v4.0.30319/"
DEPS = R + "/tools/_deps"        # fetch_deps.py 가 받아 둔 SkiaSharp 등
assert os.path.exists(DEPS + "/SkiaSharp.dll"), "먼저 python tools/fetch_deps.py 를 실행하세요"
CSC = glob.glob("C:/Program Files/dotnet/sdk/*/Roslyn/bincore/csc.dll")[0]
BASE = ["-nologo", "-nostdlib+", "-noconfig", "-langversion:7.3", "-platform:x86"]


def run(args):
    r = subprocess.run(["dotnet", "exec", CSC] + args, capture_output=True)
    out = r.stdout.decode("utf-8", "replace")
    errs = [l for l in out.splitlines() if ": error" in l]
    return r.returncode, errs


# resx -> resources 변환기
tool = OBJ + "/resx.cs"
open(tool, "w", encoding="utf-8").write(r'''
using System;using System.Collections;using System.Resources;using System.IO;
class T{static int Main(string[] a){
 Directory.SetCurrentDirectory(Path.GetDirectoryName(a[0]));
 using(ResXResourceReader r=new ResXResourceReader(a[0])){ using(ResourceWriter w=new ResourceWriter(a[1])){
  foreach(DictionaryEntry e in r) w.AddResource((string)e.Key,e.Value); w.Generate(); }}
 return 0;}}
''')
rc, e = run(BASE + ["-target:exe", "-out:" + OBJ + "/resx.exe"] + ["-r:" + FW + x + ".dll" for x in ("mscorlib", "System", "System.Windows.Forms", "System.Drawing")] + [tool])
assert rc == 0, e
open(OBJ + "/resx.exe.config", "w").write('<configuration><startup><supportedRuntime version="v4.0"/></startup></configuration>')


def class_of(cs):
    t = open(cs, encoding="utf-8-sig", errors="replace").read()
    ns = re.search(r"namespace\s+([\w.]+)", t).group(1)
    c = re.search(r"class\s+(\w+)", t).group(1)
    return ns + "." + c


P = ["library_cs/utility/utility", "library_cs/PanelManager/PanelManager", "library_cs/net/net", "library_cs/gvo_base/gvo_base", "library_cs/directx/directx", "library_cs/gvo_net_base/gvo_net_base", "gvtrademap_cs/gvtrademap_cs"]
built = []
for f in glob.glob(DEPS + "/*.dll"):
    if not RELEASE:
        shutil.copy(f, O)
if TESTS:
    P = P[:-1]
for p in P:
    cs = R + "/" + p + ".csproj"
    d = os.path.dirname(cs)
    t = open(cs, encoding="utf-8-sig").read()
    root = re.search(r"<RootNamespace>(.*?)</RootNamespace>", t).group(1)
    asm = re.search(r"<AssemblyName>(.*?)</AssemblyName>", t).group(1)
    src = [os.path.join(d, s.replace("\\", "/")) for s in re.findall(r'<Compile Include="([^"]+)"', t)]
    refs = ["mscorlib"] + [r.split(",")[0] for r in re.findall(r'<Reference Include="([^"]+)"', t)]
    a = BASE + (["-define:TRACE", "-optimize+"] if RELEASE else ["-define:DEBUG;TRACE", "-debug+"]) + ["-unsafe+", "-nowarn:CS1701,CS1702,CS0618,CS0612,CS0219,CS0168,CS0162,CS0169,CS0414,CS0649,CS0108,CS0114,CS1591,CS0105"]
    is_exe = p.endswith("gvtrademap_cs")
    if is_exe:
        # MSBuild 가 넣어 주는 대상 프레임워크 표시. 없으면 런타임이 4.0 용 앱으로 보아
        # 모니터별 화면 배율(app.config 의 DpiAwareness) 같은 4.7 이후의 동작이 꺼진다
        ver = re.search(r"<TargetFrameworkVersion>v(.*?)</TargetFrameworkVersion>", t).group(1)
        tf = OBJ + "/_target_framework.cs"
        open(tf, "w", encoding="utf-8").write('[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v%s", FrameworkDisplayName = ".NET Framework %s")]\n' % (ver, ver))
        src.append(tf)
    a += ["-target:" + ("winexe" if is_exe else "library"), "-out:%s/%s.%s" % (O, asm, "exe" if is_exe else "dll")]
    if is_exe:
        for opt, tag in (("win32icon", "ApplicationIcon"), ("win32manifest", "ApplicationManifest")):
            a.append("-%s:%s/%s" % (opt, d, re.search("<%s>(.*?)</%s>" % (tag, tag), t).group(1).replace("\\", "/")))
    for r in refs:
        if os.path.exists("%s/%s.dll" % (DEPS, r)):
            a.append("-r:%s/%s.dll" % (DEPS, r))
        else:
            a.append("-r:%s%s.dll" % (FW, r))
    a += ["-r:" + b for b in built]
    for m in re.finditer(r'<EmbeddedResource Include="([^"]+)"\s*(/>|>(.*?)</EmbeddedResource>)', t, re.S):
        inc, body = m.group(1), m.group(3) or ""
        path = os.path.join(d, inc.replace("\\", "/")).replace("\\", "/")
        if inc.endswith(".resx"):
            dep = re.search(r"<DependentUpon>(.*?)</DependentUpon>", body)
            cs_file = path[:-5] + ".cs"
            if os.path.exists(cs_file) and not path.endswith("Resources.resx"):
                name = class_of(cs_file) + ".resources"
            else:
                name = root + "." + inc[:-5].replace("\\", ".") + ".resources"
            res = OBJ + "/" + name
            r = subprocess.run([OBJ + "/resx.exe", os.path.abspath(path), os.path.abspath(res)], capture_output=True)
            assert r.returncode == 0, (path, r.stderr[:400])
            a.append("-resource:%s,%s" % (res, name))
        else:
            a.append("-resource:%s,%s.%s" % (path, root, inc.replace("\\", ".")))
    a += src
    rsp = OBJ + "/" + asm + ".rsp"
    open(rsp, "w", encoding="utf-8").write("\n".join('"%s"' % x if " " in x else x for x in a))
    rc, errs = run(["@" + rsp])
    print(asm, "exit", rc, "errors", len(errs))
    for l in errs[:8]:
        print("  ", l[:200].encode("ascii", "backslashreplace").decode())
    if rc:
        sys.exit(1)
    if not is_exe:
        built.append("%s/%s.dll" % (O, asm))

if TESTS:
    src = sorted(glob.glob(R + "/tests/render_tests/*.cs"))
    a = BASE + ["-define:DEBUG;TRACE", "-target:exe", "-out:" + O + "/render_tests.exe"]
    a += ["-r:" + FW + x + ".dll" for x in ("mscorlib", "System", "System.Core", "System.Drawing", "System.Windows.Forms")] + ["-r:" + b for b in built] + src
    rc, errs = run(a)
    print("render_tests exit", rc, "errors", len(errs))
    for l in errs[:8]:
        print("  ", l[:200].encode("ascii", "backslashreplace").decode())
    if rc:
        sys.exit(1)
    shutil.copy(R + "/gvtrademap_cs/app.config", O + "/render_tests.exe.config")
    sys.exit(subprocess.run([O + "/render_tests.exe"], cwd=O).returncode)

G = R + "/gvtrademap_cs"
shutil.copy(G + "/app.config", O + "/gvtrademap_cs.exe.config")
if RELEASE:
    # 정식 빌드와 같은 파일만 넣는다. 빠진 파일이 있으면 csproj 의 CopyToOutputDirectory 를 고친다
    for m in re.finditer(r'<(None|Content) Include="([^"]+)">(.*?)</\1>', t, re.S):
        if "<CopyToOutputDirectory>" not in m.group(3):
            continue
        for inc in m.group(2).replace("\\", "/").split(";"):
            found = glob.glob(G + "/" + inc)
            assert found, "csproj 에 있는 파일이 없습니다: " + inc
            for f in found:
                dst = O + "/" + (os.path.basename(f) if "<Link>" in m.group(3) else os.path.relpath(f, G))
                os.makedirs(os.path.dirname(dst), exist_ok=True)
                shutil.copy(f, dst)
    shutil.rmtree(OBJ)
    print(shutil.make_archive(O, "zip", O))
else:
    for sub in ("database", "map", "font"):
        shutil.copytree(G + "/" + sub, O + "/" + sub, dirs_exist_ok=True)
    for sub in ("temp", "memo", "SS"):
        os.makedirs(O + "/" + sub, exist_ok=True)
print("ok")

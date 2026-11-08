# Managed DirectX 1.1 → SkiaSharp 교체 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 지도·아이콘·글자·자체 창을 그리는 그래픽 계층을 Managed DirectX(MDX) 1.1에서 SkiaSharp로 바꾸고, 앱을 .NET Framework 4.8로 올린다. 화면과 조작은 지금과 같게 유지한다.

**Architecture:** `library_cs/directx` 의 공개 API 모양(`d3d_device`, `d3d_sprite`, `d3d_systemfont`, `d3d_sprite_rects`, `line`)을 유지한 채 속을 SkiaSharp로 다시 구현한다. 그 전에 앱 쪽에서 MDX 타입을 직접 만지는 6개 파일을 이 API 뒤로 옮겨, 교체 시점에 앱 코드가 거의 바뀌지 않게 한다. 각 단계 끝에 같은 장면을 찍어 기준 화면과 비교한다.

**Tech Stack:** C# 6, WinForms, .NET Framework 4.8(x86), SkiaSharp + SkiaSharp.Views.WindowsForms(NuGet, net462 빌드), Python 3(빌드·검증 도구), Roslyn(dotnet SDK의 csc.dll).

**Spec:** 추천안 페이지 https://claude.ai/artifact/QmgRip8hoovoQaf4Hks2fG (2026-11-09 조사). 이 계획의 결정은 아래 Global Constraints에 옮겨 적었다.

## Global Constraints

- 대상 프레임워크: .NET Framework **4.8**, PlatformTarget **x86** 유지(캡처·마우스 훅 등 기존 네이티브 호출 때문).
- 그래픽: **SkiaSharp**만 쓴다. Direct3D, OpenGL, DirectX 런타임, D3DX에 의존하지 않는다. 처음엔 CPU 래스터(`SKControl`), 성능이 모자랄 때만 `SKGLControl`.
- 버전 고정: SkiaSharp·SkiaSharp.Views.WindowsForms는 Task 2에서 NuGet 최신 **안정판**(2주 이상 지난 것)으로 정하고 `tools/deps.json`에 정확한 버전과 SHA256을 적는다. 이후 바꾸지 않는다.
- 한글 글꼴: 기본 `Malgun Gothic`, 없으면 `SKFontManager.MatchCharacter`로 대체. 크기는 지금(MS UI Gothic 9pt/8pt)과 같은 픽셀 높이.
- 공개 API 이름 유지: `d3d_device`, `d3d_sprite.BeginDrawSprites/AddDrawSprites/AddDrawSpritesNC/EndDrawSprites`, `DrawFillRect/DrawLineRect/DrawLine/DrawText/DrawTextR/DrawTextC/MeasureText`, `d3d_sprite_rects.rect`. 앱 호출부는 Task 4에서 고친 6개 파일 말고는 손대지 않는다.
- 코드 서식: `.cs`는 UTF-8 BOM + CRLF + 탭, 주석 한국어, 필드 `m_`, 메서드 snake_case(주변 파일 스타일).
- 빌드: VS 없이 `python tools/build_run.py <출력>` 으로 실행 가능한 앱이 나와야 한다. ILMerge는 쓰지 않는다(네이티브 `libSkiaSharp.dll` 을 exe 옆에 둔다).
- 백그라운드 스레드에서 그래픽 리소스를 만들거나 그리지 않는다(지금 규칙 유지).
- 실제 마우스·키보드 입력으로 검증하지 않는다. 창 메시지(`PostMessage`)와 `PrintWindow`만 쓴다(`tools/smoke/pm.ps1`).

## Review Focus

1. **한글·기호 글자**: 장소명·품목명에 `★ ♂ ♀ · （ ）` 와 한자가 섞인다. 빈 네모(두부) 없이 그려져야 한다 → Task 5 `text_glyphs_have_coverage` 테스트.
2. **지도 좌우 순환 이음매**: X=16384↔0 경계에서 지도 타일·아이콘·이름이 끊기거나 겹치면 안 된다 → Task 1 장면 `seam`, Task 6 비교.
3. **고DPI(150%)**: 글자 크기와 클릭 판정 위치가 지금처럼 맞아야 한다 → Task 6 장면 `dpi150`(스크린 배율을 바꿀 수 없으면 `--dpi-scale 1.5` 시뮬레이션 인자로).
4. **창 크기 0·최소화·크기 변경**: 클라이언트 크기 0에서 그리기 호출이 와도 예외 없이 건너뛴다 → Task 5 `zero_size_surface_is_noop` 테스트.
5. **전체 지도 축소 상태 성능**: 모든 이름을 켠 최대 축소에서 프레임 시간 평균 16ms 이하 → Task 6 `perf` 측정(넘으면 `SKGLControl`로 바꾸는 Task 6 Step 7).

---

## 파일 구조

| 경로 | 책임 |
|---|---|
| `tools/smoke/pm.ps1` | 앱 창에 메시지 보내기·`PrintWindow` 캡처(지금 scratchpad의 것을 정리해 옮김) |
| `tools/smoke/scenes.ps1` | 고정 ini로 앱을 띄워 장면 6개를 찍는다 |
| `tools/smoke/compare.py` | 기준 화면과 새 화면의 차이(%)와 나란히 놓은 비교 이미지 |
| `tools/smoke/baseline/*.png` | MDX 기준 화면(Task 1에서 생성, 커밋) |
| `tools/deps.json`, `tools/fetch_deps.py` | NuGet 패키지 내려받기·SHA256 확인 |
| `tools/build_run.py` | .NET 4.8 참조, SkiaSharp 참조·네이티브 DLL 복사, `--tests` 빌드 |
| `tests/render_tests/*.cs` | 콘솔 테스트(프레임워크 없음, `check(cond, name)` 도우미). 오프스크린 SKSurface로 픽셀 검사 |
| `library_cs/utility/vecmath.cs` | `Vector2`, `Vector3`, `Matrix`(MDX와 같은 필드·연산자) |
| `library_cs/directx/gv_texture.cs` | 텍스처 핸들(MDX 구현: `Texture` 감쌈 → Skia 구현: `SKImage`/`SKBitmap`) |
| `library_cs/directx/*.cs` | 같은 공개 API, Task 5에서 속을 Skia로 |
| `gvtrademap_cs/app.config` | Task 2 동안 MDX를 CLR 4에서 돌리는 `useLegacyV2RuntimeActivationPolicy` (Task 7에서 제거) |

---

### Task 1: 기준 화면과 검증 도구

**Files:**
- Create: `tools/smoke/pm.ps1`, `tools/smoke/scenes.ps1`, `tools/smoke/compare.py`, `tools/smoke/scenes.ini`, `tools/smoke/baseline/*.png`
- Modify: `CLAUDE.md`(검증 방법 한 단락), `gvtrademap_cs/Program.cs`(실행 인자 `--perf-log <파일>`: 300프레임마다 `update_main_window()` 평균 ms를 한 줄씩 덧붙임)

**Interfaces:**
- Produces: `scenes.ps1 -App <exe 폴더> -Out <폴더>` → `<장면>.png` 6장(`world`, `lisbon_trade`, `lisbon_ships`, `seam`, `gameinfo`, `zoomout`)과 `perf.txt`(`zoomout` 장면에서 `--perf-log` 로 받은 마지막 값). `compare.py <기준> <새것> --out <폴더>` → 장면별 `diff%`와 `side_<장면>.png`, 기준 초과 시 종료 코드 1.

- [ ] **Step 1:** `scenes.ini` 작성: 지도 중심·배율·창 크기(1500×950)·표시 옵션을 고정한 `gvtrademap_cs.ini`. 스크립트가 실행 전에 출력 폴더에 복사한다.
- [ ] **Step 2:** `scenes.ps1` 작성: 앱 실행 → `MoveWindow` → 장면별로 `pm.ps1 left/drag/move` 와 `PrintWindow`. 리스본 선택은 게임 좌표 (15784, 3205)를 고정 배율에서 화면 좌표로 계산해 클릭한다.
- [ ] **Step 3:** 현재 MDX 빌드로 `scenes.ps1` 실행 → 6장 생성 확인. 같은 빌드로 두 번 찍어 `compare.py` 결과가 0.5% 이하인지 확인(재현성).
- [ ] **Step 4:** 기준 화면을 `tools/smoke/baseline/` 에 커밋. `compare.py` 기준값: 글꼴이 바뀌므로 `world`/`zoomout`은 8%, 나머지 12%(장면별 값은 스크립트 상단 표). 초과하면 사람이 `side_*.png`를 보고 판정한다.
- [ ] **Step 5: Commit** `git commit -m "그래픽 교체 검증용 장면 캡처·비교 도구와 MDX 기준 화면"`

### Task 2: .NET Framework 4.8로 올리기(MDX 유지)

**Files:**
- Modify: 7개 `*.csproj`(`TargetFrameworkVersion` v4.8), `tools/build_run.py`(참조 경로 `Framework\v4.0.30319`, `-langversion:7.3` 허용), `gvtrademap_cs/Program.cs`(필요 시)
- Create: `gvtrademap_cs/app.config`(`<startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8"/></startup>`), `tools/deps.json`, `tools/fetch_deps.py`

**Interfaces:**
- Produces: `python tools/fetch_deps.py` → `tools/_deps/<패키지>/<버전>/...` 풀기, SHA256 불일치 시 종료 코드 1. `build_run.py`가 출력 폴더에 `gvtrademap_cs_.exe.config` 를 복사.

- [ ] **Step 1:** `deps.json`에 SkiaSharp, SkiaSharp.NativeAssets.Win32, SkiaSharp.Views.WindowsForms, SkiaSharp.Views.Desktop.Common 의 버전·SHA256 기록(NuGet `https://api.nuget.org/v3-flatcontainer/<id>/<ver>/<id>.<ver>.nupkg`). net462 lib 폴더가 있는 버전만.
- [ ] **Step 2:** `fetch_deps.py` 실행 → 4개 패키지가 풀리고 `lib/net462/*.dll`, `runtimes/win-x86/native/libSkiaSharp.dll` 이 있는지 확인.
- [ ] **Step 3:** 프레임워크를 4.8로 바꾸고 빌드 → 오류 0. MDX는 레거시 활성화로 로드된다.
- [ ] **Step 4:** `scenes.ps1` → `compare.py baseline` 모든 장면 0.5% 이하(그리기 코드는 그대로이므로 같아야 함).
- [ ] **Step 5: Commit** `git commit -m ".NET Framework 4.8 로 올림(MDX 는 레거시 활성화로 유지), SkiaSharp 패키지 내려받기 도구"`

### Task 3: 자체 수학 타입

**Files:**
- Create: `library_cs/utility/vecmath.cs`, `tests/render_tests/vecmath_tests.cs`, `tests/render_tests/main.cs`
- Modify: `using Microsoft.DirectX;` 를 쓰는 약 36개 파일(앱·라이브러리). `library_cs/directx` 안에서 MDX API를 부르는 줄에만 변환(`dxconv.to_dx(v)`, `dxconv.from_dx(v)`, 새 파일 `library_cs/directx/dxconv.cs`, Task 7에서 삭제)

**Interfaces:**
- Produces: `namespace Utility` 의 `struct Vector2 { public float X, Y; }`, `struct Vector3 { public float X, Y, Z; }`, `struct Matrix`(사용처가 쓰는 멤버만: `Identity`, `Scaling`, `Translation`, `RotationZ`, `Multiply`, `*`). 연산자 `+ - *(float) /(float) ==`, 메서드 `Length()`, `LengthSq()`, `Normalize()`, `static Normalize`, `static Dot`, `TransformCoordinate`. 사용처에서 실제로 쓰는 멤버만 만든다(grep으로 목록화).
- `tests/render_tests` → `build_run.py --tests` 가 `render_tests.exe` 를 만들고 실행, 실패 수를 종료 코드로.

- [ ] **Step 1: 실패 테스트** `vecmath_tests.cs`: `check(new Vector2(3,4).Length() == 5f, "v2_length")`, `check(Vector2.Normalize(new Vector2(0,2)) == new Vector2(0,1), "v2_normalize")`, `check(new Vector3(1,2,3) + new Vector3(1,1,1) == new Vector3(2,3,4), "v3_add")`, `check(Vector2.Dot(new Vector2(1,0), new Vector2(0,1)) == 0, "v2_dot")`, 행렬 회전 90°로 (1,0)→(0,1) 오차 1e-5.
- [ ] **Step 2:** `build_run.py --tests` → 컴파일 실패(타입 없음) 확인.
- [ ] **Step 3:** `vecmath.cs` 구현 → 테스트 통과.
- [ ] **Step 4:** 앱·라이브러리의 `using Microsoft.DirectX;` 를 `using Utility;` 로 바꾸고 MDX 경계에 `dxconv` 삽입. 빌드 오류 0.
- [ ] **Step 5:** `scenes.ps1` + `compare.py` → 모든 장면 0.5% 이하.
- [ ] **Step 6: Commit** `git commit -m "Vector2/Vector3/Matrix 를 자체 타입으로 바꿔 MDX 의존을 그리기 계층으로 한정"`

### Task 4: 앱의 직접 D3D 사용을 그리기 API 뒤로(아직 MDX)

**Files:**
- Create: `library_cs/directx/gv_texture.cs`
- Modify: `library_cs/directx/d3d_device.cs`, `d3d_sprite.cs`, `gvtrademap_cs/loop_x_image.cs`, `gvtrademap_cs/sprite_rects/nameTexture.cs`, `gvtrademap_cs/draw_infonames.cs`, `gvtrademap_cs/spot.cs`, `gvtrademap_cs/gvo/gvo_capture.cs`, `gvtrademap_cs/form/gvtrademap_cs_form.cs`, `gvtrademap_cs/myship_info.cs`

**Interfaces:**
- Produces(모두 `d3d_device` 메서드, MDX로 구현):
  - `gv_texture CreateTexture(int w, int h, gv_pixel_format fmt)`; `void UpdateTexture(gv_texture t, ushort[] pixels, int stride)`(R5G6B5·A1R5G5B5 지도 타일·마스크용); `gv_texture LoadTexture(string path)`; `void DrawTexture(gv_texture t, Vector3 pos, Vector2 size, int color)`
  - `gv_texture CreateRenderTexture(int w, int h)`; `void BeginRenderTo(gv_texture t)`; `void EndRenderTo()`(지도 병합·이름 텍스처용)
  - `void DrawSpriteBatchGlobal(gv_texture t, gv_sprite_batch batch, Vector2 map_offset, float map_scale, Vector2 global_scale)`: 지금 `draw_infonames`가 Effect `SpriteWithGlobalParams`로 그리는 미리 만든 아이콘·이름 묶음. `gv_sprite_batch`는 `(Vector2 global_pos, d3d_sprite_rects.rect rect, int color, float angle, Vector2 scale)` 목록.
  - `void SetDepthTest(bool enable)`: `RenderState.ZBufferEnable` 대체.
- 이 Task가 끝나면 `gvtrademap_cs/` 안에서 `Microsoft.DirectX` 문자열 검색 결과가 0이어야 한다.

- [ ] **Step 1:** 위 메서드를 `d3d_device`에 MDX로 추가(기존 코드를 옮기는 것).
- [ ] **Step 2:** 9개 앱 파일을 새 메서드로 바꿈. `effect == null` 폴백 경로는 `DrawSpriteBatchGlobal` 안의 CPU 변환 경로로 유지.
- [ ] **Step 3:** `grep -rn "Microsoft.DirectX\|RenderState\|\.device\.device" gvtrademap_cs --include=*.cs` → 0건.
- [ ] **Step 4:** `scenes.ps1` + `compare.py` → 모든 장면 0.5% 이하.
- [ ] **Step 5: Commit** `git commit -m "앱의 직접 Direct3D 사용을 d3d_device 그리기 API 뒤로 옮김"`

### Task 5: SkiaSharp 구현(그리기 계층 속 바꾸기)

**Files:**
- Modify: `library_cs/directx/d3d_device.cs`, `d3d_base_device.cs`, `d3d_sprite.cs`, `d3d_systemfont.cs`, `d3d_textured_font.cs`, `d3d_sprite_rect.cs`, `d3d_point.cs`, `gv_texture.cs`, `directx.csproj`
- Delete: `d3d_writable_vb.cs`, `d3d_utility.cs`, `fx/sprite.fx`, `fx/sprite.fxo`, `fx/fxc_cnv.bat`, `dxconv.cs`
- Create: `tests/render_tests/skia_device_tests.cs`

**Interfaces:**
- Consumes: Task 4의 `d3d_device` API 전부(이름·인자 그대로).
- Produces: `d3d_device(Control host)` 는 `SKControl` 을 호스트 폼에 채워 넣고, `Begin()`이 프레임용 `SKCanvas`를 연다. `Present()`는 `Invalidate()` 후 다음 `PaintSurface`에서 그린 내용을 화면에 낸다(그리기 명령은 프레임 동안 `SKPicture`로 기록). 테스트용 `d3d_device.CreateOffscreen(int w, int h)` 와 `SKBitmap Snapshot()`.
- 글자: `SKFont`(Malgun Gothic, 지금 픽셀 높이 12/11px), `DrawTextR/C`는 `SKFont.MeasureText` 로 정렬. `nameTexture`의 글자 캐시는 `SKImage` 아틀라스로.
- 스프라이트 색 곱셈: `SKPaint.ColorFilter = SKColorFilter.CreateBlendMode(color, SKBlendMode.Modulate)`, 회전·확대는 `canvas.Save/RotateRadians/Scale/Restore`.
- 선 점선: `SKPathEffect.CreateDash`.

- [ ] **Step 1: 실패 테스트** `skia_device_tests.cs`(오프스크린 64×64):
  - `fill_rect_sets_pixels`: `DrawFillRect((8,8),(16,16), 0xFFFF0000)` 뒤 (10,10) 픽셀이 빨강, (40,40)은 지운 색.
  - `sprite_draws_atlas_rect`: 4×4 초록 영역이 있는 아틀라스에서 `AddDrawSpritesNC` 로 (20,20)에 그리면 (21,21)이 초록.
  - `sprite_color_modulates`: 흰 아틀라스 + 색 0x80FF0000 → 해당 픽셀 R>200, G<30, 알파 약 128.
  - `text_glyphs_have_coverage`: `"리스본★♂♀·漢"` 의 글자마다 `MeasureText` 폭>0, 그린 영역의 불투명 픽셀 수가 글자당 8 이상(두부 방지).
  - `zero_size_surface_is_noop`: `CreateOffscreen(0,0)` 에서 모든 Draw 호출이 예외 없이 반환.
  - `render_texture_roundtrip`: `BeginRenderTo(t)` → 채우기 → `EndRenderTo()` → `DrawTexture(t)` 결과 픽셀 일치.
- [ ] **Step 2:** `build_run.py --tests` → 위 6개 실패 확인.
- [ ] **Step 3:** 디바이스·텍스처·사각형·선 구현 → `fill_rect`, `render_texture`, `zero_size` 통과.
- [ ] **Step 4:** 스프라이트 배처 구현(`Begin/Add/End`, `DrawSpriteBatchGlobal`) → `sprite_*` 통과.
- [ ] **Step 5:** 글꼴·텍스트·`nameTexture` 아틀라스 구현 → `text_glyphs_have_coverage` 통과.
- [ ] **Step 6:** 아이콘 아틀라스 `map/gv_pics20.dds` → `map/gv_pics20.png` 변환 스크립트 `tools/dds_to_png.py`(Pillow DXT1 읽기) 실행, `def.ICONSIMAGE_FULLNAME` 을 png로. 아이콘 칸 규칙(CLAUDE.md)도 png 기준으로 고침.
- [ ] **Step 7: Commit** `git commit -m "그리기 계층을 SkiaSharp 로 다시 구현"`

### Task 6: 앱 연결과 화면 검증

**Files:**
- Modify: `gvtrademap_cs/Program.cs`(60fps 루프에서 `Begin/Present` 호출 방식), `gvtrademap_cs/form/gvtrademap_cs_form.cs`(디바이스 생성 인자), `gvtrademap_cs/form/assembly_load_error_form.cs` 사용부(MDX 로드 확인 제거), `gvtrademap_cs/gvtrademap_cs.csproj`(MDX 참조 제거, SkiaSharp 참조), `tools/build_run.py`(MDX 참조 제거, `libSkiaSharp.dll` 복사)

- [ ] **Step 1:** MDX 참조를 모두 없애고 빌드 → 오류 0, `grep -rn "Microsoft.DirectX" --include=*.cs --include=*.csproj .` → 0건.
- [ ] **Step 2:** 앱 실행 → 지도·아이콘·이름·자체 창이 뜨는지 `scenes.ps1` 로 6장 생성.
- [ ] **Step 3:** `compare.py baseline` → 장면별 기준값 이하. 넘는 장면은 `side_*.png` 를 사람이 보고 차이가 글꼴 렌더링뿐인지 판정, 결과를 PR 설명에 이미지로 첨부.
- [ ] **Step 4:** `seam` 장면에서 X 경계 좌우 40px 안에 타일 틈(배경색 줄)이 없는지 `compare.py --check-seam` 로 확인.
- [ ] **Step 5:** `dpi150` 장면(시스템 배율 150% 또는 `--dpi-scale 1.5`) 캡처, 도시 창 탭 클릭 위치가 탭 글자와 맞는지 확인(메시지로 탭 클릭 → 선택된 쪽 이름이 바뀌는지).
- [ ] **Step 6:** `perf.txt` → `zoomout` 장면 평균 16ms 이하.
- [ ] **Step 7(조건부):** 16ms를 넘으면 호스트를 `SKGLControl` 로 바꾸고 Step 6 재측정. 그래도 넘으면 이름·아이콘 묶음을 `SKPicture` 캐시로 만들어 재측정하고 결과를 기록.
- [ ] **Step 8: Commit** `git commit -m "앱을 SkiaSharp 그리기 계층에 연결하고 MDX 참조 제거"`

### Task 7: 정리와 배포

**Files:**
- Delete: `gvtrademap_cs/app.config` 의 레거시 활성화 줄, `gvtrademap_cs/form/assembly_load_error_form*`(사용처 없으면), ILMerge 포스트빌드
- Modify: `CLAUDE.md`(빌드·그래픽·아이콘 칸·검증 절차), `gvtrademap_cs/README.txt`, `def.cs`(`VERSION`, `WINDOW_TITLE`), `version.dat`

- [ ] **Step 1:** 레거시 활성화와 ILMerge 제거 → 빌드·`render_tests` 통과·`scenes.ps1` 비교 통과.
- [ ] **Step 2:** 깨끗한 Windows(DirectX End-User Runtime 미설치) 가정 확인: 출력 폴더에 `d3dx9`·MDX DLL이 없고, 실행에 필요한 것이 exe·관리 DLL·`libSkiaSharp.dll`·데이터 폴더뿐인지 목록으로 확인.
- [ ] **Step 3:** 문서 갱신, 버전 올림(`def.VERSION` 다음 번호, `version.dat` 1행 같게, 2행에 "그래픽 엔진을 SkiaSharp로 교체, DirectX 런타임 설치 불필요").
- [ ] **Step 4: Commit** `git commit -m "MDX 잔재 정리, 문서·버전 갱신"` 후 `kr-feature-port`(또는 머지 후 master) 대상 PR 생성.

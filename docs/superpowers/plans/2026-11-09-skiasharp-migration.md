# Managed DirectX 1.1 → SkiaSharp 교체 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 지도·아이콘·글자·자체 창을 그리는 그래픽 계층을 Managed DirectX(MDX) 1.1에서 SkiaSharp로 바꾸고, 앱을 .NET Framework 4.8로 올린다. 화면과 조작은 지금과 같게 유지한다.

**Architecture:** `library_cs/directx` 의 공개 API 모양(`d3d_device`, `d3d_sprite`, `d3d_systemfont`, `d3d_sprite_rects`, `line`)을 유지한 채 속을 SkiaSharp로 다시 구현한다. 그 전에 앱 쪽에서 MDX 타입을 직접 만지는 6개 파일을 이 API 뒤로 옮겨, 교체 시점에 앱 코드가 거의 바뀌지 않게 한다. 각 단계 끝에 같은 장면을 찍어 기준 화면과 비교한다.

**Tech Stack:** C# 7.3, WinForms, .NET Framework 4.8(x86), SkiaSharp 4.159.0(NuGet, net48 빌드), Python 3(빌드·검증 도구), Roslyn(dotnet SDK의 csc.dll).

**Spec:** 추천안 페이지 https://claude.ai/artifact/QmgRip8hoovoQaf4Hks2fG (2026-11-09 조사). 이 계획의 결정은 아래 Global Constraints에 옮겨 적었다.

## Global Constraints

- 대상 프레임워크: .NET Framework **4.8**, PlatformTarget **x86** 유지(캡처·마우스 훅 등 기존 네이티브 호출 때문).
- 그래픽: **SkiaSharp**만 쓴다. Direct3D, OpenGL, DirectX 런타임, D3DX에 의존하지 않는다. 처음엔 CPU 래스터(`SKSurface`), 성능이 모자랄 때만 `SKGLControl`.
- 버전 고정: SkiaSharp 4.159.0. `tools/deps.json`에 버전과 SHA256이 있다. 이 작업 동안 바꾸지 않는다.
- 한글 글꼴: 기본 `Malgun Gothic`, 없으면 `SKFontManager.MatchCharacter`로 대체. 크기는 지금(MS UI Gothic 9pt/8pt)과 같은 픽셀 높이.
- 공개 API 이름 유지: `d3d_device`, `d3d_sprite.BeginDrawSprites/AddDrawSprites/AddDrawSpritesNC/EndDrawSprites`, `DrawFillRect/DrawLineRect/DrawLine/DrawText/DrawTextR/DrawTextC/MeasureText`, `d3d_sprite_rects.rect`. 앱 호출부는 Task 4에서 고친 6개 파일 말고는 손대지 않는다.
- 코드 서식: `.cs`는 UTF-8 BOM + CRLF + 탭, 주석 한국어, 필드 `m_`, 메서드 snake_case(주변 파일 스타일).
- 빌드: VS 없이 `python tools/build_run.py <출력>` 으로 실행 가능한 앱이 나와야 한다. ILMerge는 쓰지 않는다(네이티브 `libSkiaSharp.dll` 을 exe 옆에 둔다).
- 백그라운드 스레드에서 그래픽 리소스를 만들거나 그리지 않는다(지금 규칙 유지).
- 실제 마우스·키보드 입력으로 검증하지 않는다. 창 메시지(`PostMessage`)와 `PrintWindow`만 쓴다(`tools/smoke/scenes.ps1`).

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

### Task 1: 기준 화면과 검증 도구 (완료, 2026-12-20)

**Files:**
- Create: `tools/smoke/scenes.ps1`, `tools/smoke/compare.py`, `tools/smoke/baseline/*`, `library_cs/utility/smoke_option.cs`
- Modify: `gvtrademap_cs/Program.cs`, `gvtrademap_cs/form/gvtrademap_cs_form.cs`, `library_cs/directx/d3d_device.cs`(`GetClientMousePosition`), `library_cs/gvo_base/gvo_season.cs`, `CLAUDE.md`

**Interfaces:**
- `scenes.ps1 -App <exe 폴더> -Out <폴더> [-Only 장면,...] [-NoPerf]` → 장면 6장(`world`, `lisbon_trade`, `lisbon_ships`, `seam`, `gameinfo`, `zoomout`)과 `perf.txt`(`frame_ms <값>`).
- `compare.py <기준> <새것> [--out 폴더] [--strict] [--check-seam]` → 기준 초과 시 종료 코드 1. `--strict` 는 모든 장면 0.01%.
- 앱 인자 `--perf-log <파일>`(로딩 뒤 `ready`, 이후 300프레임마다 `frame_ms`), `--fixed-time <시각>`, `--ignore-mouse`.

처음 계획과 달라진 점: 지도 위치·배율·선택 도시가 ini 에 저장되므로 지도를 끌거나 도시를 누르지 않고 장면마다 ini 를 써서 앱을 새로 띄운다(`pm.ps1`, `scenes.ini` 는 만들지 않음). 계절에 따른 풍향과 실제 마우스 위치가 화면을 바꾸므로 인자로 고정했다.

결과: 같은 빌드를 두 번 찍어 전 장면 0.000%. MDX 프레임 시간 1.39ms(`zoomout`). 기준 화면은 배율 150% 에서 찍었다.

- [x] 장면 캡처, 비교 도구, 재현성 확인, 기준 화면, 커밋

### Task 2: .NET Framework 4.8로 올리기(MDX 유지) (완료, 2026-12-20)

**Files:**
- Modify: 7개 `*.csproj`(v4.8), `gvtrademap_cs/app.config`(레거시 활성화), `tools/build_run.py`(CLR 4 참조, C# 7.3), `.gitignore`, `CLAUDE.md`
- Create: `tools/deps.json`, `tools/fetch_deps.py`

**Interfaces:**
- `python tools/fetch_deps.py` → `tools/_deps/*.dll`(관리 DLL 5개 + `libSkiaSharp.dll` x86). SHA256 이 다르면 종료 코드 1, 기존 폴더는 그대로 둔다.
- Task 5 에서 `build_run.py` 가 `tools/_deps/*.dll` 을 참조하고 출력 폴더에 복사한다.

처음 계획과 달라진 점: `SkiaSharp.Views.WindowsForms` 는 OpenTK 를 함께 요구해 받지 않는다. Task 5 는 `SKSurface` 로 그린 결과를 직접 폼에 옮긴다. GPU 방식이 필요해지면 그때 추가한다.

결과: 전 장면 0.000%, 프레임 시간 1.41ms. SkiaSharp 4.159.0 이 CLR 4 x86 에서 한글·기호·한자를 그리는 것을 확인했다. csproj 의 ILMerge 명령(`/targetplatform:v4`)은 VS 가 없어 실행해 보지 못했다.

- [x] 패키지 고정, 4.8 전환, 장면 비교, 대화상자 비교, 커밋

### Task 3: 자체 수학 타입 (완료, 2026-12-20)

**Files:**
- Create: `library_cs/utility/vecmath.cs`, `library_cs/directx/d3d_line.cs`, `tests/render_tests/main.cs`, `tests/render_tests/vecmath_tests.cs`, `tools/smoke/fake_game.ps1`
- Modify: `using Microsoft.DirectX;` 를 쓰던 36개 파일, `tools/build_run.py`(`--tests`), `tools/smoke/scenes.ps1`

**Interfaces:**
- `Utility.Vector2`, `Vector3`, `Matrix`(행 벡터 기준, MDX 와 같은 규칙).
- `directx.d3d_line`: `Width`, `Antialias`, `Pattern`, `PatternScale`, `Begin()`, `Draw(Vector2[], int|Color)`, `End()`. 앱이 MDX 로 벡터를 넘기던 곳은 선 그리기뿐이어서 `dxconv` 는 만들지 않았다.
- `python tools/build_run.py <출력> --tests` → 테스트 실행, 종료 코드 = 실패 수.
- 장면 추가: `routes`(항로·재해·위험 해역·메모·위도선), `ship`(가짜 게임 창 캡처), `spot`(장소 강조).

결과: 테스트 19개 통과. 무작위 20만 건에서 사칙연산은 MDX 와 비트까지 같고 행렬 변환 오차는 5e-6 이하. 9개 장면 0.000%.

- [x] 실패 테스트, 구현, 치환, MDX 대조, 장면 비교, 커밋

### Task 4: 앱의 직접 D3D 사용을 그리기 API 뒤로(아직 MDX) (완료, 2026-12-20)

**Files:**
- Create: `library_cs/directx/gv_texture.cs`, `gv_sprite_batch.cs`, `gv_font.cs`
- Modify: `library_cs/directx/` 의 `d3d_device.cs`, `d3d_base_device.cs`, `d3d_sprite.cs`, `d3d_sprite_rect.cs`, `d3d_systemfont.cs`, `d3d_textured_font.cs`, `d3d_line.cs`, `d3d_utility.cs`, 앱 파일 18개, `tools/smoke/scenes.ps1`

**Interfaces**(Task 5 는 이 이름과 인자를 그대로 구현한다):
- `d3d_device`
  - `bool is_created`, `event DeviceReset`
  - `gv_texture CreateTexture(UInt16[] pixels, int w, int h, gv_pixel_format format, bool is_render_target)`, `CreateTexture(UInt32[] pixels, int w, int h)`, `CreateRenderTexture(int w, int h, bool has_alpha)`
  - `BeginRenderTo(gv_texture, bool use_depth)` / `EndRenderTo()`(겹쳐 쓸 수 있다), `ClearTarget(Color)`, `UInt16[] ReadPixels(gv_texture)`(R5G6B5, 스크린샷용)
  - `SetDepthTest(bool)`, `SetAdditiveBlend(bool)`(장소 강조), `DrawTexture(gv_texture, Vector3 pos, Vector2 size[, int color])`
  - `gv_sprite_batch CreateSpriteBatch(int count)`, `gv_font CreateFont(string face, int height)`
- `gv_texture`: `size`, `Restore()`(덧그린 내용을 지우고 원본으로), `Dispose()`, `static SizePow2(Size)`
- `gv_sprite_batch`: `count`, `Set(int index, Vector2 pos, Vector2 offset, rect, float angle)`, `Dispose()`
- `gv_font`: `MeasureText(string)`, `DrawText(string, int x, int y, Color)`, `Dispose()`
- `sprites.DrawBatch(gv_texture, gv_sprite_batch, Vector2 map_offset, float map_scale, Vector2 global_scale, int count = -1)`. 쉐이더가 없을 때의 처리도 이 안에 있다.
- `Program.load_mdx`: 앱이 MDX 를 직접 참조하지 않게 되어 `directx.dll` 의 참조를 확인한다. Task 6 에서 지운다.

**바뀐 동작**(둘 다 이전 코드의 오류):
- "이름을 지도에 합성" 설정(`is_mixed_info_names`)을 켜면 이름과 아이콘이 모두 사라지던 것을 고쳤다. 합성 중에 이름 텍스쳐를 만들면 깊이 버퍼가 없어 예외가 났고, 그 예외가 삼켜졌다.
- 쉐이더를 쓸 수 없을 때 아이콘과 이름이 화면 배율을 무시하고 작게 그려지던 것이 쉐이더 화면과 같아졌다.

**장면 추가:** `screenshot`(항로 스크린샷 파일), `mixed`(이름 합성), `resize`(창 크기를 바꿔 장치를 다시 만든 뒤). 모두 12개.

결과: `mixed` 를 뺀 11개 장면과 대화상자 11장이 이전 빌드와 0.000%, 프레임 1.34ms(이전 1.32ms). `NOUSE_SHADER` 빌드는 쉐이더 화면과 0.002% 이하. csproj 와 MSBuild 는 이 머신에서 돌리지 못했다.

- [x] 메서드 추가, 앱 파일 치환, 검색 0건, 장면 비교, 커밋

### Task 5: SkiaSharp 구현(그리기 계층 속 바꾸기) (완료, 2026-12-20)

**계획과 달라진 점:**
- 글자는 `SKFont` 가 아니라 GDI 로 만든 농도 그림을 쓴다(`gv_font`, `gv_gdi`). 글꼴에 없는 글자를 Windows 가 이어 주고, 글꼴과 줄 바꿈이 기존과 같다.
- 스프라이트는 `DrawAtlas` 로 한꺼번에 그린다. 깊이 버퍼가 없으므로 깊이 판정 중의 그리기는 모아서 먼 것부터 그린다.
- 화면은 `SKSurface` 대신 `SKBitmap` + `SKCanvas`, `Snapshot()` 은 `int[]`(0xAARRGGBB)를 돌려준다.
- 점선은 앱이 쓰지 않아 없앴다. `dxconv.cs` 는 이미 없었다. 쓰는 곳이 없는 `d3d_point.cs`, directx 의 `Resources.resx` 도 지웠다.
- `Paint` 에서는 기존처럼 프레임을 다시 그린다. 배경 지우기(`OnPaintBackground`)는 깜빡임 때문에 막았다.

**확인 결과:**
- MDX 기준 화면과 비교: 12장면 중 10장면이 한계 안. `world` 8.755%(한계 8%), `mixed` 13.587%(한계 12%)는 넘었다. 원인은 지도 위 이름의 흰 테두리다. MDX 는 투명한 텍스쳐에 글자를 그릴 때 투명도를 두 번 곱해 테두리가 회색으로 흐렸고, 지금은 코드가 지정한 색대로 나온다. 예전 합성을 흉내 낸 임시 빌드는 12장면 모두 한계 안이었다(`world` 4.979%, `mixed` 6.962%).
- 그래서 기준 화면을 이 빌드로 다시 찍었다. MDX 기준 화면은 커밋 7a4368c 에 있다.
- 프레임 시간(`zoomout`) 6.519 ms. MDX 는 1.339 ms, 한계는 16 ms.


**Files:**
- Modify: `library_cs/directx/d3d_device.cs`, `d3d_base_device.cs`, `d3d_sprite.cs`, `d3d_systemfont.cs`, `d3d_textured_font.cs`, `d3d_sprite_rect.cs`, `d3d_point.cs`, `gv_texture.cs`, `directx.csproj`
- Delete: `d3d_writable_vb.cs`, `d3d_utility.cs`, `fx/sprite.fx`, `fx/sprite.fxo`, `fx/fxc_cnv.bat`, `dxconv.cs`
- Create: `tests/render_tests/skia_device_tests.cs`

**Interfaces:**
- Consumes: Task 4의 `d3d_device` API 전부(이름·인자 그대로).
- Produces: `d3d_device(Form form)` 은 클라이언트 크기의 32비트 비트맵 위에 `SKSurface`를 만들고, `Begin()`이 그 `SKCanvas`를 연다. `Present()`는 비트맵을 `form` 의 DC 로 바로 옮긴다(지금처럼 호출한 자리에서 화면에 나온다). 창이 다시 그려질 때(`Paint`)는 마지막 프레임을 옮긴다. 테스트용 `d3d_device.CreateOffscreen(int w, int h)` 와 `SKBitmap Snapshot()`.
- 글자: `SKFont`(Malgun Gothic, 지금 픽셀 높이 12/11px), `DrawTextR/C`는 `SKFont.MeasureText` 로 정렬. `nameTexture`의 글자 캐시는 `SKImage` 아틀라스로.
- 스프라이트 색 곱셈: `SKPaint.ColorFilter = SKColorFilter.CreateBlendMode(color, SKBlendMode.Modulate)`, 회전·확대는 `canvas.Save/RotateRadians/Scale/Restore`.
- 선 점선: `SKPathEffect.CreateDash`.

- [x] **Step 1: 실패 테스트** `skia_device_tests.cs`(오프스크린 64×64):
  - `fill_rect_sets_pixels`: `DrawFillRect((8,8),(16,16), 0xFFFF0000)` 뒤 (10,10) 픽셀이 빨강, (40,40)은 지운 색.
  - `sprite_draws_atlas_rect`: 4×4 초록 영역이 있는 아틀라스에서 `AddDrawSpritesNC` 로 (20,20)에 그리면 (21,21)이 초록.
  - `sprite_color_modulates`: 흰 아틀라스 + 색 0x80FF0000 → 해당 픽셀 R>200, G<30, 알파 약 128.
  - `text_glyphs_have_coverage`: `"리스본★♂♀·漢"` 의 글자마다 `MeasureText` 폭>0, 그린 영역의 불투명 픽셀 수가 글자당 8 이상(두부 방지).
  - `zero_size_surface_is_noop`: `CreateOffscreen(0,0)` 에서 모든 Draw 호출이 예외 없이 반환.
  - `render_texture_roundtrip`: `BeginRenderTo(t)` → 채우기 → `EndRenderTo()` → `DrawTexture(t)` 결과 픽셀 일치.
- [x] **Step 2:** `build_run.py --tests` → 위 6개 실패 확인.
- [x] **Step 3:** 디바이스·텍스처·사각형·선 구현 → `fill_rect`, `render_texture`, `zero_size` 통과.
- [x] **Step 4:** 스프라이트 배처 구현(`Begin/Add/End`, `DrawSpriteBatchGlobal`) → `sprite_*` 통과.
- [x] **Step 5:** 글꼴·텍스트·`nameTexture` 아틀라스 구현 → `text_glyphs_have_coverage` 통과.
- [x] **Step 6:** 아이콘 아틀라스 `map/gv_pics20.dds` → `map/gv_pics20.png` 변환 스크립트 `tools/dds_to_png.py`(Pillow DXT1 읽기) 실행, `def.ICONSIMAGE_FULLNAME` 을 png로. 아이콘 칸 규칙(CLAUDE.md)도 png 기준으로 고침.
- [x] **Step 7: Commit** `git commit -m "그리기 계층을 SkiaSharp 로 다시 구현"`

### Task 6: 앱 연결과 화면 검증 (완료, 2026-12-20)

**계획과 달라진 점:** MDX 확인은 없애는 대신 동봉 DLL 이 빠졌는지 알려 주는 확인(`load_assemblies`)으로 바꿨다. `app.config` 의 `useLegacyV2RuntimeActivationPolicy` 도 지웠다.

**확인 결과:**
- `Microsoft.DirectX` 참조 0건(`vecmath.cs` 의 설명 주석만 남음). 실행 중인 앱이 읽은 모듈에 DirectX 없음.
- 12장면이 작업 5 의 기준 화면과 0.000%. 이음매 정상. 프레임 시간 6.521 ms(한계 16 ms)라 Step 7 은 하지 않았다.
- 기준 화면이 배율 150% 이고 `lisbon_ships` 장면이 탭 클릭을 포함하므로 Step 5 는 따로 만들지 않았다.
- DLL 을 하나씩 빼고 실행: 안내 뒤 종료 코드 0. `System.Numerics.Vectors.dll` 은 없어도 떴다.
- csproj 를 dotnet 판 MSBuild 로 사본에서 빌드: `directx.csproj` 의 `LangVersion` 3 때문에 실패하던 것을 7.3 으로 고쳤고, 이후 Release 빌드 성공. 이때 만든 라이브러리 6개를 앱에 끼워 돌린 화면도 기준과 같다. exe 는 dotnet 판 MSBuild 의 리소스 형식 때문에 실행해 보지 못했다.
- 확인하지 못함: Visual Studio 와 ILMerge 단계, 실제 게임.


**Files:**
- Modify: `gvtrademap_cs/Program.cs`(60fps 루프에서 `Begin/Present` 호출 방식), `gvtrademap_cs/form/gvtrademap_cs_form.cs`(디바이스 생성 인자), `gvtrademap_cs/form/assembly_load_error_form.cs` 사용부(MDX 로드 확인 제거), `gvtrademap_cs/gvtrademap_cs.csproj`(MDX 참조 제거, SkiaSharp 참조), `tools/build_run.py`(MDX 참조 제거, `libSkiaSharp.dll` 복사)

- [x] **Step 1:** MDX 참조를 모두 없애고 빌드 → 오류 0, `grep -rn "Microsoft.DirectX" --include=*.cs --include=*.csproj .` → 0건.
- [x] **Step 2:** 앱 실행 → 지도·아이콘·이름·자체 창이 뜨는지 `scenes.ps1` 로 6장 생성.
- [x] **Step 3:** `compare.py baseline` → 장면별 기준값 이하. 넘는 장면은 `side_*.png` 를 사람이 보고 차이가 글꼴 렌더링뿐인지 판정, 결과를 PR 설명에 이미지로 첨부.
- [x] **Step 4:** `seam` 장면에서 X 경계 좌우 40px 안에 타일 틈(배경색 줄)이 없는지 `compare.py --check-seam` 로 확인.
- [x] **Step 5:** `dpi150` 장면(시스템 배율 150% 또는 `--dpi-scale 1.5`) 캡처, 도시 창 탭 클릭 위치가 탭 글자와 맞는지 확인(메시지로 탭 클릭 → 선택된 쪽 이름이 바뀌는지).
- [x] **Step 6:** `perf.txt` → `zoomout` 장면 평균 16ms 이하.
- [ ] (해당 없음) **Step 7(조건부):** 16ms를 넘으면 호스트를 `SKGLControl` 로 바꾸고 Step 6 재측정. 그래도 넘으면 이름·아이콘 묶음을 `SKPicture` 캐시로 만들어 재측정하고 결과를 기록.
- [x] **Step 8: Commit** `git commit -m "앱을 SkiaSharp 그리기 계층에 연결하고 MDX 참조 제거"`

### Task 7: 정리와 배포 (완료, 2026-12-20)

**계획과 달라진 점:**
- ILMerge 를 없애면서 실행 파일 이름을 `gvtrademap_cs_.exe` 에서 배포 이름 `gvtrademap_cs.exe` 로 바꿨다.
- Visual Studio 없이 배포본을 만들 수 있게 `build_run.py --release` 를 넣었다.
- 정식 빌드에서 `map/worldmap_mask.png`(해역 표시)가 빠지던 것을 고쳤다.
- SkiaSharp 라이선스 파일을 함께 배포한다.

**확인 결과:** 배포 zip 을 새 폴더에 풀어 12장면 0.000%, 프레임 시간 6.401 ms, 수명·DLL 누락 시험 통과. csproj 를 MSBuild 로 빌드한 폴더에도 배포본의 파일이 모두 있음. DirectX 관련 파일 없음. Managed DirectX 가 없는 PC, Visual Studio, 실제 게임에서는 확인하지 못함.


**Files:**
- Delete: `gvtrademap_cs/app.config` 의 레거시 활성화 줄, `gvtrademap_cs/form/assembly_load_error_form*`(사용처 없으면), ILMerge 포스트빌드
- Modify: `CLAUDE.md`(빌드·그래픽·아이콘 칸·검증 절차), `gvtrademap_cs/README.txt`, `def.cs`(`VERSION`, `WINDOW_TITLE`), `version.dat`

- [x] **Step 1:** 레거시 활성화와 ILMerge 제거 → 빌드·`render_tests` 통과·`scenes.ps1` 비교 통과.
- [x] **Step 2:** 깨끗한 Windows(DirectX End-User Runtime 미설치) 가정 확인: 출력 폴더에 `d3dx9`·MDX DLL이 없고, 실행에 필요한 것이 exe·관리 DLL·`libSkiaSharp.dll`·데이터 폴더뿐인지 목록으로 확인.
- [x] **Step 3:** 문서 갱신, 버전 올림(`def.VERSION` 다음 번호, `version.dat` 1행 같게, 2행에 "그래픽 엔진을 SkiaSharp로 교체, DirectX 런타임 설치 불필요").
- [x] **Step 4: Commit** `git commit -m "MDX 잔재 정리, 문서·버전 갱신"` 후 `kr-feature-port`(또는 머지 후 master) 대상 PR 생성.

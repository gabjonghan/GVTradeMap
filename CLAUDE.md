# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 프로젝트 개요

Cookie Zephyros의 일본어 원본 `gvtrademap_cs`(대항해시대Online 교역MAP C#)를 한국어판 게임에 맞게 포크·현지화한 저장소다. Windows Forms 셸 위에서 SkiaSharp(CPU)로 세계지도를 그리는 오버레이 도구로, 게임 클라이언트 창을 화면 캡처해 자기 배의 위치·방향을 읽고, 채팅 로그를 파싱해 해역 변동 등을 추적한다.

## 빌드

- 솔루션: `gvtrademap_cs/gvtrademap_cs.sln` (앱 1개 + `library_cs` 하위 6개 프로젝트)
- 타깃: .NET Framework **v4.8**, PlatformTarget **x86**, WinExe. 솔루션 포맷은 VS14(2015) 기준이다. `gvtrademap_cs/README.txt` 는 배포본에 들어가는 사용자 안내다.
- 그리기는 SkiaSharp 4.x 를 쓴다(`library_cs/directx`. 폴더·네임스페이스 이름만 옛 이름이다). 실행 폴더에 `SkiaSharp.dll`, `libSkiaSharp.dll`(x86), `System.Memory.dll` 등 `tools/_deps` 의 DLL 이 모두 있어야 하며, 앱 csproj 가 출력 폴더로 복사한다. 빠지면 시작할 때 `Program.load_assemblies` 나 `d3d_device` 가 파일 이름을 알려 준다. Managed DirectX 는 더 이상 필요 없다.
- 외부 패키지(SkiaSharp 등)는 `tools/deps.json` 에 버전과 SHA256 을 고정하고 `python tools/fetch_deps.py` 로 `tools/_deps`(git 제외)에 받는다. 버전을 바꾸면 `--print-hash` 로 얻은 값을 적는다.

```powershell
# Visual Studio가 있을 때
msbuild gvtrademap_cs\gvtrademap_cs.sln /p:Configuration=Debug /p:Platform="Any CPU"
```

현재 개발 머신 상태(확인함): Visual Studio·Windows SDK가 설치돼 있지 않아 `C:\Windows\Microsoft.NET\Framework\v4.0.30319\MSBuild.exe`로 빌드하면 `utility.csproj`에서 **MSB3091 (resgen.exe 없음)**으로 실패한다. 빌드하려면 VS 또는 Windows SDK 7.0A(NetFx35 Tools)가 필요하다. 대신 `python tools/build_run.py <출력 폴더>` 로 resx 까지 묶어 **실제로 실행되는 앱**을 만들 수 있다(dotnet SDK 의 Roslyn + CLR 4, ILMerge 없음). UI·데이터를 고쳤으면 이 앱을 띄워 확인할 것. 파서만 따로 돌린 결과나 컴파일 통과를 "앱에서 된다"로 보고하지 말 것.

대신 **컴파일 검사**는 가능하다: dotnet SDK 의 Roslyn(`C:\Program Files\dotnet\sdk\<ver>\Roslyn\bincore\csc.dll`)으로 각 csproj 의 `Compile` 목록을 의존 순서(utility → PanelManager → net → gvo_base → directx → gvo_net_base → 앱)대로 `-nostdlib+ -langversion:7.3 -platform:x86 -define:DEBUG;TRACE -unsafe+`, 참조는 `Framework\v4.0.30319\*.dll` 과 `tools/_deps/*.dll` 로 넘기면 된다. resx 는 처리되지 않으므로 "컴파일 확인"이지 "빌드 확인"이 아니다. 만든 `gvo_base.dll` 등은 작은 콘솔 프로그램(x86)으로 DB 로딩·매칭을 실제 실행해 볼 수 있다. 소스의 C# 버전은 7.3 까지 쓸 수 있다.

**csproj 검사**도 가능하다. csproj 나 참조를 고쳤으면 저장소 사본에서 `dotnet msbuild gvtrademap_cs/gvtrademap_cs.csproj -p:Configuration=Release -p:Platform=AnyCPU -p:FrameworkPathOverride=C:/Windows/Microsoft.NET/Framework/v4.0.30319 -p:GenerateManifests=false -p:SignManifests=false -p:GenerateResourceUsePreserializedResources=true` 를 돌린다. 앱 csproj 사본에는 dotnet SDK 폴더의 `System.Resources.Extensions.dll` 참조를 더해야 한다(dotnet 판 MSBuild 만의 요구라 저장소에는 넣지 않는다). `build_run.py` 는 csproj 의 `LangVersion` 등을 보지 않으므로 이 검사에서만 드러나는 오류가 있다. 이렇게 만든 exe 는 리소스 형식 때문에 실행되지 않는다(라이브러리 DLL 은 `build_run.py` 결과에 끼워 돌려 볼 수 있다). 사본은 한글 파일명이 빠지지 않게 `git -c core.quotepath=off ls-files` 로 만든다.

그 밖의 빌드 관련 사실:
- 배포본은 exe 하나가 아니라 `gvtrademap_cs.exe` + DLL 폴더다(ILMerge 는 2026-12 에 없앴다). `python tools/build_run.py <빈 폴더> --release` 가 최적화 빌드와 zip 을 만든다. 이때 데이터 파일은 csproj 의 `CopyToOutputDirectory` 항목만 넣으므로, 런타임에 읽는 파일을 추가하면 csproj 에도 넣을 것(옵션 없는 빌드는 폴더째 복사해서 빠진 것이 드러나지 않는다).
- 아이콘 그림은 png 다(`map/gv_pics20.png`, `library_cs/directx/image/systemfont_8x16_ui_gothic.png`). dds 를 받으면 `tools/dds_to_png.py` 로 바꾼다.
- 단위 테스트는 `tests/render_tests`(프레임워크 없음). `python tools/build_run.py <출력 폴더> --tests` 로 빌드·실행하며 종료 코드가 실패 수다. 나머지는 실제 실행과 아래 화면 비교로 확인한다.
- 화면 비교: `pwsh tools/smoke/scenes.ps1 -App <build_run 출력> -Out <폴더>` 가 정해진 장면 17개와 프레임 시간을 찍고, `python tools/smoke/compare.py tools/smoke/baseline <폴더> --strict --check-seam --out <폴더>` 가 기준 화면과 비교한다(Pillow 필요). 마우스·키보드 입력을 쓰지 않으므로 사용자가 PC 를 쓰는 중에도 돌릴 수 있다. 화면 배율 150% 에서만 돌고, 교역MAP 이 이미 떠 있으면 중단한다. 앱의 `--perf-log`, `--fixed-time`, `--ignore-mouse` 인자(`Utility.smoke_option`)는 이 검증 전용이다. 장소·품목 데이터를 바꾸면 기준 화면도 다시 찍어 함께 커밋한다.
- 실행 확인 시 주의: 입력은 자체 루프로 처리되어 합성 클릭(`orca computer click`)은 메뉴를 띄우지 못한다. 실제 입력(`mouse_event`)을 쓴다. 지도 메뉴는 기본 설정에서 **우클릭**이다(`compatible_windows_rclick`, 2026-12 에 기본값을 바꿨다. 끄면 Ctrl+우클릭). 게임 화면 캡처(좌표·일수·나침반 인식, 배 그리기)는 `tools/smoke/fake_game.ps1` 이 띄우는 가짜 게임 창으로 시험한다(scenes.ps1 의 `ship` 장면). 실제 게임의 글꼴·화면 배율과 맞는지는 게임이 있어야 확인된다. 실제 입력은 맨 앞 창으로 가므로 사용자가 PC 를 쓰는 중이면 다른 창에 들어갈 수 있다. 입력 전에 앱이 맨 앞인지 확인할 것.

## 아키텍처

### 실행 흐름

`Program.Main`은 `Application.Run`을 쓰지 않는다. 단일 인스턴스 Mutex → 필요한 DLL 확인(`load_assemblies`) → `gvtrademap_cs_form.Initialize()` → `while(frm.Created)` 수동 루프에서 `TickCount` 기준 60fps로 `update_main_window()`를 호출하고 `Application.DoEvents()` + `Thread.Sleep(1)`을 돈다. 즉 **모든 갱신·렌더링은 이 한 루프 안에서 일어난다**. 프레임 단위 작업을 추가할 곳은 `do_tasks()`(로직)와 `do_draw()`/`draw_map()`(렌더링)이다.

### 두 개의 중심 객체

- `gvt_lib` (`lib.cs`) — `d3d_device`, `LoopXImage`(지도), `icons`, `nameTexture`, `GlobalSettings`, `IniProfileSetting`, `KeyAssignManager`를 묶은 공용 컨테이너. Dispose 순서가 중요하며 **그리기 장치(`d3d_device`)를 가장 마지막에 해제**해야 한다. 키 할당 항목은 `gvt_lib.init_key_assign()`에 `KeyFunction` enum과 1:1로 등록된다 — 기능을 추가하려면 enum과 이 메서드, 그리고 처리부(`process_cnd_key`)를 함께 건드려야 한다.
- `GvoDatabase` (`database/database.cs`) — 도메인 데이터/서비스 집합(`GvoWorldInfo`, `SeaRoutes`, `ShareRoutes`, `WebIcons`, `gvo_chat`, `map_mark`, `ItemDatabaseCustom`, `ShipPartsDataBase`, `sea_area`, `speed_calculator` 등). 생성자에서 대부분의 DB 파일을 읽고, `WriteSettings()`에서 사용자 데이터를 되쓴다.

### UI가 두 겹이다

- `window/` 아래의 `item_window`, `setting_window`, `info_windows`는 WinForms 컨트롤이 **아니라** `library_cs/directx/d3d_window.cs`의 `d3d_windows.window`를 상속한 자체 렌더링 윈도우다. 좌표 히트 테스트, 최소화, 툴팁까지 직접 구현돼 있다.
- 진짜 WinForms 대화상자는 `gvtrademap_cs/form/`에 있다(`find_form2`, `sea_routes_form2`, `setting_form2`, `map_mark_form` 등). 파일명에 `2`가 붙은 쪽이 현행이고, 접미사 없는 구버전(`setting_form.cs`, `sea_routes_form.cs`)과 `draw_setting_form.cs`, `version_form.cs`, `error_form.cs`는 디스크에만 남아 있을 뿐 csproj의 Compile 목록에서 빠진 잔재다(빌드에 포함되지 않음) — **파일을 고치기 전에 csproj에 실제로 포함돼 있는지 먼저 확인**할 것.

### 좌표계

세 좌표계가 공존하며 변환은 전부 `transform.cs`에만 있다.
- 클라이언트/화면 좌표 ↔ 지도 이미지 픽셀 좌표(`LoopXImage`가 스크롤·확대 담당) ↔ 게임 좌표(`def.GAME_WIDTH` 16384 × `def.GAME_HEIGHT` 8192).
- 지도는 X축으로 순환한다. X 방향 거리 계산에는 반드시 `transform.SubVector_LoopX()`를 써야 하고, `LoopXImage`는 좌우 끝을 이어 그리기 위해 같은 타일을 여러 번 그린다.
- 도시 좌표를 옮기는 작업은 `database/world/worldinfos.xml`의 `<position>`을 고치는 일이며, 지도 이미지 크기와 무관하게 게임 좌표 비율로 환산된다.

### 스레드

`gvtrademap_cs_form`이 지도 로드/정보 로드/항로 공유/채팅 로그 분석용 백그라운드 스레드를 각각 띄우고 `m_exit_thread_event`(ManualResetEvent)로 종료를 통보한다. `is_load` 중에는 `update_main_window_load()`가 진행률 화면만 그린다. 백그라운드에서 그리지 말 것(텍스쳐를 만드는 것은 된다).

### 게임 클라이언트 연동

- 화면 캡처: `gvo/gvo_capture.cs` → `library_cs/gvo_base/gvo_capture_base.cs`. 게임 창은 **창 제목 없이 클래스명만으로** 찾는다(`gvo_def.GVO_CLASS_NAME = "Greate Voyages Online Game MainFrame"`). 일/한/영문판 공통 동작을 위한 의도적 설계이므로 창 제목 매칭을 다시 넣지 말 것.
- 채팅 로그: `내 문서\KOEI\GV Online\Log\Chat\`을 정규식 규칙 테이블(`gvo_chat_base.analize_data`)로 파싱한다. 한국판 게임은 이 로그가 없다고 보고 분석을 기본으로 끈다. 이자·조선 카운터와 해역 변동은 수동 조작(지도 우클릭 메뉴, 창 우클릭, 해역 설정 창)으로 쓴다.
- 네트워크: 항로 공유·@web 아이콘은 `def.URL_HP_ORIGINAL`(`http://gvtrademap.daa.jp/`) 대상 HTTP, 그 밖에 `net`/`gvo_net_base`의 TCP 래퍼가 있다. 업데이트 확인은 이 저장소의 `version.dat`(raw.githubusercontent.com, `update_checker`)를 본다. HTTPS 를 위해 `HttpDownload` 정적 생성자에서 TLS 1.2(`(SecurityProtocolType)3072`)를 켠다.
- 서버는 한국 서버(헬레네, 폴라리스, 에이레네)만 둔다. 국가 표기는 잉글랜드, 에스파니아, 포르투갈, 네덜란드, 프랑스, 베네치아, 오스만 투르크. 일본 서버 동맹 정보 다운로드는 한국 서버와 맞지 않아 제거했고, 동맹국은 사용자가 지도에서 바꾼 값을 `temp\domaininfo.xml` 에 저장한다.
- 외부 링크: 도시·상륙지 클릭은 인벤 지리 DB(`def.INVEN_AREACITY_URL` + `world/worldinfos.xml` 의 `url_index`), 아이템 페이지와 레시피 검색은 대항해시대 조이(`gvo_def.URL_ITEM`, `URL2/URL3`, UTF-8 인코드). 해역 정보 수집(`gvoac.exe`)은 일본판 전용 도구라 기본 단축키 없이 수동 실행만 한다.

### 데이터 파일

`gvtrademap_cs/database/`의 파일들은 출력 폴더로 복사되며 런타임에 읽힌다. 경로 상수는 전부 `def.cs`에 모여 있다(도구 쪽은 `tools/dblayout.py`. 둘이 같아야 한다).

**자리와 형식(2026-12-24 에 계층 구조 + XML 로 정리. 사용자 결정)**: 아래 설명에서 폴더를 붙인 이름(`place/city.xml` 등)은 `database/` 아래의 자리다.

```
database/
  world/      worldinfos.xml  sea_regions.xml  links.xml  joy_pages.xml  domaininfo.xml  webicons.txt
  place/      city.xml(옛 cityinfos.xml)  place.xml(던전·유적·보상)  fieldmaps/(그림 + index.xml)
  discovery/  NN_name.xml(지도의 점: 01_shipwreck, 02_fishing, 12_treasure_map …)  library_maps.xml(도시 서고의 지도)
              discovery.xml  treasuremap.xml(상세 글)
  quest/      quest_list.xml(도시별 퀘스트 목록)  quest.xml(상세 글: 의뢰 내용·공략)
  item/       items.xml(옛 item_db.txt)  itemtype.xml  recipebook.xml
  ship/       ship.xml  shipparts.xml
  guide/      NN_name.xml(글로 된 자료: 09_aide, 10_event …)
  manual/     extra.xml(손으로 적는 자료)  renames.xml(이름이 바뀐 자료: 끝냄 기록을 옮긴다)
```

- **파일 이름은 영문으로 통일한다**(사용자 결정 2026-12-25. 한글 이름과 영문 이름이 섞여 있었다). 게임 자료 파일은 `NN_영문.xml` 이고 분류의 한글 이름은 파일 안의 `<gameinfo name>` 이다(화면과 끝냄 기록은 이 이름을 쓴다). 도구에서는 종전처럼 `"NN_한글 이름"` 으로 부르고 `dblayout.GAMEINFO_FILES` 가 실제 파일 이름으로 바꾼다. 새 분류를 넣으면 이 표에도 넣는다.
- `world/webicons.txt` 만 텍스트다(서버에서 받는 파일과 같은 형식). 나머지는 XML(UTF-8, CRLF).
- `place/city.xml`·`place/place.xml`·`discovery/library_maps.xml`·`quest/quest_list.xml`·`manual/extra.xml` 은 모두 같은 형식(`<cityinfo name><group name><item …/>`)이고 앱이 이 순서로 덧붙여 읽는다(`def.PLACE_INFOS_FULLNAMES`).
- `item/items.xml`: `<item id status type name>설명</item>`. 앱은 이것을 옛 형식의 한 줄(ID,상태,분류,이름,설명)로 바꿔 같은 해석을 거친다(`ItemDatabase.load_xml`). 그래서 이름에 쉼표를 쓰면 안 된다. 옛 `item_db.txt` 도 읽는다.
- 게임 자료(`discovery/NN_*.xml`, `guide/NN_*.xml`): `<gameinfo name><text>설명</text><group name="구역"><point name x y /></group></gameinfo>`. `x`·`y` 가 없는 point 는 자리를 모르는 항목이다. 앱은 `discovery`, `guide`, `gameinfo`(옛 `.txt` 를 넣는 폴더. 사용자가 만든 옛 파일용) 세 폴더에서 뿌리가 `<gameinfo>` 인 파일을 파일 이름(번호) 순으로 읽는다. 좌표가 있는 분류는 `discovery/`, 글만 있는 분류는 `guide/` 에 둔다. 도구에서는 `dblayout.write_gameinfo_lines` 가 옛 텍스트 줄(`이름=x,y`, `이름=-`, `// 구역`)을 받아 XML 로 쓴다.
- **자료는 분류마다 파일 하나다**(사용자 결정 2026-12-25): 조이에서 새로 모은 것을 `_new`·`_추가` 파일로 따로 두지 않고 같은 파일에 합친다. 합친 줄에는 `src="joy"` 와 `at="수집한 날"` 을 붙인다(`python tools/make_joy_quest.py` 가 `tools/_raw/joy/quest/` 에서 `quest/quest_list.xml`·`quest/quest.xml`·`discovery/16_treasure_hunt.xml`·`17_pursuit.xml` 에 끼워 넣는다. 다시 돌려도 같다). `make_place_info.py`·`make_details.py` 로 그 파일을 새로 만들면 조이의 줄이 사라지므로 뒤에 `make_joy_quest.py` 를 다시 돌린다. 받은 그대로의 원본은 `tools/_raw/joy/`(git 제외)에 따로 둔다.
- **도시의 판매 품목은 조이의 도시 상세로 맞춘다**(사용자 결정 2026-12-25): `python tools/check_joy_city.py` 가 `tools/_raw/joy/city/pages` 와 `place/city.xml` 을 대조하고(고치지 않음), `python tools/make_joy_city.py --write` 가 반영한다(다시 돌려도 같다). 값이 다르면 조이 값, 조이 칸이 비었으면 지금 값을 두고, 조이에만 있는 품목은 넣고, 앱에만 있는 품목은 지우지 않는다. 고친 줄에 `src="joy"`·`at` 이 붙는다. 조이의 이름이 `item/items.xml` 에 없고 가격이 같은 한 쌍이면 이름이 바뀐 것으로 본다. 그때는 `items.xml`·`ship.xml`·`recipebook.xml` 등의 이름도 함께 바꾸고 `tools/item_renames.tsv` 에 적는다(2026-12-25: 엑스플로더포 8문→익스플로더포 8문, 전투선→판옥선, 파란고추→풋고추). `import_dhosql.py --write` 로 `city.xml` 을 새로 만들면 이 반영이 사라지므로 뒤에 다시 돌린다. 서안·사마르칸드는 조이에 좌표가 없어 실제 경위도에서 어림한 자리에 내륙 도시로 넣었다(사용자 결정 2026-12-25. `worldinfos.xml` 의 그 줄에 `src="manual"`. 길은 `make_links.py` 의 `EXTRA`). 조이의 "길드 개척도시" 한 쪽은 지도의 개척도시 자리 20곳(`info_type="GuildCity"`. 뉴네덜란드1 등) 모두에 같은 내용으로 넣는다(사용자 지적 2026-12-25. `make_joy_city.py` 의 `GUILD`, `joy_pages.xml` 도 20곳 모두 11782). 작전본부·가나돌 사령부는 지도에 없어 넣지 않았다. 조이 교역품 목록에만 있던 교역품 23건(특선·엄선·극상 등)은 `items.xml` 에 조이 번호로 넣었다(`import_dhosql.py` 로 다시 만들면 빠진다).
- **조이 목록의 반영**(2026-12-26): `make_joy_items.py`(장비품·선박·레시피 책 목록에만 있는 아이템을 `items.xml` 에, 새 배의 성능을 `ship.xml` 에), `make_joy_discovery.py`(새 발견물을 `discovery/discovery.xml` 에), `make_joy_quest_fix.py`(`check_joy.py` 의 퀘스트 "다름"을 `quest_list.xml`·`quest.xml` 에)가 한다. 모두 `--write` 를 붙여야 고치고 다시 돌려도 같다. 넣은 줄의 설명은 목록에 있는 값뿐이다. 이름은 조이에 등록된 이름을 우선한다(사용자 결정 2026-12-26: 운영사가 낯선 이름을 쓰기도 하니 오타로 보여도 조이를 따른다. 같은 이름의 다른 아이템이 이미 있을 때만 둔다). 번호만 다르고 이름이 같은 것은 넣지 않는다. dhoSQL 로 파일을 새로 만든 뒤에는 `make_joy_quest.py` → `check_joy.py <DB> quest` → `make_joy_quest_fix.py` → `make_joy_items.py` → `make_joy_discovery.py` → `make_joy_city.py` 순으로 다시 돌린다. 자세한 것과 적용하지 않은 이름은 `docs/data-design.md`.
- **아이템의 이름과 부기명**(사용자 결정 2026-12-26): 게임에는 이름이 같은 아이템이 있고 조이가 괄호·♂♀ 로 구분한다. `items.xml` 은 `name`(게임 속 이름)과 `sub`(부기명: "(전투)", "♀")를 따로 적고 앱은 붙여서 한 이름으로 쓴다. 도구에서 온전한 이름이 필요하면 `r["name"] + r.get("sub", "")`. 앱은 괄호 없는 이름으로도 아이템을 찾는다(`find_bare`. 여럿이면 "(구입)" 이 하나일 때만. 정할 수 없으면 찾지 못한 것으로 둔다). 띄어쓰기만 다른 이름은 조이 표기로 통일한다. 판매 줄의 이름은 `make_joy_city.py` 의 `unify_names` 가 아이템의 온전한 이름과 같게 맞춘다(사용자 결정 2026-12-26: 백과사전과 목록의 명칭 통일). 조이 이름으로 바꾼 것은 `tools/joy_renames.tsv` 에 적으면 `make_joy_items.py` 가 다시 적용한다(`item_renames.tsv` 는 기록용). 끝냄을 기록하는 자료(퀘스트·서고 지도·게임 자료의 점)의 이름을 바꾸면 `manual/renames.xml` 에 적는다(앱이 사용자의 끝냄 기록을 새 이름으로 옮긴다. `dblayout.add_done_renames`).
- **칸 이름은 영문, 뜻은 머리 주석**(사용자 결정 2026-12-25): 파일·요소·속성 이름은 영문으로만 쓰고, 한글 뜻은 파일 머리의 `<!-- [칸 이름] … -->` 주석에 둔다. 주석은 `tools/dblayout.py` 의 `LEGENDS`(뿌리 요소별)가 넣는다. 칸을 더하면 거기를 고치고 `python tools/put_legend.py` 를 돌린다(`dblayout.write` 로 쓰는 도구는 저절로 넣는다. 파일에서 직접 고치지 말 것).
- **모든 자료에 출처와 수집한 날이 있다**(사용자 결정 2026-12-25): 맨 위 요소의 `src`·`at` 이 파일 전체의 값이고(`dblayout.FILE_STAMPS`. `src`: joy, dhosql, inven, original, map, manual. `at`: 연-월-일 또는 기준 달, 모르면 unknown), 줄에 `src`·`at` 이 따로 있으면 그 줄은 그것을 따른다. 조이 자료로 바꾼 파일은 `FILE_STAMPS` 를 joy 와 그날로 고친다.
- **dhoSQL 은 1차 자료다**(사용자 결정 2026-12-25): 지금 파일의 대부분은 dhoSQL(2025-10)에서 왔지만 최종 기준은 조이에서 직접 수집한 자료다. 수집·대조가 끝난 분류부터 조이 자료로 바꾼다. 문서와 설명은 중간 단계(무엇에서 만들었나)가 아니라 최종 구조 기준으로 쓴다.
- 새 분류를 넣을 때는 이 구조에 맞는 폴더에 XML 로 두고, `def.cs`·`dblayout.py`·`csproj`(폴더마다 `*.xml` 로 들어가 있다)·이 문서를 함께 고친다.

- `place/place.xml`(던전·보상)·`discovery/library_maps.xml`(서고 지도)·`quest/quest_list.xml`(퀘스트) — 장소의 던전·유적·진입 퀘스트·재조사 보상. `place/city.xml` 과 같은 형식이고 `[할 일]`·`[서고 지도]`·`[퀘스트]` 그룹이 있다. `python tools/make_place_info.py <dhoDatabase.sqlite3>` 가 dhoSQL 의 `dungeon`·`field`·`quest` 표에서 만들고, 앱은 `place/city.xml` 을 읽은 뒤 덧붙인다(`load_items_xml` 의 `is_append`). 던전은 입구를 거슬러 올라가 지도에 있는 장소에 붙인다. dhoSQL 의 DB 파일은 저장소의 `sql/input.sql`(2025-09 갱신)을 sqlite3 로 읽어 만든다. **이 DB 로 `import_dhosql.py --write` 를 다시 돌리면 `place/city.xml`·`item/items.xml` 등이 크게 달라진다**(2026-12 확인. 원인은 따지지 않았다). 그래서 새 자료는 따로 만든 파일로 덧붙였다. 전체를 다시 만들기 전에 차이를 먼저 볼 것.
- `world/links.xml` — 장소 사이의 육로 연결(위 "장소 연결선" 참고)
- `world/worldinfos.xml` — 도시/해역 마스터(좌표, 이름 오프셋, 각도, 국가, 주점 플래그 등)
- `place/city.xml` — 도시별 교역품/가격, `item/items.xml` — 아이템(`<item id status type name>설명</item>`), `item/itemtype.xml`, `ship/shipparts.xml`, `world/webicons.txt`, `domaininfo.xml`
- `ship/ship.xml`·`item/recipebook.xml` — 배의 성능·조선 정보와 레시피 책의 내용. `python tools/make_item_extra.py <dhoDatabase.sqlite3>` 가 dhoSQL 의 `ship`·`recipebook`·`recipe` 표에서 만든다. 앱은 아이템 툴팁의 설명 아래에 덧붙이고(`item_extra`, 이름으로 찾는다), 배 탭의 "모/교/전"(필요 레벨)·"건조"(일수) 칸에 쓴다.
- 판매 품목의 `investment`(필요 투자), `progress`(필요 발전도. 숫자가 없으면 "필요"), `era`(파는 시대)는 목록의 "투자" 칸과 툴팁에 나온다. `progress`·`era` 는 2026-12 에 dhoSQL 의 `npcsale` 에서 그 두 속성만 덧붙였다(`import_dhosql.py` 도 내보내도록 고쳐 두었다). 내성항(폭락 내성) 자료는 dhoSQL 에 없다.
- 데이터 간 이름 일치가 기능의 전제다: `place/city.xml`·`item/itemtype.xml`·`ship/shipparts.xml` 의 아이템명은 `item/items.xml` 의 이름으로 조회된다(`ItemDatabase.Find` — 정확 일치 → `m_ajust_name_list` → 띄어쓰기·괄호·♂♀ 무시 비교). 이름을 고칠 때는 `item/items.xml` 표기를 기준으로 할 것. `item/items.xml` 의 분류명(3열, 옛 형식은 2열)은 `gvo_item_database.cs` 의 switch 와 1:1이므로 바꾸면 카테고리 판정이 깨진다.
- `ship/shipparts.xml` 의 `PartsType`/`ShipSizeType` 값은 `ShipPartsDataBase` 의 한국어 키워드("선체","돛","대포","병기" / "소형","중형","대형","전부","중형, 대형")와 정확히 같아야 한다. 해석 실패 시 조용히 기본값(Hull/All)이 된다.
- 아이콘 그림 `map/gv_pics20.png` 는 `python tools/make_icons.py --bitmaps gvtrademap_cs/image` 가 도형으로 그려 만든다(1024×1024. 손으로 고치지 말고 스크립트를 고친다. `.pdn` 은 옛 그림의 원본이라 맞지 않는다). `icons.cs` 의 사각형은 256 너비 기준 좌표이고 그림은 그 4 배다(`SetLogicalWidth`, 줄여 그릴 때는 밉맵). 칸을 추가하려면 스크립트의 `build()` 에 그림을 넣고 `icon_index` 끝과 `add_rects()` 끝에 같은 순서로 넣는다. `--bitmaps` 는 메모 아이콘 설정 창과 동맹국 메뉴가 쓰는 `image/*.bmp`(resx 에 묶임)를 같은 그림으로 만든다. 그림을 밖에서 가져오지 말 것(가져오면 출처·라이선스 표시가 따라야 한다).
- `place/city.xml` 의 그룹명은 `world_info.cs` 의 `m_group_name_tbl` 과 정확히 같아야 한다. 다르면 그 그룹은 통째로 읽히지 않는다.
- `world/worldinfos.xml` 의 `url_index` 는 인벤 지리 DB 의 code 다(원본의 일본 사이트 번호에서 교체). 인벤에 없는 장소는 `-1`.
- 장소명은 한국 서버 표기를 따른다: dhoSQL 과 인벤 지리 DB 를 본다. `world/worldinfos.xml` 과 `place/city.xml` 의 이름은 정확히 같아야 하고(다르면 품목이 조용히 버려짐), 같은 이름이 두 번 있으면 안 된다.
- `gvtrademap_cs/データフォーマット.txt`(Shift-JIS) — 구버전 텍스트 포맷 문서지만 **필드 의미(주점 인덱스 비트, 도시 종류, 동맹 종류, 국가 번호)는 현행 XML 속성에 그대로 대응**하므로 데이터 편집 시 참고 문서다.
- `place/city.xml` 의 판매 품목([교역]~[행상인])과 `[할 일]`(투자·거래 보상, 낚시, 서고 지도)은 `tools/import_dhosql.py` 가 dhoSQL 에서 만든다. 손으로 고치지 말고 스크립트를 고쳐 다시 돌린다. dhoSQL 교역소 가격은 세금 포함값이라 스크립트가 `def.TAX` 를 빼서 기본가로 저장한다. dhoSQL 에 판매 자료가 없는 장소(해역·상륙지 채집 등)의 그룹은 스크립트가 지금 파일 값을 그대로 둔다.
- `place/city.xml` 의 `[인물]` 은 원본, `[조선공]`·`[부관]` 은 인벤 도시 페이지(`areacity/detail.php`, `areacity_detail_adjutant.php`)가 출처이며 스크립트가 그대로 보존한다. 사람·할 일 항목은 `option="~"`(price 에 내용), `option="^"`(주점 종업원)이며 아이템 DB 와 연결하지 않는다. 항목의 `kind`(출처 분류), `npc`(파는 NPC), `note`(입수 방법) 속성은 목록·툴팁에 쓰인다.
- 도시 창의 머리말(이름, 시설, 언어, 칩)과 아래 탭은 `font_type.ui` 로 쓰고 줄 높이·칸 너비를 글자 크기에서 계산한다(`item_window.update_rects`). 시설(주점·서고·조선공·번역·무역상. 조선공은 한 명뿐이라 칩이 아니라 여기에 둔다, 사용자 요청 2026-12-24. `FACILITY_BITS` 의 -1 이 조선공이고 `[조선공]` 그룹에 항목이 있는지로 판정한다)은 아이콘 옆에 이름을 함께 쓴다(사용자 요청 2026-12: 아이콘만으로는 작고 뜻을 알 수 없다. 아이콘은 남긴다). 있는 시설은 테두리 + 이름, 없는 시설은 흐린 아이콘 + 흐린 이름이고(사용자 요청 2026-12: 무엇이 없는지도 알아야 한다), 자리가 모자라면 여백을 줄이고 그래도 모자라면 이름을 모두 뺀다. 도시가 아니면 숨긴다. 이름 줄의 오른쪽에는 언어 - "지도"(필드·던전 지도 그림이 있는 장소) - "인벤" - "조이" 순으로 놓는다(사용자 요청 2026-12-24. 없는 단추는 자리를 차지하지 않는다). "조이"는 `world/joy_pages.xml`(장소 이름 → 조이 페이지 번호. `python tools/make_joy_pages.py <dhoDatabase.sqlite3>` 가 dhoSQL 의 `city.id`·`field.id` 와 조이 해역 목록에서 만든다)의 번호로 `gvo_def.URL_ITEM` 을 연다.
- 도시 창은 그룹(`GroupIndex`)을 목적별 쪽(아이템, 선박, 인물, 발견물, 퀘스트, 메모)으로 묶어 보여 준다(`item_window.cs` 의 `PAGE_GROUPS`. 사용자 결정 2026-12-24: 교역소·도구점·대장장이(그룹 이름은 [공방])·행상인은 "아이템", 배·대포·장갑·돛·선수상은 "선박". 지도의 점으로 나오는 것은 "발견물"로). "인물" 쪽은 `[인물]` 그룹을 항목의 `option` 으로 나눈 칩(스킬 `s`, 우대보고 `h`, 레시피 `%`. `TAB_SKILL`·`TAB_REPORT`·`TAB_RECIPE` 는 그룹이 아니라 `data_group()` 이 그룹 3 으로 돌린다)과 "인물 목록"(NPC 이름별로 얻는 것)으로 보인다. 칩이 넘치면 개수를 빼고 이름만 쓴다. 칩이 5개를 넘는 쪽은 항목이 있는 칩만 보인다(`chip_groups`). 그룹을 추가하면 `m_group_name_tbl`, `GroupIndex`, `GetGroupName`, `PAGE_GROUPS`·`CHIP_NAMES`·`TAB_*` 를 함께 고친다. `spot.type.tab_*` 은 `[부관]` 까지의 그룹 순서와 1:1 이며 그 뒤 그룹(`[할 일]`, `[서고 지도]`, `[퀘스트]`)에는 장소 표시가 없다.
- "발견물" 쪽의 첫 칩은 그룹이 아니다(`TAB_FOUND`): 게임 자료에서 이 장소·해역에 속한 점을 모아 보여 주고(`game_info.GetPointsFor`), 체크 상자가 지도의 "끝낸 것" 표시와 같은 값이다. 어디에 속하는지는 구역명(파일의 `// 제목`)이 장소 이름이면 그 장소, 아니면 좌표가 장소의 자리와 같으면 그 장소, 그것도 아니면 그 좌표가 들어 있는 해역이다(`build_owners`. 사용자 요청 2026-12: 둘레가 아니라 그 해역·도시의 것). 해역의 범위는 `python tools/make_sea_regions.py` 가 지도 그림의 해역 경계선을 읽어 만든 `map/worldmap_sea_regions.png`(픽셀 값이 해역 번호, 2048×1024)와 `database/world/sea_regions.xml`(번호의 이름)다. 육지와 경계선 위는 가장 가까운 해역으로 채워져 있다. 해역을 추가하거나 지도 그림을 바꾸면 다시 만든다. `Info.position` 은 게임 좌표의 1/4 이다.
- 퀘스트 목록에도 체크 상자가 있다. 끝낸 퀘스트는 이름으로 기록한다(`game_info.IsDoneName`, 같은 `game_info_done.txt` 에 `퀘스트<탭>이름<탭>`).
- `manual/extra.xml` — 스크립트가 만들지 않는 장소의 자료를 손으로 적는 파일(지금은 아크로폴리스). `place/city.xml`·`place/place.xml`(던전·보상)·`discovery/library_maps.xml`(서고 지도)·`quest/quest_list.xml`(퀘스트) 뒤에 덧붙여 읽는다.
- 보급항(우수아이아, 나르비크 등 8곳. `Info.IsSupplyPort`, 목록은 dhoSQL 의 `city."분류"`)도 가상 도시와 같은 작은 흰 네모로 그린다(사용자 결정 2026-12).
- 가상 도시(`InfoType.VirtualCity`, 작은 흰 네모): 아크로폴리스처럼 자리가 주마다 바뀌어 지도 그림에 없는 도시. dhoSQL 의 좌표에 표시만 한다.
- `place/place.xml`(던전·보상)·`discovery/library_maps.xml`(서고 지도)·`quest/quest_list.xml`(퀘스트) 의 `[퀘스트]`(그 도시에서 받는 퀘스트: 난이도, 스킬, 목적지, 발견물, 보수)와 `[서고 지도]`(그 도시 서고의 지도. 2026-12 에 `place/city.xml` 의 `[할 일]` 에서 옮겼다)도 `make_place_info.py` 가 dhoSQL 의 `quest`·`treasuremap` 에서 만든다. `[할 일]` 그룹은 화면에서 "보상·던전"으로 부른다(투자·거래 보상, 낚시, 재조사 보상, 진입 퀘스트, 유적, 던전).
- `quest/quest.xml`·`discovery/treasuremap.xml`·`discovery/discovery.xml` — 관리 창의 상세 정보 칸에 보이는 글(퀘스트의 의뢰 내용·공략·진행, 지도의 공략, 발견물의 설명). `python tools/make_details.py <dhoDatabase.sqlite3>` 가 만들고(12 MB), 앱은 처음 쓸 때 읽어 이름으로 찾는다(`game_details`. 목록 이름의 " [", " (" 뒤는 떼고 찾는다). `allData` 에 없는 번호(스킬·장비)는 `item/items.xml` 의 번호로 이름을 채운다(`make_place_info.py` 도 같다).
- 게임 자료 창은 화면에서 "백과사전"이라 부른다(사용자 결정 2026-12-24. `form/game_info_form.cs`): 왼쪽 나무는 맨 위가 모두 같은 층(발견물, 퀘스트, 서고 지도, 교역품, 장비품, 선박, 선박 부품, 조선 재료, 레시피, 스킬·테크닉, 소비품·그 밖, 인물, 자료, 연결)이고 그 아래에 세부 분류가 있다, 가운데 목록, 오른쪽 상세 칸. 도시 창의 목록을 더블클릭하면 이 창의 "연결"(같은 이름이 있는 모든 장소)이나 그 발견물의 줄이 열린다(`ShowLinked`, `ShowLinkedPoint`). **끝냄은 체크 상자로만 바뀐다**(더블클릭은 지도 이동). 목록은 `VirtualMode` 다(수천 줄을 넣으면 느려서. 줄은 `m_shown`, 체크 상자는 `points_MouseDown`·`points_KeyDown` 이 직접 처리한다. `Items`·`SelectedItems` 를 쓰지 말 것). 위쪽의 분류 상자(그 마디에 있는 분류 하나만)와 "발견물 있는 것만"으로 거르고, 퀘스트의 계열·종류도 나무가 아니라 분류 상자로 고른다(사용자 요청 2026-12). 화면 확인은 `--show-linked <이름>` 인자로 한다(`퀘스트:<분류>` 는 퀘스트 목록을 그 분류 + 발견물 있는 것만으로)(`smoke_option`. 시작한 뒤 이 창을 띄우고 첫 줄을 고른다). 체크할 줄이 없는 목록(교역품 등)에는 체크 상자 열과 "(체크: 끝냄)"을 내지 않고, 값이 하나도 없는 칸(발견물, 중간 목적지)은 감춘다(`has_check`·`has_disc`·`has_via`. `CheckBoxes` 를 바꿀 때는 `VirtualMode` 를 잠깐 꺼야 한다).
- 검색은 백과사전에 합쳤다(사용자 결정 2026-12-24): 검색 단추·단축키(`setting_window_button_12`)는 백과사전의 맨 위 "전체 검색" 마디를 연다(`ShowSearch`. 장소·발견물·퀘스트·서고 지도·아이템·인물의 줄을 모두 모은 `m_search_rows` 에서 찾고, 찾는 말이 없으면 줄이 없다. "x,y" 를 적고 Enter 면 그 좌표로 간다). 위쪽의 "장소 표시" 체크 상자는 지금 목록에 나온 줄의 장소를 지도에 밝힌다(`spot.SetSpotList`, `spot.type.list`). 옛 검색 창(`find_form2`)은 장소 목록 창으로만 남아 있고, 표시 메뉴의 "장소 표시 때 장소 목록 창 띄우기"(`show_spot_list`, 기본 꺼짐)를 켰을 때만 저절로 뜬다. 화면 확인은 `--show-linked 검색:<말>`.
- 백과사전의 아이템 묶음(사용자 요청 2026-12-24): 아이템 DB 전체를 묶음(교역품, 장비품, 선박, 선박 부품, 조선 재료, 레시피, 스킬·테크닉, 소비품·그 밖. `game_info_form.DICT_GROUPS` 가 `items.xml` 의 type 을 묶는다)으로 보이고, 장소 칸은 파는 곳이다. 더블클릭하면 "연결"로 가고 거기서 더블클릭하면 도시 창이 열린다(도시 창 ↔ 백과사전을 오간다). 인물에게서 얻는 것(스킬 배우는 곳, 우대 보고, 레시피)도 여기 있고, "연결"은 인물 이름으로도 찾는다. 화면 확인은 `--show-linked 백과:<묶음>`.
- 도시 창의 칩 아래에는 필터 줄이 있다(`item_window` 의 `m_filter_*`): 목록 안 검색, 퀘스트의 계열, 서고 지도의 "발견물이 있는 것만", "끝낸 것 제외". 퀘스트·서고 지도·발견물 목록에는 체크 상자가 있다.
- `gameinfo` 파일의 `이름=-` 는 자리를 모르는 항목이다(`point.has_pos` 가 false. 지도에는 나오지 않고 목록에만 나온다). `16_treasure_hunt`·`17_pursuit`(트레져 헌트·추구. 목적지의 자리)·`18_legacy`(레거시. 자리 없음)는 `make_place_info.py` 가 만든다. `place/place.xml`(던전·보상)·`discovery/library_maps.xml`(서고 지도)·`quest/quest_list.xml`(퀘스트) 의 퀘스트·서고 지도 항목의 `id` 는 조이의 페이지 번호다. 퀘스트의 `kind` 는 일반이면 계열(모험·상인·해양), 아니면 종류(칙명, 전직 등)다.
- `database/place/fieldmaps/` — 필드·던전 지도 그림 311 장과 `index.xml`(장소, 제목, 파일, 지도 출처). 도시 창의 "지도" 단추가 연다(`form/field_map_form.cs`, `database/field_maps.cs`. 창 아래에 지도 출처와 조이를 표시한다). `python tools/make_field_maps.py <dhoDatabase.sqlite3> <pages.tsv> --download` 가 만든다. `pages.tsv` 는 조이의 필드·던전 페이지에서 모은 그림 주소(imgur)다. 그림을 만든 사람의 허락은 받지 않았고 출처만 표시한다(사용자 결정 2026-12-22). 화면 확인은 `--show-linked 지도:<장소>`.
- `database/discovery/NN_name.xml`, `database/guide/NN_name.xml` — 게임 자료 창의 분류. 파일을 추가하면 분류가 늘고 코드 수정은 필요 없다(형식은 위 "자리와 형식"). 옛 텍스트 형식(`이름=x,y` 는 지도 표시 좌표, `// 제목` 은 이후 좌표의 구역명, 나머지는 설명문. UTF-8 BOM)은 `database/gameinfo/*.txt` 에 넣으면 읽는다.
- 런타임 생성 폴더: `temp\`(항로도·해역), `memo\`, `SS\`, `map\`. 설정은 `gvtrademap_cs.ini`에 `IIniSaveLoad.IniLoad/IniSave` 구현(`GlobalSettings`, `KeyAssignManager`)으로 저장된다.

### 게임 화면 읽기·시세·공유 (2026-12-25 추가)

- **화면 읽기**(`gvo/gvo_screen_reader.cs`, 설정 `read_game_screen`): 캡처한 게임 창에서 도시 이름·동맹국, 교역소 구입·매각 창의 줄(화살표 색으로 줄과 등락을 찾는다), 대화의 대폭락·폭락·남돌을 읽는다. 약 1초에 한 번 돈다. 거래 창이 도시 이름 줄을 가리므로 마지막으로 읽은 도시를 기억한다(`m_game_city`).
  - 품목 이름은 **그림 비교가 먼저**다(`gvo/gvo_text_match.cs`): 게임 글꼴은 굴림 14px(안티에일리어싱 없음)이라 교역품 이름을 같은 글꼴로 그려 밝은 픽셀과 맞춘다. 안 맞으면(띄어쓰기가 있는 이름 등) Windows 글자 인식(`library_cs/utility/win_ocr.cs`, 리플렉션으로 부르므로 SDK 참조가 없다)으로 읽고 `MatchName` 이 비슷한 자모(ㅁ/ㅇ 등)를 봐준다. 둘 다 쓰는 것은 사용자 결정이다.
  - 재고 0 인 줄은 화살표와 글자가 절반 밝기다(`DIM`). 가격은 "17 500"처럼 띄어 읽히기도 한다.
  - 실제 게임 화면이 있어야 확인된다. 저장해 둔 캡처로 돌리는 시험 프로그램은 저장소에 없다(작업 PC 의 임시 폴더에만 있었다).
- **시세**(`database/market_price.cs`, `temp\market_price.txt`): 도시·품목별 최신 값 + 변한 내역(12개까지, 누가 올렸는지 포함). 7일 보관. 도시 창의 "시세" 쪽 필터: 매입/매각, 3시간 넘은 것 감추기, 공유받은 것 제외(`LatestMine`). 도시의 대폭락·폭락·남돌(`database/market_state.cs`)은 3시간 뒤 지워지고 그동안 배경색이 흐려진다.
- **가격 자료가 없는 품목**: 기본가가 0 이하이면 칸을 비운다(-1 을 보이지 않는다. 사용자 결정). 화면에서 읽은 시세로 100% 가격을 구해 `temp\learned_price.txt` 에 두고 채운다(`learned_price`). 자료에 가격이 있는 품목은 건드리지 않는다.
- **관세**: 따로 입력받지 않고 기본가와 실제 가격의 차이로 어림한다(사용자 결정). 국가 순위·개척도시(`database/nation_rank.cs`)는 공식 홈페이지 첫 쪽에서 시작할 때 한 번 받는다. 내성항은 넣지 않는다.
- **디스코드 공유**(`discord_share.cs`, `form/discord_form.cs`): 웹훅 주소 하나로 쓰고 읽는다(봇 토큰을 쓰지 않는다). 웹훅 이름은 "교역Map#번호" 형식이다. 주소는 ini 에 DPAPI 로 암호화해 둔다. **웹훅 주소를 저장소·문서·커밋에 적지 말 것.** 올린 사람별로 서버를 고치거나 받지 않게 할 수 있다(`setting.GetServerFix`).
- **관세는 계산하지 않는다**(사용자 결정 2026-12-26: 복잡하다): `apply_tax_rate` 가 `GvoWorldInfo.TaxRate` 를 늘 0 으로 두어 목록의 가격은 기본 가격이다. 설정 창에는 "시세는 인식한 가격 그대로 반영하고 관세 적용 여부는 판단하지 않는다"는 안내만 있다(툴팁의 관세 문구도 뺐다). 관세율 고르기·관세를 더한 가격 표시를 되살리지 말 것(`tax_rate` 설정과 `GetTaxPrice` 는 코드에만 남아 있다).
- **설정 창의 쪽**(2026-12-26): 기본 설정(서버·국가 + "고급 설정" 상자: 위도·경도선, 스크린샷, 이름의 글꼴·크기, 도시 기호) / 지도 설정(지도 고르기 + 범례. 사용자 결정: 지도와 그 지도에 그릴 것을 함께 고른다. 기본 설정과 같은 패널에서 상자만 바꿔 보인다, `split_basic_page`) / 게임 화면 자동 인식("캡처"라고 부르지 않는다. 상자 없이 한 줄씩: 인식 주기, 읽기 켜기 + 동맹국·시세·폭락폭등·조선(`read_domain`·`read_price`·`read_state`·`read_build`), 알림 + 알릴 종류, 확인용 표시. 읽기 상태 줄은 뺐다) / 정보 공유 / 항로도 및 기타 설정(옛 "항로도 설정"과 "기타"를 기타의 자리에 합쳤다, `merge_routes_and_other`. 기타 상자는 글을 줄여 세 칸으로 놓고 뜻은 툴팁에 둔다. 조선 카운터와 "서버·있는 곳 표시"가 나란히 있다) / 키보드 할당 / 버전 정보. 지도 설정 쪽의 이름은 "지도 설정 및 범례"다. 단추는 확인 / 적용 / 취소이고 "적용"은 창을 닫지 않고 반영한다(`store_settings`, `Applied`). `--show-linked 설정:<번호>` 의 번호는 옛 쪽 번호이고 `setting_form2.OLD_PAGES` 가 바꾼다.
- **범례와 표시**(사용자 결정 2026-12-26, `setting_form2.init_legend`): 지도에 그리는 것의 범례가 곧 켜고 끄는 자리다(도시·장소 탭은 줄마다 "기호"와 "이름"을 따로 켜고 끈다. 도시 / 상륙지·교외 / 2차 필드·농장은 서로 따로 켜고 끈다(사용자 결정 2026-12-26. `map_icon_mask`·`map_name_mask` 의 비트 1·2·4. 옛 `map_icon`·`map_draw_names` 는 "하나라도 그리는가"만 맞춰 둔다). 도시·장소와 발견물 탭에는 "모두 켜기 / 모두 끄기" 단추가 있다. "큰 아이콘" 설정은 효과가 없어 뺐다. 발견물 탭의 "크게 확대하면 글자가 적힌 큰 점으로"(`map_big_badge`, 기본 꺼짐)를 켜야 200% 이상에서 글자 배지가 된다. 해역 줄의 기호는 풍향 화살표(`map_draw_wind`)이고 해역 이름과 따로다. 탭: 도시·장소, 발견물·퀘스트, 메모 아이콘, 재해, 항로 예상선, 항로·그 밖). 도시·장소와 발견물·퀘스트의 선택은 지도 그림마다 기억한다(`setting.GetMapView`, ini `[map_view]`, `map_view.Pack/Unpack`. 지도가 바뀌면 `update_map_view` 가 적용). 도시·장소의 항목을 켜면 "이 지도 그림에 이름·기호가 이미 있음"은 저절로 꺼진다. "이 지도 그림에 이름·기호가 이미 있음"을 켜면 도시·이름·발견물이 모두 꺼지고, 기억해 둔 것이 없는 지도는 이것을 켠 상태로 시작한다(`map_view.DefaultView`. 화면 비교는 ini 에 `map0=keep` 을 적어 이 기본값을 피한다)(검색의 장소 표시는 별개로 나온다). 표시 메뉴에는 자주 쓰는 것만 두고 "범례·표시 설정..."이 이 쪽을 연다.
- **디스코드 공유의 동의와 켜기**(사용자 결정 2026-12-26): 안내문·동의 체크 상자를 쪽에 두지 않고 "디스코드로 공유하기"를 켤 때 확인 창으로 묻는다. 공유는 프로그램을 켤 때마다 꺼진 상태로 시작한다(`discord_enable` 을 ini 에서 읽지 않는다. 주소 등은 남는다). 공유 상태 줄도 뺐다(알림으로 뜬다).
- **업데이트 확인은 막아 두었다**(사용자 결정 2026-12-26: 다른 사람의 판과 엇갈리지 않게. 버전은 1.5.0): `def.ENABLE_UPDATE_CHECK = false`. 시작할 때의 확인과 설정 창의 단추·체크 상자가 동작하지 않는다(코드는 남아 있다).
- **알림**(`add_toast`): 읽거나 받은 것을 지도 아래에 잠깐 띄운다(설정 `show_toast`). 종류별로 켜고 끈다(`toast_mask` 의 비트: 있는 곳, 동맹국, 시세, 폭락·폭등, 조선, 공유받은 것. `add_toast` 의 둘째 인자. 0 은 사용자가 직접 한 일의 응답이라 늘 뜬다). 글머리는 서버의 긴 이름이다.
- **서버·지금 있는 곳 막대**(`info_windows`, `get_where_text`): 이자일수 위에 쌓인다. 서버는 첫 글자만 쓴다(폴·헬·에, `GetServerShortString`. 사용자 결정 2026-12-26). 있는 곳은 굵지 않은 글자이고 다섯 글자를 넘으면 네 글자 + "…"(온전한 이름은 툴팁). 색으로 종류를 구분한다: 바다 하늘색, 도시 흰색, 상륙지·교외 주황. 값은 새로 읽힌 것(측량 좌표의 해역, 도시 이름 줄)이 들어올 때만 바뀌고 못 읽은 동안에는 마지막 값을 둔다(사용자 결정: 빈 값은 기존 값 유지. 지우면 깜빡인다). 설정은 "항로도 및 기타 설정"의 기타 상자(`show_where`).
- **조선 자동 인식**(`gvo_screen_reader.read_build_window`·`read_build_chat`, 설정 `read_build`): 조선 창에서 배 종류와 "필요한 건조일수 N일"을 읽어 두었다가(3분 안), 채팅의 "○○의 건조를 주문했습니다."로 조선 카운터를 시작하고 "진수가 무사히 끝났습니다"로 끝낸다. "앞으로 N일은 걸린다네" 대화는 읽지 않는다(사용자 결정). 정보 창의 막대는 "남은조선 N일"(다 되면 "완성", 건조 중이 아니면 "없음", 건조일수를 모르면 "조선일수 N일". `GetBarLabel`·`GetBarString`. "남은조선"은 사용자가 고른 말이다)이고, 필요한 날이 차면 "조선 완성" 알림이 한 번 뜬다(`TakeJustDone`). 실제 게임에서 주문 → 완성까지 확인했다(2026-12-26).
- **게임 창의 크기는 실제 픽셀로 구한다**(`gvo_capture_base.FindGvoWindow`. `SetThreadDpiAwarenessContext`): 게임 창이 화면 배율이 다른 모니터에 있으면 `GetClientRect` 가 1280 을 1536 으로 돌려주어, 창의 오른쪽·아래에서 재는 것(측량 좌표, 나침반, 채팅)이 모두 어긋났다. 화면 읽기의 `crop_content`(검은 여백 잘라내기)는 그 보완으로 남아 있다.
- **국기 비교**(`gvo_screen_reader.Diff`·`FindFlags`): ±1 픽셀 밀림과 밝기 차이(30%~340%)를 맞춰 비교하고, 겹친 창 아래에서 어두워진 국기도 찾는다(테두리보다 안쪽이 뚜렷이 밝은가로 판정). 국기는 게임 지도의 툴팁("도시 / 동맹국 [국기] 나라", "나라영지")에서 저절로 배워 `temp\flags` 에 두고, 없으면 함께 배포하는 기본 국기 `database/world/flags/나라.png`(일곱 나라. 사용자의 게임 화면에서 배운 24x16 그림, 사용자 결정 2026-12-26)를 쓴다. 모르는 국기를 그림으로 띄워 묻는 창은 띄우지 않는다(`ask_flag` 는 코드만 남아 있다). 툴팁의 글자는 3배·4배·2배로 키워 차례로 읽는다(함부르크는 2배에서만 읽힌다). 아는 나라의 국기는 `other_N.png`(특수 국가)로 넣지 않는다.
- **키보드 할당**(`lib.cs` 의 `init_key_assign`): 묶음은 지도 / 열기 / 표시 / 게임 연동 / 도시 창 / 창 / 폴더·사이트. ini 에는 `KeyFunction` 이름으로 저장하므로 화면의 이름·묶음은 바꿔도 된다. enum 값을 지우거나 이름을 바꾸면 사용자의 할당이 사라진다. 일본 서버용 `setting_window_button_01/02` 는 목록에서만 뺐다.
- **백과사전의 "있는 곳"**: "연결" 마디는 없앴다(사용자 결정, 설계안 A). 줄을 고르면 상세 칸 위의 목록(`m_places`)에 같은 이름이 있는 장소가 나오고, 도시 창에서 더블클릭하면 전체 검색에서 그 이름의 줄이 골라진다(`ShowLinked`). 체크 상자는 끝냄을 기록하는 줄(발견물, 퀘스트, 서고 지도, 메모리얼 앨범)에만 있다.
- **메모리얼 앨범**(`discovery/19_memorial_album.xml`): `python tools/make_joy_memorial.py` 가 조이 목록(`tools/_raw/joy/memorialAlbum/list.tsv`)에서 만든다. 앨범이 구역, 넣을 항목이 점(자리 없음)이다. 상세 쪽(`pages/<번호>.txt`)이 있으면 그것의 항목·보상·보상 NPC 를 쓴다(2026-12-25 에 170 쪽을 모두 받아 다시 만들었다: 항목 1,231 개, 잘린 앨범 0). 상세 쪽이 없는 앨범만 목록의 항목(3개까지)을 쓰고 "(일부)"가 붙는다. 항목 이름이 바뀌면 사용자의 체크가 풀린다.
- 분류 이름: 화면에서는 교역소주인→교역품, 도구점주인→도구점, 대장장이→공방 등으로 부른다(`GetGroupName`). 파일의 그룹 이름(`m_group_name_tbl`)은 그대로다.

### library_cs

`directx`(SkiaSharp 그리기 래퍼, 스프라이트, 폰트, 자체 윈도우 시스템), `utility`(ini, 키 할당, 스크린 캡처, win32 래퍼), `gvo_base`(게임 특화 파싱·DB 베이스), `net`/`gvo_net_base`(TCP), `PanelManager`. **`useful_win32`는 솔루션에 포함되지 않은 레거시**로 `utility`가 대체했다.

`utility/IIni.cs`, `utility/EnumParser*.cs`, `gvo_base/ShipPartsDataBase.cs`는 배포된 exe에서 역컴파일해 복원한 파일이다(헤더에 `Assembly location:` 주석이 남아 있음). 스타일이 다른 것은 의도된 것이 아니라 출처 때문이다.

## 작업 시 주의사항

- **인코딩·서식**: 모든 `.cs`는 UTF-8 **with BOM** + CRLF + 탭 들여쓰기다. 이걸 바꾸면 diff가 파일 전체로 번진다. 데이터 파일도 원래 인코딩(예: `データフォーマット.txt`는 Shift-JIS)을 유지할 것.
- **주석 언어**: 원본 일본어 주석은 한글화가 끝났다(2026-08). 지금 소스에 남아 있는 일본어는 **전부 의도적으로 남긴 것**이므로 번역하지 말 것:
  - (2026-10 정리 완료) `gvo_map_cs_chat_base.cs` 의 `AddAnalizeList()` 패턴, `gvo_chat_base.cs` 의 예금 이자 패턴은 한국어판 게임 문구로, `gvo_item_database.cs` 의 `m_ajust_name_list`·분류 switch 와 `world_info.cs` 의 `update_rename()` 은 한국어 데이터 표기로 교체됐다. 이들은 여전히 **게임 출력·데이터 문자열과 글자 단위로 대조하는 값**이므로 띄어쓰기·문장부호(예: `에게 승리했습니다！`의 전각 느낌표)를 "다듬지" 말 것. 바꿀 때는 실제 게임 로그나 `item/items.xml` 로 확인한다.
  - `library_cs/utility/useful.cs`, `library_cs/directx/d3d_device.cs` 의 `"メイリオ"` — Windows 폰트 이름(Meiryo)이라 바꾸면 폰트를 찾지 못한다.
  - `library_cs/utility/SFMT.cs`, `RandomBase.cs` — 제3자 라이브러리(Copyright © Rei HOBARA 2007), Shift-JIS 인코딩. 손대지 말 것.
- **네이밍**: 필드는 `m_` 접두사, 메서드·지역변수는 snake_case가 다수(일본어 원본 스타일). 새 코드도 주변 파일 스타일을 따를 것.
- **그리기는 `d3d_device` 를 거친다**: 앱(`gvtrademap_cs/`)에서 SkiaSharp 를 직접 쓰지 않는다. 텍스쳐는 `gv_texture`(`CreateTexture`/`CreateRenderTexture`), 텍스쳐에 그리기는 `BeginRenderTo`/`EndRenderTo`(겹쳐 쓸 수 있다), 깊이·합성은 `SetDepthTest`/`SetAdditiveBlend`, 반복해서 그리는 아이콘·이름은 `gv_sprite_batch` + `sprites.DrawBatch` 를 쓴다.
- **깊이(z)**: SkiaSharp 에는 깊이 버퍼가 없다. 깊이 판정이 켜져 있으면 그리기를 모아 두었다가 먼 것(z 가 큰 것)부터 그리고, 같으면 나중에 호출한 것이 앞이다. **`SetDepthTest` 를 부르는 순간 모아 둔 것이 모두 그려지므로**, 그 뒤에 그리는 것은 z 가 더 커도 앞에 나온다(본인 배는 각도선을 모두 그린 뒤에 그린다). `DrawText` 와 `line.Draw` 는 z = 0(맨 앞)이다. 그리기를 모아 둔 동안 텍스쳐를 `Dispose` 하지 말 것.
- **글자**: `gv_font` 가 GDI 로 글자의 농도 그림을 만들어 쓴다(글꼴에 없는 글자를 Windows 가 이어 주기 때문). 같은 문자열은 그림을 다시 쓴다.
- **지도의 이름(도시·상륙지·해역)**: `nameTexture` 가 화면에 나올 글자 크기 그대로 텍스쳐를 만들고(늘여 그리면 흐려진다), 크기가 바뀌면 다시 만든다. 크기는 `설정 크기 × 화면 배율 × min(1.5, 지도 배율^(확대 따라가기))` 이다(`draw_infonames.get_name_size`). 다시 만드는 데 0.2~0.3초가 걸리므로 휠로 확대하는 동안에는 `DeferBuild` 로 미루고 그동안만 늘여 그린다. 이름의 위치는 `draw_infonames.place_names` 가 지도 배율·설정이 바뀔 때마다 정한다: 중요한 것부터(수도 → 조합 도시 → 도시 → 상륙지 → 해역) 아이콘 둘레의 빈 자리에 놓고, 자리가 없으면 그리지 않는다. `world/worldinfos.xml` 의 이름 오프셋은 어느 쪽에 둘지의 힌트로만 쓰고 각도는 쓰지 않는다. 지도 좌우가 이어지므로(유럽이 이음매에 있다) 겹침 판정은 한 바퀴 떨어진 자리도 함께 본다. 글꼴·크기는 설정 창의 "도시, 해역 이름"(`map_name_*`)이며 `font` 폴더에 넣은 글꼴 파일도 고를 수 있다.
- **왼쪽 아래 단추 줄**(`window/setting_window.cs`): 항로 기록 상태 한 줄 + 글자가 붙은 단추 5개(검색, 항로, 내 배, 표시, 설정). 크기는 화면 배율과 글자 크기를 따른다. 켜 두고 쓰는 표시 항목(항로선, 말풍선, 재해, 메모 아이콘, 각도선, 공유, @Web, 항로 기록)은 단추로 늘어놓지 않고 `gvtrademap_cs_form.ShowDisplayMenu` 의 메뉴에 둔다. 기능은 여전히 `KeyFunction.setting_window_button_NN` 으로 실행하므로 단축키는 그대로다. 아이템 창의 너비는 `setting_window.BASE_WIDTH` 를 따른다. 확대·축소 단추는 `window/zoom_window.cs`(오른쪽 아래). 장소 표시 중에는 그 왼쪽에 노란 "× 장소 표시 해제 (N 곳)" 단추가 나온다(사용자 요청 2026-12: Esc·우클릭 메뉴로는 끄기 어렵다). 단추 줄과 오른쪽 정보 창(`info_windows.cs`)의 글자는 `font_type.ui`(화면 배율을 따르는 글꼴)로 그리고, 크기도 글자 크기에서 계산한다(고정 픽셀 값을 쓰지 말 것). 상태 줄은 기록 꺼짐 / 게임 창 없음 / 측량 좌표 없음 / 기록 중을 구분한다.
- **첫 실행 안내**: 설정에 `is_shown_first_guide` 가 없으면 로딩 뒤 안내 창을 한 번 띄운다. 창이 떠 있으면 화면 비교가 멈추므로 `scenes.ps1` 은 ini 에 이 값을 1 로 적는다. 앱을 직접 띄워 시험할 때도 마찬가지다.
- **지도 배율**: 30%~500%. 휠·단추는 정해진 칸만 쓴다(`gvtrademap_cs_form.ZOOM_SCALES`: 100% 까지 10% 씩, 그 뒤 120, 145, 170, 200, 240, 290, 340, 400, 500). 확대할수록 그리는 것을 단계별로 늘린다(`draw_infonames` 의 `SCALE_CITY/SEA/SHORE/ALL`: 조합 도시 → 모든 도시 → 해역명 → 1차 상륙지 → 나머지. `SCALE_ALL` 부터는 이름을 둘 쪽의 힌트로 첫째 오프셋 `StringOffset1` 을 쓴다. "큰 아이콘" 설정을 없앤 뒤에도 그대로 두어야 이름 자리가 바뀌지 않는다). 기준값은 칸과 칸 사이에 둔다.
- **해역(안전·무법) 표시**: `sea_area.cs` 의 위치·크기와 `worldmap_mask.png` 는 너비 4792 지도 기준이다. 지도 그림의 너비가 다르면(`worldmap_r.png` 는 4096) `get_map_ratio` 로 맞춰 그린다. 해역을 추가할 때도 4792 기준 픽셀로 적는다.
- **늘 안전한 해역**: 유럽 근해(흑해 제외)는 변동과 상관없이 안전해역 색으로 칠한다(`sea_area.m_always_safe`. 설정 창·저장 대상이 아니다). 범위는 `python tools/make_safe_mask.py` 가 지도 그림의 해역 경계선을 읽어 만든 `map/worldmap_safe_mask.png` 다. 해역 목록과 출처(인벤 게시글 두 건)·확인이 덜 된 해역은 스크립트 머리말에 있다. 목록을 바꾸면 스크립트를 다시 돌리고 `sea_area.cs` 의 범위 두 줄을 출력값에 맞춘다.
- **검색·항로도 목록 창의 위치**: 화면 좌표가 아니라 메인 창 기준으로 기억하고(`m_find_offset` 등), 띄울 때 메인 창이 있는 화면 안으로 넣는다. ini 에는 종전처럼 화면 좌표로 저장한다.
- **도시 기호**: 본거지(원 안의 별) > 조합 도시(겹원, `draw_infonames.is_big_city`) > 그 밖의 도시(네모. 상륙지 등이 동그란 점이라 네모로 구분한다)이고 이슬람권은 파란색이다. 건물 그림은 쓰지 않기로 했다(2026-12). 크기는 설정 창의 "도시 기호"(`map_city_icon_size`, 기본 80%). 장소의 점(상륙지·교외·2차 필드, 게임 자료의 표시)도 이 설정을 따라 커진다(기본에서 그림의 1.3 배, `icons.DOT_SCALE`). 기호와 점은 흰 테두리 안쪽에 같은 색의 진한 띠를 둔다(밝은 땅 위에서 윤곽이 서게. 사용자 요청 2026-12: 점이 작고 잘 안 보인다). `icons.SetCityIcon` 이 `map_capital` 부터 6칸의 사각형을 바꿔 넣으므로, 부른 뒤에는 `GvoWorldInfo.RefreshDrawRects` 와 묶음 다시 만들기가 따라야 한다(`draw_infonames.update` 가 한다).
- **지도의 점은 모양이 종류, 색이 세부 분류다**(사용자 결정 2026-12, `docs/design/legend_recommend.png`). 도시는 네모·겹원·별(빨강, 이슬람권 파랑. 내륙 도시는 작은 자홍 네모, 개척도시는 작은 초록 네모), 걸어 들어가는 곳은 원(상륙지 하늘, 교외 주황, 2차 필드는 내륙 도시와 같은 자홍, 농장은 개척도시와 같은 초록), 게임 자료는 그 밖의 모양 + 짙은 색이다.
- **게임 자료의 점**(`database/game_info.cs`): 분류 이름에 들어 있는 말로 모양·색·글자를 정한다(`STYLES`: 침몰선 마름모, 낚시 역삼각형, 기상 삼각형, 천문 별, 발견물 십자, 보물지도 가위표, 재조사 깃발, 퀘스트 핀, 던전 아치. 모르는 분류는 `EXTRA_COLORS` 를 차례로 받는다). 흰 모양(`icons.map_shape_*`, `make_icons.py` 의 `SHAPES` 와 같은 순서) 위에 색을 입힌 모양을 겹쳐 그리므로 색마다 그림을 두지 않는다. 설정 `map_big_badge` 를 켰으면 지도를 200% 이상 키울 때 같은 색 원에 글자 하나를 쓴 배지로 바뀐다(`BADGE_ZOOM`. 기본 꺼짐). 여러 건이 묶인 점은 우클릭 메뉴에 "끝낸 것으로 표시"를 내지 않는다(`FindMarker` 가 null). 도시·상륙지 아이콘이나 다른 분류의 점과 같은 자리에 오면 그 둘레의 대각선 자리에 비켜 놓고(`get_layout`. 아이콘 범위는 `draw_infonames.GetIconBoxes`), 같은 자리의 같은 분류는 점 하나로 묶어 툴팁에 이름을 모두 적는다. 한 자리 둘레에 붙이는 점의 수는 배율에 따라 줄이고(`get_badge_max`: 100% 미만 1, 145% 미만 2, 200% 미만 3, 그 위 6), 넘치는 분류는 작은 회색 "그 밖" 점 하나로 모은다(사용자 요청 2026-12: 너무 겹친다). 좌표가 있는 분류는 표시 메뉴에도 모양·색과 함께 나와 바로 켜고 끄며, 메뉴의 "범례"가 전체를 보여 준다.
- **끝낸 것 표시**: 게임 자료의 점은 지도 우클릭 메뉴나 게임 자료 창의 체크 상자로 "끝냄"을 표시한다. 끝낸 점에는 초록 체크(`icons.map_check`)가 붙고, 표시 메뉴의 "끝낸 것은 숨기기"를 켜면 그리지 않는다. `temp\game_info_done.txt` 에 `분류<탭>이름<탭>x,y` 로 저장한다(첫 줄 `#hide_done` 은 숨기기 설정). 자료 파일의 이름·좌표가 바뀌면 그 표시는 풀린다.
- **재조사 보상·진입 퀘스트·던전의 점**: `discovery/13~15_*.xml`(`13_resurvey_reward`, `14_entry_quest`, `15_dungeon`) 는 `make_place_info.py` 가 `place/place.xml`(던전·보상)·`discovery/library_maps.xml`(서고 지도)·`quest/quest_list.xml`(퀘스트) 과 함께 만든다(장소의 좌표에 찍힌다. 손으로 고치지 말 것).
- **지도 위 아이콘의 방식**: 지도에 그리는 것(도시 기호, 장소 점, 메모·배·재해 아이콘)은 검은 테두리를 쓰지 않는다(작게 그리면 깨져 보인다). 흰 바깥 테두리 + 옅은 그림자이고, 그림이 있는 아이콘은 도형과 같은 색의 진한 테두리를 쓴다(`make_icons.py` 의 `SOFT`, `icon(..., soft=True)`). 창 안에 그리는 아이콘(단추 줄, 도시 창)은 검은 테두리 그대로다. 도시는 지도를 줄였을 때도 같은 기호를 쓴다.
- **도시 기호는 이름보다 위에 그린다**(`draw_citytop_proc`). 본거지 기호는 조합 도시보다 조금만 크게 그린다(`SetCityIcon` 의 0.82). 이름은 다른 아이콘과 위아래로도 간격을 두고 놓는다.
- **이름과 기호의 겹침**: 도시 이름은 아이콘 바로 옆에 바짝 붙여 둔다(간격은 화면 배율 픽셀). 빈 자리 가운데서도 다른 도시의 기호가 가까이에 없는 자리를 먼저 고른다(두 기호 사이에 낀 이름은 어느 쪽 것인지 알 수 없다). 작은 도시의 이름은 다른 도시의 기호를 덮지 않고 숨긴다. 바로 놓을 자리가 없으면 옆에서 기울이고(`place_tilted` 의 far 0), 그것도 안 되면 멀리 보내지 않고 다른 아이콘을 덮는다(상륙지의 점 먼저, 없으면 다른 도시 기호. 사용자 결정 2026-12: 이름이 멀어지는 것보다 겹치는 편이 낫다). 확대해도 글자는 설정 크기의 1.5 배까지만 커진다(`draw_infonames.NAME_ZOOM_MAX`).
- **이름의 크기와 기울임**: 이름은 등급에 따라 작게 쓴다(`nameTexture.GetSizeRatio`: 해역·본거지·조합 도시 100%(셋은 같은 크기, 사용자 결정. 가장 큰 것이 설정 크기 그대로다) > 도시 88% > 보급항·상륙지 80%. 기본 글자 높이는 12). 도시 이름은 바로 놓을 자리가 없으면 아이콘 옆에서 기울여 놓는다(`place_tilted`, 25° 만 쓴다. 더 가파른 각도는 넣지 않기로 했다). 아이콘 바로 옆에서만 기울이고 떨어뜨려 놓지 않는다(다른 도시의 이름으로 보인다). 기운 이름이 다른 도시의 기호 곁을 지나도 안 된다. 자리가 없으면 그리지 않는다. 본거지와 상륙지는 기울이지 않는다.
- **지도에서 누르기·툴팁의 판정**: 화면에서 누른 자리는 `GvoWorldInfo.FindInfoAt` 으로 찾는다. 그려진 아이콘과 이름 위에서만 잡히고(`draw_infonames.HitTest`. 자리를 정할 때 범위를 기록한다), 겹치면 아이콘이 먼저, 가운데가 가까운 것이 잡힌다. 좌표만으로 찾는 `FindInfo(Point)`(지도 픽셀 ±10)는 도시가 모인 곳에서 사각형이 서로 겹치므로 화면 입력에는 쓰지 않는다(암스테르담이 로테르담·헤르데르를 가렸다). 숨겨진 이름은 누를 수 없지만 아이콘은 누를 수 있다.
- **장소 연결선**: 도시 → 교외 → 2차 필드, 상륙지 → 2차 필드처럼 걸어서 들어가는 곳은 실선, 도시 사이의 육로(마르세이유-파리, 보스턴-오마하 등)는 점선으로 잇는다(`draw_infonames.draw_links_proc`. 아이콘 밑에 깔리게 먼저 그리고, 양쪽 아이콘이 모두 보이는 배율에서만 그린다). 자료는 `database/world/links.xml` 이고 `python tools/make_links.py <dhoDatabase.sqlite3>` 가 dhoSQL 의 `field.entrance` 와 `city."입구"` 에서 만든다(손으로 고치지 말 것. dhoSQL 에 없고 지도 그림에만 있는 길은 스크립트의 `EXTRA`). 표시 메뉴의 "장소 연결선"(`draw_place_links`)으로 켜고 끄며, 툴팁에 "들어가는 곳 / 이어진 곳"으로도 나온다. 대상(카라반)·운하는 자료가 없어 그리지 않는다. 점선은 `d3d_line.Dash`.
- **스프라이트 배율**: 가로와 세로 배율이 다르면 `ArgumentException` 이 난다(`DrawAtlas` 가 지원하지 않음).
- **창 배경을 지우지 않는다**: 메인 창의 `OnPaintBackground` 를 되살리면 다시 그릴 때마다 회색으로 깜빡인다.
- **버전 문자열**: 릴리스 시 `def.VERSION`(정수)과 `def.WINDOW_TITLE`, 저장소 루트 `version.dat`(1행째 = 새 VERSION, 2행째 이후 = 업데이트 내용)을 함께 갱신한다. `version.dat` 은 master 에 올라가야 사용자에게 보인다.
- **알려진 quirk**: `gvtrademap_cs.csproj`의 `utility` ProjectReference GUID가 `{154900C4-...}`(= `useful_win32`의 GUID)로 잘못 적혀 있다. 실제 `utility.csproj`는 `{793B3A37-...}`다. 경로 기준으로는 정상 빌드되므로 굳이 손대지 말고, "고친다"며 `useful_win32`를 참조하게 만들지 말 것.
- **데이터 커밋**: `database/` 갱신은 커뮤니티 기여자(백지훈, Seyren, 데이셔넬 등)가 제공한 자료를 반영하는 작업이다. 커밋 메시지에 출처를 남기는 관례가 있고, 스키마는 유지한 채 값만 갱신한다. 2026-10 의 일본어 잔재 정리는 인벤 대항해시대 DB(dho.inven.co.kr — robots 허용, 요청 간격을 둘 것), 직접 번역을 출처로 했다.
  - **출처 순서(2026-11~)**: ① dhoSQL(오프라인 조이 DB, 2025-10 기준, https://github.com/dhosql/dhoSQL 의 `sql/dhoDatabase.sqlite3`. DB 파일은 저장소에 넣지 않는다. 저장소에 라이선스 표시는 없으나, 가공한 데이터의 공개 배포는 허락받았다고 저장소 소유자가 확인함, 2026-12-20) ② 2025-10 이후 바뀐 내용은 조이 사이트(ssjoy.org) — 운영자 허락 조건: 크롬을 직접 조종해 **시간당 100페이지 미만**. 다른 방식의 자동 수집은 하지 않는다 ③ 인벤.
  - **KR v2.0.4(연이v) 데이터는 쓰지 않는다**(재배포 금지). 무엇을 보여 줄지 정할 때만 참고하고, 구조·데이터·문구를 따라 하지 않는다. 2.0.4 에서 옮겨 온 게임 자료(침몰선·낚시·기상·해역조사 좌표, 타로, 철도, 부관 표)와 cityinfos 추가분은 2026-11 에 dhoSQL 로 바꾸거나 뺐다.
  - 일본 쪽 출처: 원본 이후 갱신된 유일한 포크는 `bN2DhXKD/gvtrademap_cs`(2023-06~2024-05, 일본 서버 월드 통합 대응). 신규 장소·풍향만 가져왔다(좌표는 지도 픽셀이라 공통 도시로 게임 좌표 환산). 아이템·도시별 교역품은 정리 wiki(gvo.gamedb.info — robots 허용, **Crawl-delay 60**)를 쓴다. gvdb.mydns.jp 는 robots 가 일반 봇을 막으므로 자동 수집하지 않는다.
  - `item/items.xml` 의 항목은 번호(id)·상태(status)·분류(type)·이름(name)·설명(본문)이다. 상태 `등록` 은 dhoSQL 에 있는 아이템으로 `tools/import_dhosql.py` 가 dhoSQL 기준(이름·분류, 설명은 dhoSQL 상세 표 또는 이전 행)으로 매번 새로 만든다. 상태 `미등록` 은 dhoSQL 에 없는 이름(일본판 이름의 임시 번역 등)으로, 스크립트가 지우지 않고 그대로 둔다. 앱은 미등록 아이템 툴팁에 상태를 표시한다. 상태가 없는 옛 형식(`item_db.txt`)도 읽는다. **이름이 같고 분류가 다른 아이템은 행을 따로 둔다**(단검, 닭, 보닛 등. 앱이 `is_group_type` 으로 그룹에 맞는 행을 고른다). 등록 행은 손으로 고치지 말고, 미등록 행을 고치거나 추가한다. 등록 행의 ID 는 dhoSQL 의 번호이자 조이의 페이지 번호다(판매 목록에만 있는 이름은 0). 앱은 목록 우클릭의 "아이템 정보를 대항해시대 조이에서 열기"에서 이 번호로 `gvo_def.URL_ITEM`(`?document_srl=번호`, 조이가 종류에 맞는 페이지로 넘긴다)을 연다. 번호가 0 이거나 미등록이면 이 메뉴는 꺼진다. 아이템 이름을 바꾸면 `tools/item_renames.tsv`(옛 이름→새 이름)에 남긴다.

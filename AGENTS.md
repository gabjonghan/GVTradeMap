# AGENTS.md

AI 코딩 도구(Claude Code, Codex 등)가 이 저장소에서 일할 때 읽는 안내다.
구조·빌드·규칙의 본문은 [CLAUDE.md](CLAUDE.md) 에 있고, 여기에는 꼭 지켜야 할 것과 문서의 위치만 적는다. 둘이 다르면 CLAUDE.md 가 맞다.

## 이 저장소

「대항해 교역Navi」. 대항해시대 Online 교역MAP C#(`gvtrademap_cs`)의 한국어판 포크(2026-12-30 에 이름을 바꿨다). Windows Forms + SkiaSharp(CPU), .NET Framework 4.8, x86.

## 문서

| 문서 | 내용 |
|---|---|
| [CLAUDE.md](CLAUDE.md) | 빌드, 아키텍처, 데이터 파일, 작업 시 주의사항(전체) |
| [docs/work-status.md](docs/work-status.md) | 지금까지 한 일과 남은 일 |
| [docs/data-design.md](docs/data-design.md) | 자료 파일의 구조·형식, 조이 자료의 수집 → 대조 → 반영 흐름과 규칙 |
| [docs/qa-checklist.md](docs/qa-checklist.md) | 확인 방법과 사람이 직접 눌러 봐야 하는 항목 |
| [.claude/skills/joy-collect/SKILL.md](.claude/skills/joy-collect/SKILL.md) | 게임 자료를 조이에서 모아 앱 데이터로 만드는 절차 |

## 꼭 지킬 것

- **서식**: `.cs` 는 UTF-8 BOM + CRLF + 탭. C# 은 7.3 까지. 데이터 파일은 원래 인코딩을 유지한다.
- **확인**: 고친 뒤에는 `python tools/build_run.py <빈 폴더>` 로 만든 앱을 실제로 띄워 본다. 컴파일 통과나 파서만 돌린 결과를 "앱에서 된다"고 보고하지 않는다. 단위 테스트는 `--tests`, 화면 비교는 `tools/smoke/scenes.ps1` + `compare.py`.
- **그리기**: 앱에서 SkiaSharp 를 직접 쓰지 않고 `d3d_device` 를 거친다.
- **만든 파일은 손으로 고치지 않는다**: `place/city.xml` 의 판매 품목, `place/place.xml`(던전·보상)·`discovery/library_maps.xml`(서고 지도)·`quest/quest_list.xml`(퀘스트), `quest/quest.xml`·`discovery/treasuremap.xml`·`discovery/discovery.xml`, `ship/ship.xml`·`item/recipebook.xml`, `world/links.xml`, `discovery/13~19_*.xml`, `map/gv_pics20.png` 등은 `tools/` 의 스크립트가 만든다. 스크립트를 고쳐 다시 돌린다.
- **자료의 출처**
  - 순서: dhoSQL(오프라인 조이 DB) → 조이(ssjoy.org) → 인벤.
  - 조이는 운영자 허락 조건이 있다: **크롬으로 직접 열기만, 시간당 100 쪽 미만.** fetch·curl·크롤러를 쓰지 않는다. 봇 검증 화면은 풀거나 누르지 않는다. 절차는 `joy-collect` 스킬에 있다.
  - **KR v2.0.4(연이v) 데이터는 쓰지 않는다**(재배포 금지).
  - 그림을 밖에서 가져오면 출처·라이선스 표시가 따라야 한다.
- **비밀 값**: 디스코드 웹훅 주소, 사용자의 ini 를 저장소·문서·커밋 메시지에 넣지 않는다. 시험용 주소도 마찬가지다.
- **게임 연동**: 게임 창의 화면 그림만 읽는다. 게임의 메모리·통신·입력에는 손대지 않는다. 화면 읽기는 실제 게임 화면이 있어야 확인되므로, 확인하지 못한 것은 그렇게 적는다(CLAUDE.md 의 "게임 화면 읽기·시세·공유").
- **사용자 데이터가 걸린 이름**: `KeyFunction` enum 이름(단축키 저장), 게임 자료의 항목 이름·좌표(끝냄 체크 저장)를 바꾸면 사용자가 기록한 것이 사라진다. 바꿀 때는 알리고 한다.
- **커밋·푸시·PR 병합·릴리스는 요청이 있을 때만** 한다. 커밋 메시지는 한국어로 쓰고 데이터 갱신은 출처를 적는다.
- **일본어로 남아 있는 문자열**(`"メイリオ"`, `SFMT.cs` 등)과 게임 문구와 대조하는 문자열은 다듬지 않는다(CLAUDE.md 의 "주석 언어").

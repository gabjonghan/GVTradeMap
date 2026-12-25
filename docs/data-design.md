# 자료의 구조와 수집·반영 흐름 (2026-12-25)

앱이 읽는 게임 자료(`gvtrademap_cs/database/`)를 어떻게 나누고, 무엇을 적고, 조이에서 모은 것을 어떻게 맞춰 넣는지를 적는다.
규칙의 세부와 앱 쪽 동작은 저장소 루트의 `CLAUDE.md`("데이터 파일")에, 수집 절차는 `.claude/skills/joy-collect/SKILL.md` 에 있다.

## 1. 정한 것 (사용자 결정 2026-12-24 ~ 25)

| 결정 | 내용 |
|---|---|
| 계층 구조 + XML | `database/` 를 목적별 폴더로 나누고 `world/webicons.txt` 를 뺀 모두를 XML(UTF-8, CRLF)로 둔다 |
| 파일 이름은 영문 | 게임 자료 파일은 `NN_english.xml`. 화면에 나오는 한글 분류 이름은 파일 안의 `<gameinfo name>` |
| 분류마다 파일 하나 | 조이에서 새로 모은 것을 `_new`·`_추가` 파일로 따로 두지 않고 같은 파일에 합친다 |
| 칸 이름은 영문, 뜻은 주석 | 요소·속성 이름은 영문. 한글 뜻은 파일 머리의 `<!-- [칸 이름] … -->` |
| 모든 자료에 출처와 수집한 날 | 맨 위 요소의 `src`·`at` 이 파일 전체의 값, 줄에 따로 있으면 그 줄은 그것을 따른다 |
| 최종 기준은 조이 | dhoSQL(2025-10)은 1차 자료다. 조이에서 직접 모아 대조가 끝난 분류부터 조이 값으로 바꾼다 |
| 받은 그대로는 따로 | 조이 원본은 `tools/_raw/joy/`(git 제외)에 두고 커밋하지 않는다 |

`src` 값: `joy`(조이에서 직접 수집), `dhosql`(1차 자료), `inven`, `original`(원본 교역MAP), `map`(지도 그림에서 계산), `manual`(손으로 적음).
`at` 값: 수집한 날(연-월-일), 자료의 기준 달(연-월), 모르면 `unknown`.

## 2. 폴더와 파일

항목 수는 2026-12-25 기준이다. "조이 줄"은 `src="joy"` 가 붙은 줄의 수다.

| 파일 | 내용 | 파일 전체의 src / at | 항목 | 조이 줄 |
|---|---|---|---|---|
| `world/worldinfos.xml` | 도시·해역·상륙지(좌표, 종류, 언어, 시설) | original / unknown | 546 | 서안·사마르칸드는 `manual` |
| `world/sea_regions.xml` | 해역 번호와 이름 | map / 2026-12-21 | 125 | |
| `world/links.xml` | 장소 사이의 길(걸어 들어가는 곳, 도시 사이 육로) | dhosql / 2025-10 | 119 | |
| `world/joy_pages.xml` | 장소 이름 → 조이 쪽 번호 | dhosql / 2025-10 | 435 | |
| `world/domaininfo.xml` | 동맹국(사용자가 바꾼 값의 기본) | manual / unknown | | |
| `world/webicons.txt` | @web 아이콘(서버 형식 그대로의 텍스트) | | | |
| `place/city.xml` | 도시별 판매 품목, 인물, 조선공, 부관, 보상 | dhosql / 2025-10 | 19,321 | 2,980 |
| `place/place.xml` | 던전·유적·진입 퀘스트·재조사 보상 | dhosql / 2025-10 | 265 | |
| `place/fieldmaps/index.xml` + 그림 | 필드·던전 지도 311 장 | joy / 2026-12-22 | 311 | |
| `discovery/01_shipwreck.xml` | 침몰선 | dhosql / 2025-10 | 285 | |
| `discovery/02_fishing.xml` | 낚시 | dhosql / 2025-10 | 94 | |
| `discovery/03_weather.xml` | 기상현상 | dhosql / 2025-10 | 77 | |
| `discovery/04_astronomy.xml` | 천문 | dhosql / 2025-10 | 52 | |
| `discovery/11_city_discovery.xml` | 도시 발견물 | dhosql / 2025-10 | 686 | |
| `discovery/12_treasure_map.xml` | 보물지도 | dhosql / 2025-10 | 1,047 | |
| `discovery/13_resurvey_reward.xml` | 재조사 보상 | dhosql / 2025-10 | 171 | |
| `discovery/14_entry_quest.xml` | 진입 퀘스트 | dhosql / 2025-10 | 40 | |
| `discovery/15_dungeon.xml` | 던전 | dhosql / 2025-10 | 35 | |
| `discovery/16_treasure_hunt.xml` | 트레져 헌트 | dhosql / 2025-10 | 57 | 1 |
| `discovery/17_pursuit.xml` | 추구 | dhosql / 2025-10 | 107 | 18 |
| `discovery/18_legacy.xml` | 레거시 | dhosql / 2025-10 | 91 | |
| `discovery/19_memorial_album.xml` | 메모리얼 앨범 | joy / 2026-12-25 | 637 | 파일 전체 |
| `discovery/library_maps.xml` | 도시 서고의 지도 | dhosql / 2025-10 | 1,693 | |
| `discovery/discovery.xml` | 발견물의 상세 글 | dhosql / 2025-10 | 3,773 | |
| `discovery/treasuremap.xml` | 보물지도의 상세 글 | dhosql / 2025-10 | 1,128 | |
| `quest/quest_list.xml` | 도시별 퀘스트 목록 | dhosql / 2025-10 | 6,929 | 53 |
| `quest/quest.xml` | 퀘스트의 상세 글 | dhosql / 2025-10 | 5,071 | 72 |
| `item/items.xml` | 아이템(번호, 상태, 분류, 이름, 설명) | dhosql / 2025-10 | 10,676 | 새 교역품 23 건(줄 표시는 없음) |
| `item/itemtype.xml` | 교역품 분류와 등급 | original / unknown | 485 | |
| `item/recipebook.xml` | 레시피 책의 내용 | dhosql / 2025-10 | 523 | |
| `ship/ship.xml` | 배의 성능·조선 정보 | dhosql / 2025-10 | 692 | |
| `ship/shipparts.xml` | 선박 부품 | original / unknown | | |
| `guide/04_constellation_survey.xml` 등 5 개 | 글로 된 자료(별자리조사, 육지조사, 해역조사, 부관, 이벤트) | manual / unknown | | |
| `manual/extra.xml` | 손으로 적는 장소 자료(아크로폴리스) | manual / 2026-12-22 | 13 | |

## 3. 형식

형식은 네 가지다. 칸의 뜻은 각 파일 머리의 주석에 있다(`tools/dblayout.py` 의 `LEGENDS` 가 넣는다).

```xml
<!-- 장소별 묶음: place/city.xml, place/place.xml, discovery/library_maps.xml, quest/quest_list.xml, manual/extra.xml -->
<cityinfo_root src="dhosql" at="2025-10">
  <cityinfo name="보스턴">
    <group name="[교역]">
      <item name="강철" option="*" price="…" investment="8000k" progress="80,000" kind="교역품 (공업품)" src="joy" at="2026-12-25" />
    </group>
  </cityinfo>
</cityinfo_root>

<!-- 지도의 점·표: discovery/NN_*.xml, guide/NN_*.xml -->
<gameinfo name="추구" src="dhosql" at="2025-10">
  <text>분류 설명</text>
  <group name="구역">
    <point name="이름" x="…" y="…" />      <!-- x·y 가 없으면 자리를 모르는 항목(목록에만 나온다) -->
  </group>
</gameinfo>

<!-- 상세 글: quest/quest.xml, discovery/discovery.xml, discovery/treasuremap.xml -->
<details kind="퀘스트"><entry name="이름" id="조이 번호">글</entry></details>

<!-- 아이템: item/items.xml -->
<items><item id="조이 번호" status="등록" type="분류" name="이름">설명</item></items>
```

- `place/city.xml` 의 `price` 는 판매 품목이면 가격(교역소는 세금을 뺀 기본가), `option` 이 있는 줄(인물·퀘스트·보상)이면 내용 글이다.
- 가격을 모르면 `-1` 이고 화면에서는 빈칸이다.
- 장소 이름은 `world/worldinfos.xml` 과 글자 그대로 같아야 한다(다르면 앱이 조용히 버린다).

## 4. 조이 자료의 흐름

```
수집 (크롬을 직접 조종, 시간당 100 쪽 미만)
  └ tools/_raw/joy/<분류>/list.tsv, pages/<번호>.txt        받은 그대로. git 제외
대조 (고치지 않는다)
  ├ tools/check_joy.py        목록의 칸(이름, 난이도 등)을 1차 자료와
  └ tools/check_joy_city.py   도시 상세의 판매 품목을 place/city.xml 과
      └ tools/_raw/joy/_report/*.tsv   줄별 결과(번호가 있어 조이의 그 쪽을 열어 볼 수 있다)
반영 (다시 돌려도 같다)
  ├ tools/make_joy_quest.py     새 퀘스트 → quest/quest_list.xml, quest/quest.xml, 16·17 번 분류
  ├ tools/make_joy_memorial.py  메모리얼 앨범 → discovery/19_memorial_album.xml
  └ tools/make_joy_city.py      도시의 판매 품목 → place/city.xml
머리 주석과 src·at
  └ tools/put_legend.py         모든 XML 에 다시 넣는다(dblayout.write 로 쓰는 도구는 저절로)
```

### 도시의 쪽에서 판매 품목 읽기

- 조이의 도시 쪽은 판매자가 탭이고 화면에는 첫 탭만 보인다. 수집할 때 보이지 않는 탭의 표를 "숨은 표"로 함께 저장한다.
- 숨은 표에는 판매자 이름이 없어 탭 이름의 순서로 맞춘다. 탭 수와 표 수가 다르면 그 도시는 건너뛴다(232 쪽 모두 맞았다).
- 댓글에 표를 붙여 넣은 쪽이 있다. 보이는 부분은 "정보 등록" 줄까지만 읽는다.
- 판매자 → 묶음: 교역소주인 `[교역]`, 도구점 주인 `[도구]`, 대장장이(도제 포함) `[공방]`, 조선소주인 `[배]`, 무기장인 `[대포]`, 제재소장인 `[추가장갑]`, 돛제작자 `[돛]`, 조각가 `[선수상]`, 그 밖은 `[행상인]`(판매자 이름을 `npc` 에).
- 교역소 가격은 조이 값(세금 포함)을 1.143 으로 나눈 기본가로 적는다.

### 반영 규칙 (`make_joy_city.py`)

| 경우 | 처리 |
|---|---|
| 값이 다르다 | 조이 값으로 바꾼다(가격, 필요 투자, 발전도, 시대, 분류) |
| 조이 쪽 칸이 비었다 | 지금 값을 둔다 |
| 조이에만 있는 품목 | 그 묶음 끝에 넣는다 |
| 앱에만 있는 품목 | 지우지 않는다 |
| 조이의 이름이 아이템 목록에 없고, 같은 묶음에서 가격이 같은 한 쌍 | 이름이 바뀐 것으로 보고 이름을 바꾼다 |
| 같은 이름을 여러 판매자가 판다 | 판매자가 같은 줄끼리 하나씩 짝짓는다(`check_joy_city.match`). 이름이 정확히 같은 것, 값까지 같은 것부터 짝짓고 ♂·♀ 는 다른 품목으로 본다. 앱의 줄에 `npc` 가 없으면 그 묶음의 판매자 누구와도 짝지을 수 있다. 대장장이 도제는 대장장이와 같은 판매자로 치고 이름을 적지 않는다(사용자 결정. 도제의 줄은 대장장이에 없는 품목만 더한다). 짝이 없는 조이의 줄은 넣고(기본 판매자가 아니면 `npc` 를 적는다), 짝이 없는 앱의 줄은 건드리지 않는다 |
| 조이의 "길드 개척도시" 쪽 | 지도의 개척도시 자리 20 곳 모두에 같은 내용으로 넣는다 |
| 지도에 없는 도시 | 넣지 않는다(작전본부, 가나돌 사령부) |

고치거나 넣은 줄에는 `src="joy"` 와 수집한 날이 붙는다.

## 5. 2026-12-25 의 대조와 반영

목록 대조(번호가 같은 항목끼리):

| 분류 | 조이 | 앱 | 같음 | 다름 | 조이에만 | 한 것 |
|---|---|---|---|---|---|---|
| 퀘스트 | 5,071 | 4,999 | 4,939 | 60 | 72 | 조이에만 있던 72 건을 넣음. 다른 60 건은 아직 |
| 교역품 | 663 | 636 | 632 | 4 | 27 | 새 23 건을 아이템 목록에 넣음. 파란고추 → 풋고추 |
| 도시 | 232 | 230 | 230 | 0 | 2 | 서안·사마르칸드를 넣음(자리는 어림) |
| 필드 | 563 | 555 | 551 | 4 | 8 | 아직(이름이 바뀐 4 곳, 새 8 곳) |
| 던전 | 35 | 35 | 35 | 0 | 0 | |

도시 상세의 판매 품목(232 도시):

| | 같음 | 다름 | 조이에만 | 앱에만 |
|---|---|---|---|---|
| 반영 전 | 12,581 | 156 | 272 | 46 |
| 반영 뒤 | 12,881 | 87 | 16 | 26 |

- 남은 "다름" 101 줄: 조이 쪽 칸이 비어 앱의 값을 둔 것(공방의 필요 투자 80 줄 등)과 세비야 공방.
- 남은 "조이에만" 16 줄: 작전본부와 가나돌 사령부(각 8 줄).
- 이름을 바꾼 품목: 엑스플로더포 8문 → 익스플로더포 8문(조이에서도 8문만 바뀌어 있다), 전투선 → 판옥선, 파란고추 → 풋고추. `items.xml`·`ship.xml`·`recipebook.xml`·`itemtype.xml`·`quest.xml` 의 이름도 함께 바꾸고 `tools/item_renames.tsv` 에 적었다.
- 조이 값이 의심스러운 것: 간디아의 범용 중형 도선 100,000(다른 도시는 1,000,000). 조이 값대로 넣었다.
- 서안(4900, 3345)과 사마르칸드(3010, 3120)는 조이에 좌표가 없어 실제 경위도를 주변 도시의 좌표에 맞춰 어림했다. 길은 운대산–서안, 서안–사마르칸드.

## 6. 아직 하지 않은 것

- 수집이 남은 것: 던전 상세, 발견물 목록, 메모리얼 앨범 상세의 나머지, 선박·레시피·장비품·소비품·보물지도 목록, 새 분류. 해상 NPC 와 논전 콤보는 모으지 않는다. 렐릭 단서·연구·장식품·아이템 효과·아이템 상점·연성은 뒤로 미뤘다.
- 대조가 남은 것: 도시·필드·던전의 이름 밖의 칸(지역, 해역, 문화, 언어, 입구, 층, 랭크), 도시 쪽의 보상·인물·시설, 퀘스트의 다른 60 건, 발견물.
- `check_joy.py` 는 아직 앱 파일이 아니라 1차 자료(dhoSQL 표)와 견준다.
- `place/city.xml` 의 인물·조선공·부관 묶음은 출처(원본, 인벤)가 줄에 적혀 있지 않다.
- 수집한 날을 앱 화면에 보이는 것.
- `import_dhosql.py`·`make_place_info.py`·`make_details.py` 로 파일을 새로 만들면 조이로 반영한 줄이 사라진다. 뒤에 `make_joy_city.py`·`make_joy_quest.py` 를 다시 돌려야 하고, 아이템 목록에 넣은 새 교역품 23 건과 바꾼 이름은 다시 넣어야 한다.

## 리뷰 뒤 고친 것 (2026-12-25)

커밋 `ad05a6f` 를 Codex 로 리뷰해 나온 것을 고쳤다.

- 짝짓기가 판매자를 가리지 않고 같은 이름의 첫 줄을 고쳤다. 샌프란시스코의 한자 동맹 인장(조합 마스터 400)이 여행자상인의 5,000 으로 바뀌었고, 개척도시의 "부관의 육전 기록"은 사무원 세 명 가운데 한 줄만 들어갔고, 예테보리의 여성용 스웨덴 민족 의상에 시대가 빠졌다. 위 표의 규칙으로 바꾸고 반영 전 파일(`git show ad05a6f~:…/city.xml`)에서 다시 반영했다. 대조 도구도 같은 짝짓기를 쓴다(전에는 가장 잘 맞는 줄 하나를 여러 번 써서 누락이 "같음"으로 세어졌다).
- 대조 결과에 "앱 중복"(출처 말고 모두 같은 줄이 둘)을 더했다. 지금은 0 건이다.
- 쪽의 본문 경계("정보 등록")를 먼저 정하고 그 안에서만 "판매 아이템"을 찾는다. 탭 수와 표 수가 다른 쪽은 견주지 않는다.
- 줄의 속성은 정규식이 아니라 XML 로 읽는다(값에 `"` 가 있으면 작은따옴표로 적힌다).
- `make_joy_quest.py`: 뿌리 요소에 `src`·`at` 이 붙은 뒤로 새 도시를 넣을 자리를 찾지 못했다. 자리를 찾지 못하면 파일을 열기 전에 멈춘다.
- 조이에서 온 아이템 줄(`items.xml` 의 새 교역품 23 건과 이름을 바꾼 3 건, `ship.xml` 의 판옥선, `itemtype.xml` 의 풋고추)에 `src="joy"`·`at` 을 붙였다. `dblayout.read_items`·`write_items` 가 이 두 칸을 지닌다.
- `worldinfos.xml` 의 도시 번호(`index`)가 암스테르담과 상트 페테르부르크에서 겹쳤다(10). 상트 페테르부르크를 조이 쪽 번호 59391 로 바꿨다. 앱은 이 번호를 읽고 되쓰기만 한다.


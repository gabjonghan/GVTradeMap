# -*- coding: utf-8 -*-
"""자료 파일의 자리와 형식(2026-12 에 계층 구조 + XML 로 정리)

tools 의 스크립트는 경로를 여기서 가져다 쓴다. 앱 쪽 경로는 gvtrademap_cs/def.cs 에 있고 둘이 같아야 한다.

    database/
      world/      worldinfos.xml  sea_regions.xml  links.xml  shortcuts.xml  step_spots.xml  events.xml  domaininfo.xml  webicons.txt
      place/      city.xml(도시별 판매 품목·인물)  place.xml(던전·유적·재조사 보상)  fieldmaps/
      discovery/  NN_이름.xml(지도의 점: 침몰선, 낚시, 보물지도 …)  library_maps.xml(도시 서고의 지도)
                  discovery.xml  treasuremap.xml(상세 글)
      quest/      quest_list.xml(도시별 퀘스트 목록)  quest.xml(상세 글: 의뢰 내용·공략)
      item/       items.xml  itemtype.xml  recipebook.xml
      ship/       ship.xml  shipparts.xml
      guide/      NN_이름.xml(글로 된 자료: 부관, 이벤트 …)
      manual/     extra.xml(손으로 적는 자료)  renames.xml(이름이 바뀐 자료)

webicons.txt 만 텍스트다(서버에서 받는 파일과 같은 형식이어야 한다).
"""
import io
import os
import re
from xml.sax.saxutils import escape, quoteattr

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DB = os.path.join(ROOT, "gvtrademap_cs", "database")


def p(*a):
    return os.path.join(DB, *a)


WORLDINFOS = p("world", "worldinfos.xml")
SEA_REGIONS = p("world", "sea_regions.xml")
LINKS = p("world", "links.xml")
CITY = p("place", "city.xml")
PLACE = p("place", "place.xml")
FIELDMAPS = p("place", "fieldmaps")
DISCOVERY_DIR = p("discovery")
GUIDE_DIR = p("guide")
LIBRARY_MAPS = p("discovery", "library_maps.xml")
DETAIL_DISCOVERY = p("discovery", "discovery.xml")
DETAIL_TREASUREMAP = p("discovery", "treasuremap.xml")
QUEST_LIST = p("quest", "quest_list.xml")
DETAIL_QUEST = p("quest", "quest.xml")
ITEMS = p("item", "items.xml")
RECIPEBOOK = p("item", "recipebook.xml")
SHIP = p("ship", "ship.xml")
EXTRA = p("manual", "extra.xml")
DONE_RENAMES = p("manual", "renames.xml")      # 이름이 바뀐 자료(앱이 끝냄 기록을 새 이름으로 옮긴다)

HEAD = '<?xml version="1.0" encoding="utf-8"?>'


def text(s):
    """XML 본문으로. XML 에 쓸 수 없는 제어 문자는 뺀다"""
    return escape(re.sub(r"[\x00-\x08\x0b\x0c\x0e-\x1f]", "", s))


def attr(s):
    return quoteattr(re.sub(r"[\x00-\x08\x0b\x0c\x0e-\x1f]", "", str(s)))


# 칸 이름(영문)의 한글 뜻. 파일마다 머리에 주석으로 넣는다(사용자 결정 2026-12-25: 저장 이름은 영문, 뜻은 주석으로)
# 뿌리 요소 이름 → 줄들. 칸을 더하거나 뜻을 바꾸면 여기를 고치고 python tools/put_legend.py 를 돌린다
LEGEND_MARK = "[칸 이름]"
_SRC = ["  src      이 줄의 출처 (없으면 파일의 src 와 같다)",
        "  at       이 줄을 수집한 날 (없으면 파일의 at 과 같다)"]
_ROOT = ["맨 위 요소의 src, at  파일 전체의 출처와 수집한 날. 줄에 src·at 이 따로 있으면 그 줄은 그것을 따른다",
         "  src 값   joy = 대항해시대 조이에서 직접 수집, dhosql = 1차 자료(오프라인 조이 DB), inven = 인벤, original = 원본 교역MAP, map = 지도 그림에서 계산, manual = 손으로 적음",
         "  at 값    수집한 날(연-월-일) 또는 자료의 기준 달(연-월). unknown = 모름"]

# 파일 전체의 출처와 수집한 날(database/ 기준 경로 → (src, at)). 모든 자료에 수집한 날이 있어야 한다(사용자 결정 2026-12-25)
# 조이 자료로 바꾼 파일은 여기를 joy 와 그날로 고친다. 표에 없는 파일은 src="unknown"
FILE_STAMPS = {
    "world/worldinfos.xml": ("original", "unknown"),
    "world/sea_regions.xml": ("map", "2026-12-21"),
    "world/field_objects.xml": ("map", "2027-01-01"),
    "world/field_steps.xml": ("dhosql", "2027-01-02"),      # tools/make_field_steps.py. 글은 공략, 자리는 판단한 값
    "world/links.xml": ("dhosql", "2025-10"),
    "world/nanban.xml": ("inven", "2026-02-05"),
    "world/events.xml": ("inven", "2026-12-30"),
    "world/shortcuts.xml": ("manual", "2026-12-31"),
    "world/step_spots.xml": ("manual", "2027-01-01"),
    "world/ports.xml": ("joy", "2026-12-25"),
    "world/recommend.xml": ("inven", "2016-02-05"),     # tools/make_recommend.py. 줄마다 출처가 따로 있다
    "world/joy_pages.xml": ("dhosql", "2025-10"),
    "world/domaininfo.xml": ("manual", "unknown"),
    "place/city.xml": ("dhosql", "2025-10"),
    "place/place.xml": ("dhosql", "2025-10"),
    "place/fieldmaps/index.xml": ("joy", "2026-12-22"),
    "place/fieldmaps/marks.xml": ("map", "2027-01-02"),     # tools/make_map_legend.py
    "discovery/library_maps.xml": ("dhosql", "2025-10"),
    "discovery/discovery.xml": ("dhosql", "2025-10"),
    "discovery/treasuremap.xml": ("dhosql", "2025-10"),
    "discovery/19_memorial_album.xml": ("joy", "2026-12-25"),
    "discovery/20_legacy_piece.xml": ("joy", "2026-12-26"),
    "discovery/21_relic.xml": ("joy", "2026-12-26"),
    "place/sea.xml": ("joy", "2026-12-26"),
    "quest/quest_list.xml": ("dhosql", "2025-10"),
    "quest/quest.xml": ("dhosql", "2025-10"),
    "item/items.xml": ("dhosql", "2025-10"),
    "item/itemtype.xml": ("original", "unknown"),
    "item/recipebook.xml": ("dhosql", "2025-10"),
    "ship/ship.xml": ("dhosql", "2025-10"),
    "ship/shipparts.xml": ("original", "unknown"),
    "manual/extra.xml": ("manual", "2026-12-22"),
    "manual/renames.xml": ("joy", "2026-12-26"),
}
for _n in ("01_shipwreck", "02_fishing", "03_weather", "04_astronomy", "11_city_discovery", "12_treasure_map", "13_resurvey_reward",
           "14_entry_quest", "15_dungeon", "16_treasure_hunt", "17_pursuit", "18_legacy"):
    FILE_STAMPS["discovery/%s.xml" % _n] = ("dhosql", "2025-10")
FILE_STAMPS["discovery/18_legacy.xml"] = ("joy", "2026-12-26")   # tools/make_joy_legacy.py
FILE_STAMPS["discovery/05_land_survey.xml"] = FILE_STAMPS["discovery/06_sea_survey.xml"] = ("inven", "2026-12-31")   # tools/make_survey.py
for _n in ("04_constellation_survey", "09_aide", "10_event"):
    FILE_STAMPS["guide/%s.xml" % _n] = ("manual", "unknown")


# 백과사전의 어느 묶음 아래에 보일지(<gameinfo menu>). 없으면 끝냄을 적는 분류는 "발견물", 글·참고 표는 "자료"
# 조이 목록으로 만드는 파일(tools/make_joy_lists.py 의 LISTS)은 그 표가 여기에 더한다
GAMEINFO_MENUS = {
    "discovery/16_treasure_hunt.xml": "트레져 헌트·레거시",
    "discovery/17_pursuit.xml": "트레져 헌트·레거시",
    "discovery/18_legacy.xml": "트레져 헌트·레거시",
    "discovery/20_legacy_piece.xml": "트레져 헌트·레거시",
    "discovery/21_relic.xml": "트레져 헌트·레거시",
    "guide/04_constellation_survey.xml": "발견물",
    "discovery/05_land_survey.xml": "발견물",
    "discovery/06_sea_survey.xml": "발견물",
    "guide/09_aide.xml": "인물",
    "guide/10_event.xml": "이벤트",
    "guide/87_era_goods.xml": "캐릭터",
    "guide/88_rare_goods.xml": "교역품",
}


# 조이 목록으로 만드는 참고 표(tools/make_joy_lists.py)
# (조이 분류, 파일, 화면 이름, 묶음)
JOY_LISTS = [
    ("job", "30_job", "직업", "캐릭터"),
    ("skill", "31_skill", "스킬 목록", "캐릭터"),
    ("title", "32_title", "호칭", "캐릭터"),
    ("courtRank", "33_court_rank", "작위", "캐릭터"),
    ("certificate", "34_certificate", "추천장", "캐릭터"),
    ("protection", "35_protection", "가호", "캐릭터"),
    ("major", "36_major", "전공", "캐릭터"),
    ("tarotCard", "37_tarot_card", "타로 카드", "캐릭터"),
    ("pet", "38_pet", "애완동물", "캐릭터"),
    ("skillRefinementEffect", "39_skill_refinement", "스킬 연성 효과", "캐릭터"),
    ("research", "44_research", "연구", "캐릭터"),
    ("researchAction", "45_research_action", "연구 행동", "캐릭터"),
    ("transmutation", "46_transmutation", "변성연금", "캐릭터"),
    ("debateCombo", "47_debate_combo", "논전 콤보", "캐릭터"),
    ("cityNpc", "40_city_npc", "도시 인물", "인물"),
    ("aide", "41_aide_list", "부관 목록", "인물"),
    ("ganador", "42_ganador", "가나돌", "인물"),
    ("marineNpc", "43_marine_npc", "해상 NPC 목록", "인물"),
    ("cannon", "50_cannon", "대포", "선박"),
    ("studdingSail", "51_studding_sail", "보조돛", "선박"),
    ("figurehead", "52_figurehead", "선수상", "선박"),
    ("extraArmor", "53_extra_armor", "추가장갑", "선박"),
    ("specialEquipment", "54_special_equipment", "특수장비", "선박"),
    ("sailorEquipment", "55_sailor_equipment", "선원 장비", "선박"),
    ("crest", "56_crest", "문장", "선박"),
    ("shipDecor", "57_ship_decor", "선박 데코", "선박"),
    ("shipMaterial", "58_ship_material", "선박 재료", "선박"),
    ("shipBaseMaterial", "59_ship_base_material", "선박 기본 재질", "선박"),
    ("gradePerformance", "60_grade_performance", "그레이드 성능", "선박"),
    ("gradeBonus", "61_grade_bonus", "그레이드 보너스", "선박"),
    ("equippedEffect", "65_equipped_effect", "장비효과", "아이템"),
    ("treasureBox", "66_treasure_box", "트레져박스", "아이템"),
    ("itemShop", "67_item_shop", "아이템 샵", "아이템"),
    ("itemEffect", "68_item_effect", "아이템 효과", "아이템"),
    ("nation", "70_nation", "국가", "세계"),
    ("culture", "71_culture", "문화", "세계"),
    ("region", "72_region", "지역", "세계"),
    ("portPermit", "73_port_permit", "입항허가", "세계"),
    ("liner", "74_liner", "정기선", "세계"),
    ("privateFarm", "75_private_farm", "개인 농장", "세계"),
    ("historicalEvent", "76_historical_event", "역사적 사건", "세계"),
    ("furniture", "80_furniture", "가구", "아파트"),
    ("installationEffect", "81_installation_effect", "설치 효과", "아파트"),
    ("ornament", "82_ornament", "장식품", "아파트"),
    ("event", "85_event", "이벤트 목록", "이벤트"),
    ("relicClue", "86_relic_piece", "렐릭 피스", "트레져 헌트·레거시"),
]
FILE_STAMPS["guide/87_era_goods.xml"] = ("joy", "2026-12-30")
FILE_STAMPS["guide/88_rare_goods.xml"] = ("inven", "2024-08-27")   # tools/make_rare_goods.py
# 목록이나 상세를 2026-12-26 뒤에 (더) 받은 분류
JOY_DATES = {"research": "2026-12-30", "researchAction": "2026-12-30", "transmutation": "2026-12-30", "relicClue": "2026-12-30"}
JOY_DATES.update(dict.fromkeys(("itemShop", "itemEffect", "ornament", "debateCombo", "marineNpc", "major", "ganador", "extraArmor"), "2027-01-01"))
JOY_DATES.update(dict.fromkeys(("shipBaseMaterial", "specialEquipment", "shipDecor", "crest", "liner", "gradePerformance", "figurehead"), "2027-01-02"))
for _c, _f, _n, _m in JOY_LISTS:
    GAMEINFO_MENUS["guide/%s.xml" % _f] = _m
    FILE_STAMPS["guide/%s.xml" % _f] = ("joy", JOY_DATES.get(_c, "2026-12-26"))


def rel_of(path):
    return os.path.relpath(path, DB).replace("\\", "/") if path else ""


def stamp_of(path):
    rel = os.path.relpath(path, DB).replace("\\", "/") if path else ""
    return FILE_STAMPS.get(rel, ("unknown", "unknown"))
LEGENDS = {
    "cityinfo_root": [
        "cityinfo  장소 하나",
        "  name     장소 이름 (world/worldinfos.xml 의 이름과 같아야 한다)",
        "group     장소 안의 묶음",
        "  name     묶음 이름: [교역] 교역품, [도구] 도구점, [공방] 대장장이, [인물], [배], [조선공], [대포], [추가장갑], [돛], [행상인], [부관], [할 일] 보상·던전, [선수상], [서고 지도], [퀘스트]",
        "item      줄 하나 (파는 품목, 인물, 퀘스트 …)",
        "  name     이름",
        "  price    가격. option 이 있는 줄(인물, 퀘스트, 보상 등)에서는 내용 글",
        "  option   줄의 종류: 없음 = 파는 품목, ~ = 글, s = 스킬, h = 우대 보고, % = 레시피, ^ = 주점 종업원",
        "  kind     분류 (아이템의 종류, 퀘스트의 계열·종류, 보상의 종류)",
        "  investment  필요 투자",
        "  progress    필요 발전도 (숫자가 없으면 \"필요\")",
        "  era      파는 시대",
        "  npc      파는 NPC",
        "  note     입수 방법",
        "  via      퀘스트의 중간 목적지: 공략 글에 나오는 장소를 차례대로 \" > \" 로 이은 것 (tools/make_quest_route.py 가 적는다)",
        "  title    퀘스트를 끝내면 받는 호칭 (tools/make_quest_title.py 가 적는다. \"때를 아는 자(시대)\" 를 달면 그 시대의 물품을 산다)",
        "  id       조이 쪽 번호"] + _SRC,
    "items": [
        "item      아이템 하나. 본문 = 설명",
        "  id       조이 쪽 번호 (0 = 번호 없음)",
        "  status   상태: 등록 = 조이에 있는 이름, 미등록 = 조이에 없는 이름",
        "  type     분류",
        "  name     게임 속 이름 (쉼표를 쓰지 않는다)",
        "  sub      부기명: 게임에서 이름이 같은 아이템을 가르는 꼬리표(괄호·♂♀. 조이의 표기). 앱은 name 뒤에 붙여 한 이름으로 쓴다",
        "  text_src, text_at  설명(본문)만 다른 곳에서 온 줄의 설명의 출처와 날"] + _SRC,
    "gameinfo": [
        "gameinfo  분류 하나",
        "  name     분류 이름 (화면에 나오는 이름)",
        "  check    0 = 체크 상자가 없는 참고 표",
        "  menu     백과사전에서 이 분류가 놓이는 묶음 (캐릭터, 인물, 선박 … 없으면 발견물 또는 자료)",
        "text      분류 설명",
        "group     구역 (해역, 장소, 테마, 앨범 …)",
        "  name     구역 이름",
        "  reward, npc, place  (메모리얼 앨범) 완성 보상 아이템, 보상을 주는 사람, 그 사람이 있는 곳",
        "  kind, note, id      (메모리얼 앨범) 앨범의 분류, 앨범 설명, 조이 쪽 번호",
        "point     항목 하나. 본문 = 상세 글",
        "  name     이름",
        "  x, y     게임 좌표 (없으면 자리를 모르는 항목: 목록에만 나온다)",
        "  note     한 줄 설명"] + _SRC,
    "details": [
        "details   상세 글 묶음",
        "  kind     종류 (퀘스트, 지도, 발견물)",
        "entry     항목 하나. 본문 = 상세 글",
        "  name     이름",
        "  id       조이 쪽 번호"] + _SRC,
    "extras": [
        "item      아이템에 덧붙는 글 하나. 본문 = 글",
        "  id       조이 쪽 번호",
        "  name     이름",
        "  short    배 탭에 쓰는 값: 모험/교역/전투 필요 레벨;건조 일수"] + _SRC,
    "renames": [
        "rename    이름이 바뀐 자료 하나. 앱이 사용자의 끝냄 기록을 새 이름으로 옮긴다(끝냄은 이름으로 기록한다)",
        "  kind     끝냄 기록의 분류: 퀘스트, 서고 지도, 또는 게임 자료의 분류 이름(기상현상 등)",
        "  old      옛 이름",
        "  name     새 이름 (옛 이름 하나가 둘로 나뉘었으면 줄을 둘 적는다)"] + _SRC,
    "info_root": [
        "info      지도의 장소 하나",
        "  name     장소 이름",
        "  url_index   인벤 지리 DB 의 번호 (-1 = 없음)",
        "  info_type   종류 (City 도시, Sea 해역, Shore 상륙지 …)",
        "  angle    이름의 각도 (쓰지 않는다)",
        "position  자리. x, y = 게임 좌표의 1/4",
        "name_offset1, name_offset2  이름을 어느 쪽에 둘지의 힌트",
        "city_detail  도시의 내용",
        "  index    도시 번호",
        "  city_type       도시 종류 (Capital 수도 …)",
        "  alliance_type   동맹 종류",
        "  cultural_sphere 문화권",
        "  default_country 기본 소속 국가",
        "  lang1, lang2    언어",
        "  bar_flags       시설 (주점·서고·번역·무역상의 비트 값)",
        "  has_name_image  지도 그림에 이름이 있는지",
        "sea_detail   해역의 내용",
        "  speedup_rate    최대 속도 증가",
        "  summer_angle_deg, winter_angle_deg  여름·겨울 풍향(도)"],
    "nanban": [
        "state     동아시아 도시의 상태. stock = 재고의 변화, stock_types = 재고가 변하는 분류(* 는 모두), good = 쳐주는 분류",
        "value     교환할 때의 가치를 아는 교역품 (글의 그림에 있던 직물·식료품만)",
        "near      가까운 곳에서 사 갈 수 있는 무난한 교역품. 줄의 순서가 추천 순서다",
        "region    남만무역을 하는 지역 (문화권 이름)",
        "  city     도시와 교환을 할 수 있게 되는 공헌도(trust), 평소에 재고가 높은 분류(full. 가져가면 교환비가 나쁘다)",
        "    pick    그 도시의 상태(state)일 때 가져갈 것(name)과 사는 곳(place. 비었으면 생산), 바꿔 올 것(gain), 파는 문화권(to)",
        "  ratio    100개를 줄 때 받는 수 (옛 판의 표를 복구한 글이라 크고 작음만 견준다)",
        "  bring    그 지역에서 잘 바꿔 준다고 적힌 교역품",
        "  gain     그 지역에서 바꿔 오는 교역품. city·trust 가 있으면 그 도시에서만, 그 공헌도부터",
        "    sell    비싸게 사는 문화권(culture)과 매각가(price. 시세 100%. 0 은 값을 모름). good = 1 은 우대하는 곳",
        "  서안은 동방 특선 교역품만 있다 (도시 상태와 가져갈 것의 자료가 없다)",
        "  src 의 jp = 일본 서버의 글 (주소는 tools/make_recommend.py 의 머리말)"] + _SRC,
    "recommends": [
        "culture   파는 곳의 문화권",
        "  name     문화권 이름",
        "item      추천 품목 하나. 줄의 순서가 추천 순서다",
        "  name     교역품 이름 (item/items.xml 의 이름)",
        "  kind     남만 = 동아시아의 남만품, 특선 = 서안의 특선품, 육메 = 육두구·메이스·크로브, 금·보석, 명산 = 먼 문화권의 비싼 명산품, 교환 = 남만무역에 들고 갈 것",
        "  grade    남만품의 등급 (SS > S > A > B > C. 인벤 글의 표기)",
        "  origin   나는 문화권",
        "  note     값이나 어림한 근거",
        "  src 의 cafe = 다음 카페 글 (주소는 tools/make_recommend.py 의 머리말)",
        "  src 의 jp = 일본 서버의 글 (주소는 tools/make_recommend.py 의 머리말)"] + _SRC,
    "events": [
        "railday    철도 이벤트의 차례(24일마다 되풀이). 손으로 적는다. 인벤 498/22483, 22448, 22308 의 표에서. database/inven_events.cs 가 쓴다",
        "  step     몇 번째 날(0 부터)",
        "  name     그날의 이벤트",
        "  invest   0 이면 철도에 투자할 수 없는 날",
        "  big      1 이면 눈에 띄게 보인다",
        "  note     설명",
        "railstart  그 서버의 그날(date)이 몇 번째 날(step)인지. 취소로 차례가 밀리면 한 줄을 더한다",
        "railfix    그 서버의 그날만 다른 것",
        "bonus      경험치·숙련도·명성 배수 이벤트의 지난 기록(인벤 495/262025). 앞으로의 일정이 아니다",
        "  name     이름",
        "  rate     몇 배",
        "  from, until  열린 기간",
        "  moves    1 이면 음력 명절이라 해마다 날이 다르다",
        "  once     1 이면 그해에만 있던 것",
        "railtable  글의 표가 있는 마지막 날(until. server 가 없으면 따로 적지 않은 서버 모두). 그 뒤는 차례로 셈한 것이라 어림이다"] + _SRC,
    "spots": [
        "spot  퀘스트 공략의 글이 좌표 없이 가리키는 자리 (손으로 적는다. 항해 계획이 쓴다. voyage_plan.FindSpot)",
        "  text     공략의 글에 들어 있는 말 (글자 그대로)",
        "  name     보일 이름",
        "  x, y     측량 좌표. 지도 그림의 강 모양에서 잰 어림값",
    ],
    "map_marks": [
        "map  던전의 층마다 그림 한 장 (python tools/make_map_legend.py 가 그림에서 찾는다. 지도 창이 쓴다)",
        "  file     fieldmaps 의 그림 파일",
        "mark  그림에 있는 것",
        "  kind     chest = 보물상자, next = 다음으로 가는 자리(짐작), start = 들어온 자리(짐작)",
        "  x, y     그림의 픽셀",
    ],
    "field_steps": [
        "step  필드에서 할 일의 추정 자리 (python tools/make_field_steps.py 가 만든다. gvo_field_spots.cs)",
        "  field    필드 이름",
        "  quest    퀘스트의 조이 번호",
        "  x, y     필드 지도의 좌표(field_objects.xml 과 같다)",
        "  kind     near = 그 근처(추정), told = 그 자리의 표식에서 east, south 미터",
        "  text     공략의 글(필드 이름 뒤)",
    ],
    "ports": [
        "port  배가 입항하는 자리 (python tools/make_ports.py 가 만든다. 항해 안내만 쓰고 지도에는 그리지 않는다)",
        "  name     도시 이름",
        "  x, y     측량 좌표",
        "  seen_x, seen_y  바다에서 건물이 보이는 자리. 지도의 좌표와 어긋난 곳만(make_ports.py 의 SEEN)",
    ],
    "shortcuts": [
        "shortcut  배가 함께 옮겨지는 지름길 하나 (손으로 적는다. 항해 계획이 쓴다. voyage_ride.cs)",
        "  name     이름",
        "  kind     종류 (육상, 철도, 운하, 캐러밴)",
        "  from, to 타고 내리는 항구. oneway = 1 이면 from 에서 to 로만 간다",
        "  via      지나는 내륙 도시 (쉼표로 나눔)",
        "  free     조건 없이 via 의 도시까지 갈 수 있는 끝",
        "  cargo    실을 수 있는 교역품의 수. 0 은 싣고는 못 감",
        "  timed    0 이면 기한 있는 퀘스트 중에는 못 쓴다",
        "  nation   이 나라 국적만 쓴다",
        "  need     그 밖의 조건"] + _SRC,
    "fields": [
        "field     필드 하나",
        "  name     장소 이름",
        "object    조사 지점이나 드나드는 곳 하나",
        "  name     보이는 것(바위, 꽃 …). 드나드는 곳이면 입구 또는 이어진 장소",
        "  type     exit = 드나드는 곳",
        "  x, y     fieldmaps 그림의 픽셀(서로의 놓인 모양만 쓴다)",
        "place     그림에 그려진 유적·건물. 게임의 측량 지도에는 나오지 않는다 (tools/field_places.tsv. make_map_legend.py 가 넣는다)",
        "  name, x, y  이름과 그림의 픽셀"],
    "links": [
        "link      장소 사이의 연결 하나",
        "  type     path = 걸어서 들어가는 곳(실선), road = 도시 사이의 육로(점선)",
        "  from     들어가는 쪽 장소",
        "  to       이어진 장소",
        "  gate_at  from 에서 to 로 넘어가는 자리가 필드의 어느 쪽인지(필드 지도의 위가 북쪽)",
        "  gate_by  거기서 누르는 것 (tools/link_gates.tsv)"],
    "pages": [
        "page      장소의 조이 쪽 하나",
        "  name     장소 이름",
        "  kind     조이의 분류 (city, field, sea …)",
        "  id       조이 쪽 번호"],
    "seas": [
        "sea       해역 하나",
        "  id       해역 번호 (map/worldmap_sea_regions.png 의 픽셀 값)",
        "  name     해역 이름"],
    "maps": [
        "map       필드·던전 지도 그림 하나",
        "  place    장소 이름",
        "  title    그림 제목",
        "  file     그림 파일",
        "  source   그림을 만든 사람(출처)"],
    "ship_parts_root": [
        "ship_part 선박 부품 하나",
        "  name     이름",
        "  PartsType       종류 (선체, 돛, 대포, 병기)",
        "  ShipSizeType    배 크기 (소형, 중형, 대형, 전부)",
        "  IsGeneralPurpose  범용 부품인지",
        "data_values  성능 값 하나. name = 성능 이름, Min·Max = 범위",
        "detail    얻는 방법. Citys 도시, Materials 재료, NPC, Price 가격, ShipType 배 종류, Skill 필요 스킬"],
    "itemtype_db_root": [
        "group     묶음. name = 묶음 이름 (fish_rank 등)",
        "item      항목 하나. name = 이름, rank = 랭크"] + _SRC,
}


def put_legend(body, path=None):
    """XML 글의 머리(선언 바로 뒤)에 칸 이름의 뜻을 주석으로 넣고, path 를 주면 맨 위 요소에 src·at 을 적는다
    이미 있으면 바꾼다. 줄바꿈은 \\n 기준"""
    body = re.sub(r"<!-- \[칸 이름\].*?-->\n", "", body, flags=re.S)
    m = re.search(r"<([A-Za-z_][\w.-]*)[\s>/]", re.sub(r"<\?.*?\?>|<!--.*?-->", lambda x: " " * len(x.group(0)), body, flags=re.S))
    if not m:
        return body
    if path:
        src, at = stamp_of(path)
        i = m.start()
        j = body.index(">", i)
        slash = body[j - 1] == "/"
        tag = re.sub(r'\s(?:src|at|menu)="[^"]*"', "", body[i:j - 1 if slash else j]).rstrip()
        menu = GAMEINFO_MENUS.get(rel_of(path)) if m.group(1) == "gameinfo" else None
        body = body[:i] + tag + (' menu="%s"' % menu if menu else "") + ' src="%s" at="%s"' % (src, at) + (" /" if slash else "") + body[j:]
    if m.group(1) not in LEGENDS:
        return body
    note = "<!-- %s 영문 이름의 뜻 (tools/dblayout.py 의 LEGENDS 가 넣는다. 여기서 고치지 말 것)\n%s\n-->\n" % (
        LEGEND_MARK, "\n".join("  " + l for l in LEGENDS[m.group(1)] + _ROOT))
    d = re.match(r"(\ufeff?<\?xml.*?\?>\n)", body)
    return body[:d.end()] + note + body[d.end():] if d else note + body


def write(path, lines):
    """UTF-8(BOM 없음) + CRLF 로 쓴다"""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    body = "\n".join(lines).replace("\r\n", "\n") + "\n"
    if path.lower().endswith(".xml"):
        body = put_legend(body, path)
    body = body.replace("\n", "\r\n")
    with io.open(path, "w", encoding="utf-8", newline="") as f:
        f.write(body)


# ---------------------------------------------------------------- 아이템
def add_done_renames(pairs, day=None):
    """이름이 바뀐 것을 manual/renames.xml 에 적는다. pairs = [(분류, 옛 이름, 새 이름)]. 이미 있는 줄은 두고 새 것만 더한다 -> 더한 수"""
    lines = []
    if os.path.exists(DONE_RENAMES):
        lines = [l.rstrip("\r\n") for l in io.open(DONE_RENAMES, encoding="utf-8-sig") if "<rename " in l]
    n = 0
    for kind, old, new in pairs:
        head = "  <rename kind=%s old=%s name=%s" % (attr(kind), attr(old), attr(new))
        if old == new or any(l.startswith(head) for l in lines):
            continue
        lines.append(head + (' at=%s' % attr(day) if day else "") + " />")
        n += 1
    if n or not os.path.exists(DONE_RENAMES):
        write(DONE_RENAMES, ['<?xml version="1.0" encoding="utf-8"?>', "<renames>"] + lines + ["</renames>"])
    return n


ITEM_EXTRA = ("sub", "src", "at", "text_src", "text_at")


def read_items():
    """items.xml 을 [{id,status,type,name,desc(,src,at)}] 로. desc 의 줄바꿈은 쉼표로 돌려준다(옛 item_db.txt 와 같은 값)"""
    import xml.etree.ElementTree as ET
    rows = []
    for e in ET.parse(ITEMS).getroot().iter("item"):
        rows.append({"id": e.get("id", "0"), "status": e.get("status", ""), "type": e.get("type", ""),
                     "name": e.get("name", ""), "desc": (e.text or "").replace("\r", "").replace("\n", ",")})
        for k in ITEM_EXTRA:        # 부기명과 줄에 따로 적힌 출처·수집한 날은 그대로 지닌다
            if e.get(k):
                rows[-1][k] = e.get(k)
    return rows


def write_items(rows):
    out = [HEAD, "<!-- 아이템. 상태 '등록' 은 tools/import_dhosql.py 가 dhoSQL 에서 만든다(손으로 고치지 말 것). '미등록' 은 손으로 고친다. 설명의 줄바꿈이 그대로 줄바꿈이다 -->", "<items>"]
    for r in rows:
        stamp = "".join(" %s=%s" % (k, attr(r[k])) for k in ITEM_EXTRA if r.get(k))
        out.append("  <item id=%s status=%s type=%s name=%s%s>%s</item>" % (
            attr(r["id"]), attr(r["status"]), attr(r["type"]), attr(r["name"]), stamp, text(r["desc"].replace(",", "\n"))))
    out.append("</items>")
    write(ITEMS, out)


def item_names():
    """번호 -> 이름"""
    return dict((r["id"], r["name"]) for r in read_items() if r["id"] != "0")


# ---------------------------------------------------------------- 게임 자료(지도의 점, 글 자료)
def write_gameinfo(path, name, text_lines, groups, source=None):
    """groups: [(구역명, [(이름, x, y) 또는 (이름, None, None)])]"""
    out = [HEAD, "<gameinfo name=%s>" % attr(name)]
    body = "\n".join(text_lines).strip()
    if body:
        out.append("  <text>%s</text>" % text(body))
    for g, pts in groups:
        if not pts:
            continue
        out.append("  <group name=%s>" % attr(g))
        for n, x, y in pts:
            if x is None:
                out.append("    <point name=%s />" % attr(n))
            else:
                out.append("    <point name=%s x=\"%d\" y=\"%d\" />" % (attr(n), x, y))
        out.append("  </group>")
    out.append("</gameinfo>")
    write(path, out)


# 게임 자료의 파일 이름. 파일 이름은 영문으로 통일하고(사용자 결정 2026-12-25) 분류의 한글 이름은 파일 안의 <gameinfo name> 에 둔다
# 도구에서는 종전처럼 "NN_한글 이름" 으로 부르고, 여기서 실제 파일 이름으로 바꾼다. 새 분류를 넣으면 여기에도 넣는다
GAMEINFO_FILES = {
    "01_침몰선": "01_shipwreck",
    "02_낚시": "02_fishing",
    "03_기상현상": "03_weather",
    "04_천문": "04_astronomy",
    "11_도시 발견물": "11_city_discovery",
    "12_보물지도": "12_treasure_map",
    "13_재조사 보상": "13_resurvey_reward",
    "14_진입 퀘스트": "14_entry_quest",
    "15_던전": "15_dungeon",
    "16_트레져 헌트": "16_treasure_hunt",
    "17_추구": "17_pursuit",
    "18_레거시": "18_legacy",
    "19_메모리얼 앨범": "19_memorial_album",
    "20_레거시 피스": "20_legacy_piece",
    "21_렐릭": "21_relic",
    "04_별자리조사": "04_constellation_survey",
    "05_육지조사": "05_land_survey",
    "06_해역조사": "06_sea_survey",
    "09_부관": "09_aide",
    "10_이벤트": "10_event",
}


def gameinfo_file(base):
    """"NN_한글 이름"(확장자 없이) → 실제 파일 이름(확장자 없이)"""
    if base not in GAMEINFO_FILES:
        raise KeyError("dblayout.GAMEINFO_FILES 에 없는 분류: " + base)
    return GAMEINFO_FILES[base]


def write_gameinfo_lines(fname, lines):
    """옛 텍스트 형식의 줄들(이름=x,y / 이름=- / // 구역 / 설명문)로 NN_이름.xml 을 쓴다
    좌표가 있는 분류는 discovery/, 글만 있는 분류는 guide/ 에 둔다"""
    texts, groups = parse_gameinfo_lines(lines)
    base = os.path.splitext(fname)[0]
    path = os.path.join(DISCOVERY_DIR if groups else GUIDE_DIR, gameinfo_file(base) + ".xml")
    write_gameinfo(path, re.sub(r"^[0-9]+_", "", base), texts, groups)
    return path


def parse_gameinfo_txt(path):
    return parse_gameinfo_lines(io.open(path, encoding="utf-8-sig").read().replace("\r", "").split("\n"))


def parse_gameinfo_lines(lines):
    """옛 gameinfo/*.txt 의 줄들을 (글 줄들, groups) 로. 앱의 옛 읽기 규칙과 같다"""
    group = ""
    texts, groups = [], []
    for line in lines:
        m = re.match(r"^(.*?)=\s*([0-9]+)\s*[,.]\s*([0-9]+)\s*$", line)
        if m:
            pt = (m.group(1).strip(), int(m.group(2)), int(m.group(3)))
        elif not line.startswith("//") and line.rstrip().endswith("=-"):
            pt = (line[:line.rindex("=-")].strip(), None, None)
        elif line.startswith("//"):
            title = line[2:].strip()
            if title.startswith("출처"):
                texts.append(title)
            else:
                group = title
            continue
        else:
            texts.append(line)
            continue
        if not groups or groups[-1][0] != group:
            groups.append((group, []))
        groups[-1][1].append(pt)
    return texts, groups


# ---------------------------------------------------------------- 상세 글
def write_details(path, kind, entries):
    """entries: [(이름, 번호, 글)]"""
    out = [HEAD, "<!-- 관리 창의 상세 정보. tools/make_details.py 가 만든다(손으로 고치지 말 것) -->", "<details kind=%s>" % attr(kind)]
    for name, page, body in entries:
        out.append("  <entry name=%s id=%s>%s</entry>" % (attr(name), attr(page), text(body.strip())))
    out.append("</details>")
    write(path, out)

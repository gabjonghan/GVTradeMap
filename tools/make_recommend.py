# -*- coding: utf-8 -*-
"""문화권마다 팔기 좋은 교역품(추천 품목)의 목록 world/recommend.xml 을 만든다

    python tools/make_recommend.py           # 문화권별 건수와 이름이 맞지 않는 것만 본다
    python tools/make_recommend.py --write

관심 품목 창(form/watch_items_form.cs)의 "추천"에 쓴다. 문화권 안의 줄 순서가 추천 순서다.

종류(kind)와 출처
  남만  동아시아에서 남만무역으로 얻는 교역품을 비싸게 쳐 주는(우대) 문화권. 등급은 SS > S > A > B > C
        ① 인벤 "남만 교역품 우대 문화권 …"(inven.co.kr/board/dho/498/15701, 2016-02-05). 표의 "내성항"은 쓰지 않는다(사용자 결정)
        ② 일본 서버의 글: 海軍省 商会HP(2020-08-15), なんでもwiki 南蛮貿易(2011-04-18), minato.game-ss.com(2014-02).
           유럽 밖의 문화권은 ①에 거의 없어 ②로 채웠다. ②만 있는 줄은 src="jp"
        ③ 매각가: 인벤 "[엑셀] 남만무역 계산기"(498/22191, 2026-02-05). 값이 있는 문화권을 ①②에 더하고 비고에 매각가를 적는다(make_nanban.SELL)
        ④ 조이 팁 "남만품 우대 지역"(3273401, 2022-05-13): ①②③에 없는 짝만 더한다. 글쓴이는 유럽 밖보다 유럽에 파는 편이 낫다고 한다
  특선  서안의 동방 무역 상인에게서 바꾸는 특선·엄선·극상·걸작·명품 20종. 매각가는 인벤 498/22189(2026-02-05, make_nanban.SPECIAL).
        문화권마다 우대하는 것 모두 + 비싼 것부터 SPECIAL_MAX 개까지
  육메  육두구·메이스·크로브. 유럽과 지중해의 모든 문화권. 매각가는 인벤 498/15850(2016-04-16)의 문화권별 표.
        이베리아의 육두구·메이스는 앱이 2026-12-25 에 리스본에서 읽은 시세(육두구 72% 17,500, 메이스 68% 15,700)를 100% 로 바꾼 값이다
        (글의 값 23,852, 22,270 과 2~4% 차이). 대서양은 표에 없다
  금·보석  금은 인벤 "호경기(이탈리아/남프랑스 귀금)"(495/257342, 2025-12-30. 희대의 호경기에 올려치기까지 한 값),
        보석은 다음 카페 글(m.cafe.daum.net/dike2009/CdNO/12, 2010-01-21)의 값뿐이다. 오래된 값이다. 해는 목록에 적지 않고(사용자 요청) 툴팁의 출처에만 나온다
        은·백금·사금·에메랄드·산호·상아·토파즈 등은 값을 적은 글을 찾지 못해 넣지 않았다
  명산  한 문화권에서만 나는 교역품 가운데 비싼 것. 문화권 관계도(inven.co.kr/board/dho/2597/141)에서 이어지지 않은
        문화권에 넣고, 나는 곳의 기본 가격이 높은 차례로 8 개까지. 러시아·북미·개척도시처럼 관계도에 없는 곳은 어림했다
        카리브와 이베리아는 실제 매각가를 적은 글(inven.co.kr/board/dho/498/19878, 2023-11-20)의 것을 먼저 둔다
  교환  남만무역에 들고 가면 잘 바꿔 주는 교역품(동아시아 문화권). 파는 것이 아니라 바꾸는 것이라 시세가 없고,
        앱은 "살 품목"의 추천으로 보인다. ②의 자료
추천 순서: 특선(매각가 순 2개) → 남만(비싼 것 3개) → 나머지 특선·남만을 매각가 순으로 → 육메 → 금·보석 → 명산.
        특선이 늘 남만보다 비싸지만 서안에 가야 얻으므로, "추천으로 채우기"(앞의 5개)에 남만도 들어가게 섞었다

읽는 것: item/items.xml, place/city.xml, world/worldinfos.xml, tools/_raw/joy/tradeGoods/list.tsv(교역품의 문화권. git 제외)
"""
import io
import os
import re
import statistics
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dblayout
import make_nanban

RAW = os.path.join(os.path.dirname(os.path.abspath(__file__)), "_raw", "joy", "tradeGoods", "list.tsv")
OUT = dblayout.p("world", "recommend.xml")
SHORT = {"이남": "이탈리아/남프랑스", "북불": "프랑스 북부", "브리튼": "브리튼 섬", "중남미동": "중남미 동해안", "중남미서": "중남미 서해안",
         "북미동": "북미 동해안", "북미서": "북미 서해안", "동남아": "동남아시아"}
CULTURES = ["북유럽", "독일", "네덜란드", "브리튼 섬", "프랑스 북부", "이베리아", "대서양", "이탈리아/남프랑스", "발칸", "터키", "서아시아",
            "북아프리카", "서아프리카", "동아프리카", "아랍", "페르시아", "인도", "인도차이나", "동남아시아", "오세아니아", "카리브",
            "중남미 동해안", "중남미 서해안", "화남", "일본", "대만", "조선", "북미 동해안", "북미 서해안"]
EAST = ["화남", "일본", "대만", "조선"]

# ① 인벤 2016-02-05: 품목 | 등급 | 우대 문화권
INVEN = """
조선: 한우|B|독일 북불; 안동소주|B|독일 네덜란드 북불; 양주 밤|B|북아프리카; 산초 된장|B|브리튼; 조선차|B|북유럽 브리튼; 산초|B|이베리아 발칸
조선: 인삼|B|북불; 호피|B|북유럽 네덜란드 서아시아; 자근|B|이베리아 서아시아; 진달래|B|이베리아; 명주|B|브리튼 터키; 조선 은|B|북불 서아시아
조선: 맥반석|B|독일; 호안석|C|서아시아 터키 북유럽; 고려청자|B|발칸 이남; 나전칠기|B|독일 이남; 조선 서적|B|브리튼; 대도|B|이남 네덜란드 터키
조선: 투척 폭탄|B|터키; 한지|B|네덜란드 이베리아 발칸
일본: 청주|B|독일 북불; 소바|B|이남; 멧돼지|B|독일 북유럽; 간장|B|이남; 가지|B|발칸; 치자나무|B|네덜란드 북불; 붓꽃|B|브리튼; 모시|B|네덜란드
일본: 등심초|B|카리브; 오배자|B|이남 네덜란드; 유자|C|이베리아; 서진 직물|B|네덜란드 브리튼; 사마 은|B|이베리아; 백자광석|B|북유럽; 칠기|B|북유럽
일본: 가는 끈|S|네덜란드 이베리아; 일본화|C|북불 이남; 일본 서적|B|이베리아 독일; 초롱|S|브리튼 이남 터키 대서양; 일본도|B|브리튼
일본: 타네가시마 총|B|이베리아 발칸 터키; 화지|B|브리튼
대만: 숭어알 젓갈|B|북유럽 북불; 대만 미주|B|브리튼 발칸; 사다장|B|독일 이베리아 이남; 애옥|B|독일 발칸; 홍두|B|브리튼 터키; 굴조개|B|이남 발칸
대만: 사슴 가죽|B|이베리아 터키; 쇼로우|B|네덜란드 터키; 해당화|B|북유럽 북불; 마직물|B|네덜란드 터키; 진과스 금|A|북유럽 이베리아
대만: 북투석|B|독일 서아시아; 대만 사파이어|B|이남 북유럽; 각 세공|B|북불 이남; 대만 목각|B|브리튼 이베리아; 등 세공|B|네덜란드 북불
대만: 덩굴 갑옷|B|독일 서아시아; 동권총|B|브리튼 서아시아; 등|B|네덜란드 발칸 서아시아
화남: 소흥주|B|북유럽 브리튼; 중화면|B|이남; 두반장|B|이베리아; 라한과|B|중남미동; 중국차|B|브리튼; 스타아니스|B|독일 이베리아
화남: 동충하초|B|네덜란드 서아시아; 파초|B|터키; 로카오|B|독일 네덜란드; 금목서|B|북불; 중국비단|B|발칸; 운남 은|B|북불; 적동광|B|서아시아
화남: 양지백옥|B|네덜란드 터키; 송백자|B|이남 북유럽; 호필|SS|이베리아 터키; 오수|SS|브리튼; 중국 서화|B|이남; 면죽연화|SS|네덜란드 이남
화남: 중국 서적|B|발칸; 고묵|S|북유럽 발칸 서아시아; 청룡도|B|이베리아; 단안총|B|터키; 대나무|B|브리튼
"""
# ② 일본 서버의 글. 값은 "비싸다"고 적힌 문화권. 뒤의 해는 글의 해
JP = [
    ("금침화", "대만", "아랍 중남미서 북미동 북미서", "2020-08-15"),
    ("링쟈오", "대만", "서아프리카", "2020-08-15"),
    ("복분자", "조선", "동아프리카 페르시아", "2020-08-15"),
    ("양주 밤", "조선", "동아프리카", "2020-08-15"),
    ("백년초", "조선", "아랍 페르시아 중남미서", "2020-08-15"),
    ("라한과", "화남", "인도", "2020-08-15"),
    ("고묵", "화남", "인도", "2011-04-18"),
    ("참다시마", "조선", "인도차이나 동남아", "2014-02-25"),
    ("물소", "대만", "인도차이나 동남아", "2014-02-24"),
    ("소바", "일본", "동남아 동아프리카", "2011-04-18"),
    ("간장", "일본", "동남아 인도차이나", "2011-04-18"),
    ("자수정", "일본", "동남아 인도차이나 동아프리카", "2011-04-18"),
    ("산초", "조선", "동남아", "2011-04-18"),
    ("사슴 가죽", "대만", "동남아", "2011-04-18"),
    ("멧돼지", "일본", "인도차이나 동아프리카", "2011-04-18"),
    ("사다장", "대만", "인도차이나", "2011-04-18"),
    ("호피", "조선", "인도차이나 중남미서", "2011-04-18"),
    ("스타아니스", "화남", "인도차이나", "2011-04-18"),
    ("숭어알 젓갈", "대만", "오세아니아 동아프리카", "2011-04-18"),
    ("양주 밤", "조선", "오세아니아", "2011-04-18"),
    ("인삼", "조선", "오세아니아 중남미서", "2011-04-18"),
    ("호안석", "조선", "오세아니아", "2011-04-18"),
    ("적동광", "화남", "오세아니아", "2011-04-18"),
    ("운남 은", "화남", "오세아니아", "2011-04-18"),
    ("자근", "조선", "인도", "2011-04-18"),
    ("진달래", "조선", "인도", "2011-04-18"),
    ("모시", "일본", "인도", "2011-04-18"),
    ("백자광석", "일본", "중남미서", "2011-04-18"),
    ("동충하초", "화남", "중남미서", "2011-04-18"),
    ("한우", "조선", "중남미서", "2011-04-18"),
]
# 남만무역에 들고 갈 것(교환)
CARRY = [
    ("일본", "와인 유리알 유리세공 초석 감자", "2014-02-21"),
    ("일본", "사프란 사향 잉카_로즈 다마스커스_소드", "2011-04-18"),
    ("대만", "유리세공 초석 유황", "2014-02-24"),
    ("대만", "사프란 사향 서양_서적 동광석 머스켓총 다마스커스_소드", "2011-04-18"),
    ("조선", "유리세공 초석 유리알 고추 풋고추 담배", "2014-02-25"),
    ("조선", "사향 사금", "2011-04-18"),
    ("화남", "서양_서적 사향 초석 와인 사프란", "2011-04-18"),
]
SPECIAL_MAX = 8
# 육두구·메이스·크로브의 시세 100% 매각가. 인벤 498/15850(2016-04-16)의 표(1,000 미만은 버린 값). 이베리아의 둘은 앱이 읽은 값
SPICE_PRICE = {}
for _names, _n, _price in (
        ("북유럽 독일 네덜란드 브리튼 북불 이베리아 이남 발칸", "육두구", "23,000"), ("터키 서아시아 북아프리카", "육두구", "18,000"),
        ("북유럽 독일 네덜란드 브리튼 북불", "메이스", "21,000"), ("이베리아 이남 발칸", "메이스", "22,000"), ("터키 서아시아 북아프리카", "메이스", "16,000"),
        ("북유럽 독일 네덜란드 브리튼 북불 이베리아 이남 발칸", "크로브", "22,000"), ("터키 서아시아 북아프리카", "크로브", "17,000")):
    for _c in _names.split():
        SPICE_PRICE[_c, _n] = (_price, "inven", "2016-04-16")
SPICE_PRICE["이베리아", "육두구"] = ("24,300", "manual", "2026-12-25")
SPICE_PRICE["이베리아", "메이스"] = ("23,100", "manual", "2026-12-25")
SPICE_PRICE = dict(((SHORT.get(c, c), n), v) for (c, n), v in SPICE_PRICE.items())
# ④ 조이 팁 "남만품 우대 지역"(ssjoy.org/dho/tip/3273401, 2022-05-13): 문화권 | 조선 | 일본 | 대만 | 화남
JOY_AT = "2022-05-13"
JOY = """
북유럽|조선차,호피,호안석|멧돼지,백자광석,칠기|숭어알 젓갈,해당화,진과스 금,대만 사파이어|소흥주,송백자,고묵
독일|한우,안동소주,맥반석,나전칠기|청주,멧돼지,일본 서적|사다장,애옥,북투석,덩굴 갑옷|스타아니스,로카오
네덜란드|안동소주,호피,대도,한지|치자나무,모시,오배자,서진 직물,가는 끈|쇼로우,마직물,등 세공,등|동충하초,로카오,양지백옥,면죽연화
브리튼|산초 된장,조선차,명주,조선 서적|붓꽃,서진 직물,초롱,일본도,화지|대만 미주,홍두,대만 목각,동권총|소흥주,중국차,오수,대나무
북불|한우,안동소주,인삼,조선 은|청주,치자나무,일본화|숭어알 젓갈,해당화,각 세공,등 세공|금목서,운남 은
이베리아|산초,자근,진달래,한지|유자,사마 은,가는 끈,일본 서적,타네가시마 총|사다장,사슴 가죽,진과스 금,대만 목각|두반장,스타아니스,호필,청룡도
이남|고려청자,나전칠기,대도|소바,간장,오배자,일본화,초롱|사다장,굴조개,대만 사파이어,각 세공|중화면,송백자,면죽연화,중국 서화
발칸|산초,고려청자,대도,한지|가지,타네가시마 총|대만 미주,애옥,굴조개,등|중국비단,중국 서적,고묵
터키|명주,호안석,대도,투척 폭탄|유자,오배자,칠기,초롱,타네가시마 총|홍두,사슴 가죽,쇼로우,마직물|호필,파초,단안총,양지백옥
서아시아|자근,호피,조선 은,호안석|일본도,타네가시마 총|북투석,덩굴 갑옷,동권총,등|고묵,동충하초,적동광
북아프리카|한우,양주 밤,호피,명주|화지|등,등 세공|당나귀,대나무
대서양|인삼,조선 서적|초롱,일본 서적|사다장,마직물|소흥주,두반장
서아프리카|안동소주,조선 은|청주,소바,멧돼지,등심초,일본도|링쟈오,굴조개,진과스 금|중화면,운남 은
동아프리카|양주 밤,복분자,맥반석,대도|청주,소바,멧돼지,등심초,자수정|숭어알 젓갈,대만 사파이어|동충하초,청룡도
아랍|산초 된장,산초,백년초|가지,자수정,타네가시마 총|동권총,각 세공,금침화|스타아니스,중국비단
페르시아|복분자,백년초,호안석|붓꽃,사마 은,자수정,화지|대만 사파이어,홍두|중국비단,양지백옥
인도|자근,진달래|자수정,치자나무,모시|굴조개,쇼로우|라한과,중국 서화,중국 서적,고묵
동남아|참다시마,호피|소바,간장,자수정|물소,링쟈오,사슴 가죽|
인도차이나|참다시마,호피|자수정,간장,가지|물소,사다장|스타아니스
북미동|백년초|백자광석|금침화,등 세공|동충하초
북미서|백년초|백자광석|금침화,등 세공|동충하초
카리브||등심초||양지백옥,송백자,중국 서화,청룡도,단안총
중남미동|산초|백자광석|해당화|라한과,양지백옥,중국차
중남미서|백년초|백자광석|금침화,등 세공|동충하초
오세아니아|양주 밤,인삼,호안석|멧돼지|숭어알 젓갈,등|운남 은,적동광
"""
# 금·보석: 품목, 나는 문화권, 문화권들, 비고, 출처, 해
NORTH = "북유럽 독일 네덜란드 브리튼"
GEMS = [
    ("금", "아랍", "이남", "호경기 53,000", "inven", "2025-12-30"),
    ("잉카 로즈", "중남미서", NORTH, "17,000~25,000", "cafe", "2010-01-21"),
    ("핑크 다이아몬드", "오세아니아", NORTH, "16,000~23,000", "cafe", "2010-01-21"),
    ("루비", "인도", NORTH, "15,000~18,000", "cafe", "2010-01-21"),
    ("진주", "", NORTH, "11,000~22,000", "cafe", "2010-01-21"),
    ("사파이어", "인도", NORTH, "13,000~16,000", "cafe", "2010-01-21"),
    ("다이아몬드", "서아프리카", NORTH, "9,000~11,000", "cafe", "2010-01-21"),
    ("오팔", "중남미동", NORTH + " 인도", "8,000~10,000", "cafe", "2010-01-21"),
    ("오팔", "중남미동", "발칸 터키 서아시아", "9,000~14,000", "cafe", "2010-01-21"),
    ("핑크 다이아몬드", "오세아니아", "카리브 중남미동", "11,000~13,000", "cafe", "2010-01-21"),
]
SPICE = ["육두구", "크로브", "메이스"]
SPICE_TO = ["북유럽", "독일", "네덜란드", "브리튼 섬", "프랑스 북부", "이베리아", "대서양", "이탈리아/남프랑스", "발칸", "터키", "서아시아", "북아프리카"]
# 실제 매각가를 적은 글(인벤 498/19878, 2023-11-20)
SOLD = {
    "카리브": [("달라헤스트", "북유럽", "차익 5,073"), ("머스켓총", "이베리아", "차익 5,006"), ("모직 원단", "", "차익 2,355"),
            ("유리세공", "", "차익 1,680"), ("네덜란드 편사", "네덜란드", "차익 1,569")],
    "이베리아": [("담배", "카리브", "5,300"), ("데킬라", "카리브", "4,900"), ("올스파이스", "카리브", "3,900")],
}
# 문화권 관계도: 이어진 두 문화권끼리는 명산품으로 쳐 주지 않는다. 마지막 줄은 관계도에 없어 어림한 것
LINKS = [("북유럽", "독일", "네덜란드", "브리튼 섬"), ("브리튼 섬", "프랑스 북부"), ("프랑스 북부", "이베리아"), ("이베리아", "이탈리아/남프랑스"),
         ("이탈리아/남프랑스", "발칸"), ("발칸", "터키", "서아시아", "북아프리카"), ("중남미 서해안", "중남미 동해안"), ("중남미 동해안", "카리브"),
         ("동아프리카", "아랍", "페르시아"), ("페르시아", "인도"), ("인도", "인도차이나", "동남아시아"),
         ("북미 동해안", "북미 서해안"), ("북미 동해안", "카리브")]
FINE_MAX, FINE_MIN = 8, 1200
GRADES = ["SS", "S", "A", "B", "C", ""]


def full(name):
    return SHORT.get(name, name)


def base_prices():
    """품목 → 나는 문화권에서의 기본 가격(없으면 파는 도시 모두의 가운데 값)"""
    world = io.open(dblayout.p("world", "worldinfos.xml"), encoding="utf-8-sig").read()
    enum = ["NorthEurope", "Germany", "Netherlands", "Britain", "NorthFrance", "Iberian", "Atlantic", "ItalySouthFrance", "Balkan", "Turkey",
            "NearEast", "NorthAfrica", "WestAfrica", "EastAfrica", "Arab", "Persia", "India", "Indochina", "SoutheastAsia", "Oceania", "Caribbean",
            "EastLatinAmerica", "WestLatinAmerica", "China", "Japan", "Taiwan", "Korea", "EastNorthAmerica", "WestNorthAmerica"]
    korean = dict(zip(enum, CULTURES))
    culture = {}
    for name, body in re.findall(r'<info name="([^"]*)"(.*?)</info>', world, re.S):
        m = re.search(r'cultural_sphere="([^"]*)"', body)
        if m and m.group(1) in korean:
            culture[name] = korean[m.group(1)]
    city = io.open(dblayout.p("place", "city.xml"), encoding="utf-8-sig").read()
    every, by = {}, {}
    for name, body in re.findall(r'<cityinfo name="([^"]*)">(.*?)</cityinfo>', city, re.S):
        for group in re.findall(r'<group name="\[교역\]">(.*?)</group>', body, re.S):
            for item, price in re.findall(r'<item name="([^"]*)"[^>]*? price="(\d+)"', group):
                if int(price) > 0:
                    every.setdefault(item, []).append(int(price))
                    by.setdefault((item, culture.get(name, "")), []).append(int(price))
    return culture, every, by


def main():
    items = set(r["name"] + r.get("sub", "") for r in dblayout.read_items())
    out = dict((c, []) for c in CULTURES)
    bad = []

    def put(culture, name, kind, grade, origin, note, src, at):
        if culture not in out:
            bad.append("문화권 " + culture)
            return
        if name not in items:
            bad.append("품목 " + name)
            return
        if any(r[0] == name and r[1] == kind for r in out[culture]):
            return
        out[culture].append((name, kind, grade, origin, note, src, at))

    # 매각가를 아는 것(③)을 먼저 넣는다. ①②는 여기 없는 문화권만 더한다
    grades = dict(p.split("|")[:2] for line in INVEN.strip().split("\n") for p in line.split(": ", 1)[1].split("; "))
    price_of = {}
    for name, (origin, to) in make_nanban.sells().items():
        for t, price in to:
            if price > 0:
                price_of[full(t), name] = price
                put(full(t), name, "남만", grades.get(name, ""), origin, format(price, ","), "inven", make_nanban.AT)
    good = {}
    for line in INVEN.strip().split("\n"):
        origin, rest = line.split(": ", 1)
        for part in rest.split("; "):
            name, grade, to = part.split("|")
            good[name] = (grade, [full(t) for t in to.split()], origin)
            for t in to.split():
                put(full(t), name, "남만", grade, origin, "약 40,000" if grade in ("SS", "S") else "", "inven", "2016-02-05")
    for name, origin, to, at in JP:
        for t in to.split():
            put(full(t), name, "남만", "", origin, "약 28,000" if name in ("복분자", "양주 밤", "백년초") and at.startswith("2020") else "", "jp", at)
    # ④ 는 앞에 없는 짝만 더한다(값은 적혀 있지 않다)
    added, joy = [], set()
    for line in JOY.strip().split("\n"):
        c, *cells = line.split("|")
        for origin, names in zip(("조선", "일본", "대만", "화남"), cells):
            for name in filter(None, names.split(",")):
                joy.add((full(c), name))
                if not any(r[0] == name and r[1] == "남만" for r in out[full(c)]):
                    added.append(full(c) + " " + name)
                    put(full(c), name, "남만", "", origin, "", "joy", JOY_AT)
    print("조이의 우대 지역에서 더한 것 %d:" % len(added), ", ".join(added))
    print("조이에는 없는 것:", ", ".join(c + " " + r[0] + (" " + r[4] if r[4] else "") for c in CULTURES if c not in EAST for r in out[c] if r[1] == "남만" and (c, r[0]) not in joy))
    special = {}
    for name, to in make_nanban.specials().items():
        for t, price, is_good in to:
            special.setdefault(full(t), []).append((not is_good, -price, name))
    for c, rows in special.items():
        for n, (plain, price, name) in enumerate(sorted(rows)):
            if plain and n >= SPECIAL_MAX:
                break
            price_of[c, name] = -price
            put(c, name, "특선", "", "서안", format(-price, ",") + ("" if plain else " ★"), "inven", make_nanban.AT)
    for c in SPICE_TO:
        for n in SPICE:
            put(c, n, "육메", "", "동남아시아", *SPICE_PRICE.get((c, n), ("", "manual", "2026-12-30")))
    for name, origin, to, note, src, at in GEMS:
        for t in to.split():
            put(full(t), name, "금·보석", "", full(origin), note, src, at)
    for c, rows in SOLD.items():
        for name, origin, note in rows:
            put(c, name, "명산", "", origin, note, "inven", "2023-11-20")

    culture, every, by = base_prices()
    alias = {"대만 섬": "대만", "카리브 해": "카리브", "러시아": "북유럽"}
    fine = []
    for line in io.open(RAW, encoding="utf-8-sig").read().replace("\r", "").split("\n"):
        c = line.split("\t")
        if len(c) < 7 or not c[6].strip():
            continue
        origin = alias.get(c[6].strip(), c[6].strip())
        name = c[2].strip()
        if origin in EAST or name in SPICE or name not in every:
            continue
        price = int(statistics.median(by.get((name, origin)) or every[name]))
        if price >= FINE_MIN:
            fine.append((-price, name, origin))
    fine.sort()
    for c in CULTURES:
        if c in EAST:
            continue
        near = set(x for link in LINKS if c in link for x in link) | {c}
        n = 0
        for price, name, origin in fine:
            if origin in near or n >= FINE_MAX or any(r[0] == name for r in out[c]):
                continue
            put(c, name, "명산", "", origin, "기본가 " + format(-price, ","), "joy", "2026-12-26")
            n += 1
    for c, names, at in CARRY:
        for n in names.split():
            put(c, n.replace("_", " "), "교환", "", "", "", "jp", at)

    def order(r):
        kind, grade = r[1], r[2]
        if kind in ("남만", "특선"):
            # 값을 모르는 남만품은 등급으로(SS·S 는 4만쯤)
            price = price_of.get((c, r[0]), 40000 if grade in ("SS", "S") else 0)
            same = sorted((-price_of.get((c, x[0]), 40000 if x[2] in ("SS", "S") else 0), x[0]) for x in out[c] if x[1] == kind)
            n = same.index((-price, r[0]))
            if n < (2 if kind == "특선" else 3):
                return (0, 0 if kind == "특선" else 1, -price)
            return (1, 0, -price, GRADES.index(grade))
        if kind == "명산" and r[5] == "inven":
            return (2, 1)
        return ({"육메": 2, "금·보석": 3, "명산": 4, "교환": 5}[kind], 0)

    lines = ["<recommends>"]
    for c in CULTURES:
        rows = sorted(out[c], key=order)
        print("%-12s %s" % (c, "  ".join("%s %d" % (k, sum(1 for r in rows if r[1] == k)) for k in ("남만", "특선", "육메", "금·보석", "명산", "교환") if any(r[1] == k for r in rows))))
        lines.append('  <culture name="%s">' % c)
        for name, kind, grade, origin, note, src, at in rows:
            a = 'name=%s kind="%s"' % (dblayout.attr(name), kind)
            for k, v in (("grade", grade), ("origin", origin), ("note", note)):
                if v:
                    a += ' %s=%s' % (k, dblayout.attr(v))
            lines.append('    <item %s src="%s" at="%s" />' % (a, src, at))
        lines.append("  </culture>")
    lines.append("</recommends>")
    print("맞지 않는 이름:", ", ".join(sorted(set(bad))) or "없음")
    if "--write" in sys.argv:
        dblayout.write(OUT, lines)
        print("wrote", OUT)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()

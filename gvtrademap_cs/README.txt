대항해 교역Navi (대항해시대 Online 지도·시세·항로 안내 도구)

원작: 대항해시대Online 교역MAP C#, cookie@Zephyros (gvtrademap_cs)
소스코드: https://github.com/gabjonghan/GVTradeMap

■ 실행
압축을 푼 파일을 모두 같은 폴더에 두고 gvtrademap_cs.exe 를 실행하십시오.
.NET Framework 4.8 이 필요합니다. Windows 10(1903) 이후와 Windows 11 에는 들어 있습니다.
DirectX(Managed DirectX) 는 설치하지 않아도 됩니다.

■ 이전 버전에서 올릴 때
이전 폴더에 덮어쓰면 설정(gvtrademap_cs.ini)과 temp, memo, SS 폴더의 자료는 그대로 남습니다.
만약을 위해 덮어쓰기 전에 폴더를 복사해 두십시오.

■ 게임 화면 읽기 (설정 → 게임 화면 캡처)
게임 창을 화면에서 읽어 배의 위치·방향, 지금 있는 도시, 동맹국, 교역소의 시세(구입·매각 창),
대화에 나온 대폭락·폭락·남돌 을 기록합니다. 게임의 메모리나 통신은 건드리지 않고 화면 그림만 봅니다.
- 게임 글꼴(굴림)과 그림을 맞춰 보고, 안 되면 Windows 의 글자 인식(한국어)을 씁니다.
  한국어 Windows 10 이상에는 들어 있습니다. 없으면 글자 읽기만 쉬고 나머지는 그대로 동작합니다.
- 게임 창이 다른 창에 가려 있거나 최소화되어 있으면 읽지 못할 수 있습니다.
- 읽은 시세는 도시 창의 "시세" 쪽에 나오고 7일 동안 남습니다(temp\market_price.txt).
  가격 자료가 없는 품목은 읽은 시세로 100% 가격을 구해 채웁니다(temp\learned_price.txt).
- 관세는 품목의 기본 가격과 실제 가격의 차이로 어림합니다. 다른 사람이 공유한 시세에는 그 사람의 관세가 섞여 있습니다.
- 오른쪽 아래에 서버(폴섭·헬섭·엘섭)와 지금 있는 곳이 나옵니다. 표시 메뉴에서 끌 수 있습니다.

■ 디스코드로 정보 나누기 (설정 → 정보 공유)
디스코드 채널의 웹훅 주소를 넣으면 같은 주소를 넣은 사람들과 동맹국, 시세, 폭락·폭등 을 주고받습니다.
- 웹훅 주소를 아는 사람은 누구나 그 채널에 글을 올릴 수 있습니다. 믿는 사람끼리만 나누십시오.
- 주소는 gvtrademap_cs.ini 에 Windows 계정으로 암호화해 저장합니다. 다른 PC 로 ini 를 옮기면 다시 넣어야 합니다.
- 올리는 것은 서버, 도시, 품목, 값과 설정에서 정한 공유 ID 뿐입니다. 캐릭터 이름은 보내지 않습니다.
- 서버가 잘못 올라온 사람의 것은 표시 메뉴의 "공유한 사람의 서버 고치기"로 바로잡거나 받지 않을 수 있습니다.
- 끄면 아무것도 보내거나 받지 않습니다(기본은 꺼짐).

■ 백과사전
검색, 발견물·퀘스트·서고 지도·메모리얼 앨범의 끝냄 체크, 아이템과 파는 곳을 한 창에서 봅니다.
줄을 고르면 오른쪽에 "있는 곳"이 나오고, 누르면 지도가 그곳으로 갑니다.

■ 단축키
설정 → 키보드 할당에서 바꿉니다. 창 테두리 숨기기, 항상 맨 위 같은 기능도 여기서 키를 지정할 수 있습니다.

■ 게임 자료 출처
dhoSQL(https://github.com/dhosql/dhoSQL), 대항해시대 인벤(https://dho.inven.co.kr),
대항해시대 조이(https://www.ssjoy.org/dho. 새 퀘스트, 메모리얼 앨범),
국가 순위·개척도시는 공식 홈페이지(https://dho.papayaplay.co.kr)에서 시작할 때 받습니다.

■ 알림
이 프로그램은 팬이 만든 비공식 도구이며 게임 운영사와 관계가 없습니다. 사용에 따른 책임은 사용자에게 있습니다.

■ 필드·던전 지도 그림 출처
대항해시대 조이(https://www.ssjoy.org/dho)의 필드·던전 페이지에 실린 그림입니다.
그림마다 만든 분이 다르며(DKK_MAP, 락키 등), 지도 창 아래에 그림별 출처를 표시합니다.
목록은 database\place\fieldmaps\index.xml 에 있습니다.

■ 함께 들어 있는 라이브러리
SkiaSharp.dll, libSkiaSharp.dll
  SkiaSharp-LICENSE.txt, SkiaSharp-THIRD-PARTY-NOTICES.txt 를 보십시오.
System.Memory.dll, System.Buffers.dll, System.Numerics.Vectors.dll,
System.Runtime.CompilerServices.Unsafe.dll
  The MIT License (MIT)
  Copyright (c) .NET Foundation and Contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

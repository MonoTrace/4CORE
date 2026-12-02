# Google Sheets 밸런스 연동

데이터 시트: https://docs.google.com/spreadsheets/d/13NSyrNgq2iFDLBNKKEsTI1kYmzuqpLtfn3gyFVINbfc/edit#gid=4060

## 사용

1. GameBalance 탭의 B열(value)을 수정한다. C열은 기존 기본값이며 D/E열은 허용 범위다.
2. SplashScene에서 Unity Play Mode를 종료하고 다시 시작한다. 데이터 준비가 끝나면 GameScene으로 자동 전환된다.
3. Console의 `[GameBalance] Applied 20 parameters from Google Sheets` 로그를 확인한다.

Unity 메뉴의 **4CORE > Data > Open Balance Sheet**로 시트를 열 수 있다.
사용법 탭에도 편집 방법이 있다. 행 순서는 바꿀 수 있지만 key를 변경하거나 행을 추가/삭제하면 검증에 실패한다.
새 매개변수는 GameBalance.Parameters의 사양과 시트 행을 함께 추가하고 게임 로직에 연결해야 한다.

## 적용 항목

아이템 드롭 확률, 챕터당 적 수, 코어 복구 이동 횟수, 시간정지 지속/증강 이동 횟수,
위상 표시·은신 주기, 적 진입 대기 턴, 방향키 연속 이동 대기/간격,
적 생성 간격, 5종 적 기본 점수, 3개 챕터 보스 칸별 체력, 보스 순간이동 후 대기 턴을 지원한다.

생성 간격의 최대값은 미포함이다. 기존 챕터 및 무한 모드 압력 보정과 하한(최소 2턴, 최대값 4턴)은 유지된다.
적 점수에는 기존 코어 배수 및 장갑 배수가 추가로 적용된다.

## 초기화와 실패 처리

- SplashScene의 SplashFlow는 CSV 다운로드와 SplashLogo 연출을 동시에 진행한다. 흰색 로고의 6번 화살표가 상승 후 내려찍히면 원래 색으로 바뀐다.
- 로고는 투명 상태에서 페이드인한다. 데이터와 연출이 모두 준비되면 로고를 검은 화면으로 페이드하고, 완전히 검은 상태에서 GameScene을 활성화한다. 게임 초기화 완료 후 검은 덮개만 페이드아웃해 메인 화면을 드러낸다. 로고가 게임 화면 위에 겹쳐 나타나지 않는다. 다운로드가 늦으면 색이 돌아온 로고를 유지한다.
- Splash Overlay는 씬 전환 동안 유지되는 최상단 UI이며, 페이드 완료 후 제거한다. 로고는 무압축 텍스처, 선형 샘플링과 화면 픽셀 기준 알파 경계 보정으로 표시한다.
- 현재 로고는 `Assets/Externals/Sprites/MON0SHIFT.png`의 `Frame 1_0`~`Frame 1_8` 조각을 사용한다. 6번이 움직이는 화살표이며, 흰색 원본의 SHIFT 색상은 각 UI Image의 Color로 지정한다. 초기 흰색 표시는 셰이더가 처리한다.
- Splash Logo의 Inspector에서 초기 대기·페이드인·흰색 유지·상승·낙하·착지·색상 유지·검은 화면 유지·페이드 시간과 상승 높이를 조절할 수 있다. 시간은 Time.timeScale의 영향을 받지 않는다.
- GameBootstrap.Start는 준비된 데이터를 재사용한 뒤 상태·프리팹·입력을 초기화한다. GameScene을 직접 실행했을 때는 여기서 다운로드한다. 다운로드 제한은 10초다.
- CSV 전체가 검증된 경우에만 적용한다. 누락/중복/알 수 없는 key, 비정상 숫자, 범위 또는 정수 제약 위반,
  잘못된 생성 간격은 전체 테이블을 거부한다. 시트의 메타데이터 열을 수정해도 코드의 검증 범위는 바뀌지 않는다.
- 마지막 정상 CSV는 `Library/4CORE/GameBalance.csv`에 원자적으로 저장한다. 이 파일은 Git 추적 대상이 아니다.
- 연결/검증 실패 시 정상 캐시를 사용하며 캐시도 없거나 잘못되면 코드 기본값을 사용한다. 출처와 실패 사유는 Console에 표시한다.
- 같은 Play 세션의 재시작/메뉴 복귀는 최초 스냅샷을 유지한다. 실행 중 시트 수정은 다음 Play부터 적용된다.
- Domain Reload를 꺼도 새 Play 진입 시 값과 로딩 상태를 초기화한다.
- 현재 연동은 **Unity Editor Play Mode 전용**이다. 빌드는 코드 기본값을 사용한다.
- CSV는 현재 시트 공유 설정으로 인증 없이 읽을 수 있다. 비공개로 변경되면 캐시/기본값으로 동작한다.
  OAuth 토큰이나 서비스 계정 키를 게임에 저장하지 않는다.

## 검증

**4CORE > Data > Validate Balance Parser** 또는 `FourCore.EditorTools.GameBalanceChecks.Run()`으로
CSV 구문, 값/범위, 필수 key, 원자적 거부를 검사한다. 라이브 연동은 시트 값을 바꾼 다음 Play에서
`GameBalance.Source` 및 해당 상태의 실제 값(예: `RunState.EnemiesPerChapter`, `CoreState.RecoveryDuration`)을 확인한다.

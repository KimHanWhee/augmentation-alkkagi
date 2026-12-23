# NETWORK.md — 메시지 스펙

클라이언트(Unity C#)와 권한 주체(서버 또는 UGS 방장) 사이의 메시지 계약.
**WebSocket과 UGS 구현 모두 이 스펙을 따른다.** 스펙을 바꾸면 클라·서버를 함께 수정한다.

## 공통
- 포맷: JSON, UTF-8
- 모든 메시지는 `type` 필드를 가진다
- 좌표: 보드 로컬 좌표 (보드 중심 = 0,0), 단위 Unity unit
- ID: `playerId`(string), `stoneId`(int, 매치 내 고유), `augmentId`(string, GDD 증강 ID)
- 권한 주체 → 클라 메시지는 `seq`(int, 단조 증가)를 가진다. 클라는 `seq`가 역행한 메시지를 버린다
- 직렬화: `MessageCodec`(`Net/Codec`, Newtonsoft). null 필드는 생략한다. 알 수 없는 `type`이나 깨진 JSON은 버린다 (상대를 끊지 않음)

## 전송 (UGS, M4)
- 방장이 `MatchAuthority`를 자기 프로세스에서 돌리고 `p1` 자리를 쓴다. 참가자는 `p2`
- Multiplayer Services 세션(최대 2명, 비공개, 코드로 참가) + Relay **WSS**. 방장·참가자 모두 WSS를 요청한다 (WebGL과 PC가 같은 방에 들어오기 위해)
- 세션에 우리 `INetworkHandler`를 꽂아 Unity Transport `NetworkDriver`(WebSocket 인터페이스)를 직접 쓴다. Netcode는 쓰지 않는다
- 파이프라인: Fragmentation(최대 64KB) + ReliableSequenced. 메시지 하나 = 길이(int) + UTF-8 JSON
- 상대가 10초간 아무것도 보내지 않거나 Relay가 할당을 무효화하면 연결 끊김으로 본다
- 온라인 방에 있는 동안 `Application.runInBackground = true`. 창이 포커스를 잃어 갱신이 멈추면 Relay가 몇 초 만에 끊기 때문

## 클라 → 권한 주체

| type | 언제 | 필드 |
|---|---|---|
| `JOIN_ROOM` | 입장 | `roomCode`, `nickname` |
| `READY` | 대기방: 준비 / 준비 취소(`ready=false`). 라운드 사이 진행 / 매치 후: 전원이 보내면 진행 (매치 후에는 온라인이면 대기방으로, 같은 기기면 바로 재대결). 턴 진행 중(`Aim`, `Simulating`)에는 `WRONG_PHASE`로 거절 | `ready` (기본 `true`) |
| `ROOM_SETTINGS` | 대기방에서 방장만. 설정 전체를 한 번에 교체. 바뀌면 다른 사람의 준비가 풀린다 | `turnSeconds`, `pickSeconds`, `disabledAugments[]`, `hideAugments` (상대 칸 증강 숨기기, 화면 표시만), `boardSize` (0 자동: 2명 보통·3~4명 크게, 1~4 작게·보통·크게·아주 크게), `targetScore` (매치 우승 점수, 0 자동 = 라운드 승리 수 × (인원−1), 그 외는 허용 목록 값만) |
| `START_MATCH` | 대기방에서 방장만. 2명 이상이고 나머지 전원이 준비됐을 때. 지금 방에 있는 인원(2~4)으로 매치를 만든다 | - |
| `END_VOTE` | 매치 중(대기방 밖) 온라인만. 열린 투표가 없으면 `agree=true`로 제안, 있으면 찬성/반대 | `agree` (기본 `true`) |
| `SEND_EMOTE` | 매치 중(대기방 밖) 온라인만. 언제든(턴 무관) | `emoteId` (`thumbs` / `laugh` / `angry` / `beg` / `snicker` / `sweat` / `tongue`) |
| `PICK_AUGMENT` | 증강 선택 | `augmentId` |
| `REROLL_AUGMENT` | 리롤 (패배자 1회) | - |
| `SHOOT` | 발사 (슈터) | `stoneId`, `dirX`, `dirY`, `power` |
| `SNAPSHOT` | 시뮬레이션 중 `GameConfig.snapshotRate`(기본 20Hz) 주기 (슈터). `tick`은 턴마다 1부터 | `tick`, `stones[]` (아직 판 위에 있는 돌만), `hits[]` (직전 스냅샷 이후 돌끼리 충돌), `beams[]` (직전 스냅샷 이후 증강이 쏜 빔 `{augmentId, x1, y1, x2, y2, hit}`, `hit`은 빔이 돌에 맞고 끝났는지, 예: 에네르기파. 메테오 잼 착지는 `x1,y1` = `x2,y2` = 착지점, `hit: true`로 쾅·충격파 링·흔들림만. 받는 쪽은 그림만 그린다) |
| `TURN_COMMIT` | 전체 정지 (슈터) | `stones[]`, `outStoneIds[]`, `chargeUses[]`, `contacts[]` (이번 샷에서 맞닿은 돌 쌍, 처음 닿은 순서, 쌍마다 한 번), `turnEndAugment?` (턴 종료 때 쓰는 액티브, 예: 미스디렉션. `{augmentId, targetStoneId, targetX, targetY}` = 옮길 내 돌과 옮길 자리), `revealedStoneIds[]` (이번 샷에서 접촉 없이 들통난 숨은 돌: 다른 돌이 잔상 위를 지나감 / 숨은 돌이 닿지 않고 밀려 움직임(메테오 잼 충격파 등). 슈터 화면에서만 보이는 판정이라 슈터가 알려줌, 기본 빈 배열) |
| `USE_AUGMENT` | 액티브 사용 | `augmentId`, `targetStoneId?`, `targetX?`, `targetY?` (지점을 고르는 증강만, 예: 영역전개. 메테오 잼은 `targetStoneId`와 지점을 둘 다 보낸다), `targetX2?`, `targetY2?` (두 번째 지점, 두 지점을 고르는 증강만, 예: 포탈), `borrowAugmentId?` (빌려 쓰는 증강만, 예: 대화가 된다. 이번에 쓸 상대의 액티브 ID) |
| `PLACE_STONE` | 진.보 성공 뒤 보너스 돌을 놓을 곳 (`PLACEMENT_START`를 받은 사람만) | `x`, `y` |
| `STANDOFF_VOTE` | 가위바위보 결판 투표 중(`STANDOFF_STATE.stage = VOTE`), 결판 당사자 둘만. 한 번만 | `agree` |
| `RPS_PICK` | 가위바위보 결판에서 낼 손 고르기(`stage = RPS`), 당사자 둘만. 한 번만 | `hand` (`ROCK` / `PAPER` / `SCISSORS`) |

## 권한 주체 → 클라

| type | 언제 | 필드 |
|---|---|---|
| `ROOM_STATE` | 입장·준비·설정 변경·대기방 복귀 시 | `players[]`, `hostId`, `selfId`, `settings`, `inLobby` |
| `AUGMENT_OFFER` | 증강 선택 페이즈 (해당 플레이어에게만) | `playerId`, `options[]`, `canReroll`, `deadlineMs` (남은 시간 ms, 0이면 제한 없음) |
| `AUGMENT_PICKED` | 선택 확정 | `playerId`, `augmentId` |
| `ROUND_START` | 라운드 시작 | `round`, `boardHalfSize` (이번 매치 판 반폭, 클라는 판 그림·판 밖 판정·카메라를 맞춘다), `stones[]` (자리 순서대로 아래·왼쪽·위·오른쪽 변에 한 줄씩, 3명은 위 생략), `charges{}` |
| `TURN_START` | 턴 시작 (시간 초과로 넘어간 턴, 쏠 돌이 없어 건너뛴 턴 포함) | `playerId`, `turn`, `deadlineMs` (쏘기까지 남은 ms, 0이면 제한 없음), `skippedPlayerIds[]` (바로 앞에서 쏠 수 있는 돌이 없어 건너뛴 플레이어. 클라는 안내 문구를 띄운다), `zones[]` (판에 남아 있는 영역 전부 `{playerId, augmentId, x, y, radius}`. 클라는 받은 목록으로 통째로 바꾼다), `portals[]` (판에 열린 포탈 쌍 전부 `{playerId, augmentId, ax, ay, bx, by, radius}`. 클라는 받은 목록으로 통째로 바꾼다), `passivesOff[]` (이번 턴 패시브가 꺼진 플레이어, 샷이 맛있어야지. 클라는 이 목록으로 통째로 바꾼다), `stacks[]` (중첩이 1 이상인 증강 전부 `{playerId, augmentId, count}`, 예: 돌바오, 왕의 귀환. 클라는 받은 목록으로 통째로 바꾸고 상태칸 타일 오른쪽 아래에 숫자로 보여준다), `reserving` (늦게 내는 권리: 이번 턴의 샷은 예약만 된다. `SHOOT`를 보내도 돌은 안 움직이고 턴이 끝난다, 액티브 불가), `reservedShots[]` (늦게 내는 권리 보유자가 돌아온 턴에만: 예약된 샷 전부 `{playerId, stoneId, dirX, dirY, power}`, 실행될 순서대로. 클라는 반투명 화살표로 보여준다), `standoffTurnsLeft` (가위바위보 결판: 남은 두 명이 돌 1개씩인 동안 투표까지 남은 턴 수, 아니면 -1. 클라는 "가위바위보 결판까지 N턴"을 띄운다) |
| `SNAPSHOT_RELAY` | 슈터 스냅샷 중계 (슈터를 뺀 나머지에게) | `tick`, `stones[]`, `hits[]`, `beams[]` |
| `AUGMENT_USED` | 액티브 사용 승인 | `playerId`, `augmentId`, `targetStoneId?`, `targetX?`, `targetY?`, `targetX2?`, `targetY2?` (포탈: 두 끝), `borrowAugmentId?`, `chargesLeft` (`augmentId`의 남은 횟수. 지점이 있으면 클라는 그 자리에 영역을 바로 그리고 이번 샷부터 적용. `borrowAugmentId`가 있으면 그 증강이 이번 턴 동안 `playerId`의 것처럼 동작한다. 발사를 대신하는 증강(메테오 잼)이면 이게 이번 턴의 발사다: 권한 주체는 `SHOOT`를 받은 것처럼 `Simulating`으로 넘어가고(대상 돌이 슈터), 슈터 클라가 비행·착지·충격파를 시뮬레이션한 뒤 평소처럼 `SNAPSHOT`, `TURN_COMMIT`을 보낸다. 다른 클라는 받는 즉시 그림자·떠오름 연출을 직접 그리고, 돌 위치는 스냅샷을 따른다). `ghostX?`, `ghostY?` (미스디렉션: 잔상이 남는 원래 자리). 턴 종료 때 쓴 증강이면 그 턴의 `TURN_RESULT`보다 먼저 온다 |
| `AUGMENT_REJECTED` | 액티브 사용 거절 | `augmentId`, `reason` |
| `AUGMENT_TRIGGERED` | 권한 주체가 직접 판정한 증강이 발동 (경화수월 되돌리기, 내가 만든 내 세상이야 승리, 진.보 성공·실패, 돌바오 성공·실패, 나혼자만 레벨업 레벨 업, 흡수). `TURN_RESULT` 바로 **앞** (클라가 바뀌기 전 판 위에서 연출을 시작할 수 있게. 예: 경화수월은 돌이 사라진 판을 깨뜨린 뒤 되돌아온 돌을 보여준다), 돌 놓기 결과도 마찬가지로 그 `TURN_RESULT` 앞. 클라는 이름 팝업을 띄우고, `failed`면 실패 안내를 띄운다 | `playerId`, `augmentId`, `failed` |
| `RESERVED_SHOT` | 늦게 내는 권리: 보유자의 돌아온 턴이 끝난 뒤(쐈든 시간 초과든), 예약된 샷을 하나씩. 그 샷 주인의 턴으로 친다(턴 수 +1, 차례 시작·턴 끝 처리 포함) 다만 `TURN_START`는 없고 시간제한도 없다 | `playerId` (샷 주인), `stoneId`, `dirX`, `dirY` (단위 방향), `power` (0~1). 샷 주인 클라는 받은 그대로 그 돌을 쏘고 평소처럼 `SNAPSHOT`, `TURN_COMMIT`을 보낸다. 다른 클라는 스냅샷을 따라간다. 커밋 결과 `TURN_RESULT` 뒤 다음 예약 샷의 `RESERVED_SHOT`, 다 끝나면 마지막으로 실행된 샷 주인의 다음 자리 `TURN_START` (하나도 실행 안 됐으면 보유자 다음 자리) |
| `PLACEMENT_START` | 진.보 성공: 그 사람이 보너스 돌을 놓을 차례 (턴은 아직 안 끝남) | `playerId`, `deadlineMs` (턴 시간제한과 같은 길이, 0이면 제한 없음) |
| `TURN_RESULT` | 턴 확정 (정답 상태) | `stones[]`, `outStoneIds[]`, `charges{}`, `ranks{}` (이번 라운드에 이미 순위가 정해진 사람만, 1 = 1등. 3인 이상에서 탈락·모서리 승리로 먼저 빠진 사람 표시용). 증강 때문에 `owner`가 바뀐 돌이나 새 `id`의 돌(복사)이 있을 수 있다. 클라는 주인을 바꾸고 새 돌을 만든다 |
| `ROUND_END` | 라운드 종료 | `winnerId` (단독 1등, 무승부면 `null`), `ranks{}` (플레이어별 순위, 1 = 1등, 무승부면 빈 맵), `points{}` (이번 라운드 순위 점수: 인원−1 … 0), `score{}` (누적 점수), `decidedBy[]` (라운드를 결정한 증강 `{playerId, augmentId, failed}`: 모서리 승리, 진.보 실패. 보통 전멸 승리면 빈 배열. 결과 카드에 이름·설명 표시) |
| `MATCH_END` | 매치 종료 | `winnerId`, `score{}` |
| `ERROR` | 잘못된 요청 | `code`, `message` |
| `END_VOTE_STATE` | 종료 투표가 열림·바뀜·닫힘 | `proposerId`, `agreed[]`, `outcome` (`PENDING` / `PASSED` / `REJECTED` / `EXPIRED`), `deadlineMs` (PENDING일 때 남은 ms) |
| `STANDOFF_STATE` | 가위바위보 결판이 열림·바뀜·닫힘. 모두에게 | `stage` (`VOTE` 투표 중 / `DECLINED` 반대·시간 초과로 무산, 바로 뒤 `TURN_START` / `RPS` 손 고르는 중 / `DECIDED` 결판남, 바로 뒤 `TURN_RESULT`, `ROUND_END`), `playerIds[]` (당사자 둘, 자리 순서), `answered[]` (VOTE: 답한 사람, RPS: 고른 사람. 고른 손은 둘 다 고를 때까지 안 보냄), `agreed[]` (VOTE: 찬성한 사람), `deadlineMs` (VOTE·RPS 남은 ms, 0이면 제한 없음), `hands{}` (DECIDED: 결판 난 손. RPS인데 `answered`가 비어 있으면 방금 비긴 손, 그 외 빈 맵), `winnerId` (DECIDED만) |
| `EMOTE` | 누군가 이모지를 보냄. 모두의 화면에서 보낸 사람 상태창 옆 말풍선에 표시 | `playerId`, `emoteId` |

## 객체
```json
// stone (effects: 턴을 넘어 유지되는 상태. untilTurn 턴이 끝나면 사라짐. id: "frozen", "in_the_zone", "misdirection", "absorber" — absorber는 흡수 돌 표시로 라운드 끝까지(untilTurn이 아주 큰 값). in_the_zone은 사라질 때 돌도 판에서 빠짐. misdirection은 숨은 돌: 규칙은 보통 돌과 같고 화면 표시만 다름, untilTurn이 아주 큰 값이고 건드려질 때까지 유지)
// absorbed: 흡수로 이 돌이 삼킨 돌 수 (0 이상, 제한 없음, 기본 0). radius는 이미 커진 값이다(흡수마다 에셋 배율). 권한 주체가 판정하고 라운드마다 0. 클라는 TURN_RESULT의 radius로 돌 크기를 맞추고 absorbed로 무게·발사 세기를 올린다. 권한 주체는 TURN_COMMIT·SNAPSHOT의 absorbed·radius를 판정에 쓰지 않는다. SNAPSHOT의 absorbed·radius는 슈터 화면에서 샷 도중 일어난 흡수를 다른 클라가 바로 보여주는 데만 쓴다(absorbed가 오른 돌을 그 radius로 키우고, 그 스냅샷에서 빠진 같은 주인의 돌은 아웃 연출 없이 그 돌 쪽으로 빨려 들게)
// level: 나혼자만 레벨업 레벨 (0~5, 기본 0). 권한 주체가 판정: 보유자가 SHOOT한 돌(메테오 잼이면 날린 돌)이 그 턴 TURN_COMMIT outStoneIds 중 상대 돌 수만큼 오름 (경화수월로 되돌아온 돌은 안 셈). 라운드마다 0. TURN_COMMIT·SNAPSHOT의 level은 무시
{ "id": 3, "owner": "p1", "x": 1.25, "y": -0.5, "vx": 0.0, "vy": 0.0, "radius": 0.3,
  "effects": [ { "id": "frozen", "untilTurn": 3 } ], "level": 0, "absorbed": 0 }

// chargeUses[]: 시뮬레이션 중 발동한 라운드 횟수제 패시브 (예: 쿠션). 슈터가 보고, 권한 주체가 검증·차감
[ { "playerId": "p2", "augmentId": "cushion" } ]

// contacts[] (TURN_COMMIT): 돌 id 쌍. 턴 끝 증강 효과(알을 가져가, 돌이 복사가 된다고)를 권한 주체가 이걸로 판정
[ { "a": 0, "b": 7 }, { "a": 7, "b": 8 } ]

// charges: 플레이어별 라운드 횟수제 증강(액티브 + 쿠션 같은 패시브)의 남은 횟수
{ "p1": { "freeze": 1, "brake": 2 }, "p2": { "double_shot": 1 } }

// player (ROOM_STATE.players[])
{ "playerId": "p1", "nickname": "A", "ready": false }

// settings (ROOM_STATE.settings). 0초 = 제한 없음. disabledAugments는 정렬·중복 제거된 상태
{ "turnSeconds": 30, "pickSeconds": 15, "disabledAugments": ["heavy"], "hideAugments": false, "boardSize": 0, "targetScore": 0 }
```
- `SHOOT.power`: 0~1로 정규화한 세기. 물리 튜닝 값(최대 충격량 등)과 무관
- `ROOM_STATE.hostId`: 먼저 입장한 플레이어
- `ROOM_STATE.inLobby`: 지금 대기방인가. 매치가 끝나고 전원 `READY`로 대기방에 돌아가면 `true`인 `ROOM_STATE`가 간다. 클라는 이걸 보고 대기방 화면으로 바꾼다
- `ROOM_STATE.selfId`: 받는 사람 자신의 `playerId`. 수신자마다 다르게 채운다. 온라인 클라는 첫 `ROOM_STATE`로 자기 자리를 안다 (같은 기기에서는 비워 둠)
- `hits[]`: `{ "a": 0, "b": 2, "x": 0.5, "y": 1.0, "impulse": 3.2, "speed": 4.1 }` (돌 id 두 개, 충돌 지점, 충격량, 상대 속도). 보는 쪽 돌은 Kinematic이라 실제로 부딪히지 않으므로, 이걸로 충돌음·화면 흔들림·히트스톱을 재생한다. 슈터는 정지 직전의 충돌이 빠지지 않도록 `TURN_COMMIT` 전에 남은 충돌이 있으면 스냅샷을 한 번 더 보낸다
- `SNAPSHOT` 받는 쪽: 돌을 Kinematic으로 두고 최신 스냅샷 위치로 부드럽게 따라간다 (`GameConfig.remoteSmoothing`, 속도로 짧게 앞질러 예측 `maxExtrapolation`). 스냅샷에서 빠진 돌은 판 밖으로 떨어진 것으로 처리. `TURN_RESULT`가 오면 그 상태로 덮어쓴다

## 에러 코드 (`ERROR.code`)
| code | 의미 |
|---|---|
| `UNKNOWN_PLAYER` | 입장하지 않은 플레이어의 요청 |
| `ROOM_FULL` | 방 인원 초과 (온라인 4명, 같은 기기 2명) |
| `WRONG_PHASE` | 지금 단계에서 허용되지 않는 요청 |
| `NOT_YOUR_TURN` | 현재 턴 플레이어가 아님 |
| `INVALID_STONE` | 없거나, 이미 탈락했거나, 동결됐거나, 남의 돌 |
| `INVALID_AUGMENT` | 선택지에 없거나, 보유하지 않았거나, 종류가 맞지 않는 증강 |
| `NO_CHARGES` | 이번 라운드 남은 횟수 없음 |
| `INVALID_TARGET` | 대상이 없거나 규칙에 맞지 않음 (예: 얼음!을 내 돌에) |
| `NO_REROLLS` | 리롤 권한 없음 |
| `NOT_HOST` | 방장만 할 수 있는 요청 (설정 변경, 시작) |
| `NOT_READY` | 시작하려 했지만 아직 준비 안 된 사람이 있음 |
| `INVALID_HAND` | `RPS_PICK`의 `hand`가 `ROCK` / `PAPER` / `SCISSORS`가 아님 |
| `INVALID_SETTINGS` | 허용되지 않은 시간 값, 없는 증강, 켜진 증강이 최소 개수(`GameConfig.minEnabledAugments`, 기본 5) 미만 |

`ERROR`는 요청한 플레이어에게만 보낸다. 거절된 요청은 상태를 바꾸지 않는다.
`USE_AUGMENT` 거절만 예외로 `AUGMENT_REJECTED`(`reason`은 위 코드)로 보낸다.

## 검증 규칙 (권한 주체)
- `SHOOT`, `SNAPSHOT`, `TURN_COMMIT`: 현재 턴 플레이어가 보낸 것만 수락. `SNAPSHOT`은 `Simulating` 중에만 중계하고, 아니면 조용히 버린다 (`ERROR` 없음)
- 증강 선택 제한 시간(`ROOM_STATE.settings.pickSeconds`, 새 방 기본값 `GameConfig.defaultPickSeconds` 15초, 온라인만): 지나면 아직 안 고른 플레이어의 선택지 중 하나를 무작위로 골라 `AUGMENT_PICKED`를 보낸다
- `USE_AUGMENT`:
  - 보유 중인 액티브 증강인가
  - 남은 횟수 > 0 인가
  - 현재 상태가 증강의 Window(`Aim` / `Simulating`)와 맞는가. `TurnEnd` 증강은 `USE_AUGMENT`로 쓸 수 없다 (`WRONG_PHASE`, `TURN_COMMIT.turnEndAugment`로만)
  - `targetStoneId`가 필요한 증강이면 유효한 대상인가 (예: 얼음!은 상대 돌)
  - 조준 중 쓴 증강으로 쏠 돌이 하나도 안 남으면(얼음!으로 내 마지막 돌을 얼림) `AUGMENT_USED` 바로 뒤에 시간 초과와 똑같이 턴을 넘긴다 (`TURN_START`)
  - 돌과 지점을 둘 다 고르는 증강(메테오 잼)이면: `targetStoneId`가 내 돌이고 쏠 수 있는 돌(얼음 아님), 지점이 그 돌 중심에서 에셋 거리(기본 돌 6개 너비) 이내, 돌이 판 안에 다 들어가고, 네 모서리 구역(에셋 크기, 기본 1.2) 밖, 다른 돌과 안 겹치는가 (아니면 `INVALID_TARGET`). 통과하면 `Simulating`이 되므로 그 턴엔 `SHOOT`를 받지 않는다 (`WRONG_PHASE`)
  - 발사를 대신하는 증강(에네르기파, 메테오 잼)은 한 턴에 하나만. 이미 하나 썼으면 `INVALID_AUGMENT`
  - 지점이 필요한 증강이면 `targetX`, `targetY`가 있고 판 안인가 (아니면 `INVALID_TARGET`). 통과하면 영역을 기록하고 만료된 영역은 턴이 넘어갈 때 지운다
  - 두 지점이 필요한 증강(포탈)이면 `targetX/Y`, `targetX2/Y2`가 다 있고, 두 끝 모두 반지름(에셋 값)만큼의 원이 판 안에 다 들어가며, 두 끝끼리, 그리고 이미 열린 포탈의 끝과 지름 이상 떨어져 있는가 (아니면 `INVALID_TARGET`). 통과하면 포탈 쌍을 기록하고 라운드가 끝날 때 지운다. 순간이동은 슈터 클라의 물리에서 일어나고(돌 중심이 한쪽 끝 안에 들어가면 다른 끝의 같은 상대 위치로 같은 속도로 옮김), 다른 클라는 스냅샷 위치가 예측보다 `GameConfig.remoteJumpDistance` 넘게 튀면 보간 없이 바로 옮긴다
  - 빌려 쓰는 증강(대화가 된다)이면 `borrowAugmentId`가 다른 플레이어가 가진 액티브여야 하고(빌려 쓰는 증강끼리는 안 됨, 없으면 `INVALID_AUGMENT`), 시점·대상·효과 검사는 모두 빌린 증강 기준으로 한다. 차감은 `augmentId`만. 다른 증강에 `borrowAugmentId`가 오면 `INVALID_AUGMENT`
  - 패시브를 끄는 증강(샷이 맛있어야지)이면 아직 순위가 안 정해진 다른 플레이어 전원의 패시브를 쓴 턴부터 에셋 턴 수 바퀴만큼 끈다 (1바퀴 = 남은 인원 수만큼의 차례, `untilTurn` = 쓴 턴 + 인원 × N − 1. 효과·영역·철심도 같은 방식, 미스디렉션만 다음 턴 끝까지). 꺼진 동안 그 사람의 규칙 패시브(경화수월·모서리·돌바오)는 판정하지 않고(모서리 기록은 그대로 둠), `TURN_COMMIT.chargeUses[]`에 그 사람의 사용이 있으면 `INVALID_AUGMENT`. 클라는 `AUGMENT_USED`를 받는 즉시 끄고, 이후엔 `TURN_START.passivesOff[]`를 따른다
  - 통과 시 차감 후 `AUGMENT_USED` 브로드캐스트, 실패 시 요청자에게만 `AUGMENT_REJECTED`
- `PICK_AUGMENT`: 받은 `options[]` 안의 ID인가, 데드라인 전인가. 같은 기기에서는 아직 안 고른 플레이어 중 자리 순서가 가장 빠른 사람의 선택으로 처리
- `TURN_COMMIT.chargeUses[]`: 해당 플레이어가 보유한 라운드 횟수제 패시브이고 남은 횟수 안인가
- 나혼자만 레벨업 (보유자의 커밋, 되돌리기 반영 뒤): 이번 턴 SHOOT한 돌(메테오 잼이면 날린 돌)이 판에 남아 있고 여전히 슈터 것이면, `outStoneIds` 중 턴 시작 때 상대 것이던 돌 수만큼 `level` +1 (최대 에셋 값 5). 오르면 `AUGMENT_TRIGGERED`. 패시브가 꺼져 있으면(샷이 맛있어야지) 안 오름
- 늦게 내는 권리 (`USE_AUGMENT`, `Aim`): 통과하면 `AUGMENT_USED` 뒤 그 턴은 발사 없이 끝난다(시간 초과와 같은 턴 끝 처리). 보유자 턴이 다시 올 때까지 다른 사람의 턴은 `reserving`:
  - `SHOOT`는 돌을 움직이지 않고 저장만 한 뒤 턴을 끝낸다. 자기 돌이고 쏠 수 있는 돌(얼음 아님), `power`가 0 초과 1 이하, 방향이 0이 아니어야 한다 (아니면 `INVALID_STONE`). `USE_AUGMENT`는 `WRONG_PHASE`
  - 시간 초과면 그 사람의 쏠 수 있는 돌 하나에 무작위 방향·세기(에셋 범위, 기본 0.3~0.8)로 예약된다
  - 보유자의 돌아온 턴은 보통 턴(액티브 가능)이고 `TURN_START.reservedShots`로 예약된 샷을 보여준다. 그 턴이 끝나면(쏘고 커밋, 시간 초과, 쏠 돌이 없어 건너뜀, 진.보 돌 놓기 후 모두) 예약된 순서대로 `RESERVED_SHOT`. 돌이 판에 없거나 주인이 바뀌었거나 얼었거나 주인이 이미 순위가 정해졌으면 그 샷은 무효로 건너뛴다. 실행되는 샷은 그 주인의 턴이다(턴 수 +1, 차례 시작 패시브, 턴 끝 모서리 세기). 실행 중 `USE_AUGMENT`는 `WRONG_PHASE`. 무효로 건너뛴 샷은 턴을 쓰지 않는다
  - 보유자 턴에 라운드가 끝나면 예약은 버린다. 보유자가 먼저 라운드에서 빠지면 예약도 버린다
  - 예약하는 턴과 실행되는 턴 둘 다 그 사람의 턴이다. 다 끝나면 마지막으로 실행된 샷 주인의 다음 자리부터 순서대로 (1:1이면 보유자 → 상대(예약) → 보유자 → 상대(실행) → 보유자. 실행 중 되돌리기가 나면 그 사람이 다음)
- 진짜 보내야 돼! 진.보! (이번 턴에 썼으면, 커밋 반영 뒤): 상대 돌이 전멸했으면 그냥 라운드 승리. 상대 돌을 하나라도 내보냈으면 `PLACEMENT_START` 후 `PLACE_STONE`을 기다린다 (그 사이 다른 요청은 `WRONG_PHASE`). 못 내보냈으면(내 돌만 나간 것 포함) `AUGMENT_TRIGGERED(failed)` 후 상대의 라운드 승리. 경화수월로 되돌아온 상대 돌은 내보낸 것으로 치지 않는다 (진.보의 카운터)
- `PLACE_STONE`: `PLACEMENT_START`를 받은 사람인가(`NOT_YOUR_TURN`), 판 안이고 다른 돌과 겹치지 않는가(`INVALID_PLACEMENT`, 계속 기다림). 통과하면 새 id로 돌을 만들고 `TURN_RESULT` 후 턴 끝 처리(모서리 세기, 다음 `TURN_START`). 시간이 다 되면 돌 없이 같은 순서로 진행
- `TURN_COMMIT.contacts[]`: 두 돌 모두 턴 시작 때 판 위에 있던 돌인가 (아니면 `INVALID_STONE`). 이번 턴에 쓴 턴 끝 효과 액티브가 있으면 커밋을 반영한 뒤 적용한다
- `TURN_COMMIT.turnEndAugment` (미스디렉션, 커밋 전체(되돌리기 등)를 반영한 뒤 검사): 보낸 사람이 그 `TurnEnd` 액티브를 갖고 횟수가 남았는가, `targetStoneId`가 슈터 자신의 돌이고 아직 판 위에 있는가, 자리가 그 돌의 확정 위치에서 에셋 거리(기본 돌 5개 너비) 이내이고 돌이 판 안에 다 들어가며 네 모서리 구역(1.2) 밖이고 다른 돌과 안 겹치는가. 통과하면 차감, 돌을 옮기고 `misdirection` 효과(라운드 끝까지)를 붙인 뒤 `AUGMENT_USED`(`ghostX/Y` = 원래 자리)를 브로드캐스트하고 평소처럼 `TURN_RESULT`. 실패하거나 그 턴에 라운드가 끝나면 커밋은 그대로 반영하고 증강만 무시한다 (요청자에게만 `AUGMENT_REJECTED`, 차감 없음)
- 미스디렉션 해제: 매 `TURN_COMMIT`에서 (이번 커밋의 턴 종료 증강을 적용하기 전에) `misdirection` 효과가 붙은 돌이 `contacts[]`에 있거나, 이번 턴 쏜 돌이거나, `revealedStoneIds[]`에 있으면 효과를 지운다 (누구 턴이든). 모르는 id는 무시. 라운드가 끝나도 사라진다
  - 알을 가져가: 슈터 돌과 닿은 상대 돌 중 판에 남은 돌의 `owner`를 슈터로
  - 돌이 복사가 된다고: 슈터 돌과 상대 돌이 처음 닿은 쌍 하나. 슈터 돌이 남아 있으면 옆에 복사, 이번 턴에 나간 상대 돌이 없으면 상대 돌도 옆에 복사. 새 돌 id는 라운드 안에서 계속 증가하고, 판 안·다른 돌과 겹치지 않는 가장 가까운 자리(판 중앙 쪽 우선)에 놓는다. 자리가 없으면 만들지 않는다
  - 판정은 샷 전의 주인 기준. 바뀐 주인 때문에 라운드가 끝날 수 있다 (상대 돌이 0개면 승리)
- `REROLL_AUGMENT`: 직전 라운드 패배자이고 미사용인가
- `ROOM_SETTINGS`: 방장인가, 대기방인가, 시간 값이 `GameConfig`의 선택지 안인가, 꺼진 증강이 모두 존재하고 켜진 증강이 최소 개수 이상인가
- 개인전 (2~4명, docs/GDD.md §3.1): 턴은 자리 순서(p1 → p2 → p3 → p4)로 돌고 순위가 정해진 사람은 건너뛴다. 돌이 다 나간 사람은 남은 순위 중 가장 낮은 순위(같은 턴에 함께면 공동), 모서리 승리는 가장 높은 순위를 받고 라운드에서 빠진다(남은 돌은 판에서 치움). 남은 사람이 1명이면 그 사람이 남은 최고 순위로 라운드 끝. 남은 사람 전원이 함께 끝나면 무승부(점수 없이 재경기). 순위 점수는 인원−1(1등) … 0(꼴등), 목표 점수 = 라운드 승리 수 × (인원−1)에 먼저 닿은 단독 최고점이 우승(최고점 동점이면 계속). 다음 라운드는 직전 꼴등(여럿이면 앞 자리)이 먼저 쏘고 리롤 보너스를 받는다
- 손님 자리 id는 비어 있는 가장 작은 번호(p2 → p3 → p4). 매치 중 누가 나가면 지금처럼 매치를 접고 대기방으로 돌아간다
- 턴 시간제한: `Aim` 동안만 잰다. 넘기면 발사 없이 다음 플레이어의 `TURN_START` (돌은 그대로, 효과 만료는 일반 턴 종료와 같음). 이미 쏜 샷은 끝까지 진행. 시간 초과도 턴 끝이라 모서리 승리가 나면 `AUGMENT_TRIGGERED` + `ROUND_END`
- 턴 끝 패시브 (권한 주체가 커밋 반영 직후 판정):
  - 깨져라, 경화수월: 남은 횟수가 있는 보유자의 돌이 이번 턴에 하나라도 나갔으면, 그 사람의 돌 전부를 턴 시작 때 자리로 되돌린다 (상대 돌은 그대로). 원래 자리가 비어 있는 돌부터 되돌리고, 막힌 돌은 가까운 빈 자리로. 되돌린 사람이 한 명이면 다음 턴은 그 사람 (자기 턴에 자기 돌이 나갔으면 한 번 더 쏜다), 여럿이면 원래 순서. `TURN_RESULT.stones[]`에 되돌아온 돌이 다시 들어 있으니 클라는 떨어진 돌을 되살린다
  - 내가 만든 내 세상이야: "턴" = 모든 플레이어가 한 번씩 쏘는 한 바퀴 (아직 순위가 안 정해진 사람이 모두 한 번씩 차례를 마치면 한 바퀴 끝). 매 차례 끝(시간 초과·건너뛴 차례 포함)에 보유자의 돌이 모서리 구역(중심 기준 |x|, |y| ≥ 판 반폭 − 구역 크기) 밖이면 기록을 지운다. 한 바퀴가 끝날 때 구역 안에 있던 돌은 그다음 바퀴부터 세고, 그 바퀴 내내 머물렀으면 +1. 주인이 바뀌어도 0부터. 정해진 횟수에 닿으면 남은 최고 순위로 라운드에서 빠진다(1대1이면 승리), 둘 이상이 같은 바퀴 끝에 닿으면 공동 순위(남은 사람 전원이면 무승부) (`ROUND_END.winnerId = null`, 발동한 사람마다 `AUGMENT_TRIGGERED`)
- 차례 시작 패시브:
  - 돌바오 돌아오는 주파수: 보유자의 차례가 시작될 때(건너뛴 차례 포함) 그 사람 돌이 라운드 시작 개수보다 적으면 중첩 +1, 중첩 × 에셋 확률로 판정. 성공하면 판 중앙에서 가장 가까운 빈 곳(경화수월 빈 자리 찾기와 같은 방식)에 새 id로 돌을 만들고 중첩을 0으로. 결과는 성공·실패 모두 `AUGMENT_TRIGGERED`(실패는 `failed`, 라운드와 무관). 직전 커밋의 `TURN_RESULT`에 돌아온 돌이 들어 있고, 시간 초과로 넘어간 턴이면 `AUGMENT_TRIGGERED` 뒤에 `TURN_RESULT`를 따로 보낸다. 패시브가 꺼진 동안엔 판정하지 않는다
  - 흡수 (`USE_AUGMENT`, `Aim`, 자기 돌 대상): 통과하면 대상 돌에 `absorber` 효과를 라운드 끝까지 붙인다. 이후 그 돌 주인이 쏜 턴의 `TURN_COMMIT`(되돌리기·턴 끝 효과 반영 뒤)에서, 샷 전에 `absorber`가 붙어 있던 그 주인의 돌마다 `contacts[]` 중 그 돌과 닿은 쌍을 순서대로 보며, 상대 돌이 샷 전에 그 주인 것이었고 아직 판에 남아 있으면 판에서 없앤다(`outStoneIds`가 아님, `TURN_RESULT.stones[]`에서 빠짐). 개수 제한 없음. 없앨 때마다 흡수 돌의 `absorbed` +1, `radius` × 에셋 배율(기본 1.3). 흡수 돌이 그 샷에서 나중에 아웃돼도 삼킨 돌은 돌아오지 않는다. 쏜 돌이 흡수 돌이 아니어도 되고, 다른 사람의 턴에 닿은 건 해당 없음. 하나라도 흡수하면 `AUGMENT_TRIGGERED`. 슈터 클라는 닿는 순간 바로 삼키고(두 돌의 운동량을 합쳐 계속 굴러감) 다른 클라는 `SNAPSHOT`으로 따라간다. 액티브라 패시브가 꺼져도 판정한다
  - 왕의 귀환: 보유자가 쏜 턴의 `TURN_COMMIT`에서 `contacts[]` 중 보유자 돌(샷 전 기준)과 다른 사람 돌이 닿은 쌍이 있거나 `outStoneIds[]`에 다른 사람 돌이 있으면 중첩을 0으로, 없으면 +1 (에셋 최대값까지). 발동 알림은 없고 다음 `TURN_START.stacks[]`로 전해진다. 클라는 그 중첩으로 보유자 돌의 발사 세기를 올린다. 패시브가 꺼진 동안엔 판정하지 않는다
- 대기방이 있는 건 온라인뿐이다. 같은 기기에서는 전원 `READY`로 바로 시작하고 시간제한이 없다
- `END_VOTE`: 첫 찬성이 투표를 연다(제안자 = 찬성 1표). 이미 답한 사람의 재투표, 열린 투표 없이 반대는 무시. 한 명이라도 반대하면 `REJECTED`, `GameConfig.endVoteSeconds`(기본 20초) 안에 전원이 답하지 않으면 `EXPIRED`, 전원 찬성이면 `PASSED` 뒤 매치를 버리고 `ROOM_STATE(inLobby=true)`로 대기방 복귀. 투표 중에도 게임은 계속된다
- 가위바위보 결판 (GDD §3.1): 라운드에 남은 사람이 딱 둘이고 둘 다 돌이 1개일 때, 턴(차례 하나)이 끝날 때마다 센다. 그 상태를 만든 턴은 세지 않고, 둘 중 하나라도 돌이 2개 이상이 되거나 셋 이상 남으면 0부터. `GameConfig.standoffTurns`(기본 5, 0 = 끔)에 닿으면 다음 `TURN_START` 대신 `STANDOFF_STATE(VOTE)`를 보낸다 (늦게 내는 권리의 예약 샷이 남아 있으면 다 끝난 뒤). 투표·가위바위보 중에는 턴 시간제한이 멈추고 `SHOOT` 등은 `WRONG_PHASE`
  - 투표: 당사자 둘만(다른 사람은 `NOT_YOUR_TURN`). 하나라도 반대하거나 `standoffVoteSeconds`(기본 10초) 안에 답하지 않으면 무산(`DECLINED`), 세기를 0부터 다시 하고 원래 다음 차례의 `TURN_START`. 둘 다 찬성하면 `RPS`
  - 가위바위보: 둘 다 고르면 판정. `rpsPickSeconds`(기본 10초) 안에 안 고른 사람은 무작위. 비기면 손을 보여주고(`RPS` + `hands{}`) 다시 고른다. 이기면 진 사람을 그 자리에서 탈락시킨 것처럼 순위를 매겨(남은 돌은 판에 그대로) `DECIDED`, `TURN_RESULT`(`ranks{}`), `ROUND_END`
  - 같은 기기: 봇 대전에서는 꺼진다. 시간제한이 없고, 한 기기에서 둘이 차례로 답한다(`STANDOFF_VOTE`·`RPS_PICK`은 아직 안 한 사람 중 자리 순서가 빠른 사람 것으로 친다)
- `SEND_EMOTE`: 매치 중(온라인, 대기방 밖)에만 받는다. 목록에 없는 `emoteId`, 같은 사람이 직전 이모지로부터 `GameConfig.emoteCooldownSeconds`(기본 1.5초) 안에 또 보낸 것은 에러 없이 버린다(보낸 사람이 고칠 게 없음). 통과하면 `EMOTE`를 모두에게 브로드캐스트

## 시퀀스 (1턴)
```
권한주체 → all     TURN_START(p1)
p1      → 권한주체  USE_AUGMENT(freeze, target=7)     # 선택
권한주체 → all     AUGMENT_USED
p1      → 권한주체  SHOOT
p1      → 권한주체  SNAPSHOT × N (20Hz)
권한주체 → others  SNAPSHOT_RELAY × N
p1      → 권한주체  TURN_COMMIT
권한주체 → all     TURN_RESULT                        # 모두 이 상태로 덮어쓰기
권한주체 → all     TURN_START(p2) | ROUND_END [+ MATCH_END] | STANDOFF_STATE(VOTE)
```

## 시퀀스 (가위바위보 결판)
```
권한주체 → all     TURN_RESULT, STANDOFF_STATE(VOTE)   # 남은 둘이 돌 1개씩으로 5턴
p1, p2  → 권한주체  STANDOFF_VOTE(agree)
권한주체 → all     STANDOFF_STATE(VOTE) …              # 답할 때마다
권한주체 → all     STANDOFF_STATE(DECLINED), TURN_START # 반대·시간 초과: 다시 5턴
권한주체 → all     STANDOFF_STATE(RPS)                 # 둘 다 찬성
p1, p2  → 권한주체  RPS_PICK(hand)
권한주체 → all     STANDOFF_STATE(RPS, hands)          # 비김: 다시 고르기
권한주체 → all     STANDOFF_STATE(DECIDED), TURN_RESULT, ROUND_END [+ MATCH_END]
```

## 시퀀스 (라운드·매치)
```
방장    → 권한주체  ROOM_SETTINGS                      # 대기방 (선택, 여러 번)
권한주체 → all     ROOM_STATE                          # 바뀐 설정, 다른 사람 준비 해제
참가자  → 권한주체  READY(ready=true|false)
방장    → 권한주체  START_MATCH                        # 나머지 전원 준비 시에만
권한주체 → all     ROUND_START, TURN_START
...턴 반복...
권한주체 → all     TURN_RESULT, ROUND_END             # 매치가 끝나면 MATCH_END가 이어짐
all     → 권한주체  READY                              # 다음 라운드. 매치 후: 온라인은 ROOM_STATE(inLobby=true)로 대기방 복귀, 같은 기기는 바로 재대결
권한주체 → all     ROUND_START, TURN_START
```
증강이 켜진 매치는 `ROUND_START` 전에 선택 페이즈가 들어간다 (1라운드 포함):
```
권한주체 → 각자   AUGMENT_OFFER                       # 패배자: 4개 + 리롤 1회
각자    → 권한주체  PICK_AUGMENT | REROLL_AUGMENT
권한주체 → all     AUGMENT_PICKED × 인원
권한주체 → all     ROUND_START, TURN_START
```

## 연결 끊김
- **참가자가 나가거나 끊기면:** 방은 남는다. 권한 주체가 그 사람을 참가자 목록에서 빼고(열린 투표는 `REJECTED`로 닫음), 진행 중인 매치는 버리고 `ROOM_STATE(inLobby=true)`로 대기방에 돌아간다. 같은 코드로 새 사람이 들어올 수 있다
- **방장이 나가거나 방장 쪽 Relay 연결이 끊기면:** 방이 없어진다. 남은 쪽은 `OnConnectionLost(reason)`을 받고 "메인으로"만 할 수 있다. 전송 계층은 "상대 하나가 나감"(`Disconnected`)과 "이쪽 Relay 자체가 끊김"(`LinkLost`)을 구분한다
- 재접속 없음
- 매치 화면을 나가면(메인으로, 종료) 세션에서도 나간다

이후 (`TBD`, 3~4인전이나 재접속을 넣을 때 정함):
- 끊긴 플레이어 턴이면 30초 대기 후 턴 스킵
- 재접속 시 권한 주체가 `ROOM_STATE` + 최신 `TURN_RESULT` 재전송
- 슈터가 시뮬레이션 중 끊기면 마지막 `SNAPSHOT` 기준으로 확정 (`TBD`)

## Unity 측 인터페이스
```csharp
public interface IGameNetwork {
    event Action<RoomStateMsg> OnRoomState;
    event Action<AugmentOfferMsg> OnAugmentOffer;
    event Action<AugmentPickedMsg> OnAugmentPicked;
    event Action<RoundStartMsg> OnRoundStart;
    event Action<TurnStartMsg> OnTurnStart;
    event Action<ReservedShotMsg> OnReservedShot;
    event Action<SnapshotRelayMsg> OnSnapshot;
    event Action<AugmentUsedMsg> OnAugmentUsed;
    event Action<AugmentRejectedMsg> OnAugmentRejected;
    event Action<TurnResultMsg> OnTurnResult;
    event Action<RoundEndMsg> OnRoundEnd;
    event Action<MatchEndMsg> OnMatchEnd;
    event Action<ErrorMsg> OnError;
    // 상대(또는 방장)와의 연결이 끊김. reason은 화면에 보여줄 문장. 같은 기기에서는 발생하지 않음
    event Action<string> OnConnectionLost;

    // 이 클라이언트가 대신 행동하는 플레이어. 같은 기기: 전원, 온라인: 자기 자신
    IReadOnlyList<string> LocalPlayerIds { get; }

    Task JoinRoom(string roomCode, string nickname);
    void SendReady(bool ready = true);
    void SendRoomSettings(RoomSettingsMsg msg);   // 방장만
    void SendStartMatch();                        // 방장만
    void SendEndVote(bool agree);                 // 온라인 매치 중
    event Action<EndVoteStateMsg> OnEndVote;
    void SendPickAugment(string augmentId);
    void SendReroll();
    void SendShoot(ShootMsg msg);
    void SendSnapshot(SnapshotMsg msg);
    void SendTurnCommit(TurnCommitMsg msg);
    void SendUseAugment(UseAugmentMsg msg);
}
// 구현체: LocalHotseatNetwork(M2~), OnlineHostNetwork / OnlineClientNetwork(M4), WebSocketNetwork(미정)
```
- `OnlineHostNetwork`(방장, 권한 주체 내장)와 `OnlineClientNetwork`(참가자)는 `Net/Online`에 있고 전송 계층을 모른다. `IMessageTransport`(연결·끊김·문자열 송수신)만 쓰고, UGS용 구현은 `Net/Ugs`의 `UtpMessageTransport`
- 메뉴·HUD는 `Gameplay/Online`의 `IOnlineSessions`(방 만들기·코드로 참가·나가기)만 알고, UGS 구현은 Bootstrap이 시작할 때 등록한다 (CLAUDE.md 규칙 5)
- 권한 주체 로직은 `MatchAuthority`(`Net/Authority`, 전송 계층 없음)에 한 벌로 두고 `LocalHotseatNetwork`와 UGS 방장이 공유한다

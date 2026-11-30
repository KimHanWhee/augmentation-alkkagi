# NETWORK.md — 메시지 스펙

클라이언트(Unity C#)와 권한 주체(서버 또는 UGS 방장) 사이의 메시지 계약.
**WebSocket과 UGS 구현 모두 이 스펙을 따른다.** 스펙을 바꾸면 클라·서버를 함께 수정한다.

## 공통
- 포맷: JSON, UTF-8
- 모든 메시지는 `type` 필드를 가진다
- 좌표: 보드 로컬 좌표 (보드 중심 = 0,0), 단위 Unity unit
- ID: `playerId`(string), `stoneId`(int, 매치 내 고유), `augmentId`(string, GDD 증강 ID)
- 권한 주체 → 클라 메시지는 `seq`(int, 단조 증가)를 가진다. 클라는 `seq`가 역행한 메시지를 버린다

## 클라 → 권한 주체

| type | 언제 | 필드 |
|---|---|---|
| `JOIN_ROOM` | 입장 | `roomCode`, `nickname` |
| `READY` | 로비 시작 / 라운드 사이 진행 / 재대결. 전원이 보내면 진행. 턴 진행 중(`Aim`, `Simulating`)에는 `WRONG_PHASE`로 거절 | - |
| `PICK_AUGMENT` | 증강 선택 | `augmentId` |
| `REROLL_AUGMENT` | 리롤 (패배자 1회) | - |
| `SHOOT` | 발사 (슈터) | `stoneId`, `dirX`, `dirY`, `power` |
| `SNAPSHOT` | 시뮬레이션 중 20Hz (슈터) | `tick`, `stones[]` |
| `TURN_COMMIT` | 전체 정지 (슈터) | `stones[]`, `outStoneIds[]`, `chargeUses[]` |
| `USE_AUGMENT` | 액티브 사용 | `augmentId`, `targetStoneId?` |

## 권한 주체 → 클라

| type | 언제 | 필드 |
|---|---|---|
| `ROOM_STATE` | 입장·변경 시 | `players[]`, `hostId` |
| `AUGMENT_OFFER` | 증강 선택 페이즈 (해당 플레이어에게만) | `playerId`, `options[]`, `canReroll`, `deadlineMs` (0이면 제한 없음) |
| `AUGMENT_PICKED` | 선택 확정 | `playerId`, `augmentId` |
| `ROUND_START` | 라운드 시작 | `round`, `stones[]`, `charges{}` |
| `TURN_START` | 턴 시작 | `playerId`, `turn` |
| `SNAPSHOT_RELAY` | 슈터 스냅샷 중계 | `tick`, `stones[]` |
| `AUGMENT_USED` | 액티브 사용 승인 | `playerId`, `augmentId`, `targetStoneId?`, `chargesLeft` |
| `AUGMENT_REJECTED` | 액티브 사용 거절 | `augmentId`, `reason` |
| `TURN_RESULT` | 턴 확정 (정답 상태) | `stones[]`, `outStoneIds[]`, `charges{}` |
| `ROUND_END` | 라운드 종료 | `winnerId` (무승부면 `null`), `score{}` |
| `MATCH_END` | 매치 종료 | `winnerId`, `score{}` |
| `ERROR` | 잘못된 요청 | `code`, `message` |

## 객체
```json
// stone (effects: 턴을 넘어 유지되는 상태. untilTurn 턴이 끝나면 사라짐)
{ "id": 3, "owner": "p1", "x": 1.25, "y": -0.5, "vx": 0.0, "vy": 0.0, "radius": 0.3,
  "effects": [ { "id": "frozen", "untilTurn": 3 } ] }

// chargeUses[]: 시뮬레이션 중 발동한 라운드 횟수제 패시브 (예: 쿠션 벽). 슈터가 보고, 권한 주체가 검증·차감
[ { "playerId": "p2", "augmentId": "cushion" } ]

// charges: 플레이어별 라운드 횟수제 증강(액티브 + 쿠션 같은 패시브)의 남은 횟수
{ "p1": { "freeze": 1, "brake": 2 }, "p2": { "double_shot": 1 } }

// player (ROOM_STATE.players[])
{ "playerId": "p1", "nickname": "A", "ready": false }
```
- `SHOOT.power`: 0~1로 정규화한 세기. 물리 튜닝 값(최대 충격량 등)과 무관
- `ROOM_STATE.hostId`: 먼저 입장한 플레이어
- `TODO(M4)`: 온라인 클라이언트가 자기 `playerId`를 알 방법이 없다. `ROOM_STATE`에 수신자 기준 `selfId`를 넣는 안을 M4에서 확정

## 에러 코드 (`ERROR.code`)
| code | 의미 |
|---|---|
| `UNKNOWN_PLAYER` | 입장하지 않은 플레이어의 요청 |
| `ROOM_FULL` | 방 인원 초과 |
| `WRONG_PHASE` | 지금 단계에서 허용되지 않는 요청 |
| `NOT_YOUR_TURN` | 현재 턴 플레이어가 아님 |
| `INVALID_STONE` | 없거나, 이미 탈락했거나, 동결됐거나, 남의 돌 |
| `INVALID_AUGMENT` | 선택지에 없거나, 보유하지 않았거나, 종류가 맞지 않는 증강 |
| `NO_CHARGES` | 이번 라운드 남은 횟수 없음 |
| `INVALID_TARGET` | 대상이 없거나 규칙에 맞지 않음 (예: 동결을 내 돌에) |
| `NO_REROLLS` | 리롤 권한 없음 |

`ERROR`는 요청한 플레이어에게만 보낸다. 거절된 요청은 상태를 바꾸지 않는다.
`USE_AUGMENT` 거절만 예외로 `AUGMENT_REJECTED`(`reason`은 위 코드)로 보낸다.

## 검증 규칙 (권한 주체)
- `SHOOT`, `SNAPSHOT`, `TURN_COMMIT`: 현재 턴 플레이어가 보낸 것만 수락
- `USE_AUGMENT`:
  - 보유 중인 액티브 증강인가
  - 남은 횟수 > 0 인가
  - 현재 상태가 증강의 Window(`Aim` / `Simulating`)와 맞는가
  - `targetStoneId`가 필요한 증강이면 유효한 대상인가 (예: 동결은 상대 돌)
  - 통과 시 차감 후 `AUGMENT_USED` 브로드캐스트, 실패 시 요청자에게만 `AUGMENT_REJECTED`
- `PICK_AUGMENT`: 받은 `options[]` 안의 ID인가, 데드라인 전인가. 같은 기기에서는 아직 안 고른 플레이어 중 자리 순서가 가장 빠른 사람의 선택으로 처리
- `TURN_COMMIT.chargeUses[]`: 해당 플레이어가 보유한 라운드 횟수제 패시브이고 남은 횟수 안인가
- `REROLL_AUGMENT`: 직전 라운드 패배자이고 미사용인가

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
권한주체 → all     TURN_START(p2) | ROUND_END [+ MATCH_END]
```

## 시퀀스 (라운드·매치)
```
all     → 권한주체  READY                              # 로비: 전원 READY 시 시작
권한주체 → all     ROUND_START, TURN_START
...턴 반복...
권한주체 → all     TURN_RESULT, ROUND_END             # 매치가 끝나면 MATCH_END가 이어짐
all     → 권한주체  READY                              # 다음 라운드 (매치 종료 후면 재대결)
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
- 끊긴 플레이어 턴이면 30초 대기 후 턴 스킵 (`TBD`)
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
    event Action<SnapshotMsg> OnSnapshot;
    event Action<AugmentUsedMsg> OnAugmentUsed;
    event Action<AugmentRejectedMsg> OnAugmentRejected;
    event Action<TurnResultMsg> OnTurnResult;
    event Action<RoundEndMsg> OnRoundEnd;
    event Action<MatchEndMsg> OnMatchEnd;
    event Action<ErrorMsg> OnError;

    // 이 클라이언트가 대신 행동하는 플레이어. 같은 기기: 전원, 온라인: 자기 자신
    IReadOnlyList<string> LocalPlayerIds { get; }

    Task JoinRoom(string roomCode, string nickname);
    void SendReady();
    void SendPickAugment(string augmentId);
    void SendReroll();
    void SendShoot(ShootMsg msg);
    void SendSnapshot(SnapshotMsg msg);
    void SendTurnCommit(TurnCommitMsg msg);
    void SendUseAugment(UseAugmentMsg msg);
}
// 구현체: LocalHotseatNetwork(M2~), WebSocketNetwork, UgsNetwork(M4)
```
- `SNAPSHOT` 관련 멤버는 M4에서 추가
- 권한 주체 로직은 `MatchAuthority`(`Net/Authority`, 전송 계층 없음)에 한 벌로 두고 `LocalHotseatNetwork`와 UGS 방장이 공유한다

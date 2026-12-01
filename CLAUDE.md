# CLAUDE.md — 증강 알까기

- 게임 기획: `docs/GDD.md`
- 네트워크 메시지 스펙: `docs/NETWORK.md`
- Unity 프로젝트: `augmentation-alkkagi/` (아래 `Assets/` 경로는 이 폴더 기준)

기획·스펙과 다른 구현이 필요하면 먼저 물어볼 것.

## 기술 스택
- 클라이언트: Unity `6000.4.10f1`, 2D, URP 2D, **C#**
- 타깃: WebGL
- 네트워크: `IGameNetwork` 인터페이스로 추상화
  - `WebSocketNetwork`: NativeWebSocket ↔ Java / Spring WebFlux 서버 (별도 레포)
  - `UgsNetwork`: Unity Multiplayer Services + Relay (WSS)
  - `LocalHotseatNetwork`: 로컬 테스트
- 테스트: Unity Test Framework (EditMode 우선)

## 폴더 구조
```
Assets/
  _Project/
    Scripts/
      Core/        # 순수 C#. UnityEngine 의존 금지. 룰·상태머신·증강 런타임 상태
      Gameplay/    # MonoBehaviour. Stone, Board, ShootController, MatchController, Feel/
        Online/      # IOnlineSessions (메뉴·HUD가 아는 방 만들기/참가 인터페이스)
      Augments/    # Augment / ActiveAugment ScriptableObject 구현체
      Net/         # UnityEngine 의존 금지 (Ugs만 예외)
        Abstractions/  # IGameNetwork, 메시지 DTO
        Authority/     # MatchAuthority (권한 주체 로직, 전송 계층 없음)
        Codec/         # MessageCodec (JSON ↔ DTO)
        Local/         # LocalHotseatNetwork
        Online/        # OnlineHostNetwork / OnlineClientNetwork, IMessageTransport (전송 계층 모름)
        WebSocket/     # WebSocketNetwork
        Ugs/           # UGS 세션 + Unity Transport. Unity 패키지 위에서만 동작하므로 UnityEngine 허용
      UI/
      Bootstrap/   # 네트워크 구현체를 고르는 유일한 곳 (규칙 5)
      Editor/      # 씬 빌더 등 에디터 전용 도구
    Data/
      Augments/    # 증강 .asset
      Config/      # PhysicsConfig, GameConfig .asset
    Fonts/         # Pretendard (OFL, LICENSE 파일 함께 유지)
    Prefabs/
    Scenes/        # Match(빌드 0번), Sandbox(조작감 튜닝용)
  Tests/
    EditMode/      # Core 테스트
```

## 아키텍처 규칙
1. **Core는 UnityEngine 의존 금지.** 턴 상태머신, 승패 판정, 증강 선택, 액티브 횟수 관리는 순수 C#으로 작성하고 EditMode 테스트를 붙인다.
2. **모든 증강은 `Augment` 훅으로만 구현한다.** 코어 코드에 `if (augmentId == ...)` 같은 분기 금지. 새 훅이 필요하면 `Augment` 베이스에 가상 메서드를 추가한다.
3. **증강 정의와 런타임 상태 분리.** ScriptableObject(`Augment`)는 읽기 전용 정의만 갖는다. 남은 횟수 등 상태는 Core의 `AugmentInstance`에 둔다. SO 필드를 런타임에 수정 금지.
4. **액티브 증강**은 `ActiveAugment`를 상속하고 `window`(Aim / Simulating), `chargesPerRound`, `needsTarget`을 정의한다. 클라는 사용 요청만 보내고, 실제 적용은 권한 주체의 `AUGMENT_USED`를 받은 뒤에 한다.
5. **게임 로직은 네트워크 구현을 모른다.** Gameplay/Core는 `IGameNetwork`에만 의존한다. `WebSocketNetwork`, `UgsNetwork` 등 구체 타입 참조 금지. 구현체 선택은 부트스트랩 한 곳에서만.
6. **메시지는 `NETWORK.md`를 따른다.** DTO 필드명은 스펙과 동일하게. 스펙 변경이 필요하면 먼저 제안할 것.
7. **매직 넘버 금지.** 마찰, 반발, 파워, 정지 임계값, 스냅샷 주기 등 튜닝 값은 `PhysicsConfig` / `GameConfig` ScriptableObject에 둔다.
8. **물리는 2D만 사용.** Rigidbody2D + CircleCollider2D + PhysicsMaterial2D. 물리 처리는 `FixedUpdate`에서.
9. **물리 권한:** 현재 턴 슈터만 시뮬레이션. 나머지는 스냅샷 보간만 하고 Rigidbody2D는 Kinematic. `TURN_RESULT` 수신 시 모든 돌을 확정 상태로 덮어쓴다.
10. **이벤트로 결합 줄이기.** 게임 이벤트(OnShoot, OnCollision, OnStoneOut, OnTurnStart, OnRoundStart, OnRoundEnd)는 중앙 `GameEvents`로 발행한다.

## 코드 컨벤션
- C# 표준 네이밍 (PascalCase 메서드·프로퍼티, _camelCase private 필드)
- 인스펙터 노출은 `[SerializeField] private`
- `GetComponent`/`Find`는 매 프레임 호출 금지 (Awake에서 캐싱)
- 비동기는 `async/await` (WebGL 제약상 스레드 사용 금지)
- 주석은 "왜"만 쓴다

## 작업 방식
- 한 번에 하나의 기능만. 여러 파일을 건드리는 작업은 계획을 먼저 보여주고 승인받기.
- Core 로직을 바꾸면 EditMode 테스트를 같이 추가하거나 수정한다.
- 씬/프리팹 YAML을 텍스트로 직접 수정하지 않는다. Unity MCP를 쓰거나 에디터 스크립트로 생성한다.
- 작업 후 Unity 콘솔에 에러/경고가 없는지 확인한다.
- 조작감·밸런스 수치는 임의로 확정하지 말고 Config에 기본값만 넣고 알려준다. 튜닝은 사람이 플레이하며 결정.
- M4 전까지 네트워크 구현체(WebSocket/UGS) 코드는 작성하지 않는다. `IGameNetwork`와 `LocalHotseatNetwork`만.

## 현재 마일스톤
M5 — 확장 (docs/GDD.md §4.4, §4.6, §7, §8). M1(손맛), M2(룰), M2.5(메뉴·싱글), M3(증강), M4(온라인 1v1, UGS), M4.5(닉네임·대기방) 완료.

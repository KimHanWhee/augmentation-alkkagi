# SFX

ComfyUI(로컬) + Stable Audio 3.0 Medium으로 생성한 효과음 후보.

- 후보(비교용, 커밋 안 함): `tools/comfy/candidates/sfx/{id}_seed{n}.ogg` (효과음마다 시드 1~3, .gitignore)
- 1차 후보는 채택 없음. 나중에 효과음 하나씩 프롬프트를 다듬어 다시 뽑고, 고른 것만 `Assets/_Project/Audio/SFX/`로 옮긴다

## 생성 설정

- 워크플로: `tools/comfy/stable_audio_sfx.json` (ComfyUI 템플릿 `audio_stable_audio_3_medium` 기반)
- 모델: `stable_audio_3_medium` / 텍스트 인코더 `t5gemma_b_b_ul2`, 8 steps, cfg 1, lcm / simple
- 카테고리 SFX, Qwen 프롬프트 재작성(use_reprompt) 끔: 아래 프롬프트가 그대로 들어감
- 모든 프롬프트 끝에 공통 톤 문구: `cartoon casual mobile game sound effect, bright and cute, clean and punchy, dry, no music, no voice, no speech`
- 생성 길이: 공통음 1초, 증강 발동음 2초 (후처리에서 앞뒤 무음을 잘라 실제 길이는 더 짧음)

## 후처리 (ffmpeg)

1. 앞뒤 무음 제거 (`silenceremove`, -50dB)
2. 음량 -16 LUFS로 맞춤: 3초 미만이라 LUFS 측정이 부정확해서, 반복 재생본으로 측정한 뒤 그만큼 게인 적용 + 리미터 -1dBTP
3. 끝 페이드아웃 (공통음 0.08초, 증강 0.15초, 클립이 짧으면 길이의 1/3까지)
4. ogg 변환 (`libvorbis -q:a 6`)

## 후보

| id | 이름 | 프롬프트 (공통 톤 문구 생략) | 생성 길이 | 최종 길이 (시드 1 / 2 / 3) | 시드 |
|---|---|---|---|---|---|
| `stone_hit` | 공통: 알끼리 충돌 | two glossy round game stones clacking together, crisp bright click with a tiny springy bounce | 1s | 0.23s / 0.25s / 0.18s | 1, 2, 3 |
| `stone_wall` | 공통: 벽 쿠션 | a game stone bouncing off a rubbery cushion wall, soft springy boing thump | 1s | 0.23s / 0.31s / 0.39s | 1, 2, 3 |
| `stone_out` | 공통: 판 밖으로 떨어짐 | a game stone slipping off the board edge and falling away, quick descending cartoon whistle ending in a soft distant plop | 1s | 0.17s / 0.29s / 0.31s | 1, 2, 3 |
| `turn_start` | 공통: 턴 시작 | short bright two-note marimba chime, cheerful your-turn notification ding | 1s | 0.39s / 0.48s / 0.48s | 1, 2, 3 |
| `augment_card_show` | 공통: 증강 카드 등장 | magical cards appearing, quick sparkly shimmer whoosh with glittering bell sparkle | 1s | 0.68s / 0.71s / 0.65s | 1, 2, 3 |
| `augment_pick` | 공통: 증강 선택 | satisfying card select confirm, punchy pop with a bright rising ding | 1s | 0.08s / 0.1s / 0.08s | 1, 2, 3 |
| `heavy` | 무거운 돌 | heavy weight power-up, deep low thud of an iron weight dropping with a solid metallic clunk and short rumble | 2s | 0.93s / 0.64s / 0.61s | 1, 2, 3 |
| `power_up` | 강타 | power-up charge, energetic rising electric zap building up into a punchy cartoon impact hit | 2s | 1.4s / 1.44s / 1.32s | 1, 2, 3 |
| `knockback` | 철권 | cartoon fighting game punch, fast whooshing fist swing into a heavy punch impact with a comic smack | 2s | 0.98s / 0.96s / 0.86s | 1, 2, 3 |
| `cushion` | 쿠션 | big soft rubber trampoline bounce, stretchy boing spring rebound | 2s | 1.02s / 0.8s / 1.08s | 1, 2, 3 |
| `last_stand` | 아~아 이런 데서 쓰고 싶진 않았는데! | last-resort comeback, two tense heartbeat thumps into a heroic rising power-up surge | 2s | 1.38s / 1.34s / 1.01s | 1, 2, 3 |
| `rope` | 로프 반동 | wrestling ring rope, taut elastic rope stretching creak then a snapping twang slingshot release | 2s | 1.08s / 0.73s / 0.97s | 1, 2, 3 |
| `corner_world` | 내가 만든 내 세상이야 | claiming territory, solid flag planting thump followed by a sparkling triumphant chime flourish | 2s | 1.5s / 1.31s / 1.41s | 1, 2, 3 |
| `mirror` | 깨져라, 경화수월 | glass mirror shattering crash followed by a reversed rewind effect, time rewinding whoosh with reversed sparkle | 2s | 1.02s / 0.84s / 1.04s | 1, 2, 3 |
| `freeze` | 얼음! | instant freeze, crystalline ice forming crackle with bright frosty chime shimmer | 2s | 1.37s / 1.17s / 1.07s | 1, 2, 3 |
| `brake` | 멈춰! | sudden stop, quick cartoon skid screech ending in a firm stop thunk | 2s | 1.05s / 1.18s / 1.08s | 1, 2, 3 |
| `jinbo` | 진짜 보내야 돼! 진.보! | explosive forceful impact punch followed by a fast forward-flying whoosh | 2s | 1.12s / 0.94s / 0.98s | 1, 2, 3 |
| `steal` | 알을 가져가 | sneaky snatch, quick swipe whoosh with a mischievous plucked pizzicato grab and a coin-like ping | 2s | 0.78s / 0.75s / 0.48s | 1, 2, 3 |
| `copy` | 돌이 복사가 된다고 | duplication, bubbly magical pop with a doubling echo blip and cloning sparkle | 2s | 0.95s / 1.28s / 0.95s | 1, 2, 3 |
| `hawaii` | 니가 가라 하와이 | comic swap teleport, slide whistle up and down with a playful ukulele pluck and a warp pop | 2s | 1.49s / 0.76s / 1.26s | 1, 2, 3 |
| `domain` | 영역전개 | magic circle domain activation, deep resonant bass boom with a swelling mystical hum and expanding shimmer | 2s | 1.32s / 1.32s / 1.65s | 1, 2, 3 |
| `energy_wave` | 에네르기파 | energy beam, quick charging hum building up then a powerful blasting energy beam release whoosh | 2s | 1.04s / 0.78s / 1.0s | 1, 2, 3 |
| `tasty_hand` | 그건 증강이 맛있는 거잖아! 샷이 맛있어야지!!! | cartoon munching chomp bite, then a descending power-down fizzle as magic switches off | 2s | 1.55s / 0.94s / 1.15s | 1, 2, 3 |
| `dolbao` | 돌바오 돌아오는 주파수 | retro radio tuning static sweep locking onto a bright beeping signal, then a cheerful return pop | 2s | 1.47s / 0.93s / 1.0s | 1, 2, 3 |
| `talk` | 대화가 된다 대화가 돼 | chat bubble pops, quick bubbly blips going back and forth like a conversation, then a magical borrow chime | 2s | 0.85s / 1.11s / 1.01s | 1, 2, 3 |

## 참고

- `augment_pick`: 세 시드 모두 짧은 '팝' 하나만 나오고 프롬프트의 상승 '딩'이 없음 (0.1초 안팎). 다시 뽑으려면 프롬프트를 바꿔야 함
- 증강음 일부는 무음을 자르고 나니 1초 미만 (heavy, steal 등)

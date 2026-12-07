# BGM

ComfyUI(로컬) + ACE-Step 1.5 XL SFT로 생성한 BGM.

- 최종 곡: `augmentation-alkkagi/Assets/_Project/Audio/BGM/`
- 후보(채택 안 된 것): `augmentation-alkkagi/Assets/_Project/Audio/BGM/candidates/`

## 최종 선택

| 파일 | 용도 | 루프 | 원본 후보 |
|---|---|---|---|
| `title.ogg` | 타이틀/로비 | O | title 시드 1 |
| `ingame.ogg` | 인게임 | O | ingame 시드 1 (`bgm_main_test_seed1.ogg`와 동일) |
| `ingame_tense.ogg` | 마지막 돌 1개 남았을 때 | O | ingame_tense 시드 1 |
| `victory.ogg` | 승리 징글 | X | victory 시드 1 |
| `defeat.ogg` | 패배 징글 | X | defeat 시드 1 |

임포트 설정: `Assets/_Project/Audio/BGM/` 아래 오디오는 `BgmImportSettings`(에디터 스크립트)가 임포트할 때 Load Type을 Streaming으로 맞춘다.
루프는 Unity 임포트 설정에 없어서 `MusicPlayer`가 재생할 때 `AudioSource.loop`로 정한다 (`MusicCueRules.Loops`).

## 재생 규칙

| 상황 | 곡 |
|---|---|
| 메인 메뉴, 온라인 대기방 | title |
| 경기 중 (증강 선택·라운드 종료 화면 포함) | ingame |
| 경기 중 내 돌이 1개 남음 (같은 기기 2인은 누구든) | ingame_tense |
| 경기 종료, 내가 이김 (같은 기기 2인은 항상) | victory 한 번, 이후 다음 경기까지 무음 |
| 경기 종료, 내가 짐 | defeat 한 번, 이후 다음 경기까지 무음 |
| 온라인 연결 끊김 | 무음 |

- 루프곡끼리는 크로스페이드, 징글은 루프를 끊고 한 번 재생
- 음량 = 곡별 음량(`Data/Config/MusicLibrary.asset`) × 설정의 배경음 볼륨(기본 0.7)
- 곡별 음량 기본값: 0.6, victory만 1.0 (다른 곡보다 약 5dB 작게 나와서). 크로스페이드 0.8초. 들어보며 조정

## 생성 설정

- 워크플로: `tools/comfy/ace_step_bgm.json` (ComfyUI 템플릿 `audio_ace_step1_5_xl_sft` 기반)
- 모델: `acestep_v1.5_xl_sft_bf16` / VAE `ace_1.5_vae` / 텍스트 인코더 `qwen_0.6b_ace15` + `qwen_4b_ace15`
- 공통: 가사 `[instrumental]`, 4/4박, 50 steps, cfg 7, euler / simple
- 출력 flac → ffmpeg `libvorbis -q:a 6` 으로 ogg 변환

| 최종 | 용도 | 태그 | BPM | 조성 | 길이 | 시드 |
|---|---|---|---|---|---|---|
| ✅ `title.ogg` | 타이틀/로비 | warm and exciting casual board game title theme, hopeful and heartwarming, marimba, pizzicato strings, glockenspiel, soft piano, light percussion, cozy, instrumental, no vocals, seamless loop | 110 | F major | 60s | 1 |
| ✅ `ingame.ogg` | 인게임 | cheerful casual board game background music, playful and bouncy, marimba, pizzicato strings, glockenspiel, light percussion, bright and cute, instrumental, seamless loop | 128 | C major | 60s | 1 |
| ✅ `ingame_tense.ogg` | 마지막 돌 1개 남았을 때 | tense and urgent casual board game music, fast and driving, suspenseful but playful, staccato pizzicato strings, marimba, glockenspiel, ticking percussion, energetic drums, instrumental, no vocals, seamless loop | 150 | A minor | 45s | 1 |
| ✅ `victory.ogg` | 승리 징글 | short triumphant victory fanfare jingle, casual board game, exciting and celebratory, bright brass, glockenspiel, marimba, pizzicato strings, snare roll, cymbal hit ending, instrumental, no vocals | 120 | C major | 8s | 1 |
| ✅ `defeat.ogg` | 패배 징글 | short comedic defeat jingle, casual board game, deflated and funny, sad trombone wah wah, tuba, pizzicato strings, marimba, descending melody, slow ending, instrumental, no vocals | 90 | C minor | 8s | 1 |

## 후보 (candidates/)

| 파일 | 설정 | 비고 |
|---|---|---|
| `bgm_main_test_seed1.ogg` | ingame과 동일, 시드 1 | ✅ 채택 → `ingame.ogg` |
| `bgm_main_test_seed2.ogg` | ingame과 동일, 시드 2 | |
| `bgm_main_test_seed3.ogg` | ingame과 동일, 시드 3 | |
| `bgm_main_test_seed4.ogg` | ingame과 동일, 시드 4 | |

# 웹 배포 (Netlify)

## 1. 빌드
- Unity: File > Build Profiles > Web (플랫폼 WebGL)
- 이미 맞춰 둔 설정
  - 씬: `MainMenu`, `Match` (Sandbox 제외)
  - 압축: Gzip + Decompression Fallback (서버 설정 없이 어디 올려도 열림)
  - 템플릿: `Assets/WebGLTemplates/Alkkagi` (탭 제목·아이콘·로딩 화면, 16:9 화면 맞춤)
  - 제품 이름: 증강 알까기
- 출력 폴더: `augmentation-alkkagi/Builds/WebGL` (git에는 안 올라감)

## 2. 로컬 확인
```
cd augmentation-alkkagi/Builds/WebGL
python -m http.server 8080
```
브라우저에서 http://localhost:8080 (파일을 더블클릭해서 열면 동작하지 않음)

## 3. Netlify에 올리기 (처음 한 번)
1. https://app.netlify.com 에 가입·로그인
2. **Sites > Add new site > Deploy manually** (또는 https://app.netlify.com/drop)
3. `augmentation-alkkagi/Builds/WebGL` **폴더 통째로** 끌어다 놓기 (폴더 안의 `index.html`이 맨 위에 있어야 함)
4. 올라가면 `https://임의이름.netlify.app` 주소가 나옴. **Site configuration > Change site name**에서 주소 이름을 바꿀 수 있음
5. 친구들에게 주소를 보내면 끝

## 4. 다시 올리기 (업데이트)
- 사이트 페이지의 **Deploys** 탭에서 새 빌드 폴더를 다시 끌어다 놓으면 같은 주소로 바뀜

## 참고
- PC 브라우저(크롬·엣지) 기준. 방장은 게임 탭을 띄워 둔 채로 플레이 (다른 탭으로 가면 브라우저가 게임을 느리게 돌림)
- 온라인 대전은 Unity Gaming Services(Relay) 무료 범위 안에서 동작. 사용량은 Unity Cloud 대시보드에서 확인
- 첫 접속은 게임 파일을 받느라 수십 초 걸릴 수 있음

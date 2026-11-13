# Semari 원본 기획 자료 보관소

- 작성일: 2026-10-30 · 작성: Claude Opus 5.5 (계획자, Orca worker `task_50565c9ae91e`) · 조율·정적 리뷰: Codex 메인
- 이 폴더는 사용자가 제공한 **원본 PDF를 바이트 그대로 보관**한다. 내용 정리·해석은 아래 정리 문서가 담당하며, 이 폴더의 PDF는 수정하지 않는다.
- 원본 위치(`~/Downloads/`)의 파일은 복사만 했고 변경하지 않았다.

## 1. 보관 파일

| 저장 경로 | 원래 파일명 | SHA-256 (원본 = 복사본) | 크기 (bytes) | PDF 페이지 수 | 정리 문서 |
|---|---|---|---|---|---|
| [`Semari_261029.pdf`](Semari_261029.pdf) | `Semari_261029.pdf` | `26329749adc4430a6f633fb941edf206d5c0162ea6acab8e69bc0f4c9dd1ab51` | 2801497 | 11 | [`2026-10-30-semari-game-design.md`](../../superpowers/specs/2026-10-30-semari-game-design.md) (요구 ID `G-xx`) |
| [`Semari-character-abilities-and-devices-1027.pdf`](Semari-character-abilities-and-devices-1027.pdf) | `Semari - 캐릭터 능력 및 인게임 장치_1027.pdf` (파일시스템상 NFD 정규화 이름) | `ef5a245d59558817ede6588c0458f1fa14c6ebc7219b7791d2487a0af10f670f` | 1111552 | 15 | [`2026-10-30-semari-character-abilities-devices.md`](../../superpowers/specs/2026-10-30-semari-character-abilities-devices.md) (요구 ID `A-xx`) |
| [`Semari-인게임-사양서.pdf`](Semari-인게임-사양서.pdf) | `Semari-인게임-사양서.pdf` | `06745526619e8bd590bb7b1ea185c719fd096090a5f68f96c7542171d7016736` | 2302636 | 8 | [`2026-11-11-semari-ingame-spec-gap.md`](../../superpowers/plans/2026-11-11-semari-ingame-spec-gap.md) |
| [`Semari_UI_261105.pdf`](Semari_UI_261105.pdf) | `Semari_UI_261105.pdf` | `de2c1a03ae5deb07ae3e21fc09a6186406370da960798b3cd97330df32a1b983` | 25551991 | 5 | [`2026-11-07-semari-ui-261105.md`](../../superpowers/plans/2026-11-07-semari-ui-261105.md) |
| [`Semari-3D-오브젝트-및-맵-리소스.pdf`](Semari-3D-오브젝트-및-맵-리소스.pdf) | `Semari-3D-오브젝트-및-맵-리소스.pdf` | `7111cf106bf0b56949c6f80d9a50355ba0e6cb016c5233613c39d3674a4e3840` | 1753300 | 7 | [`2026-11-13-semari-teample-resource-spec-alignment.md` 2.6절](../../superpowers/plans/2026-11-13-semari-teample-resource-spec-alignment.md#26-semari-3d-오브젝트-및-맵-리소스pdf--부분) |

- 두 번째 파일은 한글·공백이 섞인 원래 이름 대신 ASCII 별칭으로 저장했다(한글 경로 worktree·빌드 도구 문제 회피). 내용은 원본과 동일하며 해시로 확인한다.
- 대조 방법: `shasum -a 256 <파일>` 및 `pdfinfo <파일>`의 `Pages`. 2026-10-30 복사 직후 두 파일 모두 원본과 SHA-256·크기·페이지 수가 일치함을 확인했다.

## 2. 페이지 표기 규칙

- 모든 정리 문서의 `p.N`은 **PDF 물리 페이지(표지 = p.1)** 다.
- `Semari_261029.pdf`는 슬라이드 하단에 인쇄된 쪽수(`02 / 10` 등)가 물리 페이지와 다르다. 예: 물리 p.8(오브젝트 예시)의 인쇄 쪽수는 `06 / 10`(원문 인쇄 오류로 p.6과 중복), 물리 p.9는 `08 / 10`, p.10은 `09 / 10`, p.11은 `10 / 10`. 인쇄 쪽수로 인용하지 않는다.
- 능력·장치 PDF는 인쇄 쪽수가 없다.

## 3. 사양 우선순위

Semari 인게임 구현에서 충돌이 생기면 다음 순서로 판단한다.

1. **현재 사용자의 명시적 지시·확정 사항** — WebGL(PC 브라우저)·Windows·macOS 크로스 멀티플레이와 전원 WebGL 방 지원(2026-10-30 최신 지시, 앞선 "Windows + macOS 네이티브 전용"을 대체), Photon 매칭 유지(현 Fusion 로비는 구현 사실이며 구체 매칭 SDK는 미정. 네트워크 토폴로지는 Photon 매칭 + 플레이어 호스트 권위 별도 P2P 확정(Standalone·WebGL 모두 호스트 가능, 무료 범위 relay 폴백 허용, relay 서비스 미선정), Photon 무료 범위 우선 — [`semari-cross-platform-networking.md`](../../architecture/semari-cross-platform-networking.md)), UniTask, VContainer, Hexagonal(Ports & Adapters) Clean + UI MVVM, 모듈 루트 `Assets/_Game/Semari`. 원문의 "PC 웹 브라우저·Unity WebGL"(기획서 p.1, p.3, p.10)은 이제 제품 방향과 일치한다. "초대 링크"(p.10)는 원문 사실로 보존하며 제품 적용은 별도 결정(현행 방 코드 참가 유지). 원본 PDF 내용은 바꾸지 않는다.
2. **`Semari_261029.pdf` (기획서, 2026-10-29판)** — 게임 목표·흐름·레벨 진행·오브젝트·소통·이전 프로젝트와의 차이. 이전 판(`기획서_1026`, `기획서_1028`)과 다르면 이 판이 우선한다.
3. **`Semari - 캐릭터 능력 및 인게임 장치_1027.pdf`** — 동물 능력·장치의 상세. 기획서와 같은 대상을 다르게 말하면(예: 유리 바닥 ↔ 부서지는 바닥) 임의로 합치지 않고 정리 문서의 **비교표·미확정 결정표**에 남긴다.
4. 이 저장소의 Semari 설계 문서 — [`semari-hexagonal.md`](../../architecture/semari-hexagonal.md), [`semari-basic-lobby.md`](../../architecture/semari-basic-lobby.md).
5. **적용하지 않음**: 폐기된 옛 Enter Steal Run 규칙(파밍·재화·성장·금고·제한 시간 탈출). 기획서 p.11이 이를 명시적으로 제거했다.

## 4. 관련 문서

- 기획서 정리: [`docs/superpowers/specs/2026-10-30-semari-game-design.md`](../../superpowers/specs/2026-10-30-semari-game-design.md)
- 능력·장치 정리: [`docs/superpowers/specs/2026-10-30-semari-character-abilities-devices.md`](../../superpowers/specs/2026-10-30-semari-character-abilities-devices.md)
- 인게임 구현 계획 (승인 대기): [`docs/superpowers/plans/2026-10-30-semari-ingame-implementation.md`](../../superpowers/plans/2026-10-30-semari-ingame-implementation.md)
- 인게임 흐름도 (계획): [`docs/architecture/semari-ingame-flow.mmd`](../../architecture/semari-ingame-flow.mmd)
- 크로스 플랫폼 토폴로지 (Photon 매칭 + P2P 확정, 전송·relay 서비스 검증 대기): [`docs/architecture/semari-cross-platform-networking.md`](../../architecture/semari-cross-platform-networking.md)

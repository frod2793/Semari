# 인게임 오디오 정합성 설계

## 목표

Confluence 첨부 음원을 프로젝트 소유 오디오 계층에 반입하고 발걸음, 잡기, 가방 수납, 이모지 부착, 메인/아웃게임 테마, 설정 볼륨을 실제 이벤트에 연결한다.

## 범위와 제외

- 작업 브랜치: `codex/ingame-audio-spec-alignment`
- Codex 작업명: `ingame_audio_alignment`
- 첨부 파일: `걷기.wav`, `아이템 잡기.wav`, `아이템 가방에 넣기.wav`, `이모지 카드 부착 1.wav`~`3.wav`, `Main Theme.wav`
- 스테이지 BGM 원문은 `가챠 돌리는 중`이므로 재생 파일을 만들지 않고 빈 데이터 슬롯만 제공한다.
- 음원 라이선스/원문 첨부를 확인할 수 없으면 임의 대체 음원을 생성하지 않는다.
- `GameScene.unity` 수정과 이모지 22종 추가는 제외한다.

## 구조

프로젝트 소유 `GameAudioService`가 `AudioSettingsDTO`의 Master/BGM/SFX 값을 소비한다. `GameAudioCatalog` ScriptableObject는 SFX와 BGM 클립 참조를 보관한다. 호출부는 오디오 소스를 직접 탐색하지 않고 의미 기반 메서드(`PlayFootstep`, `PlayPickup`, `PlayBagStore`, `PlayEmojiAttach`)를 사용한다.

발걸음은 접지 상태에서 애니메이션 발 디딤 이벤트마다 재생한다. 잡기와 가방 SFX는 서버 상태 성공을 로컬 표현 이벤트로 변환한 뒤 한 번만 재생한다. 이모지 부착은 실제 부착 전이 순간에 세 클립 중 균등 무작위 하나를 재생한다.

`Main Theme.wav`는 Title/Main 및 OutGame 수명에 맞춰 루프하며 씬 재진입 시 중복 소스를 만들지 않는다. Stage BGM은 catalog의 nullable 슬롯과 API만 만들고 클립이 없으면 조용히 재생하지 않는다.

## 볼륨

최종 선형 볼륨은 `master * category`로 계산한다. 설정 변경 이벤트를 구독해 재생 중인 BGM과 이후 SFX에 즉시 반영하고, 소유 수명 종료 시 구독을 해제한다.

## 검증 기준

- 여섯 종류의 원문 첨부 계약이 프로젝트 경로와 catalog에 연결된다.
- 각 성공 이벤트당 SFX가 정확히 한 번 호출된다.
- 이모지 부착 SFX 선택 결과가 세 클립 밖으로 나가지 않는다.
- Main Theme가 Title/OutGame에서 한 소스만 루프한다.
- Stage BGM 슬롯이 비어 있으면 예외와 임의 대체 재생이 없다.
- Master/BGM/SFX 변경이 계산식대로 반영된다.

## 통합 의존성

잡기/가방 이벤트는 `player-interaction-spec-alignment`, 이모지 부착 이벤트는 기존 발사체 수명주기를 소비한다. catalog와 씬 소스의 직렬화는 `codex/confluence-spec-integration`에서 한 번만 수행한다.

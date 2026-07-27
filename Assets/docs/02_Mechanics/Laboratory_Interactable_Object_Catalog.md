# 연구소 스테이지 - 상호 작용 가능한 오브젝트 목록

> 출처: [Confluence 데이터베이스 - 연구소 스테이지 상호 작용 가능한 오브젝트 목록](https://kwangwoongame.atlassian.net/wiki/spaces/~7120201a2a5365cc404c7485a5db936184ea94/database/42827777)
>
> 원문 확인일: 2026-07-27
>
> 문서 성격: Confluence 기획 원문 이관

이 문서는 기획 데이터베이스를 보존한 것이며 현재 구현 완료 여부를 뜻하지 않는다.

## 필드 해석 경계

- `충돌 여부`, `잡을 수 있는지`, `파괴 여부`의 0/1은 관련 원문인 오브젝트 동작사항의 헤더 정의에 따라 각각 false/true를 뜻한다.
- `중력 계수`는 boolean 필드가 아니므로 0/1을 false/true로 해석하지 않는다.
- 빈 셀은 원문 데이터베이스에도 값이 없는 상태다.
- 행 번호는 원문 데이터베이스의 표시 순서다.
- 데이터베이스 UI의 선택 열과 “필드 추가” 열은 데이터 필드가 아니므로 아래 표에서 제외했다.

## 오브젝트 목록

| # | 표시 이름 | 가치 | 무게 | 가치/무게 | 에셋 링크 | 설명 | 중력 계수 | 충돌 여부 | 잡을 수 있는지 | 파괴 여부 | 파괴 시 아이템 |
|---:|---|---|---|---|---|---|---:|---:|---:|---:|---|
| 1 | 노트북 | $2000 | 100 | $20 | [Unity Asset Store](https://assetstore.unity.com/packages/3d/props/electronics/toontastic-electronic-devices-309712) | 검은색 / 파란 배경 모델 2종 사용 | 1 | 1 | 1 | 1 |  |
| 2 | 카드 키 | 가방에 넣을 수 없음 | 가방에 넣을 수 없음 | 가방에 넣을 수 없음 | [Unity Asset Store](https://assetstore.unity.com/packages/3d/props/retro-psx-horror-puzzle-item-pack-icon-lowpoly-250188) | 3색 모두 맵에 등장하여 금고를 여는 키로 사용, 카드 키 / 플로피디스크 / 작은 키 각각 3종류, 9개 중 1개가 정답 | 1 | 0 | 1 | 0 |  |
| 3 | 플로피 디스크 | 가방에 넣을 수 없음 | 가방에 넣을 수 없음 | 가방에 넣을 수 없음 | [Unity Asset Store](https://assetstore.unity.com/packages/3d/props/retro-psx-horror-puzzle-item-pack-icon-lowpoly-250188) | 3색 모두 맵에 등장하여 금고를 여는 키로 사용, 카드 키 / 플로피디스크 / 작은 키 각각 3종류, 9개 중 1개가 정답 | 1 | 0 | 1 | 0 |  |
| 4 | 작은 키 | 가방에 넣을 수 없음 | 가방에 넣을 수 없음 | 가방에 넣을 수 없음 | [Unity Asset Store](https://assetstore.unity.com/packages/3d/props/retro-psx-horror-puzzle-item-pack-icon-lowpoly-250188) | 3색 모두 맵에 등장하여 금고를 여는 키로 사용, 카드 키 / 플로피디스크 / 작은 키 각각 3종류, 9개 중 1개가 정답 | 1 | 0 | 1 | 0 |  |
| 5 | 수상한 상자 | 가방에 넣을 수 없음 | 가방에 넣을 수 없음 | 가방에 넣을 수 없음 | [Poly Pizza](https://poly.pizza/m/1dh0EFL5gl) | 부수면 이모지 카드 드롭 | 1 | 1 | 1 | 1 | 정해진 비중에 따라 이모지 카드 4장 드롭 |
| 6 | 상자 | 가방에 넣을 수 없음 | 가방에 넣을 수 없음 | 가방에 넣을 수 없음 | [Poly Pizza](https://poly.pizza/m/ykZ23x9d6p) | 부수면 이모지 카드 드롭 | 0.7 | 1 | 1 | 1 | 정해진 비중에 따라 이모지 카드 2장 드롭 |
| 7 | 라디오 | $40 | 40 | $1 | [Poly Pizza](https://poly.pizza/m/TPqvwkyWdV) | 특이사항 x | 1 | 1 | 1 | 1 |  |
| 8 | 권총 | $500 | 10 | $50 | [Poly Pizza](https://poly.pizza/m/Z7aOjJu583) | 발사는 불가능 | 1 | 0 | 1 | 0 |  |
| 9 | 로봇 머리 | $3000 | 200 | $15 | [Poly Pizza](https://poly.pizza/m/9L2Lt-sxzdp) | 노란색 제일 멍청해보이는 머리 사용 | 1.3 | 1 | 1 | 1 |  |
| 10 | 후라이팬 | $10 | 20 | $0.5 | [Poly Pizza](https://poly.pizza/m/f9my9iJZMv) |  | 1 | 1 | 1 | 0 |  |
| 11 | 전등 | $20 | 10 | $2 | [Poly Pizza](https://poly.pizza/m/uJDWrSJGVH) |  | 1 | 1 | 1 | 1 |  |
| 12 | 레이더 | $3000 | 600 | $5 | [Poly Pizza](https://poly.pizza/m/V7XQDxF8JC) |  | 1 | 1 | 1 | 0 |  |
| 13 | 그래픽 카드 | $3000 | 100 | $30 | [Free3D](https://free3d.com/3d-model/videocard-gpu-model-829700.html) | 금고 열면 등장 | 1 | 1 | 1 | 1 |  |
| 14 | DDR5 램 | $2000 | 20 | $100 | [Poly Pizza](https://poly.pizza/m/obBMPOGYvy) | 금고 열면 등장 | 1 | 1 | 1 | 1 |  |

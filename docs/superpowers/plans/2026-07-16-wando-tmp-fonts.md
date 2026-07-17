# Wando TMP Fonts Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 완도군 전용서체 4종을 GW_Devpirot의 TMP용 동적 한글 폰트 에셋으로 추가한다.

**Architecture:** DMG의 설치 패키지는 실행하지 않고 OTF 원본만 추출한다. 원본과 TMP Font Asset은 `Assets/_Game/Art_2D/Fonts`에 저장하고, 기존 제주돌담 TMP와 동일하게 Dynamic, Multi Atlas, 2048 해상도 설정을 사용한다.

**Tech Stack:** Unity 6000.3.16f1, TextMeshPro, Unity MCP HTTP, OpenType

---

### Task 1: OTF 원본 가져오기

**Files:**
- Create: `Assets/_Game/Art_2D/Fonts/WandocleanseaR.otf`
- Create: `Assets/_Game/Art_2D/Fonts/WandocleanseaB.otf`
- Create: `Assets/_Game/Art_2D/Fonts/WandohopeR.otf`
- Create: `Assets/_Game/Art_2D/Fonts/WandohopeB.otf`

- [ ] DMG 패키지에서 네 OTF를 폰트 폴더로 복사한다.
- [ ] Unity AssetDatabase를 새로 고치고 네 Font 에셋이 모두 임포트됐는지 확인한다.

### Task 2: TMP Font Asset 생성

**Files:**
- Create: `Assets/_Game/Art_2D/Fonts/WandocleanseaR SDF.asset`
- Create: `Assets/_Game/Art_2D/Fonts/WandocleanseaB SDF.asset`
- Create: `Assets/_Game/Art_2D/Fonts/WandohopeR SDF.asset`
- Create: `Assets/_Game/Art_2D/Fonts/WandohopeB SDF.asset`

- [ ] 각 OTF에서 `TMP_FontAsset.CreateFontAsset`으로 Dynamic SDF 에셋을 만든다.
- [ ] Atlas Population Mode를 Dynamic으로 설정한다.
- [ ] Atlas 크기를 2048x2048, Padding을 9로 설정한다.
- [ ] Multi Atlas와 Clear Dynamic Data On Build를 활성화한다.
- [ ] 네 TMP 에셋을 저장하고 AssetDatabase를 다시 읽는다.

### Task 3: 검증

**Files:**
- Verify: `Assets/_Game/Art_2D/Fonts/*.otf`
- Verify: `Assets/_Game/Art_2D/Fonts/* SDF.asset`

- [ ] 네 OTF의 현대 한글 11,172자와 ASCII 95자 지원을 확인한다.
- [ ] 네 TMP 에셋의 소스 폰트, Dynamic, Multi Atlas, Atlas 크기, Padding 설정을 확인한다.
- [ ] 대표 문자열 `완도 청정바다 희망체 가나다라마바사 GW Devpirot 123`의 글리프 추가가 성공하는지 확인한다.
- [ ] Unity 콘솔 오류와 경고가 없는지 확인한다.
- [ ] `git diff --check`와 변경 파일 범위를 확인한다.

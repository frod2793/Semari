# Semari Photon 공통 참조 설정

`photon-dev.json`은 사용자가 제공한 AppId를 `appIdRealtime` 필드에 등록하고 사용자의 명시적 지시에 따라 Git에 보존한 공통 참조 설정입니다. TURN 비밀번호나 계정 토큰은 포함하지 않습니다. Dashboard 앱 종류는 현재 확인되지 않았습니다.

같은 `appIdRealtime`만 `Assets/_Game/Semari/Resources/SemariPhotonConfig.json`에도 포함하여 Editor/Standalone/WebGL의 기본 설정으로 제공합니다. 사용자 수동 복사 없이 Resources에서 읽습니다. 이 참조 파일 자체는 런타임에 직접 읽지 않습니다.

Editor/Standalone 설정 순서는 명시 `explicitFile` → `--semari-photon-config` → 저장소 밖 `~/.semari/photon-dev.json` → 포함 TextAsset입니다. 명시 경로 오류 또는 실제 제공된 잘못된 JSON은 실패하며 포함 값으로 대체하지 않습니다. WebGL은 브라우저 주입 JSON이 우선이고 미주입일 때 포함 설정을 사용합니다. Fusion AppId fallback은 없으며 TURN credentials는 기존대로 저장소 밖에만 둡니다.

WebGL bridge는 미주입만 기본 설정을 허용하며, 잘못된 명시 주입·크기 초과·직렬화 실패는 오류로 구분합니다. Unity 6000.3.26f1 컴파일과 설정 DryRun은 성공했습니다. 실제 Photon 두 피어의 인증은 성공했지만 방 생성은 `227/32752 Unsupported Plugin`으로 거절됐습니다. 명시적으로 서버 플러그인이 없기를 기대한 별도 진단도 `227/32751 ErrorPlugin` 불일치로 실패했습니다. 따라서 **기본 매칭 가능 환경이라는 원문 목표는 미충족**입니다.

제공 ID가 기존 Fusion 설정 자산의 `AppIdFusion`과 같다는 로컬 비교 사실과 서버의 플러그인 거절을 확인했습니다. Dashboard 앱 종류를 Fusion으로 확정한 것은 아닙니다. 제품 어댑터·Native RTC smoke는 알려진 서버 선행조건 실패로 `not_run`입니다. 정상 Realtime 서버 앱 구성과 유효한 Realtime ID가 확인되면 같은 설정 로더로 실제 두 피어 생성·코드 참가·퇴장 및 제품 경로 검증을 재개할 수 있습니다. 계정 변경이나 ID 임의 대체는 수행하지 않았습니다.

명령·입력별 실패 증거와 나머지 `not_run`은 [구현·검증 기록](../../docs/implementation/semari-photon-basic-match-2026-11-02.md)에 기록했습니다.

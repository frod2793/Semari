# Semari Photon 공통 참조 설정

`photon-dev.json`은 사용자가 제공하여 로컬에 등록한 실제 Realtime AppId를 사용자의 명시적 지시에 따라 Git에 함께 보존한 공통 참조 설정입니다. `appIdRealtime` 필드만 포함하며 TURN 비밀번호나 계정 토큰은 포함하지 않습니다.

현재 Native/Editor loader는 여전히 저장소 밖의 `~/.semari/photon-dev.json` 또는 `--semari-photon-config`로 지정한 저장소 밖 파일을 읽습니다. 이 Git 사본은 자동으로 로드되지 않으며 런타임 동작을 변경하지 않습니다.

로컬 원본 등록과 JSON 파싱·비어 있지 않은 GUID 형식·동일 필드 값 검사를 완료했습니다. 실 Photon 연결은 `not_run`입니다.

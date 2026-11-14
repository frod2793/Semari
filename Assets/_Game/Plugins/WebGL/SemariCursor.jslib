mergeInto(LibraryManager.library, {
    // Unity가 입력 상태를 소유하고, 캔버스 경계에서 비동기 거부를 처리한다.
    SemariCursor_PrepareLock: function () {
        var canvas = Module.canvas;
        if (document.visibilityState !== "visible" || !document.hasFocus() ||
            (navigator.userActivation && !navigator.userActivation.isActive) ||
            !canvas || !canvas.requestPointerLock) { return 0; }
        if (!canvas.semariPointerLockGuarded) {
            var requestPointerLock = canvas.requestPointerLock;
            canvas.requestPointerLock = function () {
                if (document.visibilityState !== "visible" || !document.hasFocus() ||
                    (navigator.userActivation && !navigator.userActivation.isActive)) { return; }
                try {
                    var request = requestPointerLock.apply(this, arguments);
                    // 확인 직후 탭을 전환해도 거부가 unhandled rejection으로 전파되지 않는다.
                    if (request && request.catch) { request.catch(function (error) {
                        console.warn("[SemariCursor] Pointer lock declined: " + error.name);
                    }); }
                    return request;
                } catch (error) {
                    console.warn("[SemariCursor] Pointer lock declined: " + error.name);
                }
            };
            canvas.semariPointerLockGuarded = true;
        }
        return 1;
    }
});

// [기능]: 응답 시 주입된 window.SemariDevConfig만 UTF-8로 복사한다. [작성자]: 윤승종
mergeInto(LibraryManager.library, {
    SemariDevConfig_Read: function (buffer, capacity) {
        if (typeof window === "undefined" || !("SemariDevConfig" in window)) { return 0; }
        try {
            if (!buffer || capacity <= 0 || !window.SemariDevConfig ||
                typeof window.SemariDevConfig !== "object" || Array.isArray(window.SemariDevConfig)) { return -1; }
            var json = JSON.stringify(window.SemariDevConfig);
            if (typeof json !== "string") { return -1; }
            var length = lengthBytesUTF8(json);
            if (length <= 0 || length > 16383) { return -1; }
            if (capacity < length + 1) { return -length; }
            stringToUTF8(json, buffer, capacity);
            return length;
        } catch (error) { return -1; }
    }
});

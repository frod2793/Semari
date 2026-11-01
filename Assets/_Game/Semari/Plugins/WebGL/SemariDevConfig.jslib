// [기능]: 응답 시 주입된 window.SemariDevConfig만 UTF-8로 복사한다. [작성자]: 윤승종
mergeInto(LibraryManager.library, {
    SemariDevConfig_Read: function (buffer, capacity) {
        if (!buffer || capacity <= 0 || typeof window === "undefined" || !window.SemariDevConfig ||
            typeof window.SemariDevConfig !== "object") { return 0; }
        try {
            var json = JSON.stringify(window.SemariDevConfig);
            var length = lengthBytesUTF8(json);
            if (length <= 0 || length > 16383) { return 0; }
            if (capacity < length + 1) { return -length; }
            stringToUTF8(json, buffer, capacity);
            return length;
        } catch (error) { return 0; }
    }
});

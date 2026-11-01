#!/usr/bin/env node
"use strict";
const fs = require("fs");
const vm = require("vm");
const assert = require("assert");
const path = require("path");
const source = fs.readFileSync(path.join(__dirname, "../Assets/_Game/Semari/Plugins/WebGL/SemariDevConfig.jslib"), "utf8");
const heap = new Uint8Array(32768);
const lib = {};
const window = {};
for (const key of ["location", "localStorage", "sessionStorage", "document"]) {
    Object.defineProperty(window, key, { get() { throw new Error("금지된 설정 경로 조회: " + key); } });
}
const sandbox = { window, LibraryManager: { library: lib }, mergeInto: Object.assign,
    lengthBytesUTF8: text => Buffer.byteLength(text),
    stringToUTF8(text, ptr, capacity) { const bytes = Buffer.from(text); assert(bytes.length + 1 <= capacity); heap.set(bytes, ptr); heap[ptr + bytes.length] = 0; }
};
vm.runInNewContext(source, sandbox);
assert.strictEqual(lib.SemariDevConfig_Read(1, 100), 0);
window.SemariDevConfig = { photon: { appIdRealtime: "fake-only" }, turn: { credential: "fake-only" } };
const expected = JSON.stringify(window.SemariDevConfig);
assert.strictEqual(lib.SemariDevConfig_Read(1, 1000), Buffer.byteLength(expected));
assert.strictEqual(Buffer.from(heap.slice(1, 1 + Buffer.byteLength(expected))).toString(), expected);
heap.fill(99);
assert.strictEqual(lib.SemariDevConfig_Read(1, 3), -Buffer.byteLength(expected));
assert.strictEqual(heap[1], 99, "짧은 버퍼를 부분 덮어쓰지 않는다");
window.SemariDevConfig = {}; window.SemariDevConfig.self = window.SemariDevConfig;
assert.strictEqual(lib.SemariDevConfig_Read(1, 1000), 0);
window.SemariDevConfig = { value: "x".repeat(17000) };
assert.strictEqual(lib.SemariDevConfig_Read(1, 32767), 0);
console.log("[VerifySemariDevConfig] PASS: window 전용/UTF8/버퍼 보존/상한/순환 객체 실패 회귀");

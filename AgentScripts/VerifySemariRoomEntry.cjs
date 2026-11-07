const fs = require('fs');
const vm = require('vm');
const assert = require('assert');
const library = {};
const context = { LibraryManager: { library }, mergeInto: Object.assign, UTF8ToString: () => 'ROOM', window: { isSecureContext: false }, navigator: {}, document: {} };
vm.runInNewContext(fs.readFileSync('Assets/_Game/Semari/Plugins/WebGL/SemariRoomEntry.jslib', 'utf8'), context);
context.SemariRoomEntry = library.$SemariRoomEntry;
assert.strictEqual(library.SemariRoomEntry_BeginCopy(1, 0), 3);

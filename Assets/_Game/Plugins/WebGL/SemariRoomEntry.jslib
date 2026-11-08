mergeInto(LibraryManager.library, {
  $SemariRoomEntry: { active: null },
  SemariRoomEntry_BeginCopy__deps: ['$SemariRoomEntry'],
  SemariRoomEntry_BeginCopy: function (id, ptr) {
    var value = UTF8ToString(ptr);
    if (SemariRoomEntry.active) return 5;
    if (!window.isSecureContext) return 3;
    if (!navigator.clipboard || !navigator.clipboard.writeText) return 4;
    var state = { id: id, result: 0, node: null };
    SemariRoomEntry.active = state;
    function copy() {
      try {
        navigator.clipboard.writeText(value).then(function () {
        if (SemariRoomEntry.active === state) state.result = 1;
      }).catch(function (error) {
        if (SemariRoomEntry.active === state) state.result = error && error.name === 'NotAllowedError' ? 2 : 5;
        });
      } catch (error) {
        if (SemariRoomEntry.active === state) state.result = error && error.name === 'NotAllowedError' ? 2 : 5;
      }
    }
    if (navigator.userActivation && navigator.userActivation.isActive) {
      copy();
    } else {
      var container = document.createElement('div');
      var field = document.createElement('textarea');
      var button = document.createElement('button');
      field.value = value;
      field.readOnly = true;
      button.textContent = '복사';
      button.onclick = copy;
      container.appendChild(field);
      container.appendChild(button);
      document.body.appendChild(container);
      state.node = container;
    }
    return 0;
  },
  SemariRoomEntry_PollCopy__deps: ['$SemariRoomEntry'],
  SemariRoomEntry_PollCopy: function (id) {
    var state = SemariRoomEntry.active;
    return state && state.id === id ? state.result : 6;
  },
  SemariRoomEntry_CancelCopy__deps: ['$SemariRoomEntry'],
  SemariRoomEntry_CancelCopy: function (id) {
    var state = SemariRoomEntry.active;
    if (!state || state.id !== id) return;
    if (state.node) state.node.remove();
    SemariRoomEntry.active = null;
  }
});

mergeInto(LibraryManager.library, {
  // 1 when the browser has really given the mouse to the game.
  MouseIsCaught: function () { return document.pointerLockElement ? 1 : 0; }
});

mergeInto(LibraryManager.library, {
  // Megabytes of memory the browser has given the game.
  GameMemoryMB: function () { return HEAPU8.length / 1048576; }
});

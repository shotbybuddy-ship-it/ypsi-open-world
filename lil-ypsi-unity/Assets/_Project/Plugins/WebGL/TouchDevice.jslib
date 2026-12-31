mergeInto(LibraryManager.library, {
  // 1 when a finger is the main way to point, like on a phone or tablet.
  MostlyTouched: function () { return navigator.maxTouchPoints > 0 && window.matchMedia("(pointer: coarse)").matches ? 1 : 0; }
});

var LilYpsiTyping = {
  $lilType: { box: null, state: 0, fresh: false },

  // A real text field of the page, right over the one the game draws. So phones show their keyboard, and
  // pasting and accents work as everywhere else. Left, top, wide and high are parts of the canvas.
  LilYpsiTypeOpen: function (text, most, left, top, wide, high) {
    var box = lilType.box;
    if (!box) {
      box = lilType.box = document.createElement('input');
      box.type = 'text';
      box.id = 'lil-ypsi-typing';
      box.autocomplete = 'off';
      box.spellcheck = false;
      box.setAttribute('autocapitalize', 'sentences');
      box.setAttribute('enterkeyhint', 'done');
      box.style.cssText = 'position:fixed;z-index:10;box-sizing:border-box;border:0;outline:none;margin:0;padding:0 12px;color:#fff;background:#20304a;border-radius:8px;font-family:Arial,sans-serif;-webkit-user-select:text;user-select:text;touch-action:manipulation;';
      // The keys are for this field only, not for the car.
      ['keydown', 'keypress', 'keyup'].forEach(function (kind) {
        box.addEventListener(kind, function (e) {
          e.stopPropagation();
          if (kind !== 'keydown') { lilType.fresh = false; return; }
          // The T that opened the chat may still be down, and would be typed over and over.
          if (e.repeat && lilType.fresh) e.preventDefault(); else lilType.fresh = false;
          if (e.isComposing) return;
          if (e.key === 'Enter') { e.preventDefault(); lilType.state = 2; }
          else if (e.key === 'Escape') { e.preventDefault(); lilType.state = 3; }
        });
      });
      box.addEventListener('blur', function () { if (lilType.state === 1 && document.hasFocus()) lilType.state = 4; });
      document.body.appendChild(box);
    }
    var area = Module['canvas'].getBoundingClientRect();
    box.maxLength = most;
    box.value = UTF8ToString(text);
    box.style.left = area.left + left * area.width + 'px';
    box.style.top = area.top + top * area.height + 'px';
    box.style.width = wide * area.width + 'px';
    box.style.height = high * area.height + 'px';
    // Below 16 dots an iPhone zooms in on the field.
    box.style.fontSize = Math.max(16, high * area.height * 0.45) + 'px';
    box.style.display = 'block';
    lilType.state = 1;
    lilType.fresh = true;
    box.focus({ preventScroll: true });
    // An iPhone only shows its keyboard while it handles a touch. The finger that opened this goes up in a moment.
    document.addEventListener('touchend', function () { if (lilType.state === 1) box.focus({ preventScroll: true }); }, { once: true, capture: true });
    box.setSelectionRange(box.value.length, box.value.length);
  },
  // 1 typing, 2 Enter, 3 Esc, 4 pressed somewhere else.
  LilYpsiTypeState: function () { return lilType.state; },
  LilYpsiTypeText: function () {
    var text = lilType.box ? lilType.box.value : '', size = lengthBytesUTF8(text) + 1, at = _malloc(size);
    stringToUTF8(text, at, size);
    return at;
  },
  LilYpsiTypeClose: function () {
    lilType.state = 0;
    if (!lilType.box) return;
    lilType.box.style.display = 'none';
    lilType.box.blur();
    window.scrollTo(0, 0);
    Module['canvas'].focus({ preventScroll: true });
  }
};
autoAddDeps(LilYpsiTyping, '$lilType');
mergeInto(LibraryManager.library, LilYpsiTyping);

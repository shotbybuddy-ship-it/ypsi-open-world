mergeInto(LibraryManager.library, {
  // Browsers keep a page silent until the player does something. Unity only listens for the mouse going
  // down and a finger landing, and a finger landing does not count for phones. So wake the sound on every
  // kind of press, for as long as the page is open (a phone call or another tab can put it to sleep again).
  LilYpsiUnlockSound__deps: ['$WEBAudio'],
  LilYpsiUnlockSound: function () {
    if (window.lilYpsiSound || !WEBAudio.audioContext) return;
    var context = WEBAudio.audioContext, primed = false;
    window.lilYpsiSound = { state: function () { return context.state; }, context: context };
    // On an iPhone, play even when the switch on the side is on silent, like videos do.
    try { if (navigator.audioSession) navigator.audioSession.type = 'playback'; } catch (e) {}
    function wake() {
      if (context.state === 'closed') return;
      if (context.state !== 'running') {
        var answer = context.resume();
        if (answer && answer.catch) answer.catch(function () {});
      }
      if (primed) return;
      primed = true; // one silent moment, which older Safari needs to hear from the press itself
      var silence = context.createBufferSource();
      silence.buffer = context.createBuffer(1, 1, 22050);
      silence.connect(context.destination);
      silence.start(0);
    }
    ['pointerup', 'touchend', 'mousedown', 'click', 'keydown'].forEach(function (kind) {
      window.addEventListener(kind, wake, { capture: true, passive: true });
    });
    // No engine humming on in a tab nobody looks at.
    document.addEventListener('visibilitychange', function () {
      if (context.state === 'closed' || !primed) return;
      var answer = document.hidden ? context.suspend() : context.resume();
      if (answer && answer.catch) answer.catch(function () {});
    });
  }
});

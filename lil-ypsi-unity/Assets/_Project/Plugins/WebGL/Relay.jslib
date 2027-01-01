var LilYpsiRelay = {
  $lilRelay: { socket: null, state: 0, waiting: [] },

  // Where the multiplayer relay is: what the page says (window.LILYPSI_RELAY), or port 8126 of the computer
  // that served the page. A page on https needs the first one, because browsers refuse a plain ws:// there.
  LilYpsiRelayAddress: function () {
    var address = '';
    if (typeof window.LILYPSI_RELAY === 'string') address = window.LILYPSI_RELAY;
    else if (location.protocol === 'http:' && location.hostname) address = 'ws://' + location.hostname + ':8126';
    var size = lengthBytesUTF8(address) + 1, at = _malloc(size);
    stringToUTF8(address, at, size);
    return at;
  },
  LilYpsiRelayOpen: function (address) {
    if (lilRelay.socket) { lilRelay.socket.onopen = lilRelay.socket.onmessage = lilRelay.socket.onclose = null; try { lilRelay.socket.close(); } catch (e) {} }
    lilRelay.waiting = [];
    lilRelay.state = 1;
    try {
      var socket = lilRelay.socket = new WebSocket(UTF8ToString(address));
      socket.onopen = function () { lilRelay.state = 2; };
      socket.onclose = function () { lilRelay.state = 3; };
      socket.onmessage = function (e) {
        if (typeof e.data !== 'string') return;
        // A tab nobody looks at does not read. Old positions are of no use later, the rest is.
        if (lilRelay.waiting.length > 600) lilRelay.waiting = lilRelay.waiting.filter(function (m) { return m[0] !== 's'; }).slice(-300);
        lilRelay.waiting.push(e.data);
      };
    } catch (e) { lilRelay.state = 3; }
  },
  // 1 connecting, 2 open, 3 closed.
  LilYpsiRelayState: function () { return lilRelay.state; },
  LilYpsiRelaySend: function (text) { if (lilRelay.socket && lilRelay.socket.readyState === 1) lilRelay.socket.send(UTF8ToString(text)); },
  LilYpsiRelayWaiting: function () { return lilRelay.waiting.length; },
  // Everything that came in, one message on each line.
  LilYpsiRelayTake: function () {
    var all = lilRelay.waiting.join('\n'), size = lengthBytesUTF8(all) + 1, at = _malloc(size);
    lilRelay.waiting = [];
    stringToUTF8(all, at, size);
    return at;
  },
  LilYpsiRelayClose: function () { if (lilRelay.socket) try { lilRelay.socket.close(); } catch (e) {} }
};
autoAddDeps(LilYpsiRelay, '$lilRelay');
mergeInto(LibraryManager.library, LilYpsiRelay);

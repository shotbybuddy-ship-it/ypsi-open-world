var LilYpsiFilm = {
  $lilFilm: { on: false, ready: false },

  // While the Drone Cam flies: Ctrl is its slow key, so Ctrl + S, D and so on must not do what a browser does with them.
  // A page cannot stop Ctrl + W from closing the tab, but it can make the browser ask first.
  LilYpsiFilming: function (on) {
    lilFilm.on = !!on;
    if (lilFilm.ready) return;
    lilFilm.ready = true;
    window.addEventListener('keydown', function (e) {
      if (lilFilm.on && (e.ctrlKey || e.metaKey) && /^[wasdqeth=-]$/i.test(e.key)) e.preventDefault();
    }, true);
    window.addEventListener('beforeunload', function (e) {
      if (!lilFilm.on) return;
      e.preventDefault();
      e.returnValue = '';
    });
  }
};
autoAddDeps(LilYpsiFilm, '$lilFilm');
mergeInto(LibraryManager.library, LilYpsiFilm);

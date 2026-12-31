// A browser may refuse to hand over the mouse, for example on a click right after Esc.
// That is harmless, so catch the refusal here. Otherwise Unity's page shows an error popup.
(function () {
  var ask = Element.prototype.requestPointerLock;
  if (!ask) return;
  Element.prototype.requestPointerLock = function () {
    var answer = ask.apply(this, arguments);
    if (answer && answer.catch) answer.catch(function () {});
    return answer;
  };
})();

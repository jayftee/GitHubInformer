// TV mode: Esc follows the footer's "Exit TV mode" link (#tv-exit). The listener sits on the document, so it survives
// Blazor enhanced navigation, which replaces the footer.
(function () {
  'use strict';

  document.addEventListener('keydown', function (e) {
    if (e.key !== 'Escape' || e.defaultPrevented) return;
    var exit = document.getElementById('tv-exit');
    if (exit) exit.click();
  });
})();
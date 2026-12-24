// Auto-reload: reloads the page every <body data-autoreload-minutes> minutes (Dashboard:AutoReloadIntervalMinutes)
// so a wall TV always shows recent data. 0 or absent turns it off. Rescheduled after Blazor enhanced navigation.
(function () {
  'use strict';

  var timer = null;

  function schedule() {
    if (timer !== null) clearTimeout(timer);
    timer = null;
    var minutes = parseInt(document.body && document.body.dataset.autoreloadMinutes, 10);
    if (minutes > 0) timer = setTimeout(function () { location.reload(); }, minutes * 60000);
  }

  document.addEventListener('DOMContentLoaded', function () {
    schedule();
    if (window.Blazor && Blazor.addEventListener) Blazor.addEventListener('enhancedload', schedule);
  });
})();

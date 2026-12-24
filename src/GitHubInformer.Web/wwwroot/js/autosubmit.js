// Submits a form as soon as one of its [data-autosubmit] controls changes, e.g. a radio button of the Activity page's
// Period Selector, so no separate button is needed. The listener sits on the document, so it survives Blazor enhanced navigation.
(function () {
  'use strict';

  document.addEventListener('change', function (e) {
    var control = e.target.closest && e.target.closest('[data-autosubmit]');
    if (control && control.form) control.form.requestSubmit();
  });
})();

// Repo filter: "Clear" unticks every repo checkbox, and "Apply" is disabled while none is ticked, because submitting
// no repos means every repo. Listeners sit on the document, so they survive Blazor enhanced navigation.
(function () {
  'use strict';

  function syncApply(form) {
    var apply = form.querySelector('[data-repo-filter-apply]');
    if (!apply) return;
    var none = !form.querySelector('.repo-filter-list input[type=checkbox]:checked');
    apply.disabled = none;
    apply.title = none ? 'Tick at least one repo, or use All repos' : '';
  }

  document.addEventListener('click', function (e) {
    var clear = e.target.closest && e.target.closest('[data-repo-filter-clear]');
    if (!clear) return;
    var form = clear.closest('form');
    form.querySelectorAll('.repo-filter-list input[type=checkbox]').forEach(function (box) { box.checked = false; });
    syncApply(form);
  });

  document.addEventListener('change', function (e) {
    if (e.target.closest && e.target.closest('.repo-filter-list')) syncApply(e.target.closest('form'));
  });
})();

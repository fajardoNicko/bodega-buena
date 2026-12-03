(function () {
  if (window.lucide) window.lucide.createIcons();

  var toggle = document.querySelector('[data-nav-toggle]');
  var nav = document.querySelector('[data-nav]');
  if (toggle && nav) {
    toggle.addEventListener('click', function () {
      var open = nav.classList.toggle('open');
      toggle.setAttribute('aria-expanded', open ? 'true' : 'false');
    });
  }

  document.querySelectorAll('[data-stepper]').forEach(function (wrap) {
    var input = wrap.querySelector('input[type=number]');
    wrap.querySelectorAll('[data-step]').forEach(function (btn) {
      btn.addEventListener('click', function () {
        var step = parseInt(btn.getAttribute('data-step'), 10);
        var min = parseInt(input.min || '1', 10);
        var max = parseInt(input.max || '999', 10);
        var next = Math.min(max, Math.max(min, (parseInt(input.value, 10) || min) + step));
        input.value = next;
      });
    });
  });

  document.querySelectorAll('form').forEach(function (form) {
    form.addEventListener('submit', function (e) {
      var btn = e.submitter || form.querySelector('[data-busy-text]');
      if (btn && btn.hasAttribute('data-busy-text')) {
        btn.setAttribute('disabled', 'disabled');
        btn.innerHTML = '<span class="loading"><i></i><i></i><i></i></span> ' + btn.getAttribute('data-busy-text');
      }
    });
  });

  document.querySelectorAll('[data-icon-select]').forEach(function (sel) {
    var preview = sel.parentElement.querySelector('[data-icon-preview]');
    var fallback = preview.getAttribute('data-fallback');
    sel.addEventListener('change', function () {
      preview.innerHTML = '<i data-lucide="' + (sel.value || fallback) + '"></i>';
      if (window.lucide) window.lucide.createIcons();
    });
  });

  document.querySelectorAll('[data-confirm]').forEach(function (el) {
    el.addEventListener('submit', function (e) {
      if (!window.confirm(el.getAttribute('data-confirm'))) e.preventDefault();
    });
  });
})();

(function () {
  var STORE = 'keep-scroll';
  var page = document.body.getAttribute('data-scroll-key') || location.pathname;

  function remember() {
    try { sessionStorage.setItem(STORE, JSON.stringify({ page: page, y: window.scrollY, at: Date.now() })); } catch (err) { }
  }

  document.addEventListener('submit', function (e) {
    if (!e.defaultPrevented && !e.target.hasAttribute('target')) remember();
  });

  document.addEventListener('click', function (e) {
    var a = e.target.closest ? e.target.closest('a[href]') : null;
    if (!a || e.defaultPrevented || a.target === '_blank' || a.hasAttribute('download')) return;
    if (a.origin !== location.origin || a.getAttribute('href').charAt(0) === '#') return;
    remember();
  });

  var saved = null;
  try { saved = JSON.parse(sessionStorage.getItem(STORE) || 'null'); sessionStorage.removeItem(STORE); } catch (err) { }
  if (!saved || saved.page !== page || Date.now() - saved.at > 15000 || location.hash || saved.y < 1) return;

  if ('scrollRestoration' in history) history.scrollRestoration = 'manual';
  function restore() { window.scrollTo({ top: saved.y, left: 0, behavior: 'instant' }); }
  restore();
  window.addEventListener('load', restore);

  var alerts = document.querySelectorAll('.alert');
  if (alerts.length === 0) return;
  var tray = document.createElement('div');
  tray.className = 'toast-tray';
  alerts.forEach(function (al) { tray.appendChild(al); });
  document.body.appendChild(tray);
  setTimeout(function () { tray.classList.add('is-leaving'); }, 4500);
  setTimeout(function () { tray.remove(); }, 5000);
  tray.addEventListener('click', function () { tray.remove(); });
})();

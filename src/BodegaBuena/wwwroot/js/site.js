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

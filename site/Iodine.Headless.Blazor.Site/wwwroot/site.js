// The documentation site's behaviour (ADR 18): the theme toggle, the CSS/Tailwind switch, demo file tabs and copy
// buttons. Event delegation on the document, so it survives Blazor's enhanced navigation; the choices are kept in
// localStorage and re-applied after each enhanced page load, which replaces the <html> attributes.
(function () {
  var root = document.documentElement;

  function apply() {
    var theme = localStorage.getItem('iodine-theme');
    var dark = theme === 'dark' || (theme !== 'light' && matchMedia('(prefers-color-scheme: dark)').matches);
    root.dataset.theme = dark ? 'dark' : 'light';
    root.dataset.flavour = localStorage.getItem('iodine-flavour') || 'css';
  }

  document.addEventListener('click', function (event) {
    var target = event.target instanceof Element ? event.target : null;
    if (!target) return;

    var toggle = target.closest('[data-theme-toggle]');
    if (toggle) {
      localStorage.setItem('iodine-theme', root.dataset.theme === 'dark' ? 'light' : 'dark');
      // The new theme grows as a circle from the toggle, where the browser has view transitions and motion is on.
      if (!document.startViewTransition || matchMedia('(prefers-reduced-motion: reduce)').matches) {
        apply();
        return;
      }
      var box = toggle.getBoundingClientRect();
      root.style.setProperty('--iod-reveal-x', box.left + box.width / 2 + 'px');
      root.style.setProperty('--iod-reveal-y', box.top + box.height / 2 + 'px');
      document.startViewTransition(apply);
      return;
    }

    var flavour = target.closest('[data-flavour-set]');
    if (flavour) {
      localStorage.setItem('iodine-flavour', flavour.getAttribute('data-flavour-set'));
      apply();
      return;
    }

    var tab = target.closest('[data-file-tab]');
    if (tab) {
      var group = tab.closest('[data-file-tabs]');
      var index = tab.getAttribute('data-file-tab');
      group.querySelectorAll('[data-file-tab]').forEach(function (t) {
        t.setAttribute('aria-selected', String(t === tab));
      });
      group.querySelectorAll('[data-file-panel]').forEach(function (p) {
        p.hidden = p.getAttribute('data-file-panel') !== index;
      });
      return;
    }

    var copy = target.closest('[data-copy]');
    if (copy) {
      var code = copy.parentElement.querySelector('code');
      navigator.clipboard.writeText(code ? code.textContent : '').then(function () {
        copy.textContent = 'Copied';
        setTimeout(function () { copy.textContent = 'Copy'; }, 1500);
      });
    }
  });

  matchMedia('(prefers-color-scheme: dark)').addEventListener('change', apply);
  if (window.Blazor) {
    Blazor.addEventListener('enhancedload', apply);
  } else {
    document.addEventListener('DOMContentLoaded', function () {
      if (window.Blazor) Blazor.addEventListener('enhancedload', apply);
    });
  }
})();

(() => {
  const storageKey = 'jianshudazi.theme';
  const system = window.matchMedia('(prefers-color-scheme: dark)');
  const meta = document.querySelector('meta[name="theme-color"]');
  let preference = 'system';
  let picker;

  function apply(value) {
    preference = value === 'light' || value === 'dark' ? value : 'system';
    const dark = preference === 'dark' || (preference === 'system' && system.matches);
    document.documentElement.dataset.theme = dark ? 'dark' : 'light';
    meta.content = dark ? '#111b28' : '#f7f7f2';
    if (picker) picker.value = preference;
  }

  try { apply(localStorage.getItem(storageKey)); }
  catch { apply('system'); }

  system.addEventListener('change', () => apply(preference));
  window.addEventListener('storage', event => {
    if (event.key === storageKey || event.key === null) apply(event.newValue);
  });
  document.addEventListener('DOMContentLoaded', () => {
    picker = document.querySelector('#theme-mode');
    picker.value = preference;
    picker.closest('label').hidden = false;
    picker.addEventListener('change', () => {
      apply(picker.value);
      try { localStorage.setItem(storageKey, preference); }
      catch {} // The selection still applies when embedded storage is unavailable.
    });
  });
})();

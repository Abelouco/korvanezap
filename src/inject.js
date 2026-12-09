// KorvaneZAP — script injetado no WhatsApp Web.
// Só reduz animações (menos CPU), controlado pelo app.
(function () {
  'use strict';
  if (window.__ZL_LOADED) return;
  window.__ZL_LOADED = true;

  var cfg = { reduceMotion: true };
  var style = document.createElement('style');
  style.id = 'zl-style';

  function apply() {
    style.textContent = cfg.reduceMotion
      ? '*,*::before,*::after{animation-duration:.01ms!important;animation-iteration-count:1!important;' +
        'transition-duration:.01ms!important;transition-delay:0s!important;scroll-behavior:auto!important}'
      : '';
    if (!style.isConnected && (document.head || document.documentElement)) {
      (document.head || document.documentElement).appendChild(style);
    }
  }

  try {
    window.chrome.webview.addEventListener('message', function (ev) {
      var d = ev.data;
      if (!d || d.type !== 'config') return;
      cfg = d;
      apply();
    });
  } catch (e) {}

  function start() {
    if (window.__ZL_CFG) cfg = window.__ZL_CFG;
    apply();
    try { window.chrome.webview.postMessage({ type: 'ready' }); } catch (e) {}
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
  else start();
})();

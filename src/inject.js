// KorvaneZAP — script injetado no WhatsApp Web.
// Reduz animações (menos CPU), bloqueia o anúncio do app desktop e destrava figurinhas.
(function () {
  'use strict';
  if (window.__ZL_LOADED) return;
  window.__ZL_LOADED = true;


  // ---------- Bloqueio do anúncio "Baixe o WhatsApp para Windows" ----------
  // O WhatsApp Web pergunta ao módulo WAWebDesktopUpsellUtils se o usuário está
  // num Windows/Mac compatível com o app da loja. Respondemos "não" antes que
  // qualquer tela pergunte; assim nenhum banner/toast/popover de upsell aparece.
  var UPSELL_MOD = 'WAWebDesktopUpsellUtils';
  function patchUpsell(ex) {
    if (!ex || typeof ex !== 'object' || ex.__zlPatched) return false;
    if (!('isWebUserOnSupportedWindowsOSForUWPAsync' in ex)) return false;
    try {
      ex.isWebUserOnSupportedWindowsOSForUWPAsync = function () { return Promise.resolve(false); };
      ex.isWebUserOnSupportedMacOSForCatalystAsync = function () { return Promise.resolve(false); };
      if ('isAndroidAppUpsellEnabled' in ex) ex.isAndroidAppUpsellEnabled = function () { return false; };
      if ('isEmptyStateUpsellBannerVariantEnabled' in ex) ex.isEmptyStateUpsellBannerVariantEnabled = function () { return false; };
      ex.__zlPatched = true;
      return true;
    } catch (e) { return false; }
  }
  function wrapFactory(factory) {
    if (typeof factory !== 'function' || factory.__zl) return factory;
    // mantém a mesma quantidade de parâmetros (o carregador usa factory.length)
    var w = function (a, b, c, d, e, f, g) {
      var ret = factory.apply(this, arguments);
      for (var i = 0; i < arguments.length; i++) patchUpsell(arguments[i]);
      return ret;
    };
    try { Object.defineProperty(w, 'length', { value: factory.length }); } catch (e) {}
    w.__zl = true;
    return w;
  }
  function wrapDefine(def) {
    if (typeof def !== 'function' || def.__zl) return def;
    var w = function (name, deps, factory) {
      if (name === UPSELL_MOD) { var args = [].slice.call(arguments); args[2] = wrapFactory(factory); return def.apply(this, args); }
      return def.apply(this, arguments);
    };
    for (var k in def) { try { w[k] = def[k]; } catch (e) {} }
    w.__zl = true;
    return w;
  }
  try {
    var curDef = wrapDefine(window.__d);
    Object.defineProperty(window, '__d', {
      configurable: true, enumerable: true,
      get: function () { return curDef; },
      set: function (v) { curDef = wrapDefine(v); }
    });
  } catch (e) {}
  // Plano B: se o módulo já tiver sido carregado por outro caminho, corrige as exportações.
  var upsellTries = 0;
  var upsellTimer = setInterval(function () {
    upsellTries++;
    try {
      var dbg = window.require && window.require('__debug');
      var m = dbg && dbg.modulesMap && dbg.modulesMap[UPSELL_MOD];
      if (m && m.factoryFinished && m.exports) { patchUpsell(m.exports); clearInterval(upsellTimer); }
    } catch (e) {}
    if (upsellTries > 600) clearInterval(upsellTimer);
  }, 100);


  // ---------- Figurinhas: baixa as que aparecem na tela ----------
  // O WhatsApp Web só baixa mídia ao exibir a mensagem se aquele tipo estiver
  // liberado no "download automático". Com tudo desligado, figurinhas ficam
  // girando para sempre (elas não têm botão de baixar). Aqui baixamos apenas
  // as figurinhas visíveis na conversa aberta; fotos/vídeos seguem a regra do usuário.
  var stickerBusy = {};
  function stickerTick() {
    if (document.visibilityState !== 'visible') return;
    var main = document.getElementById('main');
    if (!main || typeof window.require !== 'function') return;
    var rows = main.querySelectorAll('[data-testid^="conv-msg-"]');
    if (!rows.length) return;
    var tids = '';
    for (var i = 0; i < rows.length; i++) tids += '|' + rows[i].getAttribute('data-testid');
    var C, reason = 1;
    try { C = window.require('WAWebCollections'); } catch (e) { return; }
    try { reason = window.require('WAWebWamEnumWebcRmrReasonCode').WEBC_RMR_REASON_CODE.MSG_RENDER || 1; } catch (e) {}
    var list = C && C.Msg && C.Msg.getModelsArray ? C.Msg.getModelsArray() : [];
    for (var j = 0; j < list.length; j++) {
      var m = list[j];
      if (!m || m.type !== 'sticker' || !m.id || !m.id.id || tids.indexOf(m.id.id) === -1) continue;
      var md = m.mediaData;
      if (!md || md.mediaStage !== 'INIT' || stickerBusy[m.id.id]) continue;
      (function (msg, key) {
        stickerBusy[key] = 1;
        Promise.resolve()
          .then(function () { return msg.downloadMedia({ downloadEvenIfExpensive: true, rmrReason: reason, isUserInitiated: false }); })
          .catch(function () {})
          .then(function () { setTimeout(function () { delete stickerBusy[key]; }, 15000); });
      })(m, m.id.id);
    }
  }
  setInterval(function () { try { stickerTick(); } catch (e) {} }, 1500);

  // ---------- Sons de mensagem ----------
  // O WhatsApp Web toca os sons de notificação com objetos Audio cujo src é um
  // arquivo estático do próprio WhatsApp (não blob:, que é usado em recados de voz).
  // Com som personalizado/mudo, esse play é engolido; no personalizado, o app
  // (C#) toca o arquivo do usuário. Qualquer outro áudio segue intacto.
  var cfg = { reduceMotion: true, theme: 'padrao', sound: 'default' };
  window.__ZL_SONS = [];
  function ehSomDoZap(el) {
    var src = (el && (el.currentSrc || el.src)) || '';
    if (!/^https?:/i.test(src)) return false;           // blob:/data: = mídia de conversa
    if (el.isConnected && el.closest && el.closest('#main')) return false;
    // Medido em dez/2026: WAWebNotificationTone = new Audio(static.whatsapp.net/rsrc.php/.../*.mp3);
    // o som de mensagem enviada (WAWebOutgoingMessageTone) é .m4a e fica como está.
    return /^https:\/\/static\.whatsapp\.net\/rsrc\.php\/.+\.mp3(\?|$)/i.test(src);
  }
  try {
    var playOrig = HTMLMediaElement.prototype.play;
    HTMLMediaElement.prototype.play = function () {
      try {
        if (ehSomDoZap(this)) {
          var src = this.currentSrc || this.src;
          if (window.__ZL_SONS.indexOf(src) === -1 && window.__ZL_SONS.length < 20) window.__ZL_SONS.push(src);
          if (cfg.sound === 'mute') return Promise.resolve();
          if (cfg.sound === 'custom') {
            try { window.chrome.webview.postMessage({ type: 'play-sound' }); } catch (e) {}
            return Promise.resolve();
          }
        }
      } catch (e) {}
      return playOrig.apply(this, arguments);
    };
  } catch (e) {}

  // ---------- Temas ----------
  // Cada tema só redefine variáveis CSS do WhatsApp Web (e poucos seletores
  // fixos), escritas uma vez no <style>. Nada de seletor universal nem observer.
  // Variáveis do design system do WhatsApp Web (WDS), medidas ao vivo em dez/2026.
  function tema(base, elev, elev2, entrada, saida, destaque, texto, acentoFundo) {
    return { vars: {
      '--WDS-surface-default': base, '--WDS-background-wash-plain': base, '--WDS-background-wash-inset': base,
      '--WDS-systems-chat-background-wallpaper': base, '--WDS-systems-chat-surface-tray': base,
      '--splashscreen-startup-background': base, '--splashscreen-startup-background-plain': base,
      '--WDS-surface-elevated-default': elev, '--WDS-surface-emphasized': elev, '--WDS-components-surface-nav-bar': elev,
      '--WDS-background-elevated-wash-plain': elev, '--WDS-background-elevated-wash-inset': elev,
      '--WDS-systems-bubble-surface-system': elev, '--WDS-systems-bubble-surface-e2e': elev, '--WDS-systems-bubble-surface-business': elev,
      '--WDS-surface-elevated-emphasized': elev2, '--WDS-systems-chat-surface-composer': elev2,
      '--WDS-systems-bubble-surface-incoming': entrada, '--WDS-systems-bubble-surface-outgoing': saida,
      '--WDS-accent': destaque, '--WDS-content-action-emphasized': destaque, '--WDS-persistent-always-branded': destaque,
      '--WDS-content-external-link': destaque, '--splashscreen-progress-primary': destaque, '--splashscreen-progress-background': elev2,
      '--WDS-accent-deemphasized': acentoFundo, '--WDS-components-filter-surface-selected': acentoFundo,
      '--WDS-content-default': texto, '--WDS-content-action-default': texto, '--splashscreen-primary-title': texto
    } };
  }
  var THEMES = {
    meianoite: tema('#0B1020', '#111833', '#18213F', '#1A2342', '#23407A', '#5B9BFF', '#E8ECF8', '#16264A'),
    roxo:      tema('#140F1F', '#1C152B', '#251C38', '#2A2040', '#4B2A7A', '#B388FF', '#F1EAFB', '#2C1E47'),
    verde:     tema('#050A06', '#0A140C', '#102014', '#0F1E12', '#0F3D1A', '#39FF6A', '#C8FFD4', '#0C2A14'),
    rosa:      tema('#1C0F16', '#26141E', '#321A28', '#3A1E2E', '#7A2A55', '#FF79B8', '#FCE9F3', '#3E1830'),
    contraste: tema('#000000', '#000000', '#111111', '#1A1A1A', '#003A8C', '#FFD400', '#FFFFFF', '#332B00')
  };

  var style = document.createElement('style');
  style.id = 'zl-style';

  function rgb(hex) {
    var n = parseInt(hex.slice(1), 16);
    return (n >> 16) + ',' + (n >> 8 & 255) + ',' + (n & 255);
  }

  function css(t) {
    if (!t) return '';
    var v = '';
    for (var k in t.vars) {
      v += k + ':' + t.vars[k] + ' !important;';
      // O WhatsApp guarda uma cópia "r, g, b" de cada cor (-RGB no WDS, -rgb na
      // tela de carregamento) e usa essa cópia nos degradês: o fundo da setinha de
      // ações das mensagens e o brilho sobre o logo ao abrir. Sem trocar as duas,
      // sobra um bloco com a cor original em cima do tema.
      v += k + (k.indexOf('--WDS-') === 0 ? '-RGB:' : '-rgb:') + rgb(t.vars[k]) + ' !important;';
    }
    return 'html,body,.dark,.light,:root{' + v + '}' + (t.extra || '');
  }

  function apply() {
    // Sem regra universal (* / ::before / ::after): ela obrigava o navegador a
    // recalcular o estilo de todos os elementos a cada mudança na página.
    // A redução de animações vem do --force-prefers-reduced-motion do app.
    style.textContent = css(THEMES[cfg.theme]);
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

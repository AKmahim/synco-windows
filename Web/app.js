/* Synco web app: control your Mac or Windows PC from iPhone / iPad Safari.
 *
 * Served by the Synco Mac / Windows app (HTTP port 47391) and talks to it over a WebSocket
 * on the next port (47392) using the same JSON messages as the Android app
 * (see PROTOCOL.md). No build step, no dependencies.
 */
'use strict';

// ============================================================================ icons
// Simple 24×24 line icons (stroke = currentColor). Media glyphs are filled.
const ICONS = {
  cursor: '<path d="M7 3v16l4.5-4.5 3 6.5 3-1.4-3-6.4H21z" fill="currentColor" stroke="none"/>',
  share: '<path d="M12 3v12M8 7l4-4 4 4M6 11H5v10h14V11h-1"/>',
  monitor: '<rect x="2.5" y="4" width="19" height="13" rx="2"/><path d="M8 21h8M12 17v4"/>',
  'chevron-right': '<path d="M9 6l6 6-6 6"/>',
  'chevron-up': '<path d="M6 15l6-6 6 6"/>',
  'chevron-down': '<path d="M6 9l6 6 6-6"/>',
  warning: '<path d="M12 3L2 21h20z"/><path d="M12 10v5M12 18h.01"/>',
  menu: '<path d="M4 6h16M4 12h16M4 18h16"/>',
  'play-circle': '<circle cx="12" cy="12" r="9"/><path d="M10 8.5v7l6-3.5z" fill="currentColor"/>',
  grid: '<rect x="4" y="4" width="4" height="4" rx="1"/><rect x="10" y="4" width="4" height="4" rx="1"/><rect x="16" y="4" width="4" height="4" rx="1"/><rect x="4" y="10" width="4" height="4" rx="1"/><rect x="10" y="10" width="4" height="4" rx="1"/><rect x="16" y="10" width="4" height="4" rx="1"/><rect x="4" y="16" width="4" height="4" rx="1"/><rect x="10" y="16" width="4" height="4" rx="1"/><rect x="16" y="16" width="4" height="4" rx="1"/>',
  globe: '<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3c2.5 2.6 3.8 5.6 3.8 9s-1.3 6.4-3.8 9c-2.5-2.6-3.8-5.6-3.8-9S9.5 5.6 12 3z"/>',
  keyboard: '<rect x="2.5" y="6" width="19" height="12" rx="2"/><path d="M6 10h.01M9.5 10h.01M13 10h.01M16.5 10h.01M7 14h10"/>',
  power: '<path d="M12 3v8"/><path d="M6.4 6.6a8 8 0 1 0 11.2 0"/>',
  clipboard: '<rect x="8" y="3" width="8" height="4" rx="1"/><path d="M8 5H6a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2h-2"/>',
  switcher: '<rect x="3" y="5" width="8" height="14" rx="1.5"/><rect x="13" y="5" width="8" height="6" rx="1.5"/><rect x="13" y="13" width="8" height="6" rx="1.5"/>',
  plus: '<path d="M12 5v14M5 12h14"/>',
  minus: '<path d="M5 12h14"/>',
  rewind: '<path d="M11 18L3 12l8-6zM21 18l-8-6 8-6z" fill="currentColor" stroke="none"/>',
  forward: '<path d="M13 6l8 6-8 6zM3 6l8 6-8 6z" fill="currentColor" stroke="none"/>',
  play: '<path d="M7 5v14l11-7z" fill="currentColor" stroke="none"/>',
  pause: '<path d="M7 5h3.5v14H7zM13.5 5H17v14h-3.5z" fill="currentColor" stroke="none"/>',
  mute: '<path d="M11 5L6 9H3v6h3l5 4z" fill="currentColor"/><path d="M16 9l5 6M21 9l-5 6"/>',
  fullscreen: '<path d="M4 9V4h5M20 9V4h-5M4 15v5h5M20 15v5h-5"/>',
  x: '<path d="M6 6l12 12M18 6L6 18"/>',
  refresh: '<path d="M20 12a8 8 0 1 1-2.3-5.7"/><path d="M20 4v5h-5"/>',
  'arrow-left': '<path d="M20 12H4M10 6l-6 6 6 6"/>',
  'arrow-right': '<path d="M4 12h16M14 6l6 6-6 6"/>',
  tab: '<rect x="3" y="5" width="18" height="14" rx="2"/><path d="M3 9h18M12 12v5M9.5 14.5h5"/>',
  'zoom-out': '<circle cx="11" cy="11" r="7"/><path d="M20.5 20.5L16 16M8 11h6"/>',
  'zoom-in': '<circle cx="11" cy="11" r="7"/><path d="M20.5 20.5L16 16M8 11h6M11 8v6"/>',
  home: '<path d="M3 11l9-8 9 8"/><path d="M5 10v10h14V10"/>',
  external: '<path d="M14 4h6v6M20 4l-9 9"/><path d="M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5"/>',
  bookmark: '<path d="M6 3h12v18l-6-4-6 4z"/>',
  edit: '<path d="M4 20h4L19 9l-4-4L4 16z"/>',
  moon: '<path d="M20 14.5A8.5 8.5 0 1 1 9.5 4a7 7 0 0 0 10.5 10.5z"/>',
  'display-off': '<rect x="2.5" y="4" width="19" height="13" rx="2"/><path d="M8 21h8M12 17v4M4 4l16 13"/>',
  lock: '<rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V7a4 4 0 0 1 8 0v4"/>',
  logout: '<path d="M14 4h5v16h-5M10 8l-4 4 4 4M6 12h10"/>',
  restart: '<path d="M4 12a8 8 0 1 0 2.3-5.7"/><path d="M4 4v5h5"/>',
  backspace: '<path d="M21 5H9l-6 7 6 7h12z"/><path d="M12.5 9.5l5 5M17.5 9.5l-5 5"/>',
  return: '<path d="M20 5v7H5"/><path d="M9 8l-4 4 4 4"/>',
  'tri-up': '<path d="M6 15h12l-6-7z" fill="currentColor" stroke="none"/>',
  'tri-down': '<path d="M6 9h12l-6 7z" fill="currentColor" stroke="none"/>',
  'tri-left': '<path d="M15 6v12l-7-6z" fill="currentColor" stroke="none"/>',
  'tri-right': '<path d="M9 6v12l7-6z" fill="currentColor" stroke="none"/>',
};

function renderIcons(root = document) {
  root.querySelectorAll('i[data-icon]:not([data-done])').forEach((el) => {
    const body = ICONS[el.dataset.icon];
    if (!body) return;
    el.innerHTML = `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${body}</svg>`;
    el.dataset.done = '1';
  });
}

// ============================================================================ settings
const $ = (sel, root = document) => root.querySelector(sel);
const $$ = (sel, root = document) => Array.from(root.querySelectorAll(sel));

function defaultName() {
  const ua = navigator.userAgent;
  if (/iPad/.test(ua) || (/Macintosh/.test(ua) && navigator.maxTouchPoints > 1)) return 'iPad';
  if (/iPhone/.test(ua)) return 'iPhone';
  if (/Android/.test(ua)) return 'Android (web)';
  return 'Browser';
}

const DEFAULTS = {
  tracking: 0.6, scroll: 0.4, natural: true,
  mouseButtons: true, strip: true, leftHanded: false, buffer: false,
  name: defaultName(),
  bookmarks: [
    { name: 'YouTube', url: 'https://www.youtube.com' },
    { name: 'Google', url: 'https://www.google.com' },
    { name: 'GitHub', url: 'https://github.com' },
  ],
};

const settings = Object.assign({}, DEFAULTS, JSON.parse(localStorage.getItem('synco.settings') || '{}'));
const saveSettings = () => localStorage.setItem('synco.settings', JSON.stringify(settings));

// The code can arrive in the URL (from the Mac's QR code) or be typed once and remembered.
const urlCode = new URLSearchParams(location.search).get('code');
function currentCode() {
  return localStorage.getItem('synco.code') || urlCode || '';
}

// ============================================================================ connection
const WS_URL = `ws://${location.hostname}:${(Number(location.port) || 80) + 1}`;

const link = {
  ws: null,
  ready: false,          // authenticated
  stopped: false,        // waiting for the user (code prompt)
  retry: 0,
  timer: 0,
  lastHeard: 0,

  connect() {
    clearTimeout(this.timer);
    this.stopped = false;
    if (this.ws && this.ws.readyState <= 1) this.ws.close();
    let ws;
    try { ws = new WebSocket(WS_URL); } catch (e) { return this.scheduleRetry(); }
    this.ws = ws;
    ui.status(this.retry ? 'reconnecting' : 'connecting');

    ws.onopen = () => {
      this.lastHeard = Date.now();
      ws.send(JSON.stringify({ t: 'hello', name: settings.name, code: currentCode(), v: 1 }));
    };
    ws.onmessage = (ev) => {
      this.lastHeard = Date.now();
      String(ev.data).split('\n').forEach((line) => {
        if (!line) return;
        try { handleMessage(JSON.parse(line)); } catch (e) { /* ignore malformed */ }
      });
    };
    ws.onclose = () => {
      if (this.ws !== ws) return;
      this.ready = false;
      if (!this.stopped) this.scheduleRetry();
    };
  },

  scheduleRetry() {
    this.ready = false;
    ui.status('reconnecting');
    this.retry++;
    this.timer = setTimeout(() => this.connect(), Math.min(400 * this.retry, 4000));
  },

  stop() {
    this.stopped = true;
    clearTimeout(this.timer);
    if (this.ws) this.ws.close();
  },

  send(obj) {
    if (this.ready && this.ws && this.ws.readyState === 1) this.ws.send(JSON.stringify(obj));
  },
};

// Keep-alive, and notice a silently dropped Wi-Fi link.
setInterval(() => {
  if (!link.ready) return;
  link.send({ t: 'ping' });
  if (Date.now() - link.lastHeard > 12000 && link.ws) link.ws.close();
}, 4000);

// iOS suspends the page in the background; reconnect as soon as it's visible again.
document.addEventListener('visibilitychange', () => {
  if (document.visibilityState !== 'visible' || link.stopped) return;
  if (!link.ws || link.ws.readyState > 1) { link.retry = 0; link.connect(); }
});

function handleMessage(msg) {
  switch (msg.t) {
    case 'welcome':
      link.ready = true;
      link.retry = 0;
      ui.welcome(msg);
      link.send({ t: 'focus' });
      break;
    case 'auth':
      link.stop();
      if (msg.reason === 'wrong') localStorage.removeItem('synco.code');
      ui.askCode(msg.reason === 'wrong');
      break;
    case 'focus': ui.focus(msg); break;
    case 'apps': apps.render(msg); break;
    case 'clip': clip.received(msg.s || ''); break;
  }
}

// ============================================================================ output helpers
const mods = {
  state: new Map(), // key -> 'once' | 'lock'
  active() { return Array.from(this.state.keys()); },
  toggle(k) {
    const s = this.state.get(k);
    if (!s) this.state.set(k, 'once');
    else if (s === 'once') this.state.set(k, 'lock');
    else this.state.delete(k);
    this.paint();
  },
  consume() {
    for (const [k, s] of this.state) if (s === 'once') this.state.delete(k);
    this.paint();
  },
  paint() {
    $$('[data-mod]').forEach((b) => {
      const s = this.state.get(b.dataset.mod);
      b.classList.toggle('mod-once', s === 'once');
      b.classList.toggle('mod-lock', s === 'lock');
    });
  },
};

const send = {
  key(k, extra = []) {
    move.flush();
    const m = Array.from(new Set([...extra, ...mods.active()]));
    link.send(m.length ? { t: 'k', k, m } : { t: 'k', k });
    mods.consume();
  },
  text(s) {
    if (!s) return;
    const m = mods.active();
    if (m.length && s.length === 1) return this.key(s); // e.g. Cmd + c
    link.send({ t: 'txt', s });
  },
  mouse(b, a, n) {
    move.flush();
    const msg = { t: 'b', b, a };
    const m = mods.active();
    if (m.length) msg.m = m;
    if (n) msg.n = n;
    link.send(msg);
  },
  media(k) { link.send({ t: 'media', k }); },
  sys(a) { link.send({ t: 'sys', a }); },
};

// Pointer / scroll deltas are merged per animation frame so a slow link never lags behind.
const move = {
  mx: 0, my: 0, sx: 0, sy: 0, raf: 0,
  add(dx, dy) { this.mx += dx; this.my += dy; this.schedule(); },
  scroll(dx, dy) { this.sx += dx; this.sy += dy; this.schedule(); },
  schedule() { if (!this.raf) this.raf = requestAnimationFrame(() => this.flush()); },
  flush() {
    if (this.raf) { cancelAnimationFrame(this.raf); this.raf = 0; }
    if (!link.ready) { this.mx = this.my = this.sx = this.sy = 0; return; }
    if (link.ws.bufferedAmount > 32 * 1024) { this.schedule(); return; } // let the socket drain
    const r = (v) => Math.round(v * 100) / 100;
    if (this.mx || this.my) { link.send({ t: 'm', x: r(this.mx), y: r(this.my) }); this.mx = this.my = 0; }
    if (this.sx || this.sy) { link.send({ t: 's', x: r(this.sx), y: r(this.sy) }); this.sx = this.sy = 0; }
  },
};

// Same speed curve as the Android app: precise when slow, covers the screen when flicked.
function accelerate(dx, dy) {
  const base = 0.8 + settings.tracking * 2.4;
  const mag = Math.hypot(dx, dy);
  const f = base * (1 + Math.min(mag / 6, 2.5) * 0.6);
  return [dx * f, dy * f];
}
const scrollFactor = () => (1.2 + settings.scroll * 6) * (settings.natural ? 1 : -1);

// ============================================================================ trackpad gestures
(function trackpad() {
  const pad = $('#trackpad');
  const pts = new Map(); // touch id -> {x, y}
  let g = null;          // current gesture
  const lastTap = { t: 0, x: 0, y: 0 };

  pad.addEventListener('touchstart', (e) => {
    e.preventDefault();
    const now = performance.now();
    for (const t of e.changedTouches) pts.set(t.identifier, { x: t.clientX, y: t.clientY });
    if (!g) {
      const t = e.changedTouches[0];
      g = {
        t0: now, max: 0, travel: 0, dragging: false, three: [0, 0], fired: false,
        tapHold: now - lastTap.t < 300 && Math.hypot(t.clientX - lastTap.x, t.clientY - lastTap.y) < 60,
        x: t.clientX, y: t.clientY,
      };
    }
    g.max = Math.max(g.max, pts.size);
  }, { passive: false });

  pad.addEventListener('touchmove', (e) => {
    e.preventDefault();
    if (!g) return;
    let sx = 0, sy = 0, n = 0;
    for (const t of e.changedTouches) {
      const p = pts.get(t.identifier);
      if (!p) continue;
      sx += t.clientX - p.x; sy += t.clientY - p.y; n++;
      p.x = t.clientX; p.y = t.clientY;
    }
    if (!n) return;
    const count = pts.size;

    if (count === 1 && g.max === 1) {
      g.travel += Math.hypot(sx, sy);
      if (g.tapHold && !g.dragging && g.travel > 8) {
        g.dragging = true;
        send.mouse('l', 'down', 1); // force click count 1 so it's a drag, not a double-click
      }
      const [dx, dy] = accelerate(sx, sy);
      move.add(dx, dy);
    } else if (count === 2) {
      const dx = sx / 2, dy = sy / 2;
      g.travel += Math.hypot(dx, dy);
      const k = scrollFactor();
      move.scroll(dx * k, dy * k);
    } else if (count >= 3) {
      g.travel += Math.hypot(sx, sy) / count;
      g.three[0] += sx / count; g.three[1] += sy / count;
      const [tx, ty] = g.three;
      if (!g.fired && (Math.abs(tx) > 50 || Math.abs(ty) > 50)) {
        g.fired = true;
        if (Math.abs(ty) > Math.abs(tx)) send.sys(ty < 0 ? 'missioncontrol' : 'appexpose');
        else send.sys(tx < 0 ? 'spaceright' : 'spaceleft');
      }
    }
  }, { passive: false });

  function end(e) {
    e.preventDefault();
    for (const t of e.changedTouches) pts.delete(t.identifier);
    if (pts.size || !g) return;
    const dur = performance.now() - g.t0;
    if (g.dragging) {
      send.mouse('l', 'up');
      mods.consume();
    } else if (g.travel < 10 && dur < 300) {
      if (g.max === 1) {
        send.mouse('l', 'click');
        Object.assign(lastTap, { t: performance.now(), x: g.x, y: g.y });
      } else if (g.max === 2) {
        send.mouse('r', 'click');
      } else {
        send.mouse('m', 'click');
      }
      mods.consume();
    }
    g = null;
  }
  pad.addEventListener('touchend', end, { passive: false });
  pad.addEventListener('touchcancel', end, { passive: false });

  // Scroll strip: drag anywhere on it to scroll vertically.
  const strip = $('#strip');
  let last = null;
  strip.addEventListener('touchstart', (e) => {
    if (e.target.closest('.strip-arrow')) return;
    e.preventDefault();
    last = e.touches[0].clientY;
  }, { passive: false });
  strip.addEventListener('touchmove', (e) => {
    e.preventDefault();
    if (last == null) return;
    const y = e.touches[0].clientY;
    move.scroll(0, (y - last) * scrollFactor() * 1.4);
    last = y;
  }, { passive: false });
  strip.addEventListener('touchend', () => { last = null; });
})();

// ============================================================================ mouse buttons
$$('.mbtn').forEach((el) => {
  const b = el.dataset.b;
  const down = (e) => { e.preventDefault(); el.classList.add('pressed'); send.mouse(b, 'down'); };
  const up = (e) => {
    e.preventDefault();
    if (!el.classList.contains('pressed')) return;
    el.classList.remove('pressed');
    send.mouse(b, 'up');
    mods.consume();
  };
  el.addEventListener('touchstart', down, { passive: false });
  el.addEventListener('touchend', up, { passive: false });
  el.addEventListener('touchcancel', up, { passive: false });
  el.addEventListener('mousedown', down);   // desktop browsers, for testing
  el.addEventListener('mouseup', up);
  el.addEventListener('mouseleave', up);
});

// ============================================================================ buttons with actions
// Any element with data-key / data-media / data-sys / data-scroll / data-fnkey / data-mod.
function runAction(el) {
  const d = el.dataset;
  if (d.mod) return mods.toggle(d.mod);
  if (d.key) return send.key(d.key, d.mods ? d.mods.split(',') : []);
  if (d.fnkey) return send.key($('#fn-grid').classList.contains('num-mode') ? d.numkey : d.fnkey);
  if (d.media) return send.media(d.media);
  if (d.scroll) return move.scroll(0, Number(d.scroll));
  if (d.sys) {
    const note = ui.isWindows ? '' : '\n\nThe first time, macOS asks to let Synco control System Events.';
    if (d.confirm && !confirm(`${d.confirm} ${ui.macName || 'your computer'} now? Unsaved work may be lost.${note}`)) return;
    return send.sys(d.sys);
  }
}

const ACTION_SEL = '[data-key],[data-media],[data-sys],[data-scroll],[data-fnkey],[data-mod]';
let repeatTimer = 0;
let pressedEl = null;

// While typing, tapping an on-screen key must not take focus away from the keyboard field
// (that would dismiss the iPhone keyboard). Cancelling touchstart/mousedown keeps focus put;
// the action itself still runs from the pointer events.
function keepKeyboardFocus(e) {
  if (panels.active === 'keyboard' && e.target.closest(ACTION_SEL)) e.preventDefault();
}
document.addEventListener('touchstart', keepKeyboardFocus, { passive: false });
document.addEventListener('mousedown', keepKeyboardFocus);

function stopRepeat() {
  clearTimeout(repeatTimer); clearInterval(repeatTimer); repeatTimer = 0;
}

document.addEventListener('pointerdown', (e) => {
  const el = e.target.closest(ACTION_SEL);
  if (!el) return;
  pressedEl = el;
  el.classList.add('pressed');
  if (el.hasAttribute('data-repeat')) {
    e.preventDefault();
    runAction(el);
    repeatTimer = setTimeout(() => { repeatTimer = setInterval(() => runAction(el), 60); }, 380);
  }
});
document.addEventListener('pointerup', (e) => {
  const el = pressedEl;
  pressedEl = null;
  stopRepeat();
  if (!el) return;
  el.classList.remove('pressed');
  if (!el.hasAttribute('data-repeat') && el.contains(e.target)) runAction(el);
});
document.addEventListener('pointercancel', () => {
  stopRepeat();
  if (pressedEl) pressedEl.classList.remove('pressed');
  pressedEl = null;
});

// ============================================================================ toolbar & panels
const panels = {
  active: null,
  open(name) {
    if (this.active === name) name = null;
    this.active = name;
    $$('.tool[data-panel]').forEach((b) => b.classList.toggle('active', b.dataset.panel === name));
    $$('.panel').forEach((p) => { p.hidden = p.dataset.panel !== name; });
    if (name === 'apps') link.send({ t: 'apps' });
    if (name === 'keyboard') keyboard.open(); else keyboard.close();
  },
};

$$('.tool[data-panel]').forEach((b) => b.addEventListener('click', () => panels.open(b.dataset.panel)));
$('#ctrl-btn').addEventListener('click', () => {
  const m = $('#mods');
  m.hidden = !m.hidden;
  $('#ctrl-btn').classList.toggle('active', !m.hidden);
});
$('#fn-toggle').addEventListener('click', () => $('#fn-grid').classList.toggle('num-mode'));

// ============================================================================ keyboard
const keyboard = (() => {
  const input = $('#kbd');
  const SENTINEL = '  ';
  const reset = () => { input.value = SENTINEL; input.setSelectionRange(SENTINEL.length, SENTINEL.length); };

  // Every edit is intercepted and forwarded; the field itself never changes, so backspace
  // always has something to delete and always fires.
  input.addEventListener('beforeinput', (e) => {
    if (e.isComposing) return; // let CJK / dictation compose, sent on compositionend
    e.preventDefault();
    switch (e.inputType) {
      case 'insertText':
      case 'insertReplacementText':
        send.text(e.data ?? (e.dataTransfer && e.dataTransfer.getData('text/plain')) ?? '');
        break;
      case 'insertFromPaste':
      case 'insertFromDrop':
        send.text((e.dataTransfer && e.dataTransfer.getData('text/plain')) || e.data || '');
        break;
      case 'insertLineBreak':
      case 'insertParagraph':
        send.key('return');
        break;
      case 'deleteContentBackward': send.key('backspace'); break;
      case 'deleteContentForward': send.key('delete'); break;
      case 'deleteWordBackward': send.key('backspace', ['option']); break;
      case 'deleteSoftLineBackward':
      case 'deleteHardLineBackward': send.key('backspace', ['cmd']); break;
    }
  });
  input.addEventListener('compositionend', (e) => { send.text(e.data); reset(); });

  // Return and hardware-keyboard keys that don't produce text.
  const NAMED = {
    Enter: 'return', Tab: 'tab', Escape: 'esc', ArrowLeft: 'left', ArrowRight: 'right',
    ArrowUp: 'up', ArrowDown: 'down', Home: 'home', End: 'end', PageUp: 'pageup', PageDown: 'pagedown',
  };
  input.addEventListener('keydown', (e) => {
    if (e.isComposing) return;
    const extra = [];
    if (e.metaKey) extra.push('cmd');
    if (e.ctrlKey) extra.push('ctrl');
    if (e.altKey) extra.push('option');
    if (NAMED[e.key]) {
      e.preventDefault();
      if (e.shiftKey) extra.push('shift');
      send.key(NAMED[e.key], extra);
    } else if (extra.length && e.key.length === 1) {
      e.preventDefault();
      send.key(e.key.toLowerCase(), e.shiftKey ? [...extra, 'shift'] : extra);
    }
  });

  input.addEventListener('blur', () => {
    // Keyboard dismissed by the user: close the panel too.
    setTimeout(() => {
      if (panels.active === 'keyboard' && document.activeElement !== input && !settings.buffer) panels.open(null);
    }, 150);
  });

  // Buffered mode
  $('#buffer-form').addEventListener('submit', (e) => {
    e.preventDefault();
    const field = $('#buffer-input');
    if (field.value) link.send({ t: 'txt', s: field.value });
    send.key('return');
    field.value = '';
  });
  $('#kbd-reopen').addEventListener('click', () => keyboard.open());

  return {
    // Must run inside the tap handler, or iOS won't show the keyboard.
    open() {
      $('#buffer-form').hidden = !settings.buffer;
      if (settings.buffer) { $('#buffer-input').focus(); return; }
      reset();
      input.focus({ preventScroll: true });
    },
    close() { input.blur(); $('#buffer-input').blur(); },
  };
})();

// Keep the remote above the iPhone keyboard.
if (window.visualViewport) {
  const vv = window.visualViewport;
  const fit = () => {
    document.documentElement.style.setProperty('--app-height', `${vv.height}px`);
    document.body.classList.toggle('keyboard-open', vv.height < window.innerHeight - 80);
    window.scrollTo(0, 0);
  };
  vv.addEventListener('resize', fit);
  vv.addEventListener('scroll', () => window.scrollTo(0, 0));
}

// ============================================================================ apps panel
const apps = {
  render(msg) {
    const box = $('#apps');
    box.textContent = '';
    const section = (label, list) => {
      if (!list || !list.length) return;
      const h = document.createElement('div');
      h.className = 'shelf-label';
      h.textContent = label;
      const grid = document.createElement('div');
      grid.className = 'app-grid';
      for (const a of list) {
        const b = document.createElement('button');
        b.type = 'button';
        b.className = 'app';
        const img = document.createElement('img');
        img.alt = '';
        if (a.icon) img.src = `data:image/png;base64,${a.icon}`;
        const name = document.createElement('span');
        name.textContent = a.name;
        const dot = document.createElement('i');
        dot.className = `run${a.running ? ' on' : ''}`;
        b.append(img, name, dot);
        b.addEventListener('click', () => link.send({ t: 'open', id: a.id }));
        grid.append(b);
      }
      box.append(h, grid);
    };
    section('Dock', msg.dock);
    section('Also running', msg.other);
  },
};
$('#apps-refresh').addEventListener('click', () => link.send({ t: 'apps' }));

// ============================================================================ bookmarks
const bookmarks = {
  editing: false,
  render() {
    const box = $('#bookmarks');
    box.textContent = '';
    settings.bookmarks.forEach((b, i) => {
      const chip = document.createElement('button');
      chip.type = 'button';
      chip.className = 'chip';
      chip.innerHTML = '<i data-icon="bookmark"></i>';
      chip.append(document.createTextNode(b.name));
      if (this.editing) {
        const del = document.createElement('span');
        del.className = 'del';
        del.textContent = '✕';
        chip.append(del);
      }
      chip.addEventListener('click', () => {
        if (this.editing) {
          settings.bookmarks.splice(i, 1);
          saveSettings();
          this.render();
        } else {
          link.send({ t: 'url', u: b.url });
          toast(`Opening ${b.name} on ${ui.macName || "your computer"}`);
        }
      });
      box.append(chip);
    });
    if (this.editing) {
      const add = document.createElement('button');
      add.type = 'button';
      add.className = 'chip';
      add.innerHTML = '<i data-icon="plus"></i>Add';
      add.addEventListener('click', () => {
        const name = (prompt('Bookmark name') || '').trim();
        if (!name) return;
        let url = (prompt('URL', 'https://') || '').trim();
        if (!url || url === 'https://') return;
        if (!/^https?:\/\//i.test(url)) url = `https://${url}`;
        settings.bookmarks.push({ name, url });
        saveSettings();
        this.render();
      });
      box.append(add);
    }
    const edit = document.createElement('button');
    edit.type = 'button';
    edit.className = 'chip';
    edit.innerHTML = this.editing ? 'Done' : '<i data-icon="edit"></i>Edit';
    edit.addEventListener('click', () => { this.editing = !this.editing; this.render(); });
    box.append(edit);
    renderIcons(box);
  },
};

// ============================================================================ clipboard
const clip = {
  received(text) {
    const field = $('#clip-in');
    field.value = text;
    if (!text) return toast("The computer's clipboard has no text");
    // Writing to the clipboard needs a secure page; over plain Wi-Fi HTTP use the Copy button.
    if (navigator.clipboard && window.isSecureContext) {
      navigator.clipboard.writeText(text).then(() => toast('Copied from your computer'), () => {});
    } else {
      toast('Got it. Tap Copy to put it on this iPhone');
    }
  },
};
$('#clip-send').addEventListener('click', () => {
  const v = $('#clip-out').value;
  if (!v) return toast('Paste or type some text first');
  link.send({ t: 'clip.set', s: v });
  toast("Copied to your computer's clipboard");
});
$('#clip-get').addEventListener('click', () => link.send({ t: 'clip.get' }));
$('#clip-copy').addEventListener('click', () => {
  const field = $('#clip-in');
  if (!field.value) return toast('Tap “Get” first');
  field.removeAttribute('readonly');
  field.focus();
  field.setSelectionRange(0, field.value.length);
  const ok = document.execCommand('copy');
  field.setAttribute('readonly', '');
  field.blur();
  toast(ok ? 'Copied to this iPhone' : 'Select the text and copy it');
});
if (navigator.clipboard && navigator.clipboard.readText && window.isSecureContext) {
  $('#clip-paste').hidden = false;
  $('#clip-paste').addEventListener('click', async () => {
    try { $('#clip-out').value = await navigator.clipboard.readText(); } catch (e) { /* denied */ }
  });
}

// ============================================================================ settings sheet
const sheet = {
  open() {
    $('#settings').hidden = false;
    $('#sheet-backdrop').hidden = false;
    $$('[data-setting]').forEach((el) => {
      const k = el.dataset.setting;
      if (el.type === 'checkbox') el.checked = !!settings[k];
      else el.value = settings[k];
      if (el.type === 'range') paintRange(el);
    });
  },
  close() {
    $('#settings').hidden = true;
    $('#sheet-backdrop').hidden = true;
  },
};
function paintRange(el) { el.style.setProperty('--fill', `${el.value * 100}%`); }

$('#menu-btn').addEventListener('click', () => sheet.open());
$('#topbar').addEventListener('click', () => sheet.open());
$('#settings-close').addEventListener('click', () => sheet.close());
$('#sheet-backdrop').addEventListener('click', () => sheet.close());
$$('[data-setting]').forEach((el) => {
  el.addEventListener('input', () => {
    const k = el.dataset.setting;
    settings[k] = el.type === 'checkbox' ? el.checked : el.type === 'range' ? Number(el.value) : el.value;
    if (el.type === 'range') paintRange(el);
    saveSettings();
    applyLayout();
  });
});
$('#reconnect-btn').addEventListener('click', () => { sheet.close(); link.retry = 0; link.connect(); });
$('#forget-btn').addEventListener('click', () => {
  localStorage.removeItem('synco.code');
  sheet.close();
  link.stop();
  ui.askCode(false);
});

function applyLayout() {
  document.body.classList.toggle('no-buttons', !settings.mouseButtons);
  document.body.classList.toggle('no-strip', !settings.strip);
  document.body.classList.toggle('left-handed', settings.leftHanded);
}

// ============================================================================ UI state
let toastTimer = 0;
function toast(text) {
  const t = $('#toast');
  t.textContent = text;
  t.hidden = false;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => { t.hidden = true; }, 2200);
}

const ui = {
  macName: '',

  show(view) {
    $('#connect').hidden = view !== 'connect';
    $('#remote').hidden = view !== 'remote';
  },

  status(kind) {
    const dot = $('#conn-dot');
    dot.classList.toggle('on', kind === 'ready');
    if (!$('#remote').hidden) {
      const overlay = $('#overlay');
      if (kind === 'ready') {
        overlay.hidden = !this.axMissing;
      } else {
        overlay.hidden = false;
        $('#overlay-text').textContent = kind === 'reconnecting' ? `Reconnecting to ${this.macName || 'your computer'}…` : 'Connecting…';
      }
    } else {
      $('#connect-status').textContent = kind === 'reconnecting'
        ? `Can't reach Synco at ${location.hostname}. Retrying… Make sure Synco is running on your computer and you're on the same Wi-Fi.`
        : 'Connecting to your computer…';
    }
  },

  welcome(msg) {
    this.macName = msg.name || 'Computer';
    // Windows PCs get Win / Alt instead of Cmd / Option (the server maps Mac shortcuts itself).
    this.isWindows = /windows/i.test(msg.os || '');
    const cmd = $('#mod-cmd'), opt = $('#mod-option');
    cmd.textContent = this.isWindows ? 'Win' : 'Cmd';
    cmd.dataset.mod = this.isWindows ? 'win' : 'cmd';
    opt.textContent = this.isWindows ? 'Alt' : 'Option';
    $('[data-sys="launchpad"]').setAttribute('aria-label', this.isWindows ? 'Start' : 'Launchpad');
    mods.state.clear();
    mods.paint();
    $('#mac-name').textContent = this.macName;
    $('#settings-mac').textContent = `${this.macName} · ${location.hostname}`;
    $('#code-form').hidden = true;
    const typed = $('#code-input').value;
    if (typed.length === 6) localStorage.setItem('synco.code', typed);
    else if (!localStorage.getItem('synco.code') && urlCode) localStorage.setItem('synco.code', urlCode);
    this.setAx(msg.ax !== false);
    this.show('remote');
    this.status('ready');
  },

  setAx(ok) {
    this.axMissing = !ok;
    if (!ok) {
      $('#overlay-text').textContent = `Allow Synco in System Settings → Privacy & Security → Accessibility on ${this.macName} so it can control the pointer.`;
    }
    $('#overlay').hidden = ok;
  },

  focus(msg) {
    const box = $('#focus');
    if (!msg.app) { box.hidden = true; return; }
    box.hidden = false;
    $('#focus-title').textContent = msg.title || msg.app;
    const icon = $('#focus-icon');
    if (msg.icon) { icon.src = `data:image/png;base64,${msg.icon}`; icon.hidden = false; } else icon.hidden = true;
    if ('ax' in msg) this.setAx(msg.ax !== false);
  },

  askCode(wrong) {
    this.show('connect');
    const form = $('#code-form');
    form.hidden = false;
    form.classList.toggle('error', wrong);
    $('#connect-status').textContent = wrong
      ? "That code didn't match. Check Synco Preferences on your computer."
      : 'Enter the 6-digit code shown in Synco Preferences on your computer.';
    const input = $('#code-input');
    input.value = '';
    setTimeout(() => input.focus(), 50);
  },
};

$('#code-input').addEventListener('input', (e) => {
  e.target.value = e.target.value.replace(/\D/g, '').slice(0, 6);
  if (e.target.value.length === 6) {
    const form = $('#code-form');
    if (form.requestSubmit) form.requestSubmit();
    else form.dispatchEvent(new Event('submit', { cancelable: true }));
  }
});
$('#code-form').addEventListener('submit', (e) => {
  e.preventDefault();
  const code = $('#code-input').value;
  if (code.length !== 6) return;
  localStorage.setItem('synco.code', code);
  $('#code-input').blur();
  link.retry = 0;
  link.connect();
});

// Stop iOS from rubber-banding or zooming the page; only explicit scroll areas may scroll.
document.addEventListener('touchmove', (e) => {
  if (!e.target.closest('.scrollable, .panel, textarea')) e.preventDefault();
}, { passive: false });
document.addEventListener('gesturestart', (e) => e.preventDefault());
document.addEventListener('dblclick', (e) => e.preventDefault());

// ============================================================================ start
renderIcons();
applyLayout();
bookmarks.render();
const standalone = window.navigator.standalone === true || matchMedia('(display-mode: standalone)').matches;
$('#install-hint').hidden = standalone || !/iPhone|iPad/.test(navigator.userAgent);
ui.show('connect');
link.connect();

// Offline shell when the page is served securely (localhost / https). Plain-HTTP LAN pages
// can't use service workers, which is fine: the remote needs the Mac anyway.
if ('serviceWorker' in navigator && window.isSecureContext) {
  navigator.serviceWorker.register('sw.js').catch(() => {});
}

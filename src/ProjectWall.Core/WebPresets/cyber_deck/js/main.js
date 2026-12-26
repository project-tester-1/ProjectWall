(() => {
  'use strict';

  const CELL_SIZE = 50, GAP = 2, PADDING = 12;
  const CASE_SIZES = { s:{w:10,h:6}, m:{w:11,h:7}, l:{w:12,h:8}, xl:{w:15,h:8}, custom:{w:10,h:6} };
  const BASE_DENSITY = { standard:{min:4,max:10}, hardcore:{min:11,max:20}, professional:{min:21,max:30} };
  const DENSITY_FLOOR = { standard:{min:5,max:8}, hardcore:{min:8,max:12}, professional:{min:12,max:16} };

  let currentCaseSize = 's', customCase = { w: 10, h: 6 };
  let GRID_WIDTH = 10, GRID_HEIGHT = 6;
  let currentX = 0, currentY = 0, heldItem = null, heldItemOrigin = null;
  let grabOffsetX = 0, grabOffsetY = 0, hideTextOnSkinned = true, currentDensity = 'standard', foodEnabled = true;
  let inventoryItems = [], uniqueIdCounter = 0, reshuffleCount = 0;
  const MAX_RESHUFFLES = 3;

  // --- WebAudio Tactile SFX + Ambient Synth ---
  let audioCtx = null, ambientGain = null, ambientNodes = [], ambientPlaying = false, musicVol = 0;
  function ensureAudio() {
    if (audioCtx) {
      if (audioCtx.state === 'suspended') { try { audioCtx.resume().catch(() => {}); } catch {} }
      return audioCtx;
    }
    try {
      const AC = window.AudioContext || window.webkitAudioContext;
      if (!AC) return null;
      audioCtx = new AC();
      if (audioCtx.state === 'suspended') audioCtx.resume().catch(() => {});
      return audioCtx;
    } catch { return null; }
  }
  function tone(freq, dur, type, vol, endFreq) {
    const ctx = ensureAudio();
    if (!ctx) return;
    try {
      const t = ctx.currentTime;
      const o = ctx.createOscillator(), g = ctx.createGain();
      o.type = type || 'triangle';
      o.frequency.setValueAtTime(freq, t);
      if (endFreq) o.frequency.exponentialRampToValueAtTime(Math.max(20, endFreq), t + dur);
      g.gain.setValueAtTime(vol || 0.06, t);
      g.gain.exponentialRampToValueAtTime(0.0008, t + dur);
      o.connect(g); g.connect(ctx.destination);
      o.start(t); o.stop(t + dur + 0.02);
    } catch {}
  }
  const SFX = {
    move:     () => tone(520, 0.028, 'sine', 0.025, 440),
    moveHeld: () => tone(660, 0.032, 'triangle', 0.03, 560),
    pick:     () => tone(360, 0.055, 'triangle', 0.065, 580),
    place:    () => tone(240, 0.07, 'square', 0.045, 130),
    rotate:   () => tone(480, 0.045, 'triangle', 0.055, 720),
    fail:     () => tone(140, 0.14, 'sawtooth', 0.055, 85),
    combine:  () => { tone(523, 0.08, 'sine', 0.06); setTimeout(() => tone(659, 0.09, 'sine', 0.06), 70); setTimeout(() => tone(784, 0.16, 'sine', 0.065), 140); }
  };

  function setMusicVolume(val) {
    musicVol = Math.max(0, Math.min(1, parseFloat(val) || 0));
    const ctx = ensureAudio();
    if (!ctx) return;
    if (musicVol > 0 && !ambientPlaying) {
      try {
        ambientGain = ctx.createGain();
        ambientGain.gain.setValueAtTime(musicVol * 0.12, ctx.currentTime);
        const filter = ctx.createBiquadFilter();
        filter.type = 'lowpass'; filter.frequency.value = 520;
        filter.connect(ambientGain); ambientGain.connect(ctx.destination);
        const freqs = [110, 164.81, 220, 261.63];
        ambientNodes = freqs.map((f, i) => {
          const o = ctx.createOscillator(), g = ctx.createGain();
          o.type = i % 2 === 0 ? 'sine' : 'triangle';
          o.frequency.value = f; o.detune.value = (i - 1.5) * 6;
          g.gain.value = 0.25;
          o.connect(g); g.connect(filter); o.start();
          return o;
        });
        ambientPlaying = true;
      } catch {}
    } else if (ambientGain && ctx) {
      ambientGain.gain.setTargetAtTime(musicVol * 0.12, ctx.currentTime, 0.08);
    }
  }

  // --- Rich Shaded Clean-Room SVG Gear Artwork ---
  function svgUri(w, h, body) {
    const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${w} ${h}">${body}</svg>`;
    return `url("data:image/svg+xml;utf8,${encodeURIComponent(svg)}")`;
  }

  function gunSvg(len, slideTop, slideBot, gripCol, accent, barrelH, stock, scope, pump, variant = 'std') {
    const vw = len * 50, vh = 100;
    const mid = 43;
    const stockStart = stock ? 12 : 24;
    const muzzleX = vw - 10;
    const gripX = stock ? Math.round(vw * 0.30) : Math.round(vw * 0.23);
    const frameEnd = muzzleX - (len >= 6 ? 32 : 12);

    if (variant === 'revolver') {
      return svgUri(vw, vh, `
        <defs>
          <linearGradient id="rv" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0" stop-color="${slideTop}"/>
            <stop offset="0.5" stop-color="${slideBot}"/>
            <stop offset="1" stop-color="#111318"/>
          </linearGradient>
          <linearGradient id="wg" x1="0" y1="0" x2="1" y2="1">
            <stop offset="0" stop-color="${gripCol}"/>
            <stop offset="1" stop-color="#1e130c"/>
          </linearGradient>
        </defs>
        <g stroke="#080a0f" stroke-width="2.2" stroke-linejoin="round">
          <path d="M ${gripX - 6},${mid + 10} Q ${gripX - 18},${mid + 36} ${gripX - 4},${mid + 42} L ${gripX + 16},${mid + 40} Q ${gripX + 12},${mid + 20} ${gripX + 16},${mid + 8} Z" fill="url(#wg)"/>
          <path d="M ${gripX + 14},${mid + 4} Q ${gripX + 36},${mid + 18} ${gripX + 12},${mid + 20}" fill="none" stroke="#94a3b8" stroke-width="2.6"/>
          <path d="M ${gripX + 18},${mid + 6} Q ${gripX + 23},${mid + 12} ${gripX + 18},${mid + 16}" fill="none" stroke="${accent}" stroke-width="2"/>
          <rect x="${gripX + 6}" y="${mid - 16}" width="34" height="24" rx="4" fill="url(#rv)"/>
          <line x1="${gripX + 10}" y1="${mid - 10}" x2="${gripX + 36}" y2="${mid - 10}" stroke="#0f172a" stroke-width="2.4"/>
          <line x1="${gripX + 10}" y1="${mid - 2}" x2="${gripX + 36}" y2="${mid - 2}" stroke="#0f172a" stroke-width="2.4"/>
          <rect x="${gripX + 40}" y="${mid - 15}" width="${muzzleX - gripX - 40}" height="14" rx="3" fill="url(#rv)"/>
          <rect x="${gripX + 40}" y="${mid - 1}" width="${Math.max(24, muzzleX - gripX - 48)}" height="6" rx="2" fill="#334155"/>
          <path d="M ${gripX - 4},${mid - 10} L ${gripX + 6},${mid - 14} L ${gripX + 6},${mid + 6} L ${gripX - 6},${mid + 8} Z" fill="${slideBot}"/>
          <polygon points="${muzzleX - 10},${mid - 15} ${muzzleX - 3},${mid - 20} ${muzzleX - 2},${mid - 15}" fill="${accent}"/>
        </g>
        <line x1="${gripX + 43}" y1="${mid - 11}" x2="${muzzleX - 6}" y2="${mid - 11}" stroke="#ffffff" stroke-opacity="0.45" stroke-width="1.3"/>
      `);
    }

    return svgUri(vw, vh, `
      <defs>
        <linearGradient id="sl" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stop-color="${slideTop}"/>
          <stop offset="0.48" stop-color="${slideBot}"/>
          <stop offset="1" stop-color="#11141b"/>
        </linearGradient>
        <linearGradient id="gr" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stop-color="${gripCol}"/>
          <stop offset="1" stop-color="#0d0e12"/>
        </linearGradient>
        <linearGradient id="gl" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stop-color="${accent}" stop-opacity="0.9"/>
          <stop offset="1" stop-color="#0ea5e9" stop-opacity="0.4"/>
        </linearGradient>
      </defs>
      <g stroke="#080a0f" stroke-width="2" stroke-linejoin="round">
        ${stock ? `
          <path d="M 8,${mid - 5} L 54,${mid - 9} L 54,${mid + 12} L 20,${mid + 25} Q 9,${mid + 26} 8,${mid + 14} Z" fill="url(#gr)"/>
          <rect x="8" y="${mid - 4}" width="6" height="22" rx="2" fill="#090b0f"/>
          <rect x="20" y="${mid + 2}" width="18" height="7" rx="2" fill="#090b0f" opacity="0.65"/>
        ` : ''}
        <path d="M ${gripX + 2},${mid + barrelH - 7} L ${gripX + 22},${mid + barrelH - 7} L ${gripX + 15},${mid + barrelH + 28} L ${gripX - 6},${mid + barrelH + 27} Z" fill="url(#gr)"/>
        <rect x="${gripX - 7}" y="${mid + barrelH + 23}" width="24" height="5" rx="1.5" fill="#334155"/>
        <path d="M ${gripX + 20},${mid + barrelH - 6} Q ${gripX + 38},${mid + barrelH + 11} ${gripX + 20},${mid + barrelH + 11}" fill="none" stroke="#64748b" stroke-width="2.4"/>
        ${variant === 'smg' || len >= 6 ? `
          <path d="M ${vw * 0.49},${mid + 9} L ${vw * 0.49 + 14},${mid + 9} L ${vw * 0.49 + 19},${mid + 34} L ${vw * 0.49 + 4},${mid + 34} Z" fill="#1e2430"/>
        ` : ''}
        <rect x="${stockStart + 8}" y="${mid + 2}" width="${frameEnd - stockStart - 8}" height="${Math.max(10, barrelH * 0.56)}" rx="3" fill="#1b2029"/>
        ${pump ? `
          <rect x="${vw * 0.47}" y="${mid + 4}" width="${vw * 0.26}" height="14" rx="3" fill="#27272a"/>
          ${[0,1,2,3,4,5].map(i => `<line x1="${vw * 0.49 + i * 9}" y1="${mid + 5}" x2="${vw * 0.49 + i * 9}" y2="${mid + 17}" stroke="#090b0f" stroke-width="2"/>`).join('')}
        ` : ''}
        <rect x="${stockStart}" y="${mid - 12}" width="${muzzleX - stockStart - (len >= 6 ? 12 : 0)}" height="${barrelH * 0.72}" rx="3" fill="url(#sl)"/>
        ${len >= 6 ? `<rect x="${muzzleX - 18}" y="${mid - 9}" width="18" height="9" rx="2" fill="#272c36"/>` : ''}
        ${scope ? `
          <rect x="${vw * 0.33}" y="${mid - 27}" width="${vw * 0.29}" height="12" rx="3" fill="#161922"/>
          <rect x="${vw * 0.38}" y="${mid - 15}" width="5" height="4" fill="#475569"/>
          <rect x="${vw * 0.53}" y="${mid - 15}" width="5" height="4" fill="#475569"/>
          <circle cx="${vw * 0.61}" cy="${mid - 21}" r="4.2" fill="url(#gl)"/>
        ` : ''}
        <rect x="${muzzleX - 10}" y="${mid - 16}" width="5" height="5" rx="1" fill="${accent}"/>
      </g>
      <line x1="${stockStart + 6}" y1="${mid - 9}" x2="${muzzleX - 14}" y2="${mid - 9}" stroke="#ffffff" stroke-opacity="0.38" stroke-width="1.3"/>
      ${[0,1,2,3].map(i => `<line x1="${stockStart + 10 + i * 5}" y1="${mid - 10}" x2="${stockStart + 8 + i * 5}" y2="${mid + 2}" stroke="#090b10" stroke-width="1.7"/>`).join('')}
      <rect x="${vw * 0.42}" y="${mid - 9}" width="${Math.min(26, vw * 0.16)}" height="6" rx="1.5" fill="#0b101b" stroke="${accent}" stroke-width="1.1"/>
      <line x1="${gripX + 2}" y1="${mid + barrelH}" x2="${gripX + 13}" y2="${mid + barrelH + 20}" stroke="${accent}" stroke-opacity="0.45" stroke-width="1.2"/>
    `);
  }

  function ammoSvg(bandCol, label, rounds) {
    return svgUri(100, 50, `
      <defs>
        <linearGradient id="bx" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#3b4252"/><stop offset="1" stop-color="#11151d"/></linearGradient>
        <linearGradient id="br" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#b45309"/><stop offset="0.5" stop-color="#fcd34d"/><stop offset="1" stop-color="#92400e"/></linearGradient>
      </defs>
      <rect x="6" y="6" width="88" height="38" rx="4" fill="url(#bx)" stroke="#090b10" stroke-width="2.2"/>
      <rect x="7.5" y="7.5" width="85" height="35" rx="3" fill="none" stroke="#94a3b8" stroke-opacity="0.45" stroke-width="1"/>
      <rect x="7" y="7" width="86" height="13" rx="2.5" fill="${bandCol}"/>
      <line x1="8" y1="20" x2="92" y2="20" stroke="#090b10" stroke-width="1.4"/>
      ${Array.from({ length: rounds }, (_, i) => {
        const x = 14 + i * ((72 / rounds) | 0);
        return `<rect x="${x}" y="25" width="7.5" height="14" rx="1.8" fill="url(#br)" stroke="#090b10" stroke-width="1"/>
                <path d="M ${x + 1},25 L ${x + 3.75},21 L ${x + 6.5},25 Z" fill="#f97316"/>`;
      }).join('')}
      <text x="50" y="16.5" text-anchor="middle" font-family="Consolas" font-size="8.5" font-weight="bold" fill="#070a10">${label}</text>
    `);
  }

  function sprayCanSvg() {
    return svgUri(50, 100, `
      <defs>
        <linearGradient id="can" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#4b5349"/><stop offset="0.38" stop-color="#d1d8c5"/><stop offset="0.72" stop-color="#8b9482"/><stop offset="1" stop-color="#343a31"/></linearGradient>
      </defs>
      <g stroke="#080a0f" stroke-width="1.8" stroke-linejoin="round">
        <rect x="13" y="21" width="24" height="71" rx="6" fill="url(#can)"/>
        <path d="M 14,22 Q 25,11 36,22 Z" fill="#cbd5e1"/>
        <rect x="20" y="7" width="10" height="8" rx="1.5" fill="#f1f5f9"/>
      </g>
      <rect x="26" y="9" width="3.5" height="3.5" rx="0.5" fill="#18181b"/>
      <rect x="14" y="40" width="22" height="26" fill="#14532d" opacity="0.95"/>
      <path d="M 23,46 h4 v5 h5 v4 h-5 v5 h-4 v-5 h-5 v-4 h5 z" fill="#4ade80" stroke="#dcfce7" stroke-width="0.6"/>
      <line x1="18" y1="24" x2="18" y2="87" stroke="#ffffff" stroke-opacity="0.32" stroke-width="1.6"/>
    `);
  }

  function grenadeSvg(col, hi, label) {
    return svgUri(50, 100, `
      <defs>
        <linearGradient id="grn" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="${col}"/><stop offset="0.38" stop-color="${hi}"/><stop offset="1" stop-color="#111318"/></linearGradient>
      </defs>
      <g stroke="#080a0f" stroke-width="1.8" stroke-linejoin="round">
        <rect x="19" y="15" width="12" height="11" rx="2" fill="#94a3b8"/>
        <circle cx="34" cy="20" r="6" fill="none" stroke="#e2e8f0" stroke-width="2.2"/>
        <path d="M 25,15 L 38,22 L 39,57 L 34,59 L 32,26 Z" fill="#cbd5e1"/>
        <rect x="11" y="26" width="28" height="59" rx="12" fill="url(#grn)"/>
      </g>
      <line x1="12" y1="40" x2="38" y2="40" stroke="#090b10" stroke-opacity="0.45" stroke-width="1.4"/>
      <line x1="12" y1="68" x2="38" y2="68" stroke="#090b10" stroke-opacity="0.45" stroke-width="1.4"/>
      <rect x="12" y="47" width="26" height="12" fill="rgba(0,0,0,0.52)"/>
      <text x="25" y="55.5" text-anchor="middle" font-family="Consolas" font-size="7.5" font-weight="bold" fill="#f8fafc">${label}</text>
    `);
  }

  function herbSvg(parts) {
    const pal = {
      G: ['#15803d', '#22c55e', '#86efac'],
      R: ['#991b1b', '#ef4444', '#fca5a5'],
      Y: ['#a16207', '#eab308', '#fef08a']
    };
    const sprigs = parts.map((p, idx) => {
      const [dark, mid, hi] = pal[p] || pal.G;
      const dx = parts.length === 1 ? 0 : (parts.length === 2 ? (idx === 0 ? -7 : 7) : (idx - 1) * 8);
      const rot = parts.length === 1 ? 0 : (idx - (parts.length - 1) * 0.5) * 14;
      return `
        <g transform="translate(${25 + dx}, 56) rotate(${rot})">
          <path d="M 0,28 Q -2,0 0,-34" fill="none" stroke="${dark}" stroke-width="2.6"/>
          <path d="M 0,-34 Q -14,-18 -8,-1 Q -4,7 0,2 Q 4,7 8,-1 Q 14,-18 0,-34 Z" fill="${mid}" stroke="#080a0f" stroke-width="1.3"/>
          <path d="M 0,-10 Q -15,3 -11,17 Q -5,23 0,16 Q 5,23 11,17 Q 15,3 0,-10 Z" fill="${mid}" stroke="#080a0f" stroke-width="1.3"/>
          <line x1="0" y1="-26" x2="0" y2="18" stroke="${hi}" stroke-width="1.1" opacity="0.75"/>
        </g>`;
    }).join('');
    return svgUri(50, 100, `
      ${sprigs}
      <rect x="16" y="75" width="18" height="9" rx="2.5" fill="#92400e" stroke="#080a0f" stroke-width="1.5"/>
      <line x1="17" y1="78" x2="33" y2="78" stroke="#fde68a" stroke-opacity="0.45" stroke-width="1"/>
    `);
  }

  function rationSvg(kind) {
    if (kind === 'koi' || kind === 'prime_koi') {
      const vw = kind === 'prime_koi' ? 300 : 150, vh = kind === 'prime_koi' ? 100 : 50;
      const c1 = kind === 'prime_koi' ? '#f59e0b' : '#38bdf8';
      const c2 = kind === 'prime_koi' ? '#fef08a' : '#bae6fd';
      return svgUri(vw, vh, `
        <defs><linearGradient id="fish" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="${c2}"/><stop offset="1" stop-color="${c1}"/></linearGradient></defs>
        <g stroke="#080a0f" stroke-width="1.8" stroke-linejoin="round"><path d="M ${vw * 0.17},${vh * 0.5} L ${vw * 0.04},${vh * 0.18} L ${vw * 0.11},${vh * 0.5} L ${vw * 0.04},${vh * 0.82} Z" fill="${c1}"/><path d="M ${vw * 0.45},${vh * 0.25} L ${vw * 0.58},${vh * 0.12} L ${vw * 0.64},${vh * 0.28} Z" fill="${c1}"/><ellipse cx="${vw * 0.56}" cy="${vh * 0.5}" rx="${vw * 0.36}" ry="${vh * 0.28}" fill="url(#fish)"/></g>
        <circle cx="${vw * 0.78}" cy="${vh * 0.42}" r="${vw * 0.055}" fill="#0f172a"/><circle cx="${vw * 0.79}" cy="${vh * 0.40}" r="${vw * 0.02}" fill="#ffffff"/>
      `);
    }
    const c1 = kind === 'gold' ? '#fef08a' : kind === 'amber' ? '#f59e0b' : '#f8fafc';
    const c2 = kind === 'gold' ? '#ca8a04' : kind === 'amber' ? '#78350f' : '#94a3b8';
    return svgUri(50, 50, `
      <defs><radialGradient id="eg" cx="35%" cy="30%"><stop offset="0" stop-color="${c1}"/><stop offset="1" stop-color="${c2}"/></radialGradient></defs>
      <ellipse cx="25" cy="26" rx="13" ry="17" fill="url(#eg)" stroke="#080a0f" stroke-width="2"/>
      <ellipse cx="21" cy="19" rx="3.5" ry="5.5" transform="rotate(-18 21 19)" fill="#ffffff" opacity="0.45"/>
    `);
  }

  const ICONS = {
    handgun:         gunSvg(3, '#cbd5e1', '#64748b', '#452b1f', '#38bdf8', 22, false, false, false),
    punisher:        gunSvg(3, '#94a3b8', '#475569', '#1e293b', '#a855f7', 22, false, false, false),
    blacktail:       gunSvg(3, '#475569', '#1e293b', '#27272a', '#f43f5e', 21, false, false, false),
    red9:            gunSvg(4, '#9ca3af', '#4b5563', '#5c2d16', '#f59e0b', 22, true,  false, false, 'revolver'),
    tmp:             gunSvg(3, '#64748b', '#334155', '#18181b', '#22d3ee', 25, false, true,  false, 'smg'),
    broken_butterfly:gunSvg(4, '#e2e8f0', '#94a3b8', '#6b3a1e', '#facc15', 20, false, false, false, 'revolver'),
    killer7:         gunSvg(4, '#d1d5db', '#6b7280', '#18181b', '#ef4444', 24, false, true,  false),
    striker:         gunSvg(5, '#71717a', '#3f3f46', '#18181b', '#fb923c', 26, false, false, true),
    mine_thrower:    gunSvg(5, '#52525b', '#27272a', '#3f6212', '#10b981', 26, true,  true,  false),
    semi_auto_rifle: gunSvg(7, '#64748b', '#334155', '#27272a', '#38bdf8', 22, true,  true,  false),
    shotgun:         gunSvg(8, '#9ca3af', '#4b5563', '#1f2937', '#f97316', 23, true,  false, true),
    auto_shotgun:    gunSvg(8, '#52525b', '#27272a', '#18181b', '#ef4444', 25, true,  true,  true),
    rifle:           gunSvg(9, '#6b7280', '#374151', '#3f2e21', '#22c55e', 20, true,  true,  false),
    handgun_ammo:    ammoSvg('#38bdf8', '9MM', 5),
    shotgun_shells:  ammoSvg('#dc2626', '12G', 4),
    tmp_ammo:        ammoSvg('#22d3ee', 'SMG', 5),
    rifle_ammo:      ammoSvg('#16a34a', '5.56', 4),
    magnum_ammo:     ammoSvg('#eab308', '.44', 3),
    first_aid:       sprayCanSvg(),
    grenade:         grenadeSvg('#166534', '#4ade80', 'FRAG'),
    flash:           grenadeSvg('#1e3a8a', '#60a5fa', 'FLSH'),
    incendiary:      grenadeSvg('#991b1b', '#f87171', 'THRM'),
    egg:             rationSvg('white'),
    brown_egg:       rationSvg('amber'),
    golden_egg:      rationSvg('gold'),
    bass:            rationSvg('koi'),
    large_bass:      rationSvg('prime_koi')
  };

  const ITEM_DICTIONARY = {
    handgun:          { name: 'Pulse Pistol',      w: 3, h: 2, category: 'unique' },
    punisher:         { name: 'Burst Sidearm',     w: 3, h: 2, category: 'unique' },
    blacktail:        { name: 'Precision Pistol',  w: 3, h: 2, category: 'unique' },
    red9:             { name: 'Heavy Revolver',    w: 4, h: 2, category: 'unique' },
    tmp:              { name: 'Tactical SMG',      w: 3, h: 2, category: 'unique' },
    broken_butterfly: { name: 'Magnum Revolver',   w: 4, h: 2, category: 'unique' },
    killer7:          { name: 'Spec-Ops Pistol',   w: 4, h: 2, category: 'unique' },
    striker:          { name: 'Combat Scattergun', w: 5, h: 2, category: 'unique' },
    mine_thrower:     { name: 'Plasma Launcher',   w: 5, h: 2, category: 'unique' },
    semi_auto_rifle:  { name: 'Marksman Carbine',  w: 7, h: 2, category: 'unique' },
    shotgun:          { name: 'Pump Breacher',     w: 8, h: 2, category: 'unique' },
    auto_shotgun:     { name: 'Auto Breacher',     w: 8, h: 2, category: 'unique' },
    rifle:            { name: 'Rail Rifle',        w: 9, h: 1, category: 'unique' },
    first_aid:        { name: 'Cryo-Med Spray',    w: 1, h: 2, category: 'stackable' },
    grenade:          { name: 'Frag Charge',       w: 1, h: 2, category: 'stackable' },
    flash:            { name: 'Flash Charge',      w: 1, h: 2, category: 'stackable' },
    incendiary:       { name: 'Thermite Charge',   w: 1, h: 2, category: 'stackable' },
    herb:             { name: 'Green Sprig',       w: 1, h: 2, category: 'herb' },
    red_herb:         { name: 'Crimson Sprig',     w: 1, h: 2, category: 'herb' },
    yellow_herb:      { name: 'Amber Sprig',       w: 1, h: 2, category: 'herb' },
    handgun_ammo:     { name: 'Pistol Cells',      w: 2, h: 1, category: 'stackable' },
    shotgun_shells:   { name: 'Scatter Shells',    w: 2, h: 1, category: 'stackable' },
    rifle_ammo:       { name: 'Rifle Cartridges',  w: 2, h: 1, category: 'stackable' },
    tmp_ammo:         { name: 'SMG Magazines',     w: 2, h: 1, category: 'stackable' },
    magnum_ammo:      { name: 'Heavy Slugs',       w: 2, h: 1, category: 'stackable' },
    egg:              { name: 'Synth Capsule',     w: 1, h: 1, category: 'stackable' },
    brown_egg:        { name: 'Amber Capsule',     w: 1, h: 1, category: 'stackable' },
    golden_egg:       { name: 'Gold Capsule',      w: 1, h: 1, category: 'stackable' },
    bass:             { name: 'Holo-Koi',          w: 3, h: 1, category: 'stackable' },
    large_bass:       { name: 'Prime Holo-Koi',    w: 6, h: 2, category: 'stackable' }
  };

  const HERB_LETTER = { herb: 'G', red_herb: 'R', yellow_herb: 'Y' };
  const VALID_HERB_COMBOS = new Set(['G','R','Y','GG','GGG','GR','GY','GGY','GRY']);
  function getHerbComponents(item) { return item.components ? [...item.components] : [HERB_LETTER[item.id]]; }
  function isHerb(item) { return item.category === 'herb'; }
  function getItemBg(item) {
    if (item.category === 'herb') return herbSvg(getHerbComponents(item));
    return ICONS[item.id] || '';
  }

  function tryHerbCombine(held, target) {
    if (!isHerb(held) || !isHerb(target)) return null;
    const merged = [...getHerbComponents(target), ...getHerbComponents(held)].sort();
    if (!VALID_HERB_COMBOS.has(merged.join(''))) return null;
    let cw = target.w, ch = target.h, rot = target.rotation || 0;
    if (target.x + cw > GRID_WIDTH || target.y + ch > GRID_HEIGHT) { cw = target.h; ch = target.w; rot = rot === 90 ? 0 : 90; }
    return {
      instanceId: `mixed_${uniqueIdCounter++}`, id: 'mixed_herb',
      name: `Compound (${merged.join('+')})`, w: cw, h: ch,
      category: 'herb', components: merged, x: target.x, y: target.y, rotation: rot
    };
  }

  function createItemInstance(id) {
    const bp = ITEM_DICTIONARY[id];
    if (!bp) return null;
    return { instanceId: `${id}_${uniqueIdCounter++}`, id, name: bp.name, w: bp.w, h: bp.h, category: bp.category, x: 0, y: 0, rotation: 0 };
  }
  function spawnItem(id, gx, gy) {
    const bp = ITEM_DICTIONARY[id];
    if (!bp || (bp.category === 'unique' && inventoryItems.some(i => i.id === id))) return;
    const item = createItemInstance(id);
    if (!item) return;
    item.x = Math.max(0, Math.min(gx, Math.max(0, GRID_WIDTH - item.w)));
    item.y = Math.max(0, Math.min(gy, Math.max(0, GRID_HEIGHT - item.h)));
    inventoryItems.push(item);
  }

  const gridContainer = document.getElementById('inventory-grid');
  const stageEl = document.getElementById('view-stage');

  function fitStageScale() {
    const totalW = GRID_WIDTH * (CELL_SIZE + GAP) + PADDING * 2 + 40;
    const totalH = GRID_HEIGHT * (CELL_SIZE + GAP) + PADDING * 2 + 90;
    const scale = Math.min(1, (window.innerWidth * 0.9) / totalW, (window.innerHeight * 0.85) / totalH);
    stageEl.style.transform = `scale(${scale.toFixed(3)})`;
  }
  window.addEventListener('resize', fitStageScale);

  function buildGrid() {
    gridContainer.querySelectorAll('.cell').forEach(c => c.remove());
    gridContainer.querySelectorAll('.inventory-item').forEach(c => c.remove());
    gridContainer.style.gridTemplateColumns = `repeat(${GRID_WIDTH}, ${CELL_SIZE}px)`;
    gridContainer.style.gridTemplateRows = `repeat(${GRID_HEIGHT}, ${CELL_SIZE}px)`;
    const hl = document.getElementById('highlighter-overlay');
    for (let y = 0; y < GRID_HEIGHT; y++) {
      for (let x = 0; x < GRID_WIDTH; x++) {
        const cell = document.createElement('div');
        cell.className = 'cell';
        cell.addEventListener('mouseenter', () => updateHighlight(x, y));
        cell.addEventListener('click', (e) => { e.stopPropagation(); handleAction(x, y); });
        cell.addEventListener('contextmenu', (e) => { e.preventDefault(); if (heldItem) rotateHeldItem(); });
        gridContainer.insertBefore(cell, hl);
      }
    }
    fitStageScale();
  }

  function applyTextureVisual(el, item, zPx, shadowDist) {
    const rot = item.rotation % 180 !== 0;
    const ow = rot ? item.h : item.w, oh = rot ? item.w : item.h;
    el.style.width = `${ow * CELL_SIZE + (ow - 1) * GAP}px`;
    el.style.height = `${oh * CELL_SIZE + (oh - 1) * GAP}px`;
    el.style.transform = `translate(-50%, -50%) translateZ(${zPx}px) rotate(${item.rotation}deg)`;
    const rad = (item.rotation * Math.PI) / 180;
    el.style.filter = `drop-shadow(${Math.round(shadowDist * Math.sin(rad))}px ${Math.round(shadowDist * Math.cos(rad))}px 5px rgba(0,0,0,0.8))`;
    const bg = getItemBg(item);
    el.style.backgroundImage = bg;
    el.textContent = (hideTextOnSkinned && bg) ? '' : item.name;
  }

  function drawInventoryFootprints() {
    document.querySelectorAll('.inventory-item').forEach(el => el.remove());
    for (const item of inventoryItems) {
      const itemEl = document.createElement('div');
      itemEl.className = 'inventory-item';
      itemEl.style.left = `${PADDING + item.x * (CELL_SIZE + GAP)}px`;
      itemEl.style.top = `${PADDING + item.y * (CELL_SIZE + GAP)}px`;
      itemEl.style.width = `${item.w * CELL_SIZE + (item.w - 1) * GAP}px`;
      itemEl.style.height = `${item.h * CELL_SIZE + (item.h - 1) * GAP}px`;
      const tex = document.createElement('div');
      tex.className = 'item-texture';
      applyTextureVisual(tex, item, 6, 8);
      itemEl.appendChild(tex);
      gridContainer.appendChild(itemEl);
    }
    document.getElementById('undo-btn').disabled = !heldItem;
  }

  function getItemAt(x, y) {
    return inventoryItems.find(i => x >= i.x && x < i.x + i.w && y >= i.y && y < i.y + i.h);
  }
  function checkPlacementStatus(item, tx, ty) {
    if (tx < 0 || ty < 0 || tx + item.w > GRID_WIDTH || ty + item.h > GRID_HEIGHT) return { valid: false, overlaps: [] };
    const overlaps = [];
    for (let hy = 0; hy < item.h; hy++) for (let hx = 0; hx < item.w; hx++) {
      const f = getItemAt(tx + hx, ty + hy);
      if (f && f.instanceId !== item.instanceId && !overlaps.some(o => o.instanceId === f.instanceId)) overlaps.push(f);
    }
    return { valid: overlaps.length <= 1, overlaps };
  }

  function updateHighlight(nx, ny) {
    const changed = nx !== currentX || ny !== currentY;
    currentX = Math.max(0, Math.min(nx, GRID_WIDTH - 1));
    currentY = Math.max(0, Math.min(ny, GRID_HEIGHT - 1));
    if (changed) (heldItem ? SFX.moveHeld : SFX.move)();
    const overlay = document.getElementById('highlighter-overlay');
    const edgeBtn = document.getElementById('edge-rotate-btn');
    overlay.className = '';
    const oldTex = overlay.querySelector('.item-texture');
    if (oldTex) oldTex.remove();
    let tx = currentX, ty = currentY, tw = 1, th = 1;
    if (heldItem) {
      edgeBtn.classList.add('visible');
      tw = heldItem.w; th = heldItem.h;
      tx = Math.max(0, Math.min(currentX - grabOffsetX, GRID_WIDTH - tw));
      ty = Math.max(0, Math.min(currentY - grabOffsetY, GRID_HEIGHT - th));
      const status = checkPlacementStatus(heldItem, tx, ty);
      overlay.classList.add(status.valid ? 'hl-holding' : 'hl-invalid');
      const tex = document.createElement('div');
      tex.className = 'item-texture';
      applyTextureVisual(tex, heldItem, 20, 16);
      overlay.appendChild(tex);
    } else {
      edgeBtn.classList.remove('visible');
      const hovered = getItemAt(currentX, currentY);
      if (hovered) { tx = hovered.x; ty = hovered.y; tw = hovered.w; th = hovered.h; overlay.classList.add('hl-item'); }
      else overlay.classList.add('hl-empty');
    }
    overlay.style.left = `${PADDING + tx * (CELL_SIZE + GAP)}px`;
    overlay.style.top = `${PADDING + ty * (CELL_SIZE + GAP)}px`;
    overlay.style.width = `${tw * CELL_SIZE + (tw - 1) * GAP}px`;
    overlay.style.height = `${th * CELL_SIZE + (th - 1) * GAP}px`;
    document.getElementById('undo-btn').disabled = !heldItem;
  }

  function handleAction(ax, ay) {
    if (heldItem) {
      const px = Math.max(0, Math.min(currentX - grabOffsetX, GRID_WIDTH - heldItem.w));
      const py = Math.max(0, Math.min(currentY - grabOffsetY, GRID_HEIGHT - heldItem.h));
      const st = checkPlacementStatus(heldItem, px, py);
      if (!st.valid) { SFX.fail(); return; }
      if (st.overlaps.length === 1 && isHerb(heldItem) && isHerb(st.overlaps[0])) {
        const comb = tryHerbCombine(heldItem, st.overlaps[0]);
        if (comb) {
          inventoryItems = inventoryItems.filter(i => i.instanceId !== st.overlaps[0].instanceId);
          inventoryItems.push(comb); heldItem = null; heldItemOrigin = null;
          SFX.combine(); drawInventoryFootprints(); updateHighlight(ax, ay); return;
        }
      }
      if (st.overlaps.length === 0) {
        heldItem.x = px; heldItem.y = py; inventoryItems.push(heldItem);
        heldItem = null; heldItemOrigin = null; SFX.place();
      } else {
        const swap = st.overlaps[0];
        const displacedOrigin = { x: swap.x, y: swap.y, w: swap.w, h: swap.h, rotation: swap.rotation };
        inventoryItems = inventoryItems.filter(i => i.instanceId !== swap.instanceId);
        const justPlaced = heldItem; justPlaced.x = px; justPlaced.y = py;
        inventoryItems.push(justPlaced);
        heldItemOrigin = { isSwap: true, placedItem: justPlaced, displacedOrigin, prevOrigin: heldItemOrigin };
        heldItem = swap;
        grabOffsetX = Math.max(0, Math.min(ax - heldItem.x, heldItem.w - 1));
        grabOffsetY = Math.max(0, Math.min(ay - heldItem.y, heldItem.h - 1));
        SFX.place();
      }
    } else {
      const pick = getItemAt(ax, ay);
      if (pick) {
        heldItem = pick;
        heldItemOrigin = { x: pick.x, y: pick.y, w: pick.w, h: pick.h, rotation: pick.rotation };
        grabOffsetX = ax - pick.x; grabOffsetY = ay - pick.y;
        inventoryItems = inventoryItems.filter(i => i.instanceId !== pick.instanceId);
        SFX.pick();
      }
    }
    drawInventoryFootprints(); updateHighlight(ax, ay);
  }

  function rotateHeldItem() {
    if (!heldItem) return;
    SFX.rotate();
    const tw = heldItem.w; heldItem.w = heldItem.h; heldItem.h = tw;
    heldItem.rotation = (heldItem.rotation + 90) % 360;
    grabOffsetX = Math.floor((heldItem.w - 1) / 2);
    grabOffsetY = Math.floor((heldItem.h - 1) / 2);
    updateHighlight(currentX, currentY);
  }

  function cancelHeldItem() {
    if (!heldItem || !heldItemOrigin) return;
    if (heldItemOrigin.isSwap) {
      const { placedItem, displacedOrigin, prevOrigin } = heldItemOrigin;
      Object.assign(heldItem, displacedOrigin);
      inventoryItems.push(heldItem);
      inventoryItems = inventoryItems.filter(i => i.instanceId !== placedItem.instanceId);
      heldItem = placedItem; heldItemOrigin = prevOrigin || null;
    } else {
      Object.assign(heldItem, heldItemOrigin);
      inventoryItems.push(heldItem);
      heldItem = null; heldItemOrigin = null;
    }
    SFX.place(); drawInventoryFootprints(); updateHighlight(currentX, currentY);
  }

  function scatterItemsToGrid(items) {
    const sorted = [...items].sort((a, b) => (b.w * b.h) - (a.w * a.h));
    const placed = [];
    const clear = (tx, ty, tw, th) => tx + tw <= GRID_WIDTH && ty + th <= GRID_HEIGHT &&
      !placed.some(i => tx < i.x + i.w && tx + tw > i.x && ty < i.y + i.h && ty + th > i.y);
    for (const item of sorted) {
      if (Math.random() < 0.5 && item.w !== item.h) { const t = item.w; item.w = item.h; item.h = t; item.rotation = 90; }
      const coords = [];
      for (let y = 0; y < GRID_HEIGHT; y++) for (let x = 0; x < GRID_WIDTH; x++) coords.push([x, y]);
      for (let i = coords.length - 1; i > 0; i--) { const j = (Math.random() * (i + 1)) | 0; [coords[i], coords[j]] = [coords[j], coords[i]]; }
      for (const [x, y] of coords) {
        if (clear(x, y, item.w, item.h)) { item.x = x; item.y = y; placed.push(item); break; }
        if (item.w !== item.h && clear(x, y, item.h, item.w)) {
          const t = item.w; item.w = item.h; item.h = t; item.rotation = item.rotation === 90 ? 0 : 90;
          item.x = x; item.y = y; placed.push(item); break;
        }
      }
    }
    return placed;
  }

  function updateReshuffleBtn() {
    const btn = document.getElementById('reshuffle-btn');
    const rem = MAX_RESHUFFLES - reshuffleCount;
    btn.setAttribute('data-tooltip', rem > 0 ? `Reshuffle (${rem} left)` : 'No reshuffles left');
    btn.disabled = rem <= 0;
  }

  function triggerRandomSpawn() {
    heldItem = null; heldItemOrigin = null; reshuffleCount = 0; updateReshuffleBtn();
    const ratio = (GRID_WIDTH * GRID_HEIGHT) / 120;
    const base = BASE_DENSITY[currentDensity], fl = DENSITY_FLOOR[currentDensity];
    const min = Math.max(fl.min, Math.round(base.min * ratio));
    const max = Math.max(fl.max, Math.round(base.max * ratio));
    const budget = Math.round((min + Math.floor(Math.random() * (max - min + 1))) * 1.6);
    const gunBudget = Math.max(1, Math.round(budget * (0.12 + Math.random() * 0.08)));
    const validIds = Object.keys(ITEM_DICTIONARY).filter(id => {
      const b = ITEM_DICTIONARY[id];
      return (b.w <= GRID_WIDTH && b.h <= GRID_HEIGHT) || (b.h <= GRID_WIDTH && b.w <= GRID_HEIGHT);
    });
    const guns = validIds.filter(id => ITEM_DICTIONARY[id].category === 'unique').sort(() => Math.random() - 0.5);
    const pool = [createItemInstance('handgun')];
    for (let i = 0; i < guns.length && pool.length < gunBudget; i++) if (guns[i] !== 'handgun') pool.push(createItemInstance(guns[i]));
    const stackPool = validIds.filter(id => ITEM_DICTIONARY[id].category !== 'unique' && (foodEnabled || !['egg','brown_egg','golden_egg','bass','large_bass'].includes(id)));
    while (pool.length < budget && stackPool.length > 0) {
      const id = stackPool[(Math.random() * stackPool.length) | 0];
      pool.push(createItemInstance(id));
    }
    inventoryItems = scatterItemsToGrid(pool.filter(Boolean));
    drawInventoryFootprints(); updateHighlight(currentX, currentY);
  }

  function setCaseSize(size, animate = true) {
    const t = CASE_SIZES[size]; if (!t) return;
    const apply = () => {
      if (heldItem) {
        if (heldItemOrigin && !heldItemOrigin.isSwap) {
          Object.assign(heldItem, heldItemOrigin);
          inventoryItems.push(heldItem);
        } else if (checkPlacementStatus(heldItem, heldItem.x, heldItem.y).overlaps.length === 0) {
          inventoryItems.push(heldItem);
        } else {
          inventoryItems = scatterItemsToGrid([...inventoryItems, heldItem]);
        }
        heldItem = null; heldItemOrigin = null;
      }
      currentCaseSize = size; GRID_WIDTH = t.w; GRID_HEIGHT = t.h;
      document.querySelectorAll('.size-btn').forEach(b => b.classList.remove('active'));
      const btn = document.getElementById(`size-${size}`); if (btn) btn.classList.add('active');
      if (size !== 'custom') {
        customCase = { w: t.w, h: t.h };
        document.getElementById('width-slider').value = t.w; document.getElementById('height-slider').value = t.h;
        document.getElementById('width-value').textContent = t.w; document.getElementById('height-value').textContent = t.h;
        document.getElementById('capacity-value').textContent = t.w * t.h;
        document.getElementById('size-display').textContent = `${t.w} × ${t.h}`;
      }
      inventoryItems = inventoryItems.filter(it => it.x + it.w <= GRID_WIDTH && it.y + it.h <= GRID_HEIGHT);
      currentX = Math.min(currentX, GRID_WIDTH - 1); currentY = Math.min(currentY, GRID_HEIGHT - 1);
      buildGrid(); drawInventoryFootprints(); updateHighlight(currentX, currentY);
    };
    if (!animate) { apply(); return; }
    stageEl.classList.remove('anim-in'); stageEl.classList.add('anim-out');
    stageEl.addEventListener('animationend', function outEnd() {
      stageEl.removeEventListener('animationend', outEnd); stageEl.classList.remove('anim-out');
      apply(); stageEl.classList.add('anim-in');
      stageEl.addEventListener('animationend', function inEnd() {
        stageEl.removeEventListener('animationend', inEnd); stageEl.classList.remove('anim-in');
      }, { once: true });
    }, { once: true });
  }

  document.getElementById('undo-btn').onclick = cancelHeldItem;
  document.getElementById('edge-rotate-btn').onclick = (e) => { e.stopPropagation(); rotateHeldItem(); };
  document.getElementById('reshuffle-btn').onclick = () => {
    if (reshuffleCount >= MAX_RESHUFFLES) return;
    if (heldItem) { inventoryItems.push(heldItem); heldItem = null; heldItemOrigin = null; }
    inventoryItems = scatterItemsToGrid(inventoryItems.map(i => ({ ...i, w: ITEM_DICTIONARY[i.id]?.w || i.w, h: ITEM_DICTIONARY[i.id]?.h || i.h, rotation: 0 })));
    reshuffleCount++; updateReshuffleBtn(); SFX.rotate(); drawInventoryFootprints(); updateHighlight(currentX, currentY);
  };
  document.getElementById('random-btn').onclick = () => { SFX.pick(); triggerRandomSpawn(); };
  document.getElementById('cog-btn').onclick = (e) => {
    e.stopPropagation(); SFX.pick();
    const p = document.getElementById('settings-panel');
    p.style.display = p.style.display === 'block' ? 'none' : 'block';
  };
  document.addEventListener('click', (e) => {
    const p = document.getElementById('settings-panel');
    if (p.style.display === 'block' && !p.contains(e.target) && e.target.id !== 'cog-btn') p.style.display = 'none';
  });
  ['standard','hardcore','professional'].forEach(lvl => {
    document.getElementById(`density-${lvl}`).onclick = () => {
      currentDensity = lvl; SFX.pick();
      document.querySelectorAll('.density-btn').forEach(b => b.classList.remove('active'));
      document.getElementById(`density-${lvl}`).classList.add('active');
    };
  });
  ['s','m','l','xl'].forEach(sz => {
    document.getElementById(`size-${sz}`).onclick = () => { SFX.place(); setCaseSize(sz, true); };
  });
  const onCustomSlide = () => {
    const w = parseInt(document.getElementById('width-slider').value, 10);
    const h = parseInt(document.getElementById('height-slider').value, 10);
    customCase = { w, h }; CASE_SIZES.custom = { w, h };
    document.getElementById('width-value').textContent = w; document.getElementById('height-value').textContent = h;
    document.getElementById('capacity-value').textContent = w * h;
    document.getElementById('size-display').textContent = `${w} × ${h}`;
    SFX.moveHeld(); setCaseSize('custom', false);
  };
  document.getElementById('width-slider').oninput = onCustomSlide;
  document.getElementById('height-slider').oninput = onCustomSlide;
  document.getElementById('toggle-hide-text').onchange = (e) => { hideTextOnSkinned = e.target.checked; drawInventoryFootprints(); updateHighlight(currentX, currentY); };
  document.getElementById('toggle-food').onchange = (e) => { foodEnabled = e.target.checked; };
  document.getElementById('info-btn').onclick = () => {
    SFX.pick();
    document.getElementById('info-modal').style.display = 'block';
    document.getElementById('info-overlay').style.display = 'block';
  };
  const closeModal = () => {
    document.getElementById('info-modal').style.display = 'none';
    document.getElementById('info-overlay').style.display = 'none';
  };
  document.getElementById('info-overlay').onclick = closeModal;
  document.getElementById('info-close-btn').onclick = closeModal;
  document.getElementById('volume-slider').oninput = (e) => setMusicVolume(e.target.value);
  document.getElementById('music-container').onclick = (e) => {
    if (e.target.id === 'volume-slider') return;
    const s = document.getElementById('volume-slider');
    const nv = parseFloat(s.value) > 0 ? 0 : 0.4;
    s.value = nv; setMusicVolume(nv);
  };

  window.addEventListener('contextmenu', e => { if (heldItem) { e.preventDefault(); rotateHeldItem(); } });
  window.addEventListener('wheel', e => { if (heldItem) { e.preventDefault(); rotateHeldItem(); } }, { passive: false });
  window.addEventListener('keydown', e => {
    const k = e.key.toLowerCase();
    if (k === 'arrowup' || k === 'w') { e.preventDefault(); updateHighlight(currentX, currentY - 1); }
    else if (k === 'arrowdown' || k === 's') { e.preventDefault(); updateHighlight(currentX, currentY + 1); }
    else if (k === 'arrowleft' || k === 'a') { e.preventDefault(); updateHighlight(currentX - 1, currentY); }
    else if (k === 'arrowright' || k === 'd') { e.preventDefault(); updateHighlight(currentX + 1, currentY); }
    else if (k === ' ') { e.preventDefault(); handleAction(currentX, currentY); }
    else if (k === 'r') { e.preventDefault(); rotateHeldItem(); }
    else if (k === 'escape') { e.preventDefault(); cancelHeldItem(); }
  });

  buildGrid();
  spawnItem('herb', 3, 0);
  spawnItem('red_herb', 4, 0);
  spawnItem('yellow_herb', 5, 0);
  spawnItem('handgun_ammo', 7, 0);
  spawnItem('grenade', 9, 0);
  spawnItem('flash', 0, 1);
  spawnItem('first_aid', 1, 1);
  spawnItem('first_aid', 2, 1);
  spawnItem('shotgun_shells', 7, 1);
  spawnItem('handgun', 4, 2);
  spawnItem('shotgun', 0, 4);
  spawnItem('first_aid', 9, 4);
  drawInventoryFootprints();
  updateHighlight(0, 0);
})();

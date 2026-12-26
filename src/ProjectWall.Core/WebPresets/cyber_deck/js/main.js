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

  function gunSvg(len, slideTop, slideBot, gripCol, accent, barrelH, stock, scope, pump) {
    const vw = len * 50, vh = 100;
    const mid = 40;
    const stockStart = stock ? 10 : 28;
    const muzzleX = vw - 10;
    const gripX = stock ? Math.round(vw * 0.30) : Math.round(vw * 0.22);
    const frameEnd = muzzleX - (len >= 6 ? 34 : 10);

    return svgUri(vw, vh, `
      <defs>
        <linearGradient id="sl" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0" stop-color="${slideTop}"/>
          <stop offset="0.45" stop-color="${slideBot}"/>
          <stop offset="1" stop-color="#14161b"/>
        </linearGradient>
        <linearGradient id="gr" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stop-color="${gripCol}"/>
          <stop offset="1" stop-color="#121318"/>
        </linearGradient>
      </defs>
      ${stock ? `
        <path d="M 8,${mid - 4} L 54,${mid - 8} L 54,${mid + 12} L 22,${mid + 24} Q 10,${mid + 26} 8,${mid + 14} Z"
              fill="url(#gr)" stroke="#475569" stroke-width="1.6"/>
        <rect x="8" y="${mid - 3}" width="6" height="22" rx="2" fill="#0f1115"/>
      ` : ''}
      <!-- Trigger guard & grip -->
      <path d="M ${gripX},${mid + barrelH - 7} L ${gripX + 20},${mid + barrelH - 7} L ${gripX + 14},${mid + barrelH + 26} L ${gripX - 6},${mid + barrelH + 25} Z"
            fill="url(#gr)" stroke="#52525b" stroke-width="1.6"/>
      <path d="M ${gripX + 18},${mid + barrelH - 6} Q ${gripX + 34},${mid + barrelH + 10} ${gripX + 18},${mid + barrelH + 10}"
            fill="none" stroke="#64748b" stroke-width="2.2"/>
      <!-- Lower frame / under-barrel -->
      <rect x="${stockStart + 8}" y="${mid + 3}" width="${frameEnd - stockStart - 8}" height="${Math.max(9, barrelH * 0.55)}" rx="3"
            fill="#1f232b" stroke="#3f4451" stroke-width="1.5"/>
      ${pump ? `
        <rect x="${vw * 0.48}" y="${mid + 4}" width="${vw * 0.25}" height="13" rx="3" fill="#18191e" stroke="#4b5563" stroke-width="1.6"/>
        ${[0,1,2,3,4].map(i => `<line x1="${vw * 0.50 + i * 10}" y1="${mid + 5}" x2="${vw * 0.50 + i * 10}" y2="${mid + 16}" stroke="#334155" stroke-width="2"/>`).join('')}
      ` : ''}
      <!-- Upper slide / barrel -->
      <rect x="${stockStart}" y="${mid - 11}" width="${muzzleX - stockStart}" height="${barrelH * 0.72}" rx="3.5"
            fill="url(#sl)" stroke="#94a3b8" stroke-width="1.4"/>
      <line x1="${stockStart + 6}" y1="${mid - 8}" x2="${muzzleX - 10}" y2="${mid - 8}" stroke="#ffffff" stroke-opacity="0.32" stroke-width="1.2"/>
      <!-- Slide serrations -->
      ${[0,1,2,3].map(i => `<line x1="${stockStart + 10 + i * 5}" y1="${mid - 9}" x2="${stockStart + 8 + i * 5}" y2="${mid + 2}" stroke="#111318" stroke-width="1.6"/>`).join('')}
      <!-- Ejection port & accent -->
      <rect x="${vw * 0.42}" y="${mid - 9}" width="${Math.min(26, vw * 0.16)}" height="6" rx="1.5" fill="#0f172a" stroke="${accent}" stroke-width="1"/>
      ${scope ? `
        <rect x="${vw * 0.34}" y="${mid - 25}" width="${vw * 0.28}" height="11" rx="3" fill="#181b22" stroke="#94a3b8" stroke-width="1.5"/>
        <rect x="${vw * 0.39}" y="${mid - 14}" width="5" height="4" fill="#475569"/>
        <rect x="${vw * 0.54}" y="${mid - 14}" width="5" height="4" fill="#475569"/>
        <circle cx="${vw * 0.62}" cy="${mid - 19.5}" r="3.5" fill="${accent}" opacity="0.85"/>
      ` : ''}
      <!-- Front sight -->
      <rect x="${muzzleX - 9}" y="${mid - 15}" width="5" height="5" rx="1" fill="${accent}"/>
    `);
  }

  function ammoSvg(bandCol, label, rounds) {
    return svgUri(100, 50, `
      <defs><linearGradient id="bx" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#334155"/><stop offset="1" stop-color="#111827"/></linearGradient></defs>
      <rect x="6" y="6" width="88" height="38" rx="4" fill="url(#bx)" stroke="#64748b" stroke-width="2"/>
      <rect x="6" y="6" width="88" height="13" rx="2" fill="${bandCol}"/>
      ${Array.from({ length: rounds }, (_, i) => {
        const x = 14 + i * ((72 / rounds) | 0);
        return `<rect x="${x}" y="25" width="7" height="14" rx="2" fill="#d97706" stroke="#fde68a" stroke-width="0.8"/>
                <rect x="${x + 1}" y="22" width="5" height="4" rx="2" fill="#f59e0b"/>`;
      }).join('')}
      <text x="50" y="15.5" text-anchor="middle" font-family="Consolas" font-size="8.5" font-weight="bold" fill="#090d16">${label}</text>
    `);
  }

  function sprayCanSvg() {
    return svgUri(50, 100, `
      <defs><linearGradient id="can" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#6b7265"/><stop offset="0.45" stop-color="#b6bca9"/><stop offset="1" stop-color="#484d42"/></linearGradient></defs>
      <rect x="13" y="20" width="24" height="72" rx="6" fill="url(#can)" stroke="#9ca3af" stroke-width="1.4"/>
      <path d="M 15,20 Q 25,11 35,20 Z" fill="#9ca3af"/>
      <rect x="20" y="7" width="10" height="7" rx="1.5" fill="#e5e7eb"/>
      <rect x="26" y="9" width="3" height="3" fill="#18181b"/>
      <rect x="13" y="42" width="24" height="22" fill="#1b4332" opacity="0.92"/>
      <path d="M 23,47 h4 v4 h4 v4 h-4 v4 h-4 v-4 h-4 v-4 h4 z" fill="#4ade80"/>
    `);
  }

  function grenadeSvg(col, hi, label) {
    return svgUri(50, 100, `
      <defs><linearGradient id="grn" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="${col}"/><stop offset="0.4" stop-color="${hi}"/><stop offset="1" stop-color="#18181b"/></linearGradient></defs>
      <rect x="19" y="16" width="12" height="10" rx="2" fill="#94a3b8"/>
      <circle cx="34" cy="21" r="6" fill="none" stroke="#e2e8f0" stroke-width="2"/>
      <path d="M 25,16 L 37,22 L 38,56 L 34,58 L 32,26 Z" fill="#cbd5e1" stroke="#475569" stroke-width="1"/>
      <rect x="11" y="26" width="28" height="58" rx="12" fill="url(#grn)" stroke="#64748b" stroke-width="1.5"/>
      <rect x="11" y="46" width="28" height="10" fill="rgba(0,0,0,0.4)"/>
      <text x="25" y="54" text-anchor="middle" font-family="Consolas" font-size="7.5" font-weight="bold" fill="#f8fafc">${label}</text>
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
          <path d="M 0,-34 Q -13,-18 -8,-2 Q -4,6 0,2 Q 4,6 8,-2 Q 13,-18 0,-34 Z" fill="${mid}" stroke="${hi}" stroke-width="0.9"/>
          <path d="M 0,-10 Q -15,2 -11,16 Q -5,22 0,15 Q 5,22 11,16 Q 15,2 0,-10 Z" fill="${mid}" stroke="${hi}" stroke-width="0.9"/>
          <line x1="0" y1="-26" x2="0" y2="18" stroke="${hi}" stroke-width="0.9" opacity="0.65"/>
        </g>`;
    }).join('');
    return svgUri(50, 100, `
      ${sprigs}
      <rect x="17" y="76" width="16" height="8" rx="2" fill="#78716c" stroke="#d6d3d1" stroke-width="1"/>
    `);
  }

  function rationSvg(kind) {
    if (kind === 'koi' || kind === 'prime_koi') {
      const vw = kind === 'prime_koi' ? 300 : 150, vh = kind === 'prime_koi' ? 100 : 50;
      const c1 = kind === 'prime_koi' ? '#f59e0b' : '#38bdf8';
      const c2 = kind === 'prime_koi' ? '#fef08a' : '#bae6fd';
      return svgUri(vw, vh, `
        <defs><linearGradient id="fish" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="${c2}"/><stop offset="1" stop-color="${c1}"/></linearGradient></defs>
        <path d="M ${vw * 0.16},${vh * 0.5} L ${vw * 0.05},${vh * 0.20} L ${vw * 0.10},${vh * 0.5} L ${vw * 0.05},${vh * 0.80} Z" fill="${c1}" opacity="0.88"/>
        <ellipse cx="${vw * 0.55}" cy="${vh * 0.5}" rx="${vw * 0.36}" ry="${vh * 0.28}" fill="url(#fish)" stroke="#e2e8f0" stroke-width="1.5"/>
        <circle cx="${vw * 0.78}" cy="${vh * 0.42}" r="${vh * 0.06}" fill="#0f172a"/>
      `);
    }
    const c1 = kind === 'gold' ? '#fef08a' : kind === 'amber' ? '#f59e0b' : '#f8fafc';
    const c2 = kind === 'gold' ? '#ca8a04' : kind === 'amber' ? '#78350f' : '#94a3b8';
    return svgUri(50, 50, `
      <defs><radialGradient id="eg" cx="35%" cy="30%"><stop offset="0" stop-color="${c1}"/><stop offset="1" stop-color="${c2}"/></radialGradient></defs>
      <ellipse cx="25" cy="26" rx="13" ry="17" fill="url(#eg)" stroke="#1e293b" stroke-width="1.5"/>
    `);
  }

  const ICONS = {
    handgun:         gunSvg(3, '#cbd5e1', '#64748b', '#452b1f', '#38bdf8', 22, false, false, false),
    punisher:        gunSvg(3, '#94a3b8', '#475569', '#1e293b', '#a855f7', 22, false, false, false),
    blacktail:       gunSvg(3, '#475569', '#1e293b', '#27272a', '#f43f5e', 21, false, false, false),
    red9:            gunSvg(4, '#9ca3af', '#4b5563', '#5c2d16', '#f59e0b', 22, true,  false, false),
    tmp:             gunSvg(3, '#64748b', '#334155', '#18181b', '#22d3ee', 25, false, true,  false),
    broken_butterfly:gunSvg(4, '#e2e8f0', '#94a3b8', '#6b3a1e', '#facc15', 20, false, false, false),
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

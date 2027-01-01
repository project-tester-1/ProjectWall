(() => {
  'use strict';
  const c = document.getElementById('c');
  const ctx = c.getContext('2d');

  const LOOKS = {
    obsidian: {
      label: 'LOOK: OBSIDIAN',
      bg0: '#1c1829', bg1: '#100d18', mat: 'rgba(250, 204, 21, 0.14)',
      faceTop: '#232838', faceFallen: '#1a1f2d', bevel: '#0b0e15', rim: '#facc15',
      divider: '#d97706', standEdge: 'rgba(253, 224, 71, 0.65)',
      pips: ['#facc15', '#38bdf8', '#facc15', '#34d399', '#fb7185', '#facc15', '#38bdf8']
    },
    ivory: {
      label: 'LOOK: ROYAL IVORY',
      bg0: '#271e1b', bg1: '#130e0c', mat: 'rgba(217, 119, 6, 0.18)',
      faceTop: '#faf7ee', faceFallen: '#f1ece0', bevel: '#bdb39b', rim: '#78716c',
      divider: '#44403c', standEdge: 'rgba(255, 255, 255, 0.72)',
      pips: ['#1f2937', '#dc2626', '#2563eb', '#16a34a', '#d97706', '#7c3aed', '#0891b2']
    },
    cyber: {
      label: 'LOOK: NEON CYBER',
      bg0: '#0d1b2a', bg1: '#050b14', mat: 'rgba(34, 211, 238, 0.18)',
      faceTop: '#0f172a', faceFallen: '#131d33', bevel: '#020617', rim: '#22d3ee',
      divider: '#ec4899', standEdge: 'rgba(34, 211, 238, 0.75)',
      pips: ['#22d3ee', '#f472b6', '#22d3ee', '#a3e635', '#facc15', '#f472b6', '#22d3ee']
    }
  };
  const LOOK_ORDER = ['obsidian', 'ivory', 'cyber'];

  let lookKey = 'obsidian';
  try {
    const savedLook = localStorage.getItem('pw_domino_look');
    if (savedLook && LOOKS[savedLook]) lookKey = savedLook;
  } catch {}

  let W = 1, H = 1, dpr = 1;
  let bgCanvas = document.createElement('canvas');
  let pattern = 'serpentine';
  let autoLoop = false;
  let muted = false;
  let speedScale = 1.0;
  let intensityScale = 1.0;
  let cursorReactive = true;

  let audioCtx = null;
  let lastClackAt = 0;
  function unlockAudio() {
    try {
      if (!audioCtx) {
        const AC = window.AudioContext || window.webkitAudioContext;
        if (AC) audioCtx = new AC();
      }
      if (audioCtx && audioCtx.state === 'suspended') audioCtx.resume().catch(() => {});
    } catch {}
  }

  function playClack(pitchScale = 1.0) {
    if (muted || !audioCtx || audioCtx.state !== 'running') return;
    const nowMs = performance.now();
    if (nowMs - lastClackAt < 22) return;
    lastClackAt = nowMs;
    try {
      const now = audioCtx.currentTime;
      const osc = audioCtx.createOscillator();
      const g = audioCtx.createGain();
      osc.type = 'triangle';
      const base = (440 + Math.random() * 120) * pitchScale;
      osc.frequency.setValueAtTime(base, now);
      osc.frequency.exponentialRampToValueAtTime(140, now + 0.038);
      g.gain.setValueAtTime(0.065 * Math.min(1.3, intensityScale), now);
      g.gain.exponentialRampToValueAtTime(0.001, now + 0.04);
      osc.connect(g);
      g.connect(audioCtx.destination);
      osc.start(now);
      osc.stop(now + 0.042);
    } catch {}
  }

  let chains = []; // Array of arrays of dominos (supports multi-branch / fork!)
  let customStrokes = []; // Array of point arrays for custom arrangement
  try {
    const rawCustom = localStorage.getItem('pw_domino_custom');
    if (rawCustom) {
      const parsed = JSON.parse(rawCustom);
      if (Array.isArray(parsed)) customStrokes = parsed;
    }
  } catch {}
  let activeStroke = null;
  let autoTimer = 0.7;
  let phase = 'ready';
  let fallenCount = 0;
  let totalCount = 0;

  const fallenEl = document.getElementById('fallenVal');
  const totalEl = document.getElementById('totalVal');
  const autoBtn = document.getElementById('autoBtn');
  const muteBtn = document.getElementById('muteBtn');
  const lookBtn = document.getElementById('lookBtn');
  const customBar = document.getElementById('customBar');
  const patternBtns = Array.from(document.querySelectorAll('.seg-btn'));

  function saveCustom() {
    try { localStorage.setItem('pw_domino_custom', JSON.stringify(customStrokes)); } catch {}
  }

  function buildBackground() {
    bgCanvas.width = Math.max(1, Math.round(W));
    bgCanvas.height = Math.max(1, Math.round(H));
    const bctx = bgCanvas.getContext('2d');
    const theme = LOOKS[lookKey];

    const grad = bctx.createRadialGradient(W * 0.5, H * 0.5, Math.min(W, H) * 0.1, W * 0.5, H * 0.5, Math.max(W, H) * 0.8);
    grad.addColorStop(0, theme.bg0);
    grad.addColorStop(1, theme.bg1);
    bctx.fillStyle = grad;
    bctx.fillRect(0, 0, W, H);

    // Subtle tabletop border mat
    bctx.strokeStyle = theme.mat;
    bctx.lineWidth = 1.5;
    bctx.beginPath();
    bctx.roundRect(26, 56, W - 52, H - 82, 18);
    bctx.stroke();

    // Faint studio grid dots
    bctx.fillStyle = 'rgba(255, 255, 255, 0.035)';
    const step = 42;
    for (let y = 76; y < H - 40; y += step) {
      for (let x = 48; x < W - 40; x += step) {
        bctx.fillRect(x, y, 1.5, 1.5);
      }
    }
  }

  function tileMetrics() {
    const base = Math.max(24, Math.min(34, Math.round(Math.min(W, H) * 0.036)));
    return {
      tileW: base,
      standLen: Math.round(base * 0.44),
      flatLen: Math.round(base * 1.85),
      spacing: Math.round(base * 1.08)
    };
  }

  function resize() {
    dpr = Math.min(1.25, window.devicePixelRatio || 1);
    W = Math.max(320, window.innerWidth);
    H = Math.max(240, window.innerHeight);
    c.width = Math.max(1, Math.round(W * dpr));
    c.height = Math.max(1, Math.round(H * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    buildBackground();
    rebuildTrack();
  }

  function samplePolyline(points, spacing) {
    if (points.length < 2) return [];
    const out = [{ x: points[0].x, y: points[0].y }];
    let acc = 0;
    let prev = points[0];
    for (let i = 1; i < points.length; i++) {
      const cur = points[i];
      const dx = cur.x - prev.x, dy = cur.y - prev.y;
      const segLen = Math.hypot(dx, dy);
      if (segLen < 0.001) continue;
      let dist = spacing - acc;
      while (dist <= segLen) {
        const t = dist / segLen;
        out.push({ x: prev.x + dx * t, y: prev.y + dy * t });
        dist += spacing;
      }
      acc = segLen - (dist - spacing);
      prev = cur;
    }
    return out;
  }

  function generateSerpentinePoints() {
    const marginX = Math.max(90, W * 0.12);
    const topY = Math.max(96, H * 0.16);
    const botY = H - Math.max(72, H * 0.13);
    const usableW = W - marginX * 2;
    const lanes = Math.max(4, Math.min(8, Math.floor(usableW / 145) * 2));
    const laneStep = usableW / (lanes - 1);
    const pts = [];

    for (let i = 0; i < lanes; i++) {
      const x = marginX + i * laneStep;
      const goingDown = (i % 2) === 0;
      const yStart = goingDown ? topY : botY;
      const yEnd = goingDown ? botY : topY;
      const r = laneStep * 0.5;
      const straightStart = goingDown ? yStart + r * 0.55 : yStart - r * 0.55;
      const straightEnd = goingDown ? yEnd - r * 0.55 : yEnd + r * 0.55;

      if (i === 0) pts.push({ x, y: yStart });
      for (let s = 1; s <= 14; s++) {
        const t = s / 14;
        pts.push({ x, y: straightStart + (straightEnd - straightStart) * t });
      }
      if (i < lanes - 1) {
        const cx = x + r;
        const cy = straightEnd;
        for (let a = 1; a <= 12; a++) {
          const t = a / 12;
          const ang = goingDown ? (Math.PI - t * Math.PI) : (Math.PI + t * Math.PI);
          pts.push({ x: cx + Math.cos(ang) * r, y: cy + Math.sin(ang) * r * 0.85 });
        }
      }
    }
    return [pts];
  }

  function generateSpiralPoints() {
    const pts = [];
    const cx = W * 0.5, cy = H * 0.52;
    const maxR = Math.min(W * 0.40, H * 0.38);
    const minR = 54;
    const turns = 3.2;
    for (let i = 0; i <= 240; i++) {
      const t = i / 240;
      const r = maxR - (maxR - minR) * t;
      const ang = t * Math.PI * 2 * turns;
      pts.push({ x: cx + Math.cos(ang) * r * 1.15, y: cy + Math.sin(ang) * r * 0.90 });
    }
    return [pts];
  }

  function generateRingPoints() {
    const pts = [];
    const cx = W * 0.5, cy = H * 0.52;
    const rx = W * 0.34, ry = H * 0.32;
    const count = 90;
    for (let i = 0; i <= count; i++) {
      const a = (i / count) * Math.PI * 1.92 - Math.PI * 0.5;
      const mod = 1 + 0.14 * Math.cos(a * 4);
      pts.push({ x: cx + Math.cos(a) * rx * mod, y: cy + Math.sin(a) * ry * mod });
    }
    return [pts];
  }

  function generateForkPoints() {
    const cx = W * 0.22, cy = H * 0.52;
    const splitX = W * 0.44;
    const endX = W * 0.84;

    const trunk = [];
    for (let i = 0; i <= 24; i++) {
      const t = i / 24;
      trunk.push({ x: cx + (splitX - cx) * t, y: cy });
    }
    const upper = [];
    for (let i = 0; i <= 36; i++) {
      const t = i / 36;
      upper.push({
        x: splitX + (endX - splitX) * t,
        y: cy - Math.sin(t * Math.PI * 0.5) * H * 0.24 - Math.sin(t * Math.PI * 2) * 24
      });
    }
    const lower = [];
    for (let i = 0; i <= 36; i++) {
      const t = i / 36;
      lower.push({
        x: splitX + (endX - splitX) * t,
        y: cy + Math.sin(t * Math.PI * 0.5) * H * 0.24 + Math.sin(t * Math.PI * 2) * 24
      });
    }
    return [trunk, upper, lower];
  }

  function createChain(rawPts, offsetSeed = 0) {
    const { spacing } = tileMetrics();
    const sampled = samplePolyline(rawPts, spacing);
    const out = [];
    for (let i = 0; i < sampled.length; i++) {
      const p = sampled[i];
      const prev = sampled[Math.max(0, i - 1)];
      const next = sampled[Math.min(sampled.length - 1, i + 1)];
      out.push({
        x: p.x,
        y: p.y,
        angle: Math.atan2(next.y - prev.y, next.x - prev.x),
        tilt: 0,
        vel: 0,
        falling: false,
        fallen: false,
        triggeredNext: false,
        pipsA: (i * 3 + 1 + offsetSeed) % 7,
        pipsB: (i * 5 + 2 + offsetSeed) % 7
      });
    }
    return out;
  }

  function rebuildTrack() {
    let rawChains;
    if (pattern === 'spiral') rawChains = generateSpiralPoints();
    else if (pattern === 'ring') rawChains = generateRingPoints();
    else if (pattern === 'fork') rawChains = generateForkPoints();
    else if (pattern === 'custom') rawChains = customStrokes;
    else rawChains = generateSerpentinePoints();

    chains = rawChains.map((pts, idx) => createChain(pts, idx * 3)).filter(ch => ch.length > 0);
    recountTotals();
    phase = 'ready';
    autoTimer = 0.8;
    syncHud();
  }

  function recountTotals() {
    totalCount = 0;
    fallenCount = 0;
    for (const ch of chains) {
      totalCount += ch.length;
      for (const d of ch) if (d.fallen) fallenCount++;
    }
  }

  function triggerChain(chainIdx = 0, tileIdx = 0) {
    if (chainIdx < 0 || chainIdx >= chains.length) return;
    const ch = chains[chainIdx];
    if (ch.length === 0) return;
    const d = ch[Math.max(0, Math.min(ch.length - 1, tileIdx))];
    if (!d.falling && !d.fallen) {
      d.falling = true;
      d.vel = 3.8;
      phase = 'running';
      playClack(1.05);
    }
  }

  function resetStanding() {
    for (const ch of chains) {
      for (const d of ch) {
        d.tilt = 0;
        d.vel = 0;
        d.falling = false;
        d.fallen = false;
        d.triggeredNext = false;
      }
    }
    fallenCount = 0;
    phase = 'ready';
    autoTimer = 0.7;
    syncHud();
  }

  function syncHud() {
    fallenEl.textContent = String(fallenCount);
    totalEl.textContent = String(totalCount);
    autoBtn.textContent = autoLoop ? 'AUTO: ON' : 'AUTO: OFF';
    autoBtn.className = 'btn ' + (autoLoop ? 'auto' : '');
    muteBtn.textContent = muted ? 'SFX: OFF' : 'SFX: ON';
    lookBtn.textContent = LOOKS[lookKey].label;
    customBar.style.display = pattern === 'custom' ? 'flex' : 'none';
    for (const b of patternBtns) b.classList.toggle('active', b.dataset.p === pattern);
  }

  for (const b of patternBtns) {
    b.onclick = () => {
      unlockAudio();
      pattern = b.dataset.p;
      rebuildTrack();
    };
  }
  lookBtn.onclick = () => {
    unlockAudio();
    const idx = LOOK_ORDER.indexOf(lookKey);
    lookKey = LOOK_ORDER[(idx + 1) % LOOK_ORDER.length];
    try { localStorage.setItem('pw_domino_look', lookKey); } catch {}
    buildBackground();
    syncHud();
  };
  document.getElementById('triggerBtn').onclick = () => {
    unlockAudio();
    if (phase === 'done') resetStanding();
    if (pattern === 'custom') {
      for (let i = 0; i < chains.length; i++) triggerChain(i, 0);
    } else {
      triggerChain(0, 0);
    }
  };
  document.getElementById('rebuildBtn').onclick = () => {
    unlockAudio();
    resetStanding();
  };
  document.getElementById('undoAnchorBtn').onclick = () => {
    unlockAudio();
    if (customStrokes.length > 0) {
      customStrokes.pop();
      saveCustom();
      rebuildTrack();
    }
  };
  document.getElementById('clearCustomBtn').onclick = () => {
    unlockAudio();
    customStrokes = [];
    saveCustom();
    rebuildTrack();
  };
  autoBtn.onclick = () => {
    unlockAudio();
    autoLoop = !autoLoop;
    if (autoLoop && phase === 'ready') autoTimer = 0.5;
    syncHud();
  };
  muteBtn.onclick = () => {
    unlockAudio();
    muted = !muted;
    syncHud();
  };

  function findNearestDomino(mx, my, maxDist = 52) {
    let bestC = -1, bestI = -1, bestD = maxDist;
    for (let ci = 0; ci < chains.length; ci++) {
      const ch = chains[ci];
      for (let i = 0; i < ch.length; i++) {
        const dist = Math.hypot(ch[i].x - mx, ch[i].y - my);
        if (dist < bestD) { bestD = dist; bestC = ci; bestI = i; }
      }
    }
    return { chainIdx: bestC, tileIdx: bestI };
  }

  c.addEventListener('mousedown', e => {
    unlockAudio();
    if (pattern === 'custom' && e.button === 0) {
      // If clicking near an existing standing domino when not dragging new stroke, allow pushing or drawing
      activeStroke = [{ x: e.clientX, y: e.clientY }];
      customStrokes.push(activeStroke);
      return;
    }
    if (!cursorReactive) return;
    const hit = findNearestDomino(e.clientX, e.clientY, 56);
    if (hit.chainIdx >= 0) {
      if (chains[hit.chainIdx][hit.tileIdx].fallen) resetStanding();
      triggerChain(hit.chainIdx, hit.tileIdx);
    } else if (phase === 'ready') {
      triggerChain(0, 0);
    }
  });

  window.addEventListener('mousemove', e => {
    if (!activeStroke || pattern !== 'custom') return;
    const last = activeStroke[activeStroke.length - 1];
    if (Math.hypot(e.clientX - last.x, e.clientY - last.y) >= 14) {
      activeStroke.push({ x: e.clientX, y: e.clientY });
      rebuildTrack();
    }
  });

  window.addEventListener('mouseup', () => {
    if (!activeStroke) return;
    if (activeStroke.length < 2) customStrokes.pop();
    activeStroke = null;
    saveCustom();
    rebuildTrack();
    if (autoLoop && chains.length > 0) {
      autoTimer = 0.45;
      phase = 'ready';
    }
  });

  c.addEventListener('contextmenu', e => {
    if (pattern === 'custom' && customStrokes.length > 0) {
      e.preventDefault();
      customStrokes.pop();
      saveCustom();
      rebuildTrack();
    }
  });

  const PIP_MAP = {
    0: [],
    1: [[0, 0]],
    2: [[-0.5, -0.5], [0.5, 0.5]],
    3: [[-0.5, -0.5], [0, 0], [0.5, 0.5]],
    4: [[-0.5, -0.5], [0.5, -0.5], [-0.5, 0.5], [0.5, 0.5]],
    5: [[-0.5, -0.5], [0.5, -0.5], [0, 0], [-0.5, 0.5], [0.5, 0.5]],
    6: [[-0.5, -0.55], [0.5, -0.55], [-0.5, 0], [0.5, 0], [-0.5, 0.55], [0.5, 0.55]]
  };

  function drawPips(cx, cy, halfW, halfH, count, color) {
    const pts = PIP_MAP[count] || [];
    ctx.fillStyle = color;
    const rad = Math.max(2.1, halfH * 0.21);
    for (const [px, py] of pts) {
      ctx.beginPath();
      ctx.arc(cx + px * halfW * 1.1, cy + py * halfH * 1.1, rad, 0, Math.PI * 2);
      ctx.fill();
    }
  }

  function drawDomino(d, metrics, theme) {
    ctx.save();
    ctx.translate(d.x, d.y);
    ctx.rotate(d.angle);

    const { tileW, standLen, flatLen } = metrics;
    const t = d.tilt;
    const curLen = standLen + (flatLen - standLen) * t;
    const shiftX = t * (flatLen * 0.44);
    const liftY = (1 - t) * 4.5;

    // Ground shadow
    ctx.fillStyle = 'rgba(0, 0, 0, 0.42)';
    ctx.beginPath();
    ctx.roundRect(shiftX - curLen * 0.5 + 3.5, -tileW * 0.5 + 5, curLen, tileW, 4);
    ctx.fill();

    // 3D beveled thickness
    ctx.fillStyle = theme.bevel;
    ctx.beginPath();
    ctx.roundRect(shiftX - curLen * 0.5, -tileW * 0.5 - liftY + 4, curLen, tileW, 4);
    ctx.fill();

    // Glossy domino top face
    ctx.fillStyle = t > 0.65 ? theme.faceFallen : theme.faceTop;
    ctx.strokeStyle = theme.rim;
    ctx.lineWidth = t > 0.4 ? 1.1 : 1.3;
    ctx.beginPath();
    ctx.roundRect(shiftX - curLen * 0.5, -tileW * 0.5 - liftY, curLen, tileW, 4);
    ctx.fill();
    ctx.stroke();

    if (t > 0.35) {
      ctx.globalAlpha = Math.min(1, (t - 0.35) / 0.45);
      // Metallic center divider
      ctx.strokeStyle = theme.divider;
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.moveTo(shiftX, -tileW * 0.38 - liftY);
      ctx.lineTo(shiftX, tileW * 0.38 - liftY);
      ctx.stroke();

      const qx = curLen * 0.24;
      drawPips(shiftX - qx, -liftY, qx * 0.72, tileW * 0.35, d.pipsA, theme.pips[d.pipsA]);
      drawPips(shiftX + qx, -liftY, qx * 0.72, tileW * 0.35, d.pipsB, theme.pips[d.pipsB]);
      ctx.globalAlpha = 1;
    } else {
      // Standing domino edge highlight
      ctx.fillStyle = theme.standEdge;
      ctx.beginPath();
      ctx.roundRect(shiftX - curLen * 0.3, -tileW * 0.38 - liftY, curLen * 0.6, tileW * 0.76, 2);
      ctx.fill();
    }

    ctx.restore();
  }

  let lastTs = performance.now();
  function frame(now) {
    requestAnimationFrame(frame);
    const dt = Math.min(0.05, Math.max(0.001, (now - lastTs) / 1000)) * speedScale;
    lastTs = now;

    if (autoLoop && !activeStroke && totalCount >= 2) {
      if (phase === 'ready') {
        autoTimer -= dt;
        if (autoTimer <= 0) {
          if (pattern === 'custom') {
            for (let i = 0; i < chains.length; i++) triggerChain(i, 0);
          } else {
            triggerChain(0, 0);
          }
        }
      } else if (phase === 'done') {
        autoTimer -= dt;
        if (autoTimer <= 0) resetStanding();
      }
    }

    let newlyFallen = false;
    let activeCount = 0;
    for (let ci = 0; ci < chains.length; ci++) {
      const ch = chains[ci];
      for (let i = 0; i < ch.length; i++) {
        const d = ch[i];
        if (!d.falling) continue;
        activeCount++;
        d.vel += 14.5 * dt;
        d.tilt += d.vel * dt;

        if (!d.triggeredNext && d.tilt >= 0.28) {
          d.triggeredNext = true;
          if (i + 1 < ch.length) {
            const next = ch[i + 1];
            if (!next.falling && !next.fallen) {
              next.falling = true;
              next.vel = Math.max(3.4, d.vel * 0.88);
              playClack(0.92 + (i % 5) * 0.04);
            }
          } else if (pattern === 'fork' && ci === 0) {
            // Branch onto upper and lower forks!
            triggerChain(1, 0);
            triggerChain(2, 0);
          }
        }

        if (d.tilt >= 1) {
          d.tilt = 1;
          d.falling = false;
          if (!d.fallen) {
            d.fallen = true;
            fallenCount++;
            newlyFallen = true;
          }
        }
      }
    }

    if (newlyFallen) fallenEl.textContent = String(fallenCount);
    if (phase === 'running' && activeCount === 0 && fallenCount > 0) {
      phase = 'done';
      autoTimer = 2.4;
    }

    ctx.drawImage(bgCanvas, 0, 0);
    const metrics = tileMetrics();
    const theme = LOOKS[lookKey];

    for (const ch of chains) {
      for (let i = 0; i < ch.length; i++) {
        drawDomino(ch[i], metrics, theme);
      }
    }
  }

  window.__pwInteractive = (spd, inten, reactive) => {
    if (typeof spd === 'number' && !Number.isNaN(spd)) speedScale = Math.max(0.3, Math.min(2.5, spd));
    if (typeof inten === 'number' && !Number.isNaN(inten)) intensityScale = Math.max(0.3, Math.min(2.5, inten));
    if (typeof reactive === 'boolean') cursorReactive = reactive;
  };
  window.__pwSetPerf = () => {};
  window.__pwResumeCheck = () => { lastTs = performance.now(); };

  window.addEventListener('resize', resize);
  resize();
  requestAnimationFrame(frame);
})();

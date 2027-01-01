(() => {
  'use strict';
  const c = document.getElementById('c');
  const ctx = c.getContext('2d');

  const DIFF_CFG = {
    Easy:   { aiSpeed: 310, puckMax: 680, react: 0.72 },
    Normal: { aiSpeed: 460, puckMax: 840, react: 0.90 },
    Hard:   { aiSpeed: 640, puckMax: 980, react: 1.00 }
  };

  let difficulty = 'Normal';
  try {
    const saved = localStorage.getItem('pw_rink_diff');
    if (saved && DIFF_CFG[saved]) difficulty = saved;
  } catch {}

  let W = 1, H = 1, dpr = 1;
  let rx = 60, ry = 70, rw = 600, rh = 340, rRad = 52;
  let goalH = 120, goalY0 = 180, goalY1 = 300;
  let bgCache = document.createElement('canvas');

  let autoPilot = false;
  let muted = false;
  let speedScale = 1.0;
  let cursorReactive = true;

  let audioCtx = null;
  function unlockAudio() {
    try {
      if (!audioCtx) {
        const AC = window.AudioContext || window.webkitAudioContext;
        if (AC) audioCtx = new AC();
      }
      if (audioCtx && audioCtx.state === 'suspended') audioCtx.resume().catch(() => {});
    } catch {}
  }
  function sfx(freq, dur = 0.06, type = 'triangle', gain = 0.07, slide = 1) {
    if (muted || !audioCtx || audioCtx.state !== 'running') return;
    try {
      const now = audioCtx.currentTime;
      const osc = audioCtx.createOscillator();
      const g = audioCtx.createGain();
      osc.type = type;
      osc.frequency.setValueAtTime(freq, now);
      if (slide !== 1) osc.frequency.exponentialRampToValueAtTime(Math.max(40, freq * slide), now + dur);
      g.gain.setValueAtTime(gain, now);
      g.gain.exponentialRampToValueAtTime(0.001, now + dur);
      osc.connect(g); g.connect(audioCtx.destination);
      osc.start(now); osc.stop(now + dur);
    } catch {}
  }

  let p1Score = 0, p2Score = 0;
  let malletR = 26, puckR = 16;
  let p1 = { x: 0, y: 0, vx: 0, vy: 0, hitPop: 0 };
  let p2 = { x: 0, y: 0, vx: 0, vy: 0, hitPop: 0 };
  let puck = { x: 0, y: 0, vx: 0, vy: 0, trail: [] };
  let pointer = { x: 0, y: 0, active: false };
  let iceChips = [];
  let goalFlash = 0;
  let goalSide = 0;

  const p1El = document.getElementById('p1Val');
  const p2El = document.getElementById('p2Val');
  const modeBtn = document.getElementById('modeBtn');
  const muteBtn = document.getElementById('muteBtn');
  const diffBtns = Array.from(document.querySelectorAll('.diff-btn'));

  function buildRinkCache() {
    bgCache.width = Math.max(1, Math.round(W));
    bgCache.height = Math.max(1, Math.round(H));
    const b = bgCache.getContext('2d');

    const arenaGrad = b.createRadialGradient(W * 0.5, H * 0.5, 40, W * 0.5, H * 0.5, Math.max(W, H) * 0.75);
    arenaGrad.addColorStop(0, '#1e293b');
    arenaGrad.addColorStop(1, '#0b1220');
    b.fillStyle = arenaGrad;
    b.fillRect(0, 0, W, H);

    // Outer dasher board shadow & frame
    b.fillStyle = 'rgba(0, 0, 0, 0.45)';
    b.beginPath();
    b.roundRect(rx - 8, ry - 4, rw + 16, rh + 16, rRad + 8);
    b.fill();

    b.fillStyle = '#334155';
    b.beginPath();
    b.roundRect(rx - 10, ry - 10, rw + 20, rh + 20, rRad + 10);
    b.fill();

    // Ice sheet surface
    b.save();
    b.beginPath();
    b.roundRect(rx, ry, rw, rh, rRad);
    b.clip();

    const iceGrad = b.createLinearGradient(rx, ry, rx, ry + rh);
    iceGrad.addColorStop(0, '#dbeafe');
    iceGrad.addColorStop(0.5, '#f0f9ff');
    iceGrad.addColorStop(1, '#dbeafe');
    b.fillStyle = iceGrad;
    b.fillRect(rx, ry, rw, rh);

    // Subtle Zamboni ice lanes & light scuffs
    b.fillStyle = 'rgba(255, 255, 255, 0.35)';
    for (let x = rx; x < rx + rw; x += 64) {
      b.fillRect(x, ry, 32, rh);
    }

    // Blue zone lines
    b.fillStyle = 'rgba(37, 99, 235, 0.55)';
    b.fillRect(rx + rw * 0.32 - 3, ry, 6, rh);
    b.fillRect(rx + rw * 0.68 - 3, ry, 6, rh);

    // Red center line (dashed)
    b.fillStyle = 'rgba(220, 38, 38, 0.70)';
    b.fillRect(rx + rw * 0.5 - 3, ry, 6, rh);
    b.fillStyle = '#f0f9ff';
    for (let y = ry + 10; y < ry + rh; y += 22) {
      b.fillRect(rx + rw * 0.5 - 2, y, 4, 9);
    }

    // Center faceoff circle
    b.strokeStyle = 'rgba(37, 99, 235, 0.65)';
    b.lineWidth = 3;
    b.beginPath();
    b.arc(rx + rw * 0.5, ry + rh * 0.5, Math.min(rw, rh) * 0.14, 0, Math.PI * 2);
    b.stroke();
    b.fillStyle = '#2563eb';
    b.beginPath();
    b.arc(rx + rw * 0.5, ry + rh * 0.5, 6, 0, Math.PI * 2);
    b.fill();

    // 4 zone faceoff circles
    const fDots = [
      [rx + rw * 0.18, ry + rh * 0.26],
      [rx + rw * 0.18, ry + rh * 0.74],
      [rx + rw * 0.82, ry + rh * 0.26],
      [rx + rw * 0.82, ry + rh * 0.74]
    ];
    b.strokeStyle = 'rgba(220, 38, 38, 0.55)';
    b.lineWidth = 2.2;
    for (const [fx, fy] of fDots) {
      b.beginPath();
      b.arc(fx, fy, Math.min(rw, rh) * 0.095, 0, Math.PI * 2);
      b.stroke();
      b.fillStyle = '#dc2626';
      b.beginPath();
      b.arc(fx, fy, 4, 0, Math.PI * 2);
      b.fill();
    }

    // Goal creases
    b.fillStyle = 'rgba(59, 130, 246, 0.25)';
    b.strokeStyle = 'rgba(220, 38, 38, 0.75)';
    b.lineWidth = 2.5;
    b.beginPath();
    b.arc(rx, ry + rh * 0.5, goalH * 0.58, -Math.PI * 0.5, Math.PI * 0.5);
    b.fill();
    b.stroke();

    b.beginPath();
    b.arc(rx + rw, ry + rh * 0.5, goalH * 0.58, Math.PI * 0.5, Math.PI * 1.5);
    b.fill();
    b.stroke();
    b.restore();

    // Top red/yellow dasher rim
    b.strokeStyle = '#dc2626';
    b.lineWidth = 4;
    b.beginPath();
    b.roundRect(rx, ry, rw, rh, rRad);
    b.stroke();

    // Goal pockets
    b.fillStyle = '#0f172a';
    b.strokeStyle = '#94a3b8';
    b.lineWidth = 2;
    b.fillRect(rx - 14, goalY0, 16, goalH);
    b.strokeRect(rx - 14, goalY0, 16, goalH);
    b.fillRect(rx + rw - 2, goalY0, 16, goalH);
    b.strokeRect(rx + rw - 2, goalY0, 16, goalH);
  }

  function resize() {
    dpr = Math.min(1.25, window.devicePixelRatio || 1);
    W = Math.max(320, window.innerWidth);
    H = Math.max(240, window.innerHeight);
    c.width = Math.max(1, Math.round(W * dpr));
    c.height = Math.max(1, Math.round(H * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

    const padX = Math.max(48, W * 0.07);
    const padTop = 70;
    const padBot = 32;
    rw = Math.min(W - padX * 2, (H - padTop - padBot) * 1.82);
    rh = Math.min(H - padTop - padBot, rw / 1.82);
    rx = Math.round((W - rw) * 0.5);
    ry = Math.round(padTop + (H - padTop - padBot - rh) * 0.5);
    rRad = Math.round(Math.min(rw, rh) * 0.14);
    goalH = Math.round(rh * 0.34);
    goalY0 = Math.round(ry + (rh - goalH) * 0.5);
    goalY1 = goalY0 + goalH;

    malletR = Math.max(18, Math.round(Math.min(rw, rh) * 0.068));
    puckR = Math.max(11, Math.round(malletR * 0.62));
    buildRinkCache();
    resetPositions(0);
  }

  function resetPositions(serveDir = 0) {
    p1.x = rx + rw * 0.16; p1.y = ry + rh * 0.5; p1.vx = 0; p1.vy = 0;
    p2.x = rx + rw * 0.84; p2.y = ry + rh * 0.5; p2.vx = 0; p2.vy = 0;
    puck.x = rx + rw * 0.5 + serveDir * 36;
    puck.y = ry + rh * 0.5;
    puck.vx = (serveDir === 0 ? (Math.random() < 0.5 ? 1 : -1) : serveDir) * 240;
    puck.vy = (Math.random() - 0.5) * 220;
    puck.trail = [];
  }

  function syncHud() {
    p1El.textContent = String(p1Score);
    p2El.textContent = String(p2Score);
    modeBtn.textContent = autoPilot ? 'MODE: AUTO AI' : 'MODE: MOUSE';
    modeBtn.className = 'btn ' + (autoPilot ? 'auto' : 'play');
    muteBtn.textContent = muted ? 'SFX: OFF' : 'SFX: ON';
    for (const b of diffBtns) b.classList.toggle('active', b.dataset.d === difficulty);
  }

  function sprayIce(x, y, count = 8) {
    for (let i = 0; i < count; i++) {
      const a = Math.random() * Math.PI * 2;
      const spd = 60 + Math.random() * 190;
      iceChips.push({ x, y, vx: Math.cos(a) * spd, vy: Math.sin(a) * spd, life: 1, sz: 2 + Math.random() * 2.5 });
    }
    if (iceChips.length > 40) iceChips.splice(0, iceChips.length - 40);
  }

  function steerAi(mallet, isLeft, dt) {
    const cfg = DIFF_CFG[difficulty];
    const minX = isLeft ? rx + malletR : rx + rw * 0.5 + malletR;
    const maxX = isLeft ? rx + rw * 0.5 - malletR : rx + rw - malletR;
    const homeX = isLeft ? rx + rw * 0.14 : rx + rw * 0.86;
    const cy = ry + rh * 0.5;

    const puckInHalf = isLeft ? (puck.x < rx + rw * 0.52) : (puck.x > rx + rw * 0.48);
    let tx = homeX, ty = cy;

    if (puckInHalf) {
      const behindOffset = isLeft ? -malletR * 0.65 : malletR * 0.65;
      tx = Math.max(minX, Math.min(maxX, puck.x + behindOffset));
      ty = Math.max(ry + malletR, Math.min(ry + rh - malletR, puck.y + puck.vy * 0.08 * cfg.react));
    } else {
      tx = homeX;
      ty = Math.max(goalY0, Math.min(goalY1, puck.y * 0.65 + cy * 0.35));
    }

    const dx = tx - mallet.x, dy = ty - mallet.y;
    const dist = Math.hypot(dx, dy);
    const maxStep = cfg.aiSpeed * dt;
    const prevX = mallet.x, prevY = mallet.y;
    if (dist > 1) {
      const step = Math.min(dist, maxStep);
      mallet.x += (dx / dist) * step;
      mallet.y += (dy / dist) * step;
    }
    mallet.vx = (mallet.x - prevX) / Math.max(0.001, dt);
    mallet.vy = (mallet.y - prevY) / Math.max(0.001, dt);
  }

  function collideMallet(mallet) {
    const dx = puck.x - mallet.x;
    const dy = puck.y - mallet.y;
    const dist = Math.hypot(dx, dy);
    const minD = malletR + puckR;
    if (dist < minD && dist > 0.0001) {
      const nx = dx / dist, ny = dy / dist;
      puck.x = mallet.x + nx * minD;
      puck.y = mallet.y + ny * minD;

      const rvx = puck.vx - mallet.vx;
      const rvy = puck.vy - mallet.vy;
      const velAlongNormal = rvx * nx + rvy * ny;
      if (velAlongNormal < 0) {
        const bounce = 1.06;
        puck.vx -= (1 + bounce) * velAlongNormal * nx;
        puck.vy -= (1 + bounce) * velAlongNormal * ny;
      }
      puck.vx += mallet.vx * 0.32;
      puck.vy += mallet.vy * 0.32;

      const maxSpd = DIFF_CFG[difficulty].puckMax;
      const spd = Math.hypot(puck.vx, puck.vy);
      if (spd < 220) {
        puck.vx = nx * 320;
        puck.vy = ny * 320;
      } else if (spd > maxSpd) {
        puck.vx = (puck.vx / spd) * maxSpd;
        puck.vy = (puck.vy / spd) * maxSpd;
      }

      mallet.hitPop = 1;
      sprayIce(puck.x - nx * puckR, puck.y - ny * puckR, 7);
      sfx(420, 0.045, 'triangle', 0.07, 1.4);
    }
  }

  modeBtn.onclick = () => { unlockAudio(); autoPilot = !autoPilot; syncHud(); };
  muteBtn.onclick = () => { unlockAudio(); muted = !muted; syncHud(); };
  document.getElementById('resetBtn').onclick = () => {
    unlockAudio();
    p1Score = 0; p2Score = 0;
    resetPositions(0);
    syncHud();
  };
  for (const b of diffBtns) {
    b.onclick = () => {
      unlockAudio();
      difficulty = b.dataset.d;
      try { localStorage.setItem('pw_rink_diff', difficulty); } catch {}
      syncHud();
    };
  }

  window.addEventListener('mousemove', e => {
    if (!cursorReactive) return;
    pointer.x = e.clientX;
    pointer.y = e.clientY;
    pointer.active = true;
  });
  c.addEventListener('mousedown', e => {
    unlockAudio();
    if (autoPilot) { autoPilot = false; syncHud(); }
    pointer.x = e.clientX;
    pointer.y = e.clientY;
    pointer.active = true;
  });

  function drawMallet(m, primaryCol, darkCol, rimCol) {
    ctx.save();
    const scale = 1 + m.hitPop * 0.08;
    ctx.translate(m.x, m.y);
    ctx.scale(scale, scale);

    // Shadow on ice
    ctx.fillStyle = 'rgba(15, 23, 42, 0.25)';
    ctx.beginPath();
    ctx.arc(2, 4, malletR, 0, Math.PI * 2);
    ctx.fill();

    // Base puck body
    ctx.fillStyle = darkCol;
    ctx.beginPath();
    ctx.arc(0, 2, malletR, 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = primaryCol;
    ctx.strokeStyle = rimCol;
    ctx.lineWidth = 2.5;
    ctx.beginPath();
    ctx.arc(0, 0, malletR, 0, Math.PI * 2);
    ctx.fill();
    ctx.stroke();

    // Inner ring & handle knob
    ctx.strokeStyle = 'rgba(255, 255, 255, 0.55)';
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.arc(0, 0, malletR * 0.62, 0, Math.PI * 2);
    ctx.stroke();

    ctx.fillStyle = darkCol;
    ctx.beginPath();
    ctx.arc(0, 0, malletR * 0.32, 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = 'rgba(255, 255, 255, 0.45)';
    ctx.beginPath();
    ctx.arc(-malletR * 0.1, -malletR * 0.1, malletR * 0.12, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();
  }

  let lastTs = performance.now();
  function frame(now) {
    requestAnimationFrame(frame);
    const dt = Math.min(0.035, Math.max(0.001, (now - lastTs) / 1000)) * speedScale;
    lastTs = now;

    if (goalFlash > 0) goalFlash = Math.max(0, goalFlash - dt * 2.2);
    p1.hitPop = Math.max(0, p1.hitPop - dt * 6);
    p2.hitPop = Math.max(0, p2.hitPop - dt * 6);

    if (autoPilot) {
      steerAi(p1, true, dt);
    } else if (pointer.active) {
      const prevX = p1.x, prevY = p1.y;
      const tx = Math.max(rx + malletR, Math.min(rx + rw * 0.5 - malletR, pointer.x));
      const ty = Math.max(ry + malletR, Math.min(ry + rh - malletR, pointer.y));
      p1.x += (tx - p1.x) * Math.min(1, dt * 22);
      p1.y += (ty - p1.y) * Math.min(1, dt * 22);
      p1.vx = (p1.x - prevX) / Math.max(0.001, dt);
      p1.vy = (p1.y - prevY) / Math.max(0.001, dt);
    }
    steerAi(p2, false, dt);

    // Sub-step puck physics
    const subSteps = 2;
    const sdt = dt / subSteps;
    for (let s = 0; s < subSteps; s++) {
      puck.x += puck.vx * sdt;
      puck.y += puck.vy * sdt;
      puck.vx *= Math.pow(0.992, sdt * 60);
      puck.vy *= Math.pow(0.992, sdt * 60);

      // Top/bottom walls
      if (puck.y - puckR < ry) {
        puck.y = ry + puckR;
        puck.vy = Math.abs(puck.vy);
        sprayIce(puck.x, ry, 4);
        sfx(240, 0.035, 'sine', 0.04, 0.8);
      } else if (puck.y + puckR > ry + rh) {
        puck.y = ry + rh - puckR;
        puck.vy = -Math.abs(puck.vy);
        sprayIce(puck.x, ry + rh, 4);
        sfx(240, 0.035, 'sine', 0.04, 0.8);
      }

      // Left/right walls & goals
      const inGoal = puck.y > goalY0 + puckR * 0.4 && puck.y < goalY1 - puckR * 0.4;
      if (puck.x - puckR < rx) {
        if (inGoal) {
          p2Score++;
          goalFlash = 1; goalSide = -1;
          sfx(300, 0.28, 'sawtooth', 0.08, 0.6);
          resetPositions(-1);
          syncHud();
          break;
        } else {
          puck.x = rx + puckR;
          puck.vx = Math.abs(puck.vx);
          sprayIce(rx, puck.y, 4);
          sfx(240, 0.035, 'sine', 0.04, 0.8);
        }
      } else if (puck.x + puckR > rx + rw) {
        if (inGoal) {
          p1Score++;
          goalFlash = 1; goalSide = 1;
          sfx(660, 0.24, 'triangle', 0.08, 1.35);
          resetPositions(1);
          syncHud();
          break;
        } else {
          puck.x = rx + rw - puckR;
          puck.vx = -Math.abs(puck.vx);
          sprayIce(rx + rw, puck.y, 4);
          sfx(240, 0.035, 'sine', 0.04, 0.8);
        }
      }

      collideMallet(p1);
      collideMallet(p2);
    }

    puck.trail.push({ x: puck.x, y: puck.y });
    if (puck.trail.length > 8) puck.trail.shift();

    for (let i = iceChips.length - 1; i >= 0; i--) {
      const ch = iceChips[i];
      ch.x += ch.vx * dt; ch.y += ch.vy * dt;
      ch.life -= dt * 2.4;
      if (ch.life <= 0) iceChips.splice(i, 1);
    }

    ctx.drawImage(bgCache, 0, 0);

    // Goal lamp flash
    if (goalFlash > 0) {
      ctx.fillStyle = goalSide > 0
        ? `rgba(220, 38, 38, ${(goalFlash * 0.26).toFixed(2)})`
        : `rgba(37, 99, 235, ${(goalFlash * 0.26).toFixed(2)})`;
      ctx.beginPath();
      ctx.roundRect(rx, ry, rw, rh, rRad);
      ctx.fill();
    }

    // Puck speed trail
    for (let i = 0; i < puck.trail.length - 1; i++) {
      const pt = puck.trail[i];
      const frac = (i + 1) / puck.trail.length;
      ctx.fillStyle = `rgba(30, 41, 59, ${(frac * 0.16).toFixed(2)})`;
      ctx.beginPath();
      ctx.arc(pt.x, pt.y, puckR * frac * 0.9, 0, Math.PI * 2);
      ctx.fill();
    }

    // Puck
    ctx.fillStyle = 'rgba(15, 23, 42, 0.25)';
    ctx.beginPath();
    ctx.arc(puck.x + 2, puck.y + 3, puckR, 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = '#111827';
    ctx.strokeStyle = '#475569';
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.arc(puck.x, puck.y, puckR, 0, Math.PI * 2);
    ctx.fill();
    ctx.stroke();

    ctx.fillStyle = 'rgba(255, 255, 255, 0.22)';
    ctx.beginPath();
    ctx.arc(puck.x - puckR * 0.28, puck.y - puckR * 0.28, puckR * 0.28, 0, Math.PI * 2);
    ctx.fill();

    drawMallet(p1, '#ef4444', '#991b1b', '#fecaca');
    drawMallet(p2, '#3b82f6', '#1e3a8a', '#bfdbfe');

    // Ice chips
    ctx.fillStyle = '#ffffff';
    for (const ch of iceChips) {
      ctx.globalAlpha = Math.max(0, ch.life);
      ctx.fillRect(ch.x, ch.y, ch.sz, ch.sz);
    }
    ctx.globalAlpha = 1;
  }

  window.__pwInteractive = (spd, _inten, reactive) => {
    if (typeof spd === 'number' && !Number.isNaN(spd)) speedScale = Math.max(0.3, Math.min(2.5, spd));
    if (typeof reactive === 'boolean') cursorReactive = reactive;
  };
  window.__pwSetPerf = () => {};
  window.__pwResumeCheck = () => { lastTs = performance.now(); };

  window.addEventListener('resize', resize);
  resize();
  syncHud();
  requestAnimationFrame(frame);
})();

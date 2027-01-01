(() => {
  'use strict';
  const c = document.getElementById('c');
  const ctx = c.getContext('2d');

  const DIFF_CFG = {
    Easy:   { aiSpeed: 340, ballSpd: 440, react: 0.72 },
    Normal: { aiSpeed: 510, ballSpd: 580, react: 0.90 },
    Hard:   { aiSpeed: 700, ballSpd: 720, react: 1.00 }
  };

  let difficulty = 'Normal';
  try {
    const saved = localStorage.getItem('pw_rally_diff');
    if (saved && DIFF_CFG[saved]) difficulty = saved;
  } catch {}

  let W = 1, H = 1, dpr = 1;
  let tx = 80, ty = 90, tw = 640, th = 360;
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
  function playTok(isTable = false) {
    if (muted || !audioCtx || audioCtx.state !== 'running') return;
    try {
      const now = audioCtx.currentTime;
      const osc = audioCtx.createOscillator();
      const g = audioCtx.createGain();
      osc.type = 'triangle';
      osc.frequency.setValueAtTime(isTable ? 920 : 540, now);
      osc.frequency.exponentialRampToValueAtTime(isTable ? 480 : 280, now + 0.035);
      g.gain.setValueAtTime(isTable ? 0.045 : 0.075, now);
      g.gain.exponentialRampToValueAtTime(0.001, now + 0.04);
      osc.connect(g); g.connect(audioCtx.destination);
      osc.start(now); osc.stop(now + 0.045);
    } catch {}
  }

  let p1Score = 0, p2Score = 0;
  let padR = 24;
  let p1 = { x: 0, y: 0, vx: 0, vy: 0, swing: 0 };
  let p2 = { x: 0, y: 0, vx: 0, vy: 0, swing: 0 };
  let ball = { x: 0, y: 0, z: 30, vx: 0, vy: 0, vz: 0, r: 9, trail: [] };
  let pointer = { x: 0, y: 0, active: false };
  let flashTimer = 0;

  const p1El = document.getElementById('p1Val');
  const p2El = document.getElementById('p2Val');
  const modeBtn = document.getElementById('modeBtn');
  const muteBtn = document.getElementById('muteBtn');
  const diffBtns = Array.from(document.querySelectorAll('.diff-btn'));

  function buildTableCache() {
    bgCache.width = Math.max(1, Math.round(W));
    bgCache.height = Math.max(1, Math.round(H));
    const b = bgCache.getContext('2d');

    // Warm dark studio hardwood floor
    const floorGrad = b.createRadialGradient(W * 0.5, H * 0.5, 40, W * 0.5, H * 0.5, Math.max(W, H) * 0.78);
    floorGrad.addColorStop(0, '#2c1e16');
    floorGrad.addColorStop(1, '#140c08');
    b.fillStyle = floorGrad;
    b.fillRect(0, 0, W, H);

    b.strokeStyle = 'rgba(0, 0, 0, 0.22)';
    b.lineWidth = 1;
    for (let y = 0; y < H; y += 36) {
      b.beginPath(); b.moveTo(0, y); b.lineTo(W, y); b.stroke();
    }

    // Table drop shadow
    b.fillStyle = 'rgba(0, 0, 0, 0.50)';
    b.beginPath();
    b.roundRect(tx - 6, ty + 10, tw + 12, th + 12, 10);
    b.fill();

    // Tournament matte-teal table surface
    const tblGrad = b.createLinearGradient(tx, ty, tx + tw, ty + th);
    tblGrad.addColorStop(0, '#0f5c63');
    tblGrad.addColorStop(0.5, '#136f77');
    tblGrad.addColorStop(1, '#0d4e54');
    b.fillStyle = tblGrad;
    b.beginPath();
    b.roundRect(tx, ty, tw, th, 8);
    b.fill();

    // Crisp white painted sidelines & center service line
    b.strokeStyle = 'rgba(248, 250, 252, 0.90)';
    b.lineWidth = 3;
    b.strokeRect(tx + 3, ty + 3, tw - 6, th - 6);

    b.fillStyle = 'rgba(248, 250, 252, 0.50)';
    b.fillRect(tx + 3, ty + th * 0.5 - 1.5, tw - 6, 3);

    // Center net shadow & mesh post assembly
    const netX = tx + tw * 0.5;
    b.fillStyle = 'rgba(0, 0, 0, 0.25)';
    b.fillRect(netX - 2, ty + 2, 10, th - 4);

    b.fillStyle = '#0f172a';
    b.fillRect(netX - 3, ty - 8, 6, th + 16);

    b.strokeStyle = 'rgba(255, 255, 255, 0.55)';
    b.lineWidth = 1;
    b.beginPath();
    for (let y = ty - 4; y < ty + th + 4; y += 8) {
      b.moveTo(netX - 3, y); b.lineTo(netX + 3, y);
    }
    b.stroke();
    b.fillStyle = '#f8fafc';
    b.fillRect(netX - 2, ty - 8, 4, th + 16);

    // Metal net clamps
    b.fillStyle = '#94a3b8';
    b.fillRect(netX - 7, ty - 10, 14, 8);
    b.fillRect(netX - 7, ty + th + 2, 14, 8);
  }

  function resize() {
    dpr = Math.min(1.25, window.devicePixelRatio || 1);
    W = Math.max(320, window.innerWidth);
    H = Math.max(240, window.innerHeight);
    c.width = Math.max(1, Math.round(W * dpr));
    c.height = Math.max(1, Math.round(H * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

    const padX = Math.max(68, W * 0.10);
    const padTop = 76;
    const padBot = 38;
    tw = Math.min(W - padX * 2, (H - padTop - padBot) * 1.80);
    th = Math.min(H - padTop - padBot, tw / 1.80);
    tx = Math.round((W - tw) * 0.5);
    ty = Math.round(padTop + (H - padTop - padBot - th) * 0.5);
    padR = Math.max(18, Math.round(Math.min(tw, th) * 0.068));

    buildTableCache();
    serveBall(1);
  }

  function serveBall(dir) {
    p1.x = tx + tw * 0.09; p1.y = ty + th * 0.5; p1.vx = 0; p1.vy = 0;
    p2.x = tx + tw * 0.91; p2.y = ty + th * 0.5; p2.vx = 0; p2.vy = 0;
    const spd = DIFF_CFG[difficulty].ballSpd * 0.85;
    ball.x = tx + tw * (dir > 0 ? 0.22 : 0.78);
    ball.y = ty + th * (0.35 + Math.random() * 0.30);
    ball.z = 36;
    ball.vx = dir * spd;
    ball.vy = (Math.random() - 0.5) * 200;
    ball.vz = 140;
    ball.trail = [];
  }

  function syncHud() {
    p1El.textContent = String(p1Score);
    p2El.textContent = String(p2Score);
    modeBtn.textContent = autoPilot ? 'MODE: AUTO AI' : 'MODE: MOUSE';
    modeBtn.className = 'btn ' + (autoPilot ? 'auto' : 'play');
    muteBtn.textContent = muted ? 'SFX: OFF' : 'SFX: ON';
    for (const b of diffBtns) b.classList.toggle('active', b.dataset.d === difficulty);
  }

  function steerAi(pad, isLeft, dt) {
    const cfg = DIFF_CFG[difficulty];
    const minX = isLeft ? tx - 28 : tx + tw * 0.58;
    const maxX = isLeft ? tx + tw * 0.42 : tx + tw + 28;
    const homeX = isLeft ? tx + tw * 0.08 : tx + tw * 0.92;
    const cy = ty + th * 0.5;

    const coming = isLeft ? (ball.vx < 0) : (ball.vx > 0);
    const targetX = coming ? homeX : homeX;
    const targetY = coming
      ? Math.max(ty + padR, Math.min(ty + th - padR, ball.y + ball.vy * 0.10 * cfg.react))
      : Math.max(ty + padR, Math.min(ty + th - padR, ball.y * 0.55 + cy * 0.45));

    const prevX = pad.x, prevY = pad.y;
    const dx = targetX - pad.x, dy = targetY - pad.y;
    const dist = Math.hypot(dx, dy);
    if (dist > 1) {
      const step = Math.min(dist, cfg.aiSpeed * dt);
      pad.x += (dx / dist) * step;
      pad.y += (dy / dist) * step;
    }
    pad.x = Math.max(minX, Math.min(maxX, pad.x));
    pad.vx = (pad.x - prevX) / Math.max(0.001, dt);
    pad.vy = (pad.y - prevY) / Math.max(0.001, dt);
  }

  function hitPaddle(pad, dirOut) {
    const dx = ball.x - pad.x;
    const dy = ball.y - pad.y;
    const dist = Math.hypot(dx, dy);
    if (dist < padR + ball.r && ((dirOut > 0 && ball.vx < 0) || (dirOut < 0 && ball.vx > 0))) {
      const cfg = DIFF_CFG[difficulty];
      const offset = Math.max(-1, Math.min(1, dy / padR));
      const spd = Math.min(cfg.ballSpd * 1.25, Math.max(cfg.ballSpd * 0.92, Math.hypot(ball.vx, ball.vy) * 1.04));
      const ang = offset * 0.62;
      ball.vx = Math.cos(ang) * spd * dirOut;
      ball.vy = Math.sin(ang) * spd + pad.vy * 0.25;
      ball.z = Math.max(18, ball.z);
      ball.vz = 175 + Math.random() * 45;
      ball.x = pad.x + dirOut * (padR + ball.r + 2);
      pad.swing = 1;
      playTok(false);
    }
  }

  modeBtn.onclick = () => { unlockAudio(); autoPilot = !autoPilot; syncHud(); };
  muteBtn.onclick = () => { unlockAudio(); muted = !muted; syncHud(); };
  document.getElementById('resetBtn').onclick = () => {
    unlockAudio();
    p1Score = 0; p2Score = 0;
    serveBall(1);
    syncHud();
  };
  for (const b of diffBtns) {
    b.onclick = () => {
      unlockAudio();
      difficulty = b.dataset.d;
      try { localStorage.setItem('pw_rally_diff', difficulty); } catch {}
      syncHud();
    };
  }

  window.addEventListener('mousemove', e => {
    if (!cursorReactive) return;
    pointer.x = e.clientX; pointer.y = e.clientY; pointer.active = true;
  });
  c.addEventListener('mousedown', e => {
    unlockAudio();
    if (autoPilot) { autoPilot = false; syncHud(); }
    pointer.x = e.clientX; pointer.y = e.clientY; pointer.active = true;
  });

  function drawPaddle(pad, rubberCol, rimCol, isLeft) {
    ctx.save();
    ctx.translate(pad.x, pad.y);
    const tilt = (isLeft ? -0.25 : 0.25) + (pad.vy * 0.0005) + (pad.swing * (isLeft ? 0.35 : -0.35));
    ctx.rotate(tilt);

    // Shadow
    ctx.fillStyle = 'rgba(0, 0, 0, 0.32)';
    ctx.beginPath();
    ctx.arc(3, 6, padR, 0, Math.PI * 2);
    ctx.fill();

    // Wooden flared handle
    const hDir = isLeft ? -1 : 1;
    ctx.fillStyle = '#d97706';
    ctx.strokeStyle = '#78350f';
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    ctx.roundRect(hDir > 0 ? padR * 0.6 : -padR * 0.6 - 24, -6, 24, 12, 4);
    ctx.fill();
    ctx.stroke();

    // Rubber blade
    ctx.fillStyle = rubberCol;
    ctx.strokeStyle = rimCol;
    ctx.lineWidth = 2.5;
    ctx.beginPath();
    ctx.arc(0, 0, padR, 0, Math.PI * 2);
    ctx.fill();
    ctx.stroke();

    // Specular sheen
    ctx.fillStyle = 'rgba(255, 255, 255, 0.16)';
    ctx.beginPath();
    ctx.ellipse(-padR * 0.22, -padR * 0.22, padR * 0.45, padR * 0.24, -0.5, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();
  }

  let lastTs = performance.now();
  function frame(now) {
    requestAnimationFrame(frame);
    const dt = Math.min(0.035, Math.max(0.001, (now - lastTs) / 1000)) * speedScale;
    lastTs = now;

    if (flashTimer > 0) flashTimer = Math.max(0, flashTimer - dt * 2.5);
    p1.swing = Math.max(0, p1.swing - dt * 5.5);
    p2.swing = Math.max(0, p2.swing - dt * 5.5);

    if (autoPilot) {
      steerAi(p1, true, dt);
    } else if (pointer.active) {
      const prevX = p1.x, prevY = p1.y;
      const targetX = Math.max(tx - 24, Math.min(tx + tw * 0.42, pointer.x));
      const targetY = Math.max(ty - 10, Math.min(ty + th + 10, pointer.y));
      p1.x += (targetX - p1.x) * Math.min(1, dt * 24);
      p1.y += (targetY - p1.y) * Math.min(1, dt * 24);
      p1.vx = (p1.x - prevX) / Math.max(0.001, dt);
      p1.vy = (p1.y - prevY) / Math.max(0.001, dt);
    }
    steerAi(p2, false, dt);

    // Ball 2.5D tabletop arc physics
    ball.x += ball.vx * dt;
    ball.y += ball.vy * dt;
    ball.vz -= 680 * dt;
    ball.z += ball.vz * dt;

    const onTable = ball.x >= tx && ball.x <= tx + tw && ball.y >= ty && ball.y <= ty + th;
    if (ball.z <= 0) {
      if (onTable) {
        ball.z = 0;
        ball.vz = Math.max(150, Math.abs(ball.vz) * 0.84);
        playTok(true);
      } else if (ball.z < -25) {
        // Off-table bounce reset
        if (ball.x < tx + tw * 0.5) { p2Score++; serveBall(1); }
        else { p1Score++; serveBall(-1); }
        flashTimer = 1;
        syncHud();
      }
    }

    // Keep ball within side table bounds softly during rallies unless missed past ends
    if (ball.y < ty + ball.r && ball.vy < 0) { ball.y = ty + ball.r; ball.vy = Math.abs(ball.vy); }
    if (ball.y > ty + th - ball.r && ball.vy > 0) { ball.y = ty + th - ball.r; ball.vy = -Math.abs(ball.vy); }

    hitPaddle(p1, 1);
    hitPaddle(p2, -1);

    if (ball.x < tx - 56) {
      p2Score++; flashTimer = 1; serveBall(1); syncHud();
    } else if (ball.x > tx + tw + 56) {
      p1Score++; flashTimer = 1; serveBall(-1); syncHud();
    }

    ball.trail.push({ x: ball.x, y: ball.y - Math.max(0, ball.z * 0.42), r: ball.r * (1 + Math.max(0, ball.z) * 0.004) });
    if (ball.trail.length > 7) ball.trail.shift();

    ctx.drawImage(bgCache, 0, 0);

    // Ball shadow on table surface
    const zClamped = Math.max(0, ball.z);
    ctx.fillStyle = `rgba(0, 0, 0, ${Math.max(0.14, 0.38 - zClamped * 0.0025).toFixed(2)})`;
    ctx.beginPath();
    ctx.ellipse(ball.x + zClamped * 0.14, ball.y + 3, Math.max(4, ball.r * (1 - zClamped * 0.003)), Math.max(3, ball.r * 0.65 * (1 - zClamped * 0.003)), 0, 0, Math.PI * 2);
    ctx.fill();

    // Motion trail
    for (let i = 0; i < ball.trail.length - 1; i++) {
      const tr = ball.trail[i];
      ctx.fillStyle = `rgba(255, 255, 255, ${((i + 1) / ball.trail.length * 0.18).toFixed(2)})`;
      ctx.beginPath();
      ctx.arc(tr.x, tr.y, tr.r * 0.8, 0, Math.PI * 2);
      ctx.fill();
    }

    drawPaddle(p1, '#dc2626', '#fca5a5', true);
    drawPaddle(p2, '#1e293b', '#5eead4', false);

    // 3-star ping pong ball lifted by z height
    const by = ball.y - zClamped * 0.42;
    const br = ball.r * (1 + zClamped * 0.004);
    const bGrad = ctx.createRadialGradient(by - br * 0.3, by - br * 0.3, 1, ball.x, by, br);
    ctx.fillStyle = '#fef3c7';
    ctx.strokeStyle = '#fbbf24';
    ctx.lineWidth = 1.2;
    ctx.beginPath();
    ctx.arc(ball.x, by, br, 0, Math.PI * 2);
    ctx.fill();
    ctx.stroke();

    ctx.fillStyle = '#ffffff';
    ctx.beginPath();
    ctx.arc(ball.x - br * 0.28, by - br * 0.28, br * 0.32, 0, Math.PI * 2);
    ctx.fill();

    if (flashTimer > 0) {
      ctx.fillStyle = `rgba(255, 255, 255, ${(flashTimer * 0.12).toFixed(2)})`;
      ctx.fillRect(tx, ty, tw, th);
    }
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

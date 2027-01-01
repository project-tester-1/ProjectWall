(() => {
  'use strict';
  const c = document.getElementById('c');
  const ctx = c.getContext('2d');

  const DIFF_CFG = {
    Easy:   { stepMs: 130 },
    Normal: { stepMs: 92 },
    Hard:   { stepMs: 64 }
  };

  let difficulty = 'Normal';
  try {
    const saved = localStorage.getItem('pw_snake_diff');
    if (saved && DIFF_CFG[saved]) difficulty = saved;
  } catch {}

  let controlMode = 'cursor'; // 'auto' | 'keyboard' | 'cursor'
  try {
    const savedCtrl = localStorage.getItem('pw_snake_ctrl');
    if (savedCtrl === 'auto' || savedCtrl === 'keyboard' || savedCtrl === 'cursor') controlMode = savedCtrl;
  } catch {}

  let bestScore = 0;
  try {
    bestScore = parseInt(localStorage.getItem('pw_snake_best') || '0', 10) || 0;
  } catch {}

  let W = 1, H = 1, dpr = 1;
  let cellSz = 26, cols = 32, rows = 18, ox = 0, oy = 0;
  let boardCache = document.createElement('canvas');

  let muted = false;
  let paused = false;
  let speedScale = 1.0;
  let cursorReactive = true;
  let pointerGrid = null;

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
  function sfx(freq, dur = 0.07, type = 'triangle', gain = 0.06, slide = 1) {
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

  let snake = [];
  let prevSnake = [];
  let dir = { x: 1, y: 0 };
  let turnQueue = [];
  let food = { x: 10, y: 10, kind: 'apple' };
  let particles = [];
  let popups = [];
  let score = 0;
  let flashTimer = 0;
  let stepAccum = 0;

  const scoreEl = document.getElementById('scoreVal');
  const bestEl = document.getElementById('bestVal');
  const lenEl = document.getElementById('lenVal');
  const muteBtn = document.getElementById('muteBtn');
  const keyHint = document.getElementById('keyHint');
  const ctrlBtns = Array.from(document.querySelectorAll('.ctrl-mode'));
  const diffBtns = Array.from(document.querySelectorAll('.diff-btn'));

  function buildBoardCache() {
    boardCache.width = Math.max(1, Math.round(W));
    boardCache.height = Math.max(1, Math.round(H));
    const bctx = boardCache.getContext('2d');

    const bgGrad = bctx.createLinearGradient(0, 0, W, H);
    bgGrad.addColorStop(0, '#0a192f');
    bgGrad.addColorStop(0.5, '#0f2744');
    bgGrad.addColorStop(1, '#091a2e');
    bctx.fillStyle = bgGrad;
    bctx.fillRect(0, 0, W, H);

    const bw = cols * cellSz;
    const bh = rows * cellSz;
    bctx.fillStyle = '#071320';
    bctx.beginPath();
    bctx.roundRect(ox - 6, oy - 6, bw + 12, bh + 12, 14);
    bctx.fill();

    bctx.save();
    bctx.beginPath();
    bctx.roundRect(ox, oy, bw, bh, 10);
    bctx.clip();

    for (let r = 0; r < rows; r++) {
      for (let col = 0; col < cols; col++) {
        bctx.fillStyle = ((r + col) & 1) === 0 ? '#143844' : '#102e39';
        bctx.fillRect(ox + col * cellSz, oy + r * cellSz, cellSz, cellSz);
      }
    }
    bctx.restore();

    bctx.strokeStyle = 'rgba(56, 189, 248, 0.52)';
    bctx.lineWidth = 2;
    bctx.beginPath();
    bctx.roundRect(ox - 1, oy - 1, bw + 2, bh + 2, 10);
    bctx.stroke();
  }

  function resize() {
    dpr = Math.min(1.25, window.devicePixelRatio || 1);
    W = Math.max(320, window.innerWidth);
    H = Math.max(240, window.innerHeight);
    c.width = Math.max(1, Math.round(W * dpr));
    c.height = Math.max(1, Math.round(H * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

    const topMargin = 62;
    const sideMargin = 32;
    const botMargin = 34;
    cellSz = Math.max(20, Math.min(32, Math.floor(Math.min(W, H) / 24)));
    cols = Math.max(14, Math.floor((W - sideMargin * 2) / cellSz));
    rows = Math.max(10, Math.floor((H - topMargin - botMargin) / cellSz));
    ox = Math.floor((W - cols * cellSz) * 0.5);
    oy = Math.floor(topMargin + (H - topMargin - botMargin - rows * cellSz) * 0.5);
    buildBoardCache();
    resetGame(true);
  }

  function spawnFood() {
    const occupied = new Set(snake.map(s => `${s.x},${s.y}`));
    const free = [];
    for (let y = 0; y < rows; y++) {
      for (let x = 0; x < cols; x++) {
        if (!occupied.has(`${x},${y}`)) free.push({ x, y });
      }
    }
    if (free.length === 0) {
      resetGame(false);
      return;
    }
    const pick = free[(Math.random() * free.length) | 0];
    const kind = Math.random() < 0.18 ? 'star' : 'apple';
    food = { x: pick.x, y: pick.y, kind };
  }

  function resetGame(keepScore = false) {
    if (!keepScore) score = 0;
    const cx = Math.floor(cols * 0.35);
    const cy = Math.floor(rows * 0.52);
    snake = [
      { x: cx, y: cy },
      { x: cx - 1, y: cy },
      { x: cx - 2, y: cy },
      { x: cx - 3, y: cy },
      { x: cx - 4, y: cy }
    ];
    prevSnake = snake.map(s => ({ x: s.x, y: s.y }));
    dir = { x: 1, y: 0 };
    turnQueue = [];
    paused = false;
    particles = [];
    popups = [];
    stepAccum = 0;
    spawnFood();
    syncHud();
  }

  function syncHud() {
    scoreEl.textContent = String(score);
    bestEl.textContent = String(bestScore);
    lenEl.textContent = String(snake.length);
    muteBtn.textContent = muted ? 'SFX: OFF' : 'SFX: ON';
    keyHint.style.display = controlMode === 'keyboard' ? 'block' : 'none';
    for (const b of ctrlBtns) b.classList.toggle('active', b.dataset.m === controlMode);
    for (const b of diffBtns) b.classList.toggle('active', b.dataset.d === difficulty);
  }

  function setControlMode(mode) {
    controlMode = mode;
    paused = false;
    try { localStorage.setItem('pw_snake_ctrl', controlMode); } catch {}
    syncHud();
  }

  const DIRS = [
    { x: 1, y: 0 },
    { x: -1, y: 0 },
    { x: 0, y: 1 },
    { x: 0, y: -1 }
  ];

  function isSafeCell(x, y, bodyList) {
    if (x < 0 || x >= cols || y < 0 || y >= rows) return false;
    for (let i = 0; i < bodyList.length - 1; i++) {
      if (bodyList[i].x === x && bodyList[i].y === y) return false;
    }
    return true;
  }

  function reachableCount(startX, startY, bodyList) {
    const blocked = new Set();
    for (let i = 0; i < bodyList.length - 1; i++) blocked.add(bodyList[i].y * cols + bodyList[i].x);
    const vis = new Uint8Array(cols * rows);
    const q = [startY * cols + startX];
    vis[q[0]] = 1;
    let head = 0;
    while (head < q.length) {
      const idx = q[head++];
      const cx = idx % cols, cy = (idx / cols) | 0;
      for (const d of DIRS) {
        const nx = cx + d.x, ny = cy + d.y;
        if (nx < 0 || nx >= cols || ny < 0 || ny >= rows) continue;
        const nidx = ny * cols + nx;
        if (!vis[nidx] && !blocked.has(nidx)) {
          vis[nidx] = 1;
          q.push(nidx);
        }
      }
    }
    return q.length;
  }

  function chooseAiDir() {
    const head = snake[0];
    const blocked = new Set();
    for (let i = 0; i < snake.length - 1; i++) blocked.add(snake[i].y * cols + snake[i].x);

    const parent = new Int32Array(cols * rows).fill(-1);
    const vis = new Uint8Array(cols * rows);
    const startIdx = head.y * cols + head.x;
    const goalIdx = food.y * cols + food.x;
    const q = [startIdx];
    vis[startIdx] = 1;
    let qh = 0, found = false;

    while (qh < q.length) {
      const cur = q[qh++];
      if (cur === goalIdx) { found = true; break; }
      const cx = cur % cols, cy = (cur / cols) | 0;
      for (const d of DIRS) {
        const nx = cx + d.x, ny = cy + d.y;
        if (nx < 0 || nx >= cols || ny < 0 || ny >= rows) continue;
        const nidx = ny * cols + nx;
        if (!vis[nidx] && !blocked.has(nidx)) {
          vis[nidx] = 1;
          parent[nidx] = cur;
          q.push(nidx);
        }
      }
    }

    if (found) {
      let step = goalIdx;
      while (parent[step] !== startIdx && parent[step] !== -1) step = parent[step];
      const sx = step % cols, sy = (step / cols) | 0;
      const cand = { x: sx - head.x, y: sy - head.y };
      if (reachableCount(sx, sy, snake) >= snake.length) return cand;
    }

    let bestDir = null, bestScore = -1;
    for (const d of DIRS) {
      if (d.x === -dir.x && d.y === -dir.y) continue;
      const nx = head.x + d.x, ny = head.y + d.y;
      if (!isSafeCell(nx, ny, snake)) continue;
      const reach = reachableCount(nx, ny, snake);
      const distFood = Math.abs(nx - food.x) + Math.abs(ny - food.y);
      const sc = reach * 100 - distFood;
      if (sc > bestScore) { bestScore = sc; bestDir = d; }
    }
    return bestDir || dir;
  }

  function chooseCursorDir() {
    if (!pointerGrid) return dir;
    const head = snake[0];
    const dx = pointerGrid.x - head.x, dy = pointerGrid.y - head.y;
    if (dx === 0 && dy === 0) return dir;

    const candidates = Math.abs(dx) >= Math.abs(dy)
      ? [{ x: Math.sign(dx), y: 0 }, { x: 0, y: Math.sign(dy) }]
      : [{ x: 0, y: Math.sign(dy) }, { x: Math.sign(dx), y: 0 }];

    for (const cand of candidates) {
      if (cand.x === 0 && cand.y === 0) continue;
      if (cand.x === -dir.x && cand.y === -dir.y) continue;
      if (isSafeCell(head.x + cand.x, head.y + cand.y, snake)) return cand;
    }
    return dir;
  }

  function burst(gx, gy, color) {
    const px = ox + (gx + 0.5) * cellSz;
    const py = oy + (gy + 0.5) * cellSz;
    for (let i = 0; i < 12; i++) {
      const a = (i / 12) * Math.PI * 2 + Math.random() * 0.3;
      const spd = 65 + Math.random() * 140;
      particles.push({ x: px, y: py, vx: Math.cos(a) * spd, vy: Math.sin(a) * spd, life: 1, col: color, r: 2.5 + Math.random() * 2.5 });
    }
    if (particles.length > 48) particles.splice(0, particles.length - 48);
  }

  function stepSnake() {
    prevSnake = snake.map(s => ({ x: s.x, y: s.y }));

    if (controlMode === 'auto') {
      dir = chooseAiDir();
    } else if (controlMode === 'keyboard') {
      if (turnQueue.length > 0) {
        const queued = turnQueue.shift();
        if (queued.x !== -dir.x || queued.y !== -dir.y) dir = queued;
      }
    } else if (controlMode === 'cursor') {
      if (cursorReactive && pointerGrid) dir = chooseCursorDir();
    }

    const head = snake[0];
    const nx = head.x + dir.x, ny = head.y + dir.y;
    const willEat = nx === food.x && ny === food.y;

    const hitWall = nx < 0 || nx >= cols || ny < 0 || ny >= rows;
    let hitSelf = false;
    const checkLen = willEat ? snake.length : snake.length - 1;
    for (let i = 0; i < checkLen; i++) {
      if (snake[i].x === nx && snake[i].y === ny) { hitSelf = true; break; }
    }

    if (hitWall || hitSelf) {
      flashTimer = 0.4;
      sfx(170, 0.2, 'sawtooth', 0.06, 0.45);
      resetGame(false);
      return;
    }

    snake.unshift({ x: nx, y: ny });
    if (willEat) {
      const pts = food.kind === 'star' ? 25 : 10;
      score += pts;
      if (score > bestScore) {
        bestScore = score;
        try { localStorage.setItem('pw_snake_best', String(bestScore)); } catch {}
      }
      burst(nx, ny, food.kind === 'star' ? '#fde047' : '#fb7185');
      popups.push({ x: ox + (nx + 0.5) * cellSz, y: oy + (ny + 0.2) * cellSz, text: `+${pts}`, life: 1 });
      sfx(food.kind === 'star' ? 880 : 660, 0.08, 'triangle', 0.06, 1.45);
      spawnFood();
      syncHud();
    } else {
      snake.pop();
    }
  }

  function enqueueKeyDirection(cand) {
    const refDir = turnQueue.length > 0 ? turnQueue[turnQueue.length - 1] : dir;
    if ((cand.x !== refDir.x || cand.y !== refDir.y) &&
        (cand.x !== -refDir.x || cand.y !== -refDir.y) &&
        turnQueue.length < 2) {
      turnQueue.push(cand);
    }
  }

  for (const b of ctrlBtns) {
    b.onclick = () => {
      unlockAudio();
      setControlMode(b.dataset.m);
    };
  }
  muteBtn.onclick = () => { unlockAudio(); muted = !muted; syncHud(); };
  document.getElementById('resetBtn').onclick = () => { unlockAudio(); resetGame(false); };
  for (const b of diffBtns) {
    b.onclick = () => {
      unlockAudio();
      difficulty = b.dataset.d;
      try { localStorage.setItem('pw_snake_diff', difficulty); } catch {}
      syncHud();
    };
  }

  c.addEventListener('mousedown', e => {
    unlockAudio();
    if (controlMode === 'auto') setControlMode('cursor');
    pointerGrid = {
      x: Math.max(0, Math.min(cols - 1, Math.floor((e.clientX - ox) / cellSz))),
      y: Math.max(0, Math.min(rows - 1, Math.floor((e.clientY - oy) / cellSz)))
    };
  });

  window.addEventListener('mousemove', e => {
    if (!cursorReactive || controlMode !== 'cursor') return;
    pointerGrid = {
      x: Math.max(0, Math.min(cols - 1, Math.floor((e.clientX - ox) / cellSz))),
      y: Math.max(0, Math.min(rows - 1, Math.floor((e.clientY - oy) / cellSz)))
    };
  });

  window.addEventListener('keydown', e => {
    unlockAudio();
    if (e.code === 'Space' || e.key === ' ') {
      if (controlMode === 'keyboard') paused = !paused;
      return;
    }
    if (e.key === 'r' || e.key === 'R') {
      resetGame(false);
      return;
    }

    let cand = null;
    if (e.key === 'ArrowUp' || e.key === 'w' || e.key === 'W') cand = { x: 0, y: -1 };
    else if (e.key === 'ArrowDown' || e.key === 's' || e.key === 'S') cand = { x: 0, y: 1 };
    else if (e.key === 'ArrowLeft' || e.key === 'a' || e.key === 'A') cand = { x: -1, y: 0 };
    else if (e.key === 'ArrowRight' || e.key === 'd' || e.key === 'D') cand = { x: 1, y: 0 };

    if (cand) {
      if (controlMode !== 'keyboard') setControlMode('keyboard');
      if (paused) paused = false;
      enqueueKeyDirection(cand);
    }
  });

  function drawFood(now) {
    const bob = Math.sin(now * 0.0055) * 2.2;
    const pulse = 1 + 0.08 * Math.sin(now * 0.007);
    const fx = ox + (food.x + 0.5) * cellSz;
    const fy = oy + (food.y + 0.5) * cellSz + bob;
    const r = cellSz * 0.36 * pulse;

    if (food.kind === 'star') {
      ctx.fillStyle = 'rgba(250, 204, 21, 0.25)';
      ctx.beginPath();
      ctx.arc(fx, fy, r * 1.45, 0, Math.PI * 2);
      ctx.fill();

      ctx.fillStyle = '#facc15';
      ctx.strokeStyle = '#fef08a';
      ctx.lineWidth = 1.5;
      ctx.beginPath();
      for (let i = 0; i < 10; i++) {
        const ang = (i * Math.PI) / 5 - Math.PI * 0.5 + now * 0.002;
        const rad = (i % 2 === 0) ? r * 1.08 : r * 0.48;
        const px = fx + Math.cos(ang) * rad;
        const py = fy + Math.sin(ang) * rad;
        if (i === 0) ctx.moveTo(px, py); else ctx.lineTo(px, py);
      }
      ctx.closePath();
      ctx.fill();
      ctx.stroke();
      return;
    }

    ctx.fillStyle = 'rgba(244, 63, 94, 0.22)';
    ctx.beginPath();
    ctx.arc(fx, fy, r * 1.4, 0, Math.PI * 2);
    ctx.fill();

    const grad = ctx.createRadialGradient(fx - r * 0.3, fy - r * 0.3, r * 0.1, fx, fy, r);
    grad.addColorStop(0, '#ff8fa3');
    grad.addColorStop(0.55, '#f43f5e');
    grad.addColorStop(1, '#be123c');
    ctx.fillStyle = grad;
    ctx.beginPath();
    ctx.arc(fx, fy, r, 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = '#4ade80';
    ctx.beginPath();
    ctx.ellipse(fx + r * 0.25, fy - r * 0.95, r * 0.35, r * 0.18, -0.5, 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = 'rgba(255, 255, 255, 0.72)';
    ctx.beginPath();
    ctx.ellipse(fx - r * 0.32, fy - r * 0.32, r * 0.22, r * 0.14, -0.6, 0, Math.PI * 2);
    ctx.fill();
  }

  function drawAnimatedSnake(now, t) {
    if (snake.length === 0) return;

    const pts = [];
    for (let i = 0; i < snake.length; i++) {
      const cur = snake[i];
      const prev = prevSnake[Math.min(i, prevSnake.length - 1)] || cur;
      const ix = prev.x + (cur.x - prev.x) * t;
      const iy = prev.y + (cur.y - prev.y) * t;
      pts.push({
        x: ox + (ix + 0.5) * cellSz,
        y: oy + (iy + 0.5) * cellSz
      });
    }

    const headPt = pts[0];
    const tailPt = pts[pts.length - 1];
    const bodyWidth = cellSz * 0.68;

    ctx.save();
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';
    ctx.strokeStyle = 'rgba(0, 0, 0, 0.35)';
    ctx.lineWidth = bodyWidth + 4;
    ctx.beginPath();
    ctx.moveTo(pts[0].x, pts[0].y + 3);
    for (let i = 1; i < pts.length; i++) ctx.lineTo(pts[i].x, pts[i].y + 3);
    ctx.stroke();

    const bodyGrad = ctx.createLinearGradient(headPt.x, headPt.y, tailPt.x, tailPt.y);
    bodyGrad.addColorStop(0, '#a3e635');
    bodyGrad.addColorStop(0.45, '#22d3ee');
    bodyGrad.addColorStop(1, '#10b981');

    ctx.strokeStyle = '#064e3b';
    ctx.lineWidth = bodyWidth + 3;
    ctx.beginPath();
    ctx.moveTo(pts[0].x, pts[0].y);
    for (let i = 1; i < pts.length; i++) ctx.lineTo(pts[i].x, pts[i].y);
    ctx.stroke();

    ctx.strokeStyle = bodyGrad;
    ctx.lineWidth = bodyWidth;
    ctx.stroke();

    for (let i = 1; i < pts.length; i++) {
      const wave = 0.72 + 0.28 * Math.sin(now * 0.008 - i * 0.7);
      ctx.fillStyle = `rgba(255, 255, 255, ${(0.22 * wave).toFixed(2)})`;
      ctx.beginPath();
      ctx.arc(pts[i].x, pts[i].y, bodyWidth * 0.22 * wave, 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.restore();

    const ang = Math.atan2(dir.y, dir.x);
    const hr = bodyWidth * 0.56;
    ctx.save();
    ctx.translate(headPt.x, headPt.y);
    ctx.rotate(ang);

    const flick = Math.sin(now * 0.011);
    if (flick > 0.2) {
      const tLen = hr * (0.55 + 0.45 * flick);
      ctx.strokeStyle = '#fb7185';
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.moveTo(hr * 0.8, 0);
      ctx.lineTo(hr * 0.8 + tLen, 0);
      ctx.lineTo(hr * 0.8 + tLen + 4, -3.5);
      ctx.moveTo(hr * 0.8 + tLen, 0);
      ctx.lineTo(hr * 0.8 + tLen + 4, 3.5);
      ctx.stroke();
    }

    ctx.fillStyle = '#bef264';
    ctx.strokeStyle = '#064e3b';
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.ellipse(2, 0, hr * 1.12, hr * 0.96, 0, 0, Math.PI * 2);
    ctx.fill();
    ctx.stroke();

    const ex = hr * 0.28, ey = hr * 0.46, er = Math.max(3, hr * 0.30);
    for (const side of [-1, 1]) {
      ctx.fillStyle = '#ffffff';
      ctx.beginPath();
      ctx.arc(ex, side * ey, er, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = '#0f172a';
      ctx.beginPath();
      ctx.arc(ex + er * 0.25, side * ey, er * 0.52, 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.restore();
  }

  function drawScene(now, t) {
    ctx.drawImage(boardCache, 0, 0);
    drawFood(now);
    drawAnimatedSnake(now, t);

    for (const p of particles) {
      ctx.globalAlpha = Math.max(0, p.life);
      ctx.fillStyle = p.col;
      ctx.beginPath();
      ctx.arc(p.x, p.y, p.r, 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.globalAlpha = 1;

    ctx.font = '800 13px "Segoe UI", sans-serif';
    ctx.textAlign = 'center';
    for (const pop of popups) {
      ctx.globalAlpha = Math.max(0, pop.life);
      ctx.fillStyle = '#fde047';
      ctx.fillText(pop.text, pop.x, pop.y);
    }
    ctx.globalAlpha = 1;

    if (paused) {
      ctx.fillStyle = 'rgba(7, 19, 32, 0.48)';
      ctx.fillRect(ox, oy, cols * cellSz, rows * cellSz);
      ctx.fillStyle = '#f8fafc';
      ctx.font = '800 24px "Segoe UI", sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText('PAUSED (PRESS SPACE)', ox + cols * cellSz * 0.5, oy + rows * cellSz * 0.5);
    }

    if (flashTimer > 0) {
      ctx.fillStyle = `rgba(244, 63, 94, ${(flashTimer * 0.35).toFixed(2)})`;
      ctx.fillRect(0, 0, W, H);
    }
  }

  let lastTs = performance.now();
  function frame(now) {
    requestAnimationFrame(frame);
    const dt = Math.min(0.05, Math.max(0.001, (now - lastTs) / 1000));
    lastTs = now;

    if (flashTimer > 0) flashTimer = Math.max(0, flashTimer - dt);

    for (let i = particles.length - 1; i >= 0; i--) {
      const p = particles[i];
      p.x += p.vx * dt; p.y += p.vy * dt;
      p.life -= dt * 2.2;
      if (p.life <= 0) particles.splice(i, 1);
    }
    for (let i = popups.length - 1; i >= 0; i--) {
      const pop = popups[i];
      pop.y -= 28 * dt;
      pop.life -= dt * 1.4;
      if (pop.life <= 0) popups.splice(i, 1);
    }

    const stepSec = (DIFF_CFG[difficulty].stepMs / 1000) / speedScale;
    if (!paused) {
      stepAccum += dt;
      while (stepAccum >= stepSec) {
        stepAccum -= stepSec;
        stepSnake();
      }
    }

    const t = Math.min(1, stepAccum / stepSec);
    drawScene(now, t);
  }

  window.__pwInteractive = (spd, _inten, reactive) => {
    if (typeof spd === 'number' && !Number.isNaN(spd)) speedScale = Math.max(0.3, Math.min(2.5, spd));
    if (typeof reactive === 'boolean') cursorReactive = reactive;
  };
  window.__pwSetPerf = () => {};
  window.__pwResumeCheck = () => { lastTs = performance.now(); };

  window.addEventListener('resize', resize);
  resize();
  requestAnimationFrame(frame);
})();

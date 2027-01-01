(() => {
  'use strict';

  const bgCanvas = document.getElementById('bg');
  const bgCtx = bgCanvas.getContext('2d');
  const boardCanvas = document.getElementById('board');
  const ctx = boardCanvas.getContext('2d');

  const streakEl = document.getElementById('streakLabel');
  const levelEl = document.getElementById('levelLabel');
  const timerEl = document.getElementById('timerLabel');
  const typeBtn = document.getElementById('typeBtn');
  const autoBtn = document.getElementById('autoBtn');
  const muteBtn = document.getElementById('muteBtn');
  const diffBtns = Array.from(document.querySelectorAll('.seg-btn'));

  const DIFF_CFG = {
    Easy:   { n: 5, wpMin: 4, wpMax: 5 },
    Normal: { n: 6, wpMin: 6, wpMax: 7 },
    Hard:   { n: 7, wpMin: 8, wpMax: 10 }
  };
  const LEVEL_MODES = ['mixed', 'classic', 'obstacles', 'corridor'];
  const MODE_LABELS = {
    mixed: 'MODE: MIXED',
    classic: 'MODE: CLASSIC',
    obstacles: 'MODE: OBSTACLES',
    corridor: 'MODE: CORRIDOR'
  };

  let difficulty = 'Normal';
  try {
    const saved = localStorage.getItem('pw_oneline_diff');
    if (saved && DIFF_CFG[saved]) difficulty = saved;
  } catch {}

  let levelMode = 'mixed';
  try {
    const savedMode = localStorage.getItem('pw_oneline_mode');
    if (savedMode && MODE_LABELS[savedMode]) levelMode = savedMode;
  } catch {}

  let muted = false;
  let autoSolve = false;
  let speedScale = 1.0;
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

  function playNote(stepIdx, win = false) {
    if (muted || !audioCtx || audioCtx.state !== 'running') return;
    try {
      const now = audioCtx.currentTime;
      const scale = [293.66, 329.63, 392.00, 440.00, 493.88, 587.33, 659.25, 783.99];
      if (win) {
        [587.33, 739.99, 880.00, 1174.66].forEach((f, idx) => {
          const osc = audioCtx.createOscillator();
          const g = audioCtx.createGain();
          osc.type = 'sine';
          osc.frequency.setValueAtTime(f, now + idx * 0.06);
          g.gain.setValueAtTime(0.065, now + idx * 0.06);
          g.gain.exponentialRampToValueAtTime(0.001, now + idx * 0.06 + 0.24);
          osc.connect(g); g.connect(audioCtx.destination);
          osc.start(now + idx * 0.06); osc.stop(now + idx * 0.06 + 0.25);
        });
        return;
      }
      const osc = audioCtx.createOscillator();
      const g = audioCtx.createGain();
      osc.type = 'triangle';
      osc.frequency.setValueAtTime(scale[stepIdx % scale.length], now);
      g.gain.setValueAtTime(0.045, now);
      g.gain.exponentialRampToValueAtTime(0.001, now + 0.07);
      osc.connect(g); g.connect(audioCtx.destination);
      osc.start(now); osc.stop(now + 0.075);
    } catch {}
  }

  let bgLayer = document.createElement('canvas');
  let W = 1, H = 1, boardSize = 400, dpr = 1;

  function rebuildBg() {
    W = Math.max(320, window.innerWidth);
    H = Math.max(240, window.innerHeight);
    bgCanvas.width = W;
    bgCanvas.height = H;

    bgLayer.width = Math.max(180, W >> 2);
    bgLayer.height = Math.max(120, H >> 2);
    const sctx = bgLayer.getContext('2d');
    const base = sctx.createRadialGradient(
      bgLayer.width * 0.5, bgLayer.height * 0.5, 10,
      bgLayer.width * 0.5, bgLayer.height * 0.5, Math.max(bgLayer.width, bgLayer.height) * 0.74
    );
    base.addColorStop(0, '#172042');
    base.addColorStop(0.55, '#0d142c');
    base.addColorStop(1, '#060a16');
    sctx.fillStyle = base;
    sctx.fillRect(0, 0, bgLayer.width, bgLayer.height);

    const glows = [
      { x: 0.22, y: 0.30, r: 0.45, c: 'rgba(56, 189, 248, 0.14)' },
      { x: 0.78, y: 0.70, r: 0.48, c: 'rgba(139, 92, 246, 0.14)' },
      { x: 0.76, y: 0.24, r: 0.36, c: 'rgba(244, 63, 94, 0.09)' }
    ];
    for (const p of glows) {
      const gx = p.x * bgLayer.width, gy = p.y * bgLayer.height;
      const gr = p.r * Math.max(bgLayer.width, bgLayer.height);
      const grad = sctx.createRadialGradient(gx, gy, 2, gx, gy, gr);
      grad.addColorStop(0, p.c);
      grad.addColorStop(1, 'rgba(0,0,0,0)');
      sctx.fillStyle = grad;
      sctx.fillRect(0, 0, bgLayer.width, bgLayer.height);
    }

    bgCtx.drawImage(bgLayer, 0, 0, W, H);

    dpr = Math.min(1.25, window.devicePixelRatio || 1);
    const rect = boardCanvas.getBoundingClientRect();
    boardSize = Math.max(200, Math.round(Math.min(rect.width || 420, rect.height || 420)));
    boardCanvas.width = Math.round(boardSize * dpr);
    boardCanvas.height = Math.round(boardSize * dpr);
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }

  let gridN = 6;
  let level = 1;
  let streak = 0;
  let elapsedSec = 0;
  let blockedCells = new Set(); // "r,c"
  let playableTotal = 36;
  let solution = [];
  let waypoints = new Map();
  let waypointCells = [];
  let path = [];
  let dragging = false;
  let solvedFlash = 0;
  let autoStepTimer = 0;

  function keyOf(r, c) { return `${r},${c}`; }

  function buildBlockedPattern(n, shapeKind) {
    const blocked = new Set();
    if (shapeKind === 'classic') return blocked;

    if (shapeKind === 'corridor') {
      // Carve a clean 2x1 or 2x2 notch on an edge/corner while preserving parity
      const corner = (Math.random() * 4) | 0;
      const notch = corner === 0 ? [[0, 0], [0, 1]] :
                    corner === 1 ? [[0, n - 1], [0, n - 2]] :
                    corner === 2 ? [[n - 1, 0], [n - 1, 1]] :
                                   [[n - 1, n - 1], [n - 1, n - 2]];
      for (const [r, c] of notch) blocked.add(keyOf(r, c));
      return blocked;
    }

    // 'obstacles': place 1 or 2 balanced obstacle pairs (even count, non-trapping)
    const mid = Math.floor(n / 2);
    const presets = [
      [[1, 1], [n - 2, n - 2]],
      [[1, n - 2], [n - 2, 1]],
      [[mid, 1], [mid, n - 2]],
      [[1, mid], [n - 2, mid]]
    ];
    const pick = presets[(Math.random() * presets.length) | 0];
    for (const [r, c] of pick) blocked.add(keyOf(r, c));
    return blocked;
  }

  function generateHamiltonianPath(n, blocked) {
    const total = n * n - blocked.size;
    const dirs = [[1, 0], [-1, 0], [0, 1], [0, -1]];
    const validCells = [];
    for (let r = 0; r < n; r++) {
      for (let c = 0; c < n; c++) {
        if (!blocked.has(keyOf(r, c))) validCells.push({ r, c });
      }
    }

    for (let attempt = 0; attempt < 16; attempt++) {
      const visited = Array.from({ length: n }, () => new Uint8Array(n));
      for (let r = 0; r < n; r++) {
        for (let c = 0; c < n; c++) {
          if (blocked.has(keyOf(r, c))) visited[r][c] = 1;
        }
      }
      const start = validCells[(Math.random() * validCells.length) | 0];
      const stack = [{ r: start.r, c: start.c }];
      visited[start.r][start.c] = 1;
      let steps = 0;

      function degree(r, c) {
        let d = 0;
        for (const [dr, dc] of dirs) {
          const nr = r + dr, nc = c + dc;
          if (nr >= 0 && nr < n && nc >= 0 && nc < n && !visited[nr][nc]) d++;
        }
        return d;
      }

      function dfs() {
        if (stack.length === total) return true;
        if (++steps > 1400) return false;
        const cur = stack[stack.length - 1];
        const neighbors = [];
        for (const [dr, dc] of dirs) {
          const nr = cur.r + dr, nc = cur.c + dc;
          if (nr >= 0 && nr < n && nc >= 0 && nc < n && !visited[nr][nc]) {
            neighbors.push({ r: nr, c: nc, deg: degree(nr, nc), tie: Math.random() });
          }
        }
        neighbors.sort((a, b) => (a.deg - b.deg) || (a.tie - b.tie));
        for (const nb of neighbors) {
          visited[nb.r][nb.c] = 1;
          stack.push({ r: nb.r, c: nb.c });
          if (dfs()) return true;
          stack.pop();
          visited[nb.r][nb.c] = 0;
        }
        return false;
      }

      if (dfs()) return { path: stack, usedBlocked: blocked };
    }

    // Instant deterministic fallback (clear obstacles so puzzle is always 100% solvable in < 1ms)
    const fallback = [];
    for (let r = 0; r < n; r++) {
      for (let k = 0; k < n; k++) {
        const col = (r % 2 === 0) ? k : (n - 1 - k);
        fallback.push({ r, c: col });
      }
    }
    return { path: fallback, usedBlocked: new Set() };
  }

  function newPuzzle() {
    const cfg = DIFF_CFG[difficulty];
    gridN = cfg.n;
    const shapeKind = levelMode === 'mixed'
      ? ['classic', 'obstacles', 'corridor'][(Math.random() * 3) | 0]
      : levelMode;

    const candidateBlocked = buildBlockedPattern(gridN, shapeKind);
    const gen = generateHamiltonianPath(gridN, candidateBlocked);
    solution = gen.path;
    blockedCells = gen.usedBlocked;
    playableTotal = solution.length;

    const wpCount = Math.min(playableTotal, cfg.wpMin + ((Math.random() * (cfg.wpMax - cfg.wpMin + 1)) | 0));
    waypoints = new Map();
    waypointCells = [];
    const chosenIndices = [0];
    for (let i = 1; i < wpCount - 1; i++) {
      const ideal = Math.round((i / (wpCount - 1)) * (playableTotal - 1));
      const jitter = ((Math.random() * 3) | 0) - 1;
      const idx = Math.max(chosenIndices[chosenIndices.length - 1] + 1, Math.min(playableTotal - 2, ideal + jitter));
      chosenIndices.push(idx);
    }
    chosenIndices.push(playableTotal - 1);

    chosenIndices.forEach((solIdx, i) => {
      const cell = solution[solIdx];
      const num = i + 1;
      waypoints.set(keyOf(cell.r, cell.c), num);
      waypointCells.push({ r: cell.r, c: cell.c, num });
    });

    path = [{ r: solution[0].r, c: solution[0].c }];
    elapsedSec = 0;
    solvedFlash = 0;
    syncHud();
  }

  function syncHud() {
    levelEl.textContent = `LV ${String(level).padStart(2, '0')}`;
    streakEl.textContent = streak > 0 ? `STREAK: ${streak}` : 'START YOUR STREAK';
    const mins = Math.floor(elapsedSec / 60);
    const secs = Math.floor(elapsedSec % 60);
    timerEl.textContent = `${mins}:${String(secs).padStart(2, '0')}`;
    typeBtn.textContent = MODE_LABELS[levelMode];
    autoBtn.textContent = autoSolve ? 'AUTO: ON' : 'AUTO: OFF';
    autoBtn.className = 'pill-btn' + (autoSolve ? ' active' : '');
    muteBtn.textContent = muted ? 'SFX: OFF' : 'SFX: ON';
    for (const b of diffBtns) b.classList.toggle('active', b.dataset.d === difficulty);
  }

  function highestVisitedWaypoint() {
    let maxWp = 1;
    for (const cell of path) {
      const wp = waypoints.get(keyOf(cell.r, cell.c));
      if (wp && wp > maxWp) maxWp = wp;
    }
    return maxWp;
  }

  function canStepTo(r, c) {
    if (r < 0 || r >= gridN || c < 0 || c >= gridN) return false;
    if (blockedCells.has(keyOf(r, c))) return false;
    if (path.length === 0) return waypoints.get(keyOf(r, c)) === 1;
    const head = path[path.length - 1];
    if (Math.abs(head.r - r) + Math.abs(head.c - c) !== 1) return false;
    if (path.some(p => p.r === r && p.c === c)) return false;

    const wp = waypoints.get(keyOf(r, c));
    if (wp && wp !== highestVisitedWaypoint() + 1) return false;
    return true;
  }

  function checkSolved() {
    if (path.length !== playableTotal) return false;
    const last = path[path.length - 1];
    return waypoints.get(keyOf(last.r, last.c)) === waypointCells.length;
  }

  function tryAdvanceTo(r, c) {
    if (solvedFlash > 0) return;

    if (path.length >= 2) {
      const prev = path[path.length - 2];
      if (prev.r === r && prev.c === c) {
        path.pop();
        playNote(path.length);
        return;
      }
    }

    if (canStepTo(r, c)) {
      path.push({ r, c });
      if (checkSolved()) {
        solvedFlash = 1.0;
        streak++;
        level++;
        playNote(0, true);
      } else {
        playNote(path.length);
      }
    }
  }

  function cellFromPointer(clientX, clientY) {
    const rect = boardCanvas.getBoundingClientRect();
    const x = clientX - rect.left;
    const y = clientY - rect.top;
    const pad = 8;
    const inner = Math.max(1, rect.width - pad * 2);
    const cellSz = inner / gridN;
    const col = Math.floor((x - pad) / cellSz);
    const row = Math.floor((y - pad) / cellSz);
    if (row < 0 || row >= gridN || col < 0 || col >= gridN) return null;
    if (blockedCells.has(keyOf(row, col))) return null;
    return { r: row, c: col };
  }

  boardCanvas.addEventListener('mousedown', e => {
    unlockAudio();
    const cell = cellFromPointer(e.clientX, e.clientY);
    if (!cell) return;
    dragging = true;
    const idx = path.findIndex(p => p.r === cell.r && p.c === cell.c);
    if (idx >= 0 && idx < path.length - 1) {
      path.splice(idx + 1);
      playNote(path.length);
      return;
    }
    tryAdvanceTo(cell.r, cell.c);
  });

  window.addEventListener('mousemove', e => {
    if (!dragging) return;
    const cell = cellFromPointer(e.clientX, e.clientY);
    if (!cell) return;
    const head = path[path.length - 1];
    if (!head || (head.r === cell.r && head.c === cell.c)) return;
    tryAdvanceTo(cell.r, cell.c);
  });

  window.addEventListener('mouseup', () => { dragging = false; });

  window.addEventListener('keydown', e => {
    const h = path[path.length - 1];
    if (e.key === 'ArrowUp' || e.key === 'w' || e.key === 'W') { unlockAudio(); if (h) tryAdvanceTo(h.r - 1, h.c); }
    else if (e.key === 'ArrowDown' || e.key === 's' || e.key === 'S') { unlockAudio(); if (h) tryAdvanceTo(h.r + 1, h.c); }
    else if (e.key === 'ArrowLeft' || e.key === 'a' || e.key === 'A') { unlockAudio(); if (h) tryAdvanceTo(h.r, h.c - 1); }
    else if (e.key === 'ArrowRight' || e.key === 'd' || e.key === 'D') { unlockAudio(); if (h) tryAdvanceTo(h.r, h.c + 1); }
    else if (e.key === 'z' || e.key === 'Z' || e.key === 'Backspace') { if (path.length > 1) path.pop(); }
  });

  for (const b of diffBtns) {
    b.onclick = () => {
      unlockAudio();
      difficulty = b.dataset.d;
      try { localStorage.setItem('pw_oneline_diff', difficulty); } catch {}
      newPuzzle();
    };
  }
  typeBtn.onclick = () => {
    unlockAudio();
    const idx = LEVEL_MODES.indexOf(levelMode);
    levelMode = LEVEL_MODES[(idx + 1) % LEVEL_MODES.length];
    try { localStorage.setItem('pw_oneline_mode', levelMode); } catch {}
    newPuzzle();
  };
  document.getElementById('undoBtn').onclick = () => {
    unlockAudio();
    if (path.length > 1 && solvedFlash <= 0) { path.pop(); playNote(path.length); }
  };
  document.getElementById('hintBtn').onclick = () => {
    unlockAudio();
    if (solvedFlash > 0) return;
    let matchLen = 0;
    while (matchLen < path.length && matchLen < solution.length &&
           path[matchLen].r === solution[matchLen].r && path[matchLen].c === solution[matchLen].c) {
      matchLen++;
    }
    if (matchLen < path.length) path = solution.slice(0, Math.max(1, matchLen));
    const target = Math.min(solution.length, path.length + 2);
    path = solution.slice(0, target).map(p => ({ r: p.r, c: p.c }));
    playNote(path.length);
    if (checkSolved()) { solvedFlash = 1.0; streak++; level++; playNote(0, true); }
  };
  document.getElementById('clearBtn').onclick = () => {
    unlockAudio();
    if (solvedFlash <= 0) path = [{ r: solution[0].r, c: solution[0].c }];
  };
  document.getElementById('newBtn').onclick = () => { unlockAudio(); newPuzzle(); };
  autoBtn.onclick = () => { unlockAudio(); autoSolve = !autoSolve; syncHud(); };
  muteBtn.onclick = () => { unlockAudio(); muted = !muted; syncHud(); };

  function drawBoard(now) {
    ctx.clearRect(0, 0, boardSize, boardSize);
    const pad = 8;
    const inner = boardSize - pad * 2;
    const cellSz = inner / gridN;
    const gap = Math.max(3, cellSz * 0.09);

    const visitedSet = new Set(path.map(p => keyOf(p.r, p.c)));

    for (let r = 0; r < gridN; r++) {
      for (let c = 0; c < gridN; c++) {
        const k = keyOf(r, c);
        const x = pad + c * cellSz + gap * 0.5;
        const y = pad + r * cellSz + gap * 0.5;
        const s = cellSz - gap;

        if (blockedCells.has(k)) {
          ctx.fillStyle = '#0f172a';
          ctx.strokeStyle = 'rgba(148, 163, 184, 0.16)';
          ctx.lineWidth = 1;
          ctx.beginPath();
          ctx.roundRect(x, y, s, s, 8);
          ctx.fill();
          ctx.stroke();

          ctx.strokeStyle = 'rgba(100, 116, 139, 0.35)';
          ctx.lineWidth = 1.6;
          ctx.beginPath();
          ctx.moveTo(x + s * 0.32, y + s * 0.32);
          ctx.lineTo(x + s * 0.68, y + s * 0.68);
          ctx.moveTo(x + s * 0.68, y + s * 0.32);
          ctx.lineTo(x + s * 0.32, y + s * 0.68);
          ctx.stroke();
          continue;
        }

        const isVisited = visitedSet.has(k);
        ctx.fillStyle = isVisited ? 'rgba(56, 189, 248, 0.12)' : 'rgba(255, 255, 255, 0.038)';
        ctx.strokeStyle = isVisited ? 'rgba(56, 189, 248, 0.34)' : 'rgba(148, 163, 184, 0.10)';
        ctx.lineWidth = 1;
        ctx.beginPath();
        ctx.roundRect(x, y, s, s, 8);
        ctx.fill();
        ctx.stroke();
      }
    }

    if (path.length >= 2) {
      ctx.save();
      ctx.lineCap = 'round';
      ctx.lineJoin = 'round';

      const first = path[0];
      const last = path[path.length - 1];
      const grad = ctx.createLinearGradient(
        pad + (first.c + 0.5) * cellSz,
        pad + (first.r + 0.5) * cellSz,
        pad + (last.c + 0.5) * cellSz,
        pad + (last.r + 0.5) * cellSz
      );
      if (solvedFlash > 0) {
        grad.addColorStop(0, '#34d399');
        grad.addColorStop(1, '#a3e635');
      } else {
        grad.addColorStop(0, '#22d3ee');
        grad.addColorStop(0.55, '#818cf8');
        grad.addColorStop(1, '#f472b6');
      }

      ctx.strokeStyle = solvedFlash > 0 ? 'rgba(52, 211, 153, 0.25)' : 'rgba(56, 189, 248, 0.22)';
      ctx.lineWidth = cellSz * 0.44;
      ctx.beginPath();
      path.forEach((p, idx) => {
        const cx = pad + (p.c + 0.5) * cellSz;
        const cy = pad + (p.r + 0.5) * cellSz;
        if (idx === 0) ctx.moveTo(cx, cy);
        else ctx.lineTo(cx, cy);
      });
      ctx.stroke();

      ctx.strokeStyle = grad;
      ctx.lineWidth = cellSz * 0.26;
      ctx.stroke();

      ctx.fillStyle = '#f8fafc';
      for (let i = 0; i < path.length; i++) {
        const p = path[i];
        const cx = pad + (p.c + 0.5) * cellSz;
        const cy = pad + (p.r + 0.5) * cellSz;
        ctx.beginPath();
        ctx.arc(cx, cy, i === path.length - 1 ? 4.5 : 2.1, 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.restore();
    }

    // Active head pulse ring
    if (path.length >= 1 && solvedFlash <= 0) {
      const head = path[path.length - 1];
      const hx = pad + (head.c + 0.5) * cellSz;
      const hy = pad + (head.r + 0.5) * cellSz;
      const pr = cellSz * (0.28 + 0.06 * Math.sin(now * 0.008));
      ctx.strokeStyle = 'rgba(244, 114, 182, 0.65)';
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.arc(hx, hy, pr, 0, Math.PI * 2);
      ctx.stroke();
    }

    // Waypoints
    for (const wp of waypointCells) {
      const cx = pad + (wp.c + 0.5) * cellSz;
      const cy = pad + (wp.r + 0.5) * cellSz;
      const box = cellSz * 0.50;
      const isVisited = visitedSet.has(keyOf(wp.r, wp.c));

      ctx.fillStyle = isVisited
        ? (solvedFlash > 0 ? '#34d399' : '#38bdf8')
        : '#e2e8f0';
      ctx.beginPath();
      ctx.roundRect(cx - box * 0.5, cy - box * 0.5, box, box, box * 0.28);
      ctx.fill();

      ctx.fillStyle = '#0f172a';
      ctx.font = `800 ${Math.round(cellSz * 0.25)}px "Segoe UI", Consolas, sans-serif`;
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText(String(wp.num), cx, cy + 1);
    }
  }

  let lastTs = performance.now();
  let secAccum = 0;
  function frame(now) {
    requestAnimationFrame(frame);
    const dt = Math.min(0.05, Math.max(0.001, (now - lastTs) / 1000)) * speedScale;
    lastTs = now;

    if (solvedFlash > 0) {
      solvedFlash -= dt * 1.1;
      if (solvedFlash <= 0) newPuzzle();
    } else {
      secAccum += dt;
      if (secAccum >= 1) {
        secAccum -= 1;
        elapsedSec++;
        const mins = Math.floor(elapsedSec / 60);
        const secs = Math.floor(elapsedSec % 60);
        timerEl.textContent = `${mins}:${String(secs).padStart(2, '0')}`;
      }

      if (autoSolve) {
        autoStepTimer += dt;
        if (autoStepTimer >= 0.14) {
          autoStepTimer = 0;
          let matchLen = 0;
          while (matchLen < path.length && matchLen < solution.length &&
                 path[matchLen].r === solution[matchLen].r && path[matchLen].c === solution[matchLen].c) {
            matchLen++;
          }
          if (matchLen < path.length) {
            path = solution.slice(0, Math.max(1, matchLen));
          } else if (path.length < solution.length) {
            const nxt = solution[path.length];
            tryAdvanceTo(nxt.r, nxt.c);
          }
        }
      }
    }

    drawBoard(now);
  }

  window.__pwInteractive = (spd) => {
    if (typeof spd === 'number' && !Number.isNaN(spd)) speedScale = Math.max(0.3, Math.min(2.5, spd));
  };
  window.__pwSetPerf = () => {};
  window.__pwResumeCheck = () => { lastTs = performance.now(); };

  window.addEventListener('resize', rebuildBg);
  rebuildBg();
  newPuzzle();
  requestAnimationFrame(frame);
})();

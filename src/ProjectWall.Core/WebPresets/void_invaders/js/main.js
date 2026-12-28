(() => {
  'use strict';

  const bgC = document.getElementById('bg');
  const bgCtx = bgC.getContext('2d');
  const gameC = document.getElementById('game');
  const ctx = gameC.getContext('2d');
  const stage = document.getElementById('stage');
  const scanEl = document.getElementById('scanlines');

  const DIFF = {
    Easy:   { lives: 5, stepMul: 0.78, fireRate: 0.85, bulletSpd: 108, beamRate: 0.45, waveRamp: 0.06 },
    Normal: { lives: 3, stepMul: 1.00, fireRate: 1.35, bulletSpd: 142, beamRate: 0.85, waveRamp: 0.11 },
    Hard:   { lives: 2, stepMul: 1.32, fireRate: 2.05, bulletSpd: 185, beamRate: 1.35, waveRamp: 0.17 }
  };

  let difficulty = 'Normal';
  try {
    const d = localStorage.getItem('pw_void_diff');
    if (d && DIFF[d]) difficulty = d;
  } catch {}

  let targetResH = 360;
  let skin = 'ace';
  let songIdx = 0;
  let autofire = true;
  let showScanlines = true;
  let showCurve = true;
  let showBunkers = true;
  let marginBottom = 48;

  let VW = 640, VH = 360;
  let stars = [];
  let meteor = { on: false, x: 0, y: 0, vx: 0, vy: 0, life: 0, nextIn: 5 };
  let nebulaCanvas = document.createElement('canvas');

  function rebuildViewport(preserveBunkers = false) {
    const oldVW = VW, oldVH = VH;
    const winW = Math.max(320, window.innerWidth);
    const winH = Math.max(240, window.innerHeight);
    bgC.width = winW; bgC.height = winH;
    VH = targetResH;
    VW = Math.max(320, Math.round((winW / winH) * VH));
    gameC.width = VW;
    gameC.height = VH;
    ctx.imageSmoothingEnabled = false;

    if (preserveBunkers && oldVW > 0 && oldVH > 0 && (oldVW !== VW || oldVH !== VH) && typeof aliens !== 'undefined') {
      const sx = VW / oldVW, sy = VH / oldVH;
      playerX = Math.max(24, Math.min(VW - 24, playerX * sx));
      targetPlayerX = Math.max(24, Math.min(VW - 24, targetPlayerX * sx));
      let minAX = Infinity, maxAX = -Infinity;
      for (const a of aliens) {
        a.x *= sx; a.y *= sy;
        if (a.alive) { minAX = Math.min(minAX, a.x); maxAX = Math.max(maxAX, a.x); }
      }
      if (minAX < 28) { const shift = 28 - minAX; for (const a of aliens) a.x += shift; }
      else if (maxAX > VW - 28) { const shift = (VW - 28) - maxAX; for (const a of aliens) a.x += shift; }
      for (const b of playerBullets) { b.x *= sx; b.y *= sy; }
      for (const eb of enemyBullets) { eb.x *= sx; eb.y *= sy; }
      for (const cr of crates) { cr.x *= sx; cr.y *= sy; }
      for (const p of particles) { p.x *= sx; p.y *= sy; }
      ufo.x *= sx; ufo.y *= sy;
      if (showBunkers && bunkers.length > 0) {
        const py = getFloorY() - 36;
        for (const bk of bunkers) { bk.x = Math.round(bk.x * sx); bk.y = py; }
      }
    }

    nebulaCanvas.width = Math.max(160, winW >> 2);
    nebulaCanvas.height = Math.max(90, winH >> 2);
    const nctx = nebulaCanvas.getContext('2d');
    nctx.fillStyle = '#0b0816';
    nctx.fillRect(0, 0, nebulaCanvas.width, nebulaCanvas.height);
    const clouds = [
      { x: 0.24, y: 0.36, r: 0.58, c: 'rgba(88, 28, 135, 0.28)' },
      { x: 0.74, y: 0.56, r: 0.62, c: 'rgba(30, 58, 138, 0.26)' },
      { x: 0.50, y: 0.20, r: 0.46, c: 'rgba(131, 24, 67, 0.18)' }
    ];
    for (const cl of clouds) {
      const gx = cl.x * nebulaCanvas.width, gy = cl.y * nebulaCanvas.height;
      const gr = cl.r * Math.max(nebulaCanvas.width, nebulaCanvas.height);
      const grad = nctx.createRadialGradient(gx, gy, 2, gx, gy, gr);
      grad.addColorStop(0, cl.c);
      grad.addColorStop(1, 'rgba(0,0,0,0)');
      nctx.fillStyle = grad;
      nctx.fillRect(0, 0, nebulaCanvas.width, nebulaCanvas.height);
    }

    stars = Array.from({ length: 140 }, (_, i) => ({
      x: Math.random() * winW,
      y: Math.random() * winH,
      layer: (i % 3) + 1,
      ph: Math.random() * 6.28
    }));
  }
  window.addEventListener('resize', () => { rebuildViewport(true); });
  rebuildViewport();

  // Multi-tone Shaded Pixel Sprites (0=transparent, 1=primary, 2=highlight, 3=core/eye, 4=shadow, 5=accent)
  const PLAYER_ACE = [
    [
      '0000001000000',
      '0000012100000',
      '0000013100000',
      '0004012104000',
      '0011012101100',
      '0121113111210',
      '1221412141221',
      '1514113114151',
      '1004014104001',
      '0000052500000'
    ],
    [
      '0000001000000',
      '0000012100000',
      '0000013100000',
      '0004012104000',
      '0011012101100',
      '0121113111210',
      '1221412141221',
      '1514113114151',
      '1004014104001',
      '0000025200000'
    ]
  ];

  const PLAYER_ROTOR = [
    [
      '2222221222222',
      '0000001000000',
      '0000112110000',
      '0001233321000',
      '0011122211100',
      '0151411141510',
      '0100014100010',
      '1110052500111'
    ],
    [
      '0002221222000',
      '0000001000000',
      '0000112110000',
      '0001233321000',
      '0011122211100',
      '0151411141510',
      '0100014100010',
      '1110025200111'
    ]
  ];

  const DRONE_SPRITES = [
    [ // Rank 0: Abyssal Watcher
      [
        '000011110000',
        '001122221100',
        '011233332110',
        '114112211411',
        '111111111111',
        '101104401101',
        '101000000101',
        '000110011000'
      ],
      [
        '000011110000',
        '001122221100',
        '011233332110',
        '114112211411',
        '111111111111',
        '011104401110',
        '010100001010',
        '100011110001'
      ]
    ],
    [ // Rank 1: Prism Stalker
      [
        '001000000100',
        '000100001000',
        '001111111100',
        '011231132110',
        '111112211111',
        '101411114101',
        '101000000101',
        '000110011000'
      ],
      [
        '001000000100',
        '100100001001',
        '101111111101',
        '111231132111',
        '111112211111',
        '011411114110',
        '001000000100',
        '010000000010'
      ]
    ],
    [ // Rank 2: Scarab Drone
      [
        '000111111000',
        '011122221110',
        '111111111111',
        '113314413311',
        '111111111111',
        '001110011100',
        '011001100110',
        '110000000011'
      ],
      [
        '000111111000',
        '011122221110',
        '111111111111',
        '113314413311',
        '111111111111',
        '001110011100',
        '010011110010',
        '001100001100'
      ]
    ]
  ];

  const DREADNOUGHT_SPRITE = [
    '000000111111000000',
    '000011223322110000',
    '001111411114111100',
    '011231131131132110',
    '111111111111111111',
    '001114001100411100',
    '000100002200001000'
  ];

  function drawSprite(sprite, x, y, scale, pal) {
    const h = sprite.length, w = sprite[0].length;
    const ox = Math.round(x - (w * scale) * 0.5);
    const oy = Math.round(y - (h * scale) * 0.5);
    for (let r = 0; r < h; r++) {
      const row = sprite[r];
      for (let col = 0; col < w; col++) {
        const ch = row[col];
        if (ch === '0') continue;
        ctx.fillStyle = pal[ch] || pal['1'];
        ctx.fillRect(ox + col * scale, oy + r * scale, scale, scale);
      }
    }
  }

  let audioCtx = null, audioEnabled = false, nextNoteAt = 0, stepIdx = 0;
  const SONGS = [
    [220, 261.6, 329.6, 392, 329.6, 261.6, 293.7, 349.2],
    [196, 246.9, 293.7, 392, 440, 392, 293.7, 246.9],
    [261.6, 329.6, 392, 523.2, 440, 392, 329.6, 293.7]
  ];
  function ensureAudio() {
    try {
      if (!audioCtx) {
        const AC = window.AudioContext || window.webkitAudioContext;
        if (AC) audioCtx = new AC();
      }
      if (audioCtx && audioCtx.state === 'suspended') audioCtx.resume().catch(() => {});
    } catch {}
  }
  function tone(freq, dur, type = 'square', vol = 0.04, slide = 1) {
    if (!audioEnabled || !audioCtx || audioCtx.state !== 'running') return;
    try {
      const now = audioCtx.currentTime;
      const o = audioCtx.createOscillator();
      const g = audioCtx.createGain();
      o.type = type;
      o.frequency.setValueAtTime(freq, now);
      if (slide !== 1) o.frequency.exponentialRampToValueAtTime(Math.max(40, freq * slide), now + dur);
      g.gain.setValueAtTime(vol, now);
      g.gain.exponentialRampToValueAtTime(0.001, now + dur);
      o.connect(g); g.connect(audioCtx.destination);
      o.start(now); o.stop(now + dur);
    } catch {}
  }
  function tickChiptune() {
    if (!audioEnabled || !audioCtx || audioCtx.state !== 'running') return;
    const now = audioCtx.currentTime;
    if (now < nextNoteAt) return;
    nextNoteAt = now + 0.19;
    const melody = SONGS[songIdx];
    const f = melody[stepIdx % melody.length];
    tone(f, 0.14, 'square', 0.018, 1);
    if ((stepIdx & 1) === 0) tone(f * 0.5, 0.16, 'triangle', 0.022, 1);
    stepIdx++;
  }

  let manualMode = false, lastManualInput = 0;
  let score = 0, highScore = 0, wave = 1, lives = DIFF[difficulty].lives;
  let playerX = VW * 0.5, targetPlayerX = VW * 0.5, invulnTimer = 0, rapidTimer = 0, spreadTimer = 0;
  let fireCooldown = 0, animFrame = 0, animTimer = 0, gameOverTimer = 0;
  let aliens = [], alienDir = 1, stepTimer = 0;
  let playerBullets = [], enemyBullets = [], crates = [], particles = [], bunkers = [];
  let ufo = { active: false, x: 0, y: 34, vx: 65, state: 'idle', timer: 0, nextSpawn: 8, hp: 3 };
  const keys = { left: false, right: false, fire: false };

  function initBunkers() {
    bunkers = [];
    if (!showBunkers) return;
    const count = 4;
    const gw = 16, gh = 10, p = 2;
    const totalSpan = VW * 0.72;
    const startX = (VW - totalSpan) * 0.5;
    const py = getFloorY() - 36;
    for (let b = 0; b < count; b++) {
      const bx = Math.round(startX + (b + 0.5) * (totalSpan / count) - (gw * p) * 0.5);
      const grid = [];
      for (let r = 0; r < gh; r++) {
        const row = [];
        for (let c = 0; c < gw; c++) {
          const cutArch = r >= 6 && c >= 5 && c <= 10;
          const cutCorner = (r === 0 && (c < 2 || c > gw - 3));
          row.push(!(cutArch || cutCorner));
        }
        grid.push(row);
      }
      bunkers.push({ x: bx, y: py, p, gw, gh, grid });
    }
  }

  function getFloorY() {
    const winH = Math.max(240, window.innerHeight);
    const scaledMargin = Math.round((marginBottom / winH) * VH);
    return VH - Math.max(18, scaledMargin + 16);
  }

  function spawnWave(resetRun = false) {
    const cfg = DIFF[difficulty];
    if (resetRun) {
      score = 0; wave = 1; lives = cfg.lives;
      rapidTimer = 0; spreadTimer = 0; invulnTimer = 1.6;
      fireCooldown = 0; gameOverTimer = 0;
      crates = []; playerBullets = []; enemyBullets = []; particles = [];
      keys.left = false; keys.right = false; keys.fire = false;
      ufo.active = false; ufo.state = 'idle'; ufo.timer = 0; ufo.nextSpawn = 7;
      playerX = VW * 0.5; targetPlayerX = VW * 0.5;
      initBunkers();
    }
    aliens = [];
    const cols = 10, rows = 4;
    const spacingX = Math.min(34, (VW * 0.64) / cols);
    const ox = (VW - (cols - 1) * spacingX) * 0.5;
    for (let r = 0; r < rows; r++) {
      for (let c = 0; c < cols; c++) {
        aliens.push({
          x: ox + c * spacingX,
          y: 54 + r * 24,
          rank: r === 0 ? 0 : (r === 1 ? 1 : 2),
          alive: true
        });
      }
    }
    alienDir = 1;
    stepTimer = 0;
  }

  initBunkers();
  spawnWave(true);

  const modeBtn = document.getElementById('modeBtn');
  const audioBtn = document.getElementById('audioBtn');
  const audioLbl = document.getElementById('audioLbl');
  const cfgBtn = document.getElementById('cfgBtn');
  const drawer = document.getElementById('drawer');
  const diffBtns = Array.from(document.querySelectorAll('.d-btn'));

  function syncHud() {
    modeBtn.textContent = manualMode ? 'AUTO (MANUAL)' : 'CLICK TO PLAY';
    modeBtn.classList.toggle('manual', manualMode);
    for (const b of diffBtns) b.classList.toggle('active', b.dataset.d === difficulty);
  }
  syncHud();

  modeBtn.onclick = () => {
    ensureAudio();
    manualMode = !manualMode;
    lastManualInput = performance.now();
    syncHud();
  };
  audioBtn.onclick = () => {
    ensureAudio();
    audioEnabled = !audioEnabled;
    if (audioLbl) audioLbl.textContent = audioEnabled ? 'ON' : 'OFF';
  };
  cfgBtn.onclick = () => { ensureAudio(); drawer.classList.toggle('open'); };
  for (const b of diffBtns) {
    b.onclick = () => {
      difficulty = b.dataset.d;
      try { localStorage.setItem('pw_void_diff', difficulty); } catch {}
      spawnWave(true);
      syncHud();
    };
  }
  document.getElementById('resSel').onchange = e => { targetResH = Number(e.target.value); rebuildViewport(true); };
  document.getElementById('skinSel').onchange = e => { skin = e.target.value; };
  document.getElementById('songSel').onchange = e => { songIdx = Number(e.target.value); };
  document.getElementById('autoFireChk').onchange = e => { autofire = e.target.checked; };
  document.getElementById('scanChk').onchange = e => { showScanlines = e.target.checked; scanEl.style.display = showScanlines ? 'block' : 'none'; };
  document.getElementById('curveChk').onchange = e => { showCurve = e.target.checked; stage.classList.toggle('curved', showCurve); };
  document.getElementById('bunkChk').onchange = e => { showBunkers = e.target.checked; initBunkers(); };
  document.getElementById('marginRng').oninput = e => { marginBottom = Number(e.target.value); initBunkers(); };
  stage.classList.toggle('curved', showCurve);

  window.addEventListener('mousemove', e => {
    targetPlayerX = (e.clientX / Math.max(1, window.innerWidth)) * VW;
    if (manualMode) lastManualInput = performance.now();
  });
  window.addEventListener('mousedown', e => {
    if (e.target.closest('.hud-top') || e.target.closest('.drawer')) return;
    ensureAudio();
    targetPlayerX = (e.clientX / Math.max(1, window.innerWidth)) * VW;
    lastManualInput = performance.now();
    if (!manualMode) {
      manualMode = true;
      syncHud();
    } else if (fireCooldown <= 0) {
      shootPlayer();
    }
  });
  window.addEventListener('keydown', e => {
    ensureAudio();
    if (e.key === 'ArrowLeft' || e.key === 'a' || e.key === 'A') { keys.left = true; manualMode = true; lastManualInput = performance.now(); syncHud(); }
    if (e.key === 'ArrowRight' || e.key === 'd' || e.key === 'D') { keys.right = true; manualMode = true; lastManualInput = performance.now(); syncHud(); }
    if (e.code === 'Space') { keys.fire = true; manualMode = true; lastManualInput = performance.now(); syncHud(); }
  });
  window.addEventListener('keyup', e => {
    if (e.key === 'ArrowLeft' || e.key === 'a' || e.key === 'A') keys.left = false;
    if (e.key === 'ArrowRight' || e.key === 'd' || e.key === 'D') keys.right = false;
    if (e.code === 'Space') keys.fire = false;
  });

  function shootPlayer() {
    const py = getFloorY();
    const cd = rapidTimer > 0 ? 0.14 : 0.28;
    fireCooldown = cd;
    playerBullets.push({ x: playerX, y: py - 10, vx: 0, vy: -260 });
    if (spreadTimer > 0) {
      playerBullets.push({ x: playerX - 6, y: py - 8, vx: -58, vy: -245 });
      playerBullets.push({ x: playerX + 6, y: py - 8, vx:  58, vy: -245 });
    }
    tone(740, 0.06, 'square', 0.035, 0.45);
  }

  function addBurst(x, y, col, count = 10) {
    for (let i = 0; i < count; i++) {
      const a = Math.random() * Math.PI * 2;
      const s = 25 + Math.random() * 95;
      particles.push({ x, y, vx: Math.cos(a) * s, vy: Math.sin(a) * s, life: 1, col });
    }
    if (particles.length > 260) particles.splice(0, particles.length - 260);
  }

  function damageBunkers(x, y, radius = 3) {
    for (const bk of bunkers) {
      const lx = Math.floor((x - bk.x) / bk.p);
      const ly = Math.floor((y - bk.y) / bk.p);
      if (lx < -radius || lx >= bk.gw + radius || ly < -radius || ly >= bk.gh + radius) continue;
      let hit = false;
      for (let r = Math.max(0, ly - radius); r <= Math.min(bk.gh - 1, ly + radius); r++) {
        for (let c = Math.max(0, lx - radius); c <= Math.min(bk.gw - 1, lx + radius); c++) {
          if (bk.grid[r][c]) {
            hit = true;
            if ((r - ly) * (r - ly) + (c - lx) * (c - lx) <= radius * radius) {
              bk.grid[r][c] = false;
            }
          }
        }
      }
      if (hit) return true;
    }
    return false;
  }

  function hitPlayer() {
    if (invulnTimer > 0 || gameOverTimer > 0) return;
    const py = getFloorY();
    addBurst(playerX, py, '#38bdf8', 18);
    tone(140, 0.28, 'sawtooth', 0.06, 0.3);
    lives--;
    invulnTimer = 2.0;
    if (lives <= 0) {
      if (!manualMode) {
        lives = DIFF[difficulty].lives;
        score = Math.max(0, score - 250);
      } else {
        lives = 0;
        gameOverTimer = 1.6;
        ufo.active = false;
        ufo.state = 'idle';
        playerBullets = [];
        enemyBullets = [];
      }
    }
  }

  let lastT = performance.now();
  function loop(now) {
    try {
    const dt = Math.min(0.035, Math.max(0.004, (now - lastT) / 1000));
    lastT = now;
    const cfg = DIFF[difficulty];
    const py = getFloorY();

    tickChiptune();

    if (gameOverTimer > 0) {
      gameOverTimer -= dt;
      if (gameOverTimer <= 0) {
        spawnWave(true);
      }
    }

    if (manualMode && now - lastManualInput > 20000) {
      manualMode = false;
      syncHud();
    }

    if (invulnTimer > 0) invulnTimer = Math.max(0, invulnTimer - dt);
    if (rapidTimer > 0) rapidTimer = Math.max(0, rapidTimer - dt);
    if (spreadTimer > 0) spreadTimer = Math.max(0, spreadTimer - dt);
    if (fireCooldown > 0) fireCooldown = Math.max(0, fireCooldown - dt);

    animTimer += dt;
    if (animTimer > 0.34) { animTimer = 0; animFrame ^= 1; }

    if (gameOverTimer <= 0) {
    if (!manualMode) {
      let desiredX = playerX;
      let threatX = null, minDanger = 9999;
      if (ufo.active && (ufo.state === 'charge' || ufo.state === 'beam') && Math.abs(ufo.x - playerX) < 34) {
        desiredX = ufo.x > VW * 0.5 ? ufo.x - 54 : ufo.x + 54;
      } else {
        for (const eb of enemyBullets) {
          const dy = py - eb.y;
          if (dy > 0 && dy < 95 && Math.abs(eb.x - playerX) < 22 && dy < minDanger) {
            minDanger = dy; threatX = eb.x;
          }
        }
        if (threatX !== null) {
          desiredX = playerX + (playerX >= threatX ? 34 : -34);
        } else if (crates.length > 0) {
          desiredX = crates[0].x;
        } else {
          let target = ufo.active && ufo.state === 'glide' ? ufo : null;
          if (!target) {
            let bestY = -1;
            for (const a of aliens) if (a.alive && a.y > bestY) { bestY = a.y; target = a; }
          }
          if (target) desiredX = target.x + Math.sin(now * 0.002) * 8;
        }
      }
      desiredX = Math.max(24, Math.min(VW - 24, desiredX));
      playerX += (desiredX - playerX) * Math.min(1, dt * 6.5);
      if (fireCooldown <= 0 && (aliens.some(a => a.alive) || ufo.active)) shootPlayer();
    } else {
      if (keys.left) targetPlayerX -= 220 * dt;
      if (keys.right) targetPlayerX += 220 * dt;
      targetPlayerX = Math.max(22, Math.min(VW - 22, targetPlayerX));
      playerX += (targetPlayerX - playerX) * Math.min(1, dt * 16);
      if ((autofire || keys.fire) && fireCooldown <= 0) shootPlayer();
    }

    const aliveList = aliens.filter(a => a.alive);
    const aliveFrac = Math.max(0.18, aliveList.length / 40);
    const stepInterval = Math.max(0.11, (0.52 * aliveFrac) / (cfg.stepMul * (1 + (wave - 1) * cfg.waveRamp)));
    stepTimer += dt;
    if (stepTimer >= stepInterval && aliveList.length > 0) {
      stepTimer = 0;
      let hitEdge = false;
      for (const a of aliveList) {
        if ((alienDir > 0 && a.x > VW - 28) || (alienDir < 0 && a.x < 28)) { hitEdge = true; break; }
      }
      for (const a of aliveList) {
        if (hitEdge) a.y += 10;
        else a.x += alienDir * 8;
      }
      if (hitEdge) alienDir *= -1;

      if (Math.random() < 0.28 * cfg.fireRate) {
        const shooter = aliveList[(Math.random() * aliveList.length) | 0];
        enemyBullets.push({ x: shooter.x, y: shooter.y + 8, vy: cfg.bulletSpd });
      }
      if (aliveList.some(a => a.y >= py - 14)) {
        hitPlayer();
        spawnWave(false);
      }
    }

    if (!ufo.active) {
      ufo.nextSpawn -= dt * cfg.beamRate;
      if (ufo.nextSpawn <= 0) {
        ufo.active = true;
        ufo.state = 'glide';
        ufo.x = Math.random() < 0.5 ? -20 : VW + 20;
        ufo.vx = ufo.x < 0 ? 68 : -68;
        ufo.timer = 2.0 + Math.random() * 2.2;
        ufo.hp = 3;
      }
    } else {
      if (ufo.state === 'glide') {
        ufo.x += ufo.vx * dt;
        ufo.timer -= dt;
        if (ufo.timer <= 0 && ufo.x > 60 && ufo.x < VW - 60) {
          ufo.state = 'charge';
          ufo.timer = 2.0;
          tone(310, 0.25, 'sawtooth', 0.03, 1.8);
        }
        if ((ufo.vx > 0 && ufo.x > VW + 32) || (ufo.vx < 0 && ufo.x < -32)) {
          ufo.active = false; ufo.nextSpawn = 9;
        }
      } else if (ufo.state === 'charge') {
        ufo.timer -= dt;
        if (ufo.timer <= 0) {
          ufo.state = 'beam';
          ufo.timer = 3.0;
          tone(180, 0.45, 'sawtooth', 0.05, 0.7);
        }
      } else if (ufo.state === 'beam') {
        ufo.timer -= dt;
        if (Math.abs(ufo.x - playerX) < 15) hitPlayer();
        damageBunkers(ufo.x, py - 34, 4);
        if (ufo.timer <= 0) {
          ufo.state = 'glide';
          ufo.timer = 99;
        }
      }
    }

    for (let i = playerBullets.length - 1; i >= 0; i--) {
      const b = playerBullets[i];
      b.x += b.vx * dt; b.y += b.vy * dt;
      let remove = b.y < 10;
      if (!remove && damageBunkers(b.x, b.y, 1)) remove = true;
      if (!remove && ufo.active && Math.abs(b.x - ufo.x) < 18 && Math.abs(b.y - ufo.y) < 10) {
        ufo.hp--;
        addBurst(b.x, b.y, '#f43f5e', 8);
        if (ufo.hp <= 0) {
          score += 500;
          highScore = Math.max(highScore, score);
          addBurst(ufo.x, ufo.y, '#fbbf24', 22);
          crates.push({ x: ufo.x, y: ufo.y + 8, vy: 58, kind: Math.random() < 0.5 ? 'SPREAD' : 'RAPID' });
          ufo.active = false; ufo.nextSpawn = 11;
          tone(220, 0.2, 'square', 0.05, 0.4);
        }
        remove = true;
      }
      if (!remove) {
        for (const a of aliens) {
          if (!a.alive) continue;
          if (Math.abs(b.x - a.x) < 11 && Math.abs(b.y - a.y) < 8) {
            a.alive = false;
            score += (3 - a.rank) * 50 + 50;
            highScore = Math.max(highScore, score);
            addBurst(a.x, a.y, '#c084fc', 10);
            tone(460, 0.07, 'triangle', 0.04, 0.5);
            if (Math.random() < 0.06) {
              crates.push({ x: a.x, y: a.y, vy: 56, kind: Math.random() < 0.5 ? 'SPREAD' : 'RAPID' });
            }
            remove = true;
            break;
          }
        }
      }
      if (remove) playerBullets.splice(i, 1);
    }

    for (let i = enemyBullets.length - 1; i >= 0; i--) {
      const eb = enemyBullets[i];
      eb.y += eb.vy * dt;
      let remove = eb.y > py + 14;
      if (!remove && damageBunkers(eb.x, eb.y, 2)) remove = true;
      if (!remove && Math.abs(eb.x - playerX) < 11 && Math.abs(eb.y - py) < 8) {
        hitPlayer();
        remove = true;
      }
      if (remove) enemyBullets.splice(i, 1);
    }

    for (let i = crates.length - 1; i >= 0; i--) {
      const cr = crates[i];
      cr.y += cr.vy * dt;
      if (Math.abs(cr.x - playerX) < 15 && Math.abs(cr.y - py) < 12) {
        if (cr.kind === 'SPREAD') spreadTimer = 9;
        else rapidTimer = 9;
        score += 150;
        addBurst(cr.x, cr.y, '#34d399', 12);
        tone(680, 0.14, 'sine', 0.05, 1.5);
        crates.splice(i, 1);
      } else if (cr.y > py + 16) {
        crates.splice(i, 1);
      }
    }

    if (aliens.every(a => !a.alive)) {
      wave++;
      score += 300;
      highScore = Math.max(highScore, score);
      spawnWave(false);
    }
    } // end if (gameOverTimer <= 0)

    for (let i = particles.length - 1; i >= 0; i--) {
      const p = particles[i];
      p.x += p.vx * dt; p.y += p.vy * dt;
      p.life -= dt * 2.2;
      if (p.life <= 0) particles.splice(i, 1);
    }

    // Shooting star meteor
    if (meteor.on) {
      meteor.x += meteor.vx * dt;
      meteor.y += meteor.vy * dt;
      meteor.life -= dt;
      if (meteor.life <= 0) meteor.on = false;
    } else {
      meteor.nextIn -= dt;
      if (meteor.nextIn <= 0) {
        meteor.on = true;
        meteor.x = Math.random() * bgC.width * 0.7;
        meteor.y = Math.random() * bgC.height * 0.4;
        meteor.vx = 240 + Math.random() * 140;
        meteor.vy = meteor.vx * 0.36;
        meteor.life = 0.85;
        meteor.nextIn = 7 + Math.random() * 12;
      }
    }

    // Draw Background Nebula, Stars & Meteor
    bgCtx.drawImage(nebulaCanvas, 0, 0, bgC.width, bgC.height);
    const t = now * 0.001;
    for (const s of stars) {
      s.y = (s.y + s.layer * 7 * dt) % bgC.height;
      const a = 0.25 + 0.65 * (0.5 + 0.5 * Math.sin(t * 2.2 + s.ph));
      bgCtx.fillStyle = `rgba(226, 232, 240, ${a.toFixed(2)})`;
      const sz = s.layer === 3 ? 2 : 1;
      bgCtx.fillRect(s.x, s.y, sz, sz);
    }
    if (meteor.on) {
      bgCtx.fillStyle = '#bae6fd';
      for (let k = 0; k < 8; k++) {
        bgCtx.fillRect(meteor.x - meteor.vx * 0.01 * k, meteor.y - meteor.vy * 0.01 * k, 2, 2);
      }
    }

    // Render Pixel Game Buffer
    ctx.clearRect(0, 0, VW, VH);

    // Subtle horizon floor strip
    ctx.fillStyle = 'rgba(56, 189, 248, 0.32)';
    ctx.fillRect(10, py + 12, VW - 20, 1);

    // Bunkers with shaded top rim
    for (const bk of bunkers) {
      for (let r = 0; r < bk.gh; r++) {
        for (let c = 0; c < bk.gw; c++) {
          if (!bk.grid[r][c]) continue;
          ctx.fillStyle = r < 2 ? '#5eead4' : '#0ea5e9';
          ctx.fillRect(bk.x + c * bk.p, bk.y + r * bk.p, bk.p, bk.p);
        }
      }
    }

    // Aliens (5-tone shaded)
    const dronePals = [
      { '1': '#9333ea', '2': '#e879f9', '3': '#fde047', '4': '#4c1d95', '5': '#f472b6' },
      { '1': '#6d28d9', '2': '#c084fc', '3': '#fb7185', '4': '#3b0764', '5': '#38bdf8' },
      { '1': '#4f46e5', '2': '#818cf8', '3': '#22d3ee', '4': '#1e1b4b', '5': '#a5b4fc' }
    ];
    for (const a of aliens) {
      if (!a.alive) continue;
      drawSprite(DRONE_SPRITES[a.rank][animFrame], a.x, a.y, 2, dronePals[a.rank]);
    }

    // Command Dreadnought + Disintegration Beam
    if (ufo.active) {
      drawSprite(DREADNOUGHT_SPRITE, ufo.x, ufo.y, 2, { '1': '#dc2626', '2': '#fbbf24', '3': '#fef08a', '4': '#7f1d1d' });
      if (ufo.state === 'charge') {
        const pulse = Math.sin(now * 0.03) > 0;
        ctx.strokeStyle = pulse ? 'rgba(244,63,94,0.85)' : 'rgba(251,191,36,0.55)';
        ctx.lineWidth = 1;
        ctx.setLineDash([4, 4]);
        ctx.beginPath(); ctx.moveTo(ufo.x, ufo.y + 8); ctx.lineTo(ufo.x, py + 6); ctx.stroke();
        ctx.setLineDash([]);
      } else if (ufo.state === 'beam') {
        const bw = 18 + Math.sin(now * 0.05) * 4;
        ctx.fillStyle = 'rgba(225, 29, 72, 0.48)';
        ctx.fillRect(ufo.x - bw * 0.5, ufo.y + 8, bw, py - ufo.y);
        ctx.fillStyle = '#fef08a';
        ctx.fillRect(ufo.x - 4, ufo.y + 8, 8, py - ufo.y);
      }
    }

    // Supply Crates
    for (const cr of crates) {
      ctx.fillStyle = '#34d399';
      ctx.fillRect(cr.x - 5, cr.y - 5, 10, 10);
      ctx.fillStyle = '#064e3b';
      ctx.fillRect(cr.x - 3, cr.y - 1, 6, 2);
      ctx.fillRect(cr.x - 1, cr.y - 3, 2, 6);
    }

    // Bullets with pixel core
    for (const b of playerBullets) {
      ctx.fillStyle = '#38bdf8';
      ctx.fillRect(Math.round(b.x) - 1, Math.round(b.y) - 4, 2, 8);
      ctx.fillStyle = '#f8fafc';
      ctx.fillRect(Math.round(b.x), Math.round(b.y) - 3, 1, 4);
    }
    for (const eb of enemyBullets) {
      ctx.fillStyle = '#fb7185';
      ctx.fillRect(Math.round(eb.x) - 1, Math.round(eb.y) - 3, 2, 6);
    }

    // Shaded Player Fighter
    if (invulnTimer <= 0 || ((now * 0.02) & 1) === 0) {
      const spr = skin === 'rotor' ? PLAYER_ROTOR[animFrame] : PLAYER_ACE[animFrame];
      drawSprite(spr, playerX, py, 2, {
        '1': '#2563eb', '2': '#7dd3fc', '3': '#f8fafc', '4': '#1e3a8a', '5': '#f97316'
      });
    }

    for (const p of particles) {
      ctx.globalAlpha = Math.max(0, p.life);
      ctx.fillStyle = p.col;
      ctx.fillRect(Math.round(p.x), Math.round(p.y), 2, 2);
    }
    ctx.globalAlpha = 1;

    ctx.fillStyle = '#e2e8f0';
    ctx.font = 'bold 10px Consolas';
    ctx.fillText(`SCORE ${score}   HI ${highScore}   WAVE ${wave}   [${difficulty.toUpperCase()}]`, 12, 16);
    ctx.fillStyle = '#38bdf8';
    ctx.fillText(`LIVES ${lives}`, VW - 62, 16);

    if (gameOverTimer > 0) {
      ctx.fillStyle = 'rgba(11, 8, 22, 0.72)';
      ctx.fillRect(VW * 0.25, VH * 0.40, VW * 0.50, 44);
      ctx.strokeStyle = '#f43f5e';
      ctx.strokeRect(VW * 0.25, VH * 0.40, VW * 0.50, 44);
      ctx.fillStyle = '#f8fafc';
      ctx.font = 'bold 14px Consolas';
      ctx.textAlign = 'center';
      ctx.fillText('GAME OVER - RESTARTING', VW * 0.5, VH * 0.40 + 26);
      ctx.textAlign = 'left';
    }
    } catch {}

    requestAnimationFrame(loop);
  }
  requestAnimationFrame(loop);
})();

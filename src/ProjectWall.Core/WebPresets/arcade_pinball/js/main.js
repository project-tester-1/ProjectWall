(() => {
  'use strict';
  const c = document.getElementById('c');
  const ctx = c.getContext('2d');

  const DIFF_CFG = {
    Easy:   { padW: 170, speedMul: 0.80, lives: 5, dropRate: 0.32, armorBonus: 0, ramp: 0.008 },
    Normal: { padW: 130, speedMul: 1.00, lives: 3, dropRate: 0.22, armorBonus: 1, ramp: 0.015 },
    Hard:   { padW: 96,  speedMul: 1.32, lives: 2, dropRate: 0.16, armorBonus: 2, ramp: 0.024 }
  };

  let difficulty = 'Normal';
  try {
    const saved = localStorage.getItem('pw_breaker_diff');
    if (saved && DIFF_CFG[saved]) difficulty = saved;
  } catch {}

  let W = 1, H = 1, dpr = 1;
  function resize() {
    dpr = Math.min(2, window.devicePixelRatio || 1);
    W = Math.max(320, window.innerWidth);
    H = Math.max(240, window.innerHeight);
    c.width = Math.max(1, Math.round(W * dpr));
    c.height = Math.max(1, Math.round(H * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }
  window.addEventListener('resize', () => { resize(); rebuildLevel(false); });
  resize();

  let audioCtx = null, muted = false;
  function unlockAudio() {
    try {
      if (!audioCtx) {
        const AC = window.AudioContext || window.webkitAudioContext;
        if (AC) audioCtx = new AC();
      }
      if (audioCtx && audioCtx.state === 'suspended') audioCtx.resume().catch(() => {});
    } catch {}
  }
  function sfx(freq, dur = 0.06, type = 'triangle', gain = 0.08, slide = 1) {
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

  let autoPilot = true;
  let lastMouseInput = 0;
  let keys = { left: false, right: false };
  let score = 0, level = 1, lives = DIFF_CFG[difficulty].lives, combo = 0, shake = 0;
  let padX = W * 0.5, padTargetX = W * 0.5;
  let wideTimer = 0, laserTimer = 0, laserCooldown = 0, fireballTimer = 0;
  let bricks = [], balls = [], capsules = [], lasers = [], particles = [];

  const scoreEl = document.getElementById('scoreVal');
  const lvlEl = document.getElementById('lvlVal');
  const livesEl = document.getElementById('livesVal');
  const comboBox = document.getElementById('comboBox');
  const comboEl = document.getElementById('comboVal');
  const modeBtn = document.getElementById('modeBtn');
  const muteBtn = document.getElementById('muteBtn');
  const diffBtns = Array.from(document.querySelectorAll('.diff-btn'));

  function syncHud() {
    scoreEl.textContent = String(score);
    lvlEl.textContent = String(level);
    livesEl.textContent = String(lives);
    if (combo >= 2) { comboBox.style.display = 'inline'; comboEl.textContent = 'x' + combo; }
    else comboBox.style.display = 'none';
    modeBtn.textContent = autoPilot ? 'MODE: AUTO AI' : 'MODE: MOUSE PLAY';
    modeBtn.className = 'btn ' + (autoPilot ? 'auto' : 'play');
    for (const b of diffBtns) b.classList.toggle('active', b.dataset.d === difficulty);
  }

  function spawnBall(x, y, angleDeg = -65) {
    const cfg = DIFF_CFG[difficulty];
    const spd = 430 * cfg.speedMul * (1 + Math.min(0.35, (level - 1) * 0.06));
    const rad = (angleDeg * Math.PI) / 180;
    balls.push({
      x, y,
      vx: Math.cos(rad) * spd,
      vy: Math.sin(rad) * spd,
      r: 7,
      trail: []
    });
  }

  function rebuildLevel(resetRun = true) {
    const cfg = DIFF_CFG[difficulty];
    if (resetRun) {
      score = 0; level = 1; lives = cfg.lives; combo = 0;
      wideTimer = 0; laserTimer = 0; fireballTimer = 0;
      capsules = []; lasers = []; particles = [];
    }
    bricks = [];
    const cols = 12, rows = 6;
    const areaW = Math.min(W * 0.84, 1080);
    const ox = (W - areaW) * 0.5;
    const oy = 74;
    const bw = areaW / cols;
    const bh = 24;
    const neonCols = ['#f43f5e', '#fb923c', '#facc15', '#22c55e', '#38bdf8', '#a855f7'];
    const pat = (level - 1) % 4;

    for (let r = 0; r < rows; r++) {
      for (let col = 0; col < cols; col++) {
        if (pat === 1 && (Math.abs(col - 5.5) + Math.abs(r - 2.5) > 5.5)) continue;
        if (pat === 2 && (col === 5 || col === 6) && r > 0 && r < 5) continue;
        if (pat === 3 && ((r + col) & 1) === 1 && r > 1) continue;

        let kind = 'neon', hp = 1, maxHp = 1;
        if (difficulty === 'Hard' && r === rows - 1 && (col === 2 || col === 9)) {
          kind = 'gold'; hp = 999; maxHp = 999;
        } else if (r === 2 && (col === 3 || col === 8)) {
          kind = 'bomb'; hp = 1; maxHp = 1;
        } else if (r === 0 || (cfg.armorBonus >= 1 && r === 1 && (col & 1) === 0) || (cfg.armorBonus >= 2 && r === 3)) {
          kind = 'armor';
          hp = difficulty === 'Hard' ? 3 : 2;
          maxHp = hp;
        }
        bricks.push({
          x: ox + col * bw + 3,
          y: oy + r * (bh + 4),
          w: bw - 6,
          h: bh - 2,
          kind, hp, maxHp,
          col: kind === 'gold' ? '#eab308' : kind === 'bomb' ? '#ef4444' : kind === 'armor' ? '#94a3b8' : neonCols[r % neonCols.length],
          alive: true
        });
      }
    }

    if (balls.length === 0 || resetRun) {
      balls = [];
      padX = W * 0.5;
      padTargetX = padX;
      spawnBall(padX, H - 88, -68 + Math.random() * 24);
    }
    syncHud();
  }

  modeBtn.onclick = () => {
    unlockAudio();
    autoPilot = !autoPilot;
    if (!autoPilot) lastMouseInput = performance.now();
    syncHud();
  };
  muteBtn.onclick = () => {
    unlockAudio();
    muted = !muted;
    muteBtn.textContent = muted ? 'SFX: OFF' : 'SFX: ON';
  };
  document.getElementById('resetBtn').onclick = () => { unlockAudio(); rebuildLevel(true); };
  for (const b of diffBtns) {
    b.onclick = () => {
      unlockAudio();
      difficulty = b.dataset.d;
      try { localStorage.setItem('pw_breaker_diff', difficulty); } catch {}
      rebuildLevel(true);
    };
  }

  window.addEventListener('mousemove', e => {
    padTargetX = e.clientX;
    if (!autoPilot) lastMouseInput = performance.now();
  });
  window.addEventListener('mousedown', e => {
    if (e.target.closest('.hud-top')) return;
    unlockAudio();
    padTargetX = e.clientX;
    lastMouseInput = performance.now();
    if (autoPilot) { autoPilot = false; syncHud(); }
    if (laserTimer > 0 && laserCooldown <= 0) fireLasers();
  });
  window.addEventListener('keydown', e => {
    unlockAudio();
    if (e.key === 'ArrowLeft' || e.key === 'a' || e.key === 'A') { keys.left = true; autoPilot = false; lastMouseInput = performance.now(); syncHud(); }
    if (e.key === 'ArrowRight' || e.key === 'd' || e.key === 'D') { keys.right = true; autoPilot = false; lastMouseInput = performance.now(); syncHud(); }
    if (e.code === 'Space' && laserTimer > 0 && laserCooldown <= 0) fireLasers();
  });
  window.addEventListener('keyup', e => {
    if (e.key === 'ArrowLeft' || e.key === 'a' || e.key === 'A') keys.left = false;
    if (e.key === 'ArrowRight' || e.key === 'd' || e.key === 'D') keys.right = false;
  });

  function currentPadW() {
    return DIFF_CFG[difficulty].padW * (wideTimer > 0 ? 1.45 : 1.0);
  }

  function fireLasers() {
    const pw = currentPadW();
    const py = H - 70;
    lasers.push({ x: padX - pw * 0.38, y: py - 8, vy: -760 });
    lasers.push({ x: padX + pw * 0.38, y: py - 8, vy: -760 });
    laserCooldown = 0.24;
    sfx(780, 0.05, 'square', 0.05, 0.45);
  }

  function burst(x, y, col, count = 12) {
    for (let i = 0; i < count; i++) {
      const a = Math.random() * Math.PI * 2;
      const s = 60 + Math.random() * 240;
      particles.push({ x, y, vx: Math.cos(a) * s, vy: Math.sin(a) * s, life: 1, col, sz: 2 + Math.random() * 3 });
    }
    if (particles.length > 360) particles.splice(0, particles.length - 360);
  }

  function maybeDropPowerup(b) {
    if (Math.random() > DIFF_CFG[difficulty].dropRate) return;
    const types = [
      { kind: 'M', col: '#38bdf8', label: 'MULTI' },
      { kind: 'W', col: '#22c55e', label: 'WIDE' },
      { kind: 'L', col: '#f43f5e', label: 'LASER' },
      { kind: 'F', col: '#f97316', label: 'FIRE' }
    ];
    const pick = types[(Math.random() * types.length) | 0];
    capsules.push({ x: b.x + b.w * 0.5, y: b.y + b.h * 0.5, vy: 165, ...pick });
  }

  function damageBrick(b, isFireball = false) {
    if (!b.alive) return;
    if (b.kind === 'gold') {
      sfx(220, 0.04, 'triangle', 0.06, 0.9);
      burst(b.x + b.w * 0.5, b.y + b.h * 0.5, '#fde047', 4);
      return;
    }
    b.hp = isFireball ? 0 : b.hp - 1;
    if (b.hp <= 0) {
      b.alive = false;
      combo++;
      score += 100 * Math.min(5, 1 + Math.floor(combo / 4));
      burst(b.x + b.w * 0.5, b.y + b.h * 0.5, b.col, 14);
      maybeDropPowerup(b);
      if (b.kind === 'bomb') {
        shake = Math.max(shake, 8);
        sfx(130, 0.18, 'sawtooth', 0.1, 0.35);
        const cx = b.x + b.w * 0.5, cy = b.y + b.h * 0.5;
        for (const nb of bricks) {
          if (!nb.alive || nb === b || nb.kind === 'gold') continue;
          const nd = Math.hypot((nb.x + nb.w * 0.5) - cx, (nb.y + nb.h * 0.5) - cy);
          if (nd < 115) {
            nb.alive = false;
            score += 120;
            burst(nb.x + nb.w * 0.5, nb.y + nb.h * 0.5, '#fb923c', 10);
          }
        }
      } else {
        sfx(380 + Math.min(500, combo * 22), 0.055, 'triangle', 0.06, 1.15);
      }
    } else {
      sfx(290, 0.04, 'square', 0.05, 0.85);
      burst(b.x + b.w * 0.5, b.y + b.h * 0.5, '#e2e8f0', 5);
    }
    syncHud();
  }

  rebuildLevel(true);

  let lastT = performance.now();
  function loop(now) {
    const dt = Math.min(0.032, Math.max(0.004, (now - lastT) / 1000));
    lastT = now;

    if (!autoPilot && now - lastMouseInput > 20000) {
      autoPilot = true;
      syncHud();
    }

    if (wideTimer > 0) wideTimer = Math.max(0, wideTimer - dt);
    if (laserTimer > 0) {
      laserTimer = Math.max(0, laserTimer - dt);
      laserCooldown = Math.max(0, laserCooldown - dt);
      if (autoPilot && laserCooldown <= 0) fireLasers();
    }
    if (fireballTimer > 0) fireballTimer = Math.max(0, fireballTimer - dt);
    if (shake > 0) shake = Math.max(0, shake - dt * 26);

    const pw = currentPadW();
    const py = H - 70;

    if (autoPilot) {
      let target = W * 0.5;
      let bestBall = null;
      for (const ball of balls) {
        if (!bestBall || (ball.vy > 0 && ball.y > bestBall.y) || (bestBall.vy <= 0 && ball.vy > 0)) {
          bestBall = ball;
        }
      }
      if (bestBall) target = bestBall.x + bestBall.vx * 0.06 + Math.sin(now * 0.0023) * 14;
      if (capsules.length > 0 && (!bestBall || bestBall.y < H * 0.65)) {
        target = capsules[0].x;
      }
      padX += (target - padX) * Math.min(1, dt * 11.5);
    } else {
      if (keys.left) padTargetX -= 640 * dt;
      if (keys.right) padTargetX += 640 * dt;
      padTargetX = Math.max(pw * 0.5 + 8, Math.min(W - pw * 0.5 - 8, padTargetX));
      padX += (padTargetX - padX) * Math.min(1, dt * 24);
    }
    padX = Math.max(pw * 0.5 + 8, Math.min(W - pw * 0.5 - 8, padX));

    const cfg = DIFF_CFG[difficulty];
    for (let bi = balls.length - 1; bi >= 0; bi--) {
      const ball = balls[bi];
      ball.trail.push({ x: ball.x, y: ball.y });
      if (ball.trail.length > 10) ball.trail.shift();

      ball.x += ball.vx * dt;
      ball.y += ball.vy * dt;

      if (ball.x - ball.r < 6) { ball.x = 6 + ball.r; ball.vx = Math.abs(ball.vx); sfx(320, 0.03); }
      if (ball.x + ball.r > W - 6) { ball.x = W - 6 - ball.r; ball.vx = -Math.abs(ball.vx); sfx(320, 0.03); }
      if (ball.y - ball.r < 54) { ball.y = 54 + ball.r; ball.vy = Math.abs(ball.vy); sfx(340, 0.03); }

      if (ball.vy > 0 && ball.y + ball.r >= py && ball.y - ball.r <= py + 14 &&
          Math.abs(ball.x - padX) <= pw * 0.5 + ball.r) {
        const hitNorm = Math.max(-0.92, Math.min(0.92, (ball.x - padX) / (pw * 0.5)));
        const spd = Math.min(820, Math.hypot(ball.vx, ball.vy) * (1 + cfg.ramp));
        const angle = -Math.PI * 0.5 + hitNorm * 1.05;
        ball.vx = Math.cos(angle) * spd;
        ball.vy = Math.sin(angle) * spd;
        ball.y = py - ball.r - 1;
        combo = 0;
        sfx(480, 0.05, 'triangle', 0.07, 1.25);
        burst(ball.x, py, '#38bdf8', 6);
        syncHud();
      }

      for (const b of bricks) {
        if (!b.alive) continue;
        const cx = Math.max(b.x, Math.min(ball.x, b.x + b.w));
        const cy = Math.max(b.y, Math.min(ball.y, b.y + b.h));
        const dx = ball.x - cx, dy = ball.y - cy;
        if (dx * dx + dy * dy <= ball.r * ball.r) {
          const fire = fireballTimer > 0 && b.kind !== 'gold';
          if (!fire) {
            if (Math.abs(dx) > Math.abs(dy)) ball.vx *= -1;
            else ball.vy *= -1;
          }
          damageBrick(b, fire);
          if (!fire) break;
        }
      }

      if (ball.y - ball.r > H + 12) {
        balls.splice(bi, 1);
      }
    }

    if (balls.length === 0) {
      combo = 0;
      lives--;
      sfx(170, 0.22, 'sawtooth', 0.09, 0.4);
      if (lives <= 0) {
        if (autoPilot) {
          lives = cfg.lives;
          score = Math.max(0, score - 500);
        } else {
          rebuildLevel(true);
          requestAnimationFrame(loop);
          return;
        }
      }
      spawnBall(padX, py - 18, -72 + Math.random() * 28);
      syncHud();
    }

    for (let i = capsules.length - 1; i >= 0; i--) {
      const cap = capsules[i];
      cap.y += cap.vy * dt;
      if (cap.y + 9 >= py && cap.y - 9 <= py + 14 && Math.abs(cap.x - padX) <= pw * 0.5 + 16) {
        sfx(620, 0.11, 'sine', 0.08, 1.6);
        burst(cap.x, py, cap.col, 14);
        if (cap.kind === 'M') {
          const src = balls[0];
          if (src && balls.length < 6) {
            spawnBall(src.x, src.y, -50);
            spawnBall(src.x, src.y, -130);
          }
        } else if (cap.kind === 'W') wideTimer = 11;
        else if (cap.kind === 'L') laserTimer = 9;
        else if (cap.kind === 'F') fireballTimer = 8;
        capsules.splice(i, 1);
      } else if (cap.y > H + 20) {
        capsules.splice(i, 1);
      }
    }

    for (let i = lasers.length - 1; i >= 0; i--) {
      const l = lasers[i];
      l.y += l.vy * dt;
      let hit = false;
      for (const b of bricks) {
        if (!b.alive) continue;
        if (l.x >= b.x && l.x <= b.x + b.w && l.y >= b.y && l.y <= b.y + b.h) {
          damageBrick(b, false);
          hit = true;
          break;
        }
      }
      if (hit || l.y < 48) lasers.splice(i, 1);
    }

    let remainingBreakable = false;
    for (const b of bricks) {
      if (b.alive && b.kind !== 'gold') { remainingBreakable = true; break; }
    }
    if (!remainingBreakable) {
      level++;
      score += 500;
      sfx(520, 0.25, 'triangle', 0.09, 1.8);
      balls = [];
      rebuildLevel(false);
    }

    for (let i = particles.length - 1; i >= 0; i--) {
      const p = particles[i];
      p.x += p.vx * dt; p.y += p.vy * dt;
      p.vy += 280 * dt;
      p.life -= dt * 1.9;
      if (p.life <= 0) particles.splice(i, 1);
    }

    ctx.save();
    if (shake > 0) {
      ctx.translate((Math.random() - 0.5) * shake, (Math.random() - 0.5) * shake);
    }
    ctx.fillStyle = 'rgba(5, 8, 20, 0.34)';
    ctx.fillRect(0, 0, W, H);

    ctx.strokeStyle = 'rgba(30, 58, 138, 0.14)';
    ctx.lineWidth = 1;
    for (let gx = 0; gx < W; gx += 64) {
      ctx.beginPath(); ctx.moveTo(gx, 52); ctx.lineTo(gx, H); ctx.stroke();
    }

    for (const b of bricks) {
      if (!b.alive) continue;
      ctx.fillStyle = b.col;
      ctx.fillRect(b.x, b.y, b.w, b.h);
      ctx.fillStyle = 'rgba(255,255,255,0.22)';
      ctx.fillRect(b.x, b.y, b.w, 4);
      ctx.strokeStyle = 'rgba(255,255,255,0.25)';
      ctx.strokeRect(b.x + 0.5, b.y + 0.5, b.w - 1, b.h - 1);

      if (b.kind === 'bomb') {
        ctx.fillStyle = '#fef08a';
        ctx.beginPath();
        ctx.arc(b.x + b.w * 0.5, b.y + b.h * 0.5, 4 + Math.sin(now * 0.01) * 1.2, 0, Math.PI * 2);
        ctx.fill();
      } else if (b.kind === 'armor' && b.hp < b.maxHp) {
        ctx.strokeStyle = '#0f172a';
        ctx.lineWidth = 1.6;
        ctx.beginPath();
        ctx.moveTo(b.x + b.w * 0.3, b.y + 2);
        ctx.lineTo(b.x + b.w * 0.48, b.y + b.h * 0.55);
        ctx.lineTo(b.x + b.w * 0.65, b.y + b.h - 2);
        ctx.stroke();
        ctx.lineWidth = 1;
      }
    }

    for (const cap of capsules) {
      ctx.fillStyle = cap.col;
      ctx.beginPath();
      ctx.roundRect(cap.x - 18, cap.y - 8, 36, 16, 8);
      ctx.fill();
      ctx.fillStyle = '#050814';
      ctx.font = 'bold 10px Consolas';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText(cap.kind, cap.x, cap.y + 0.5);
    }

    ctx.fillStyle = '#fb7185';
    for (const l of lasers) ctx.fillRect(l.x - 2, l.y, 4, 14);

    const grad = ctx.createLinearGradient(padX - pw * 0.5, py, padX + pw * 0.5, py);
    grad.addColorStop(0, '#0284c7');
    grad.addColorStop(0.5, '#38bdf8');
    grad.addColorStop(1, '#0284c7');
    ctx.fillStyle = grad;
    ctx.beginPath();
    ctx.roundRect(padX - pw * 0.5, py, pw, 12, 6);
    ctx.fill();
    if (laserTimer > 0) {
      ctx.fillStyle = '#f43f5e';
      ctx.fillRect(padX - pw * 0.38 - 3, py - 5, 6, 5);
      ctx.fillRect(padX + pw * 0.38 - 3, py - 5, 6, 5);
    }

    const isFire = fireballTimer > 0;
    for (const ball of balls) {
      for (let ti = 0; ti < ball.trail.length; ti++) {
        const tp = ball.trail[ti];
        const ratio = (ti + 1) / ball.trail.length;
        ctx.fillStyle = isFire ? `rgba(249,115,22,${ratio * 0.45})` : `rgba(250,204,21,${ratio * 0.35})`;
        ctx.beginPath();
        ctx.arc(tp.x, tp.y, ball.r * ratio * 0.85, 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.fillStyle = isFire ? '#fb923c' : '#fde047';
      ctx.beginPath();
      ctx.arc(ball.x, ball.y, ball.r, 0, Math.PI * 2);
      ctx.fill();
    }

    for (const p of particles) {
      ctx.globalAlpha = Math.max(0, p.life);
      ctx.fillStyle = p.col;
      ctx.fillRect(p.x - p.sz * 0.5, p.y - p.sz * 0.5, p.sz, p.sz);
    }
    ctx.globalAlpha = 1;
    ctx.restore();

    requestAnimationFrame(loop);
  }
  requestAnimationFrame(loop);
})();

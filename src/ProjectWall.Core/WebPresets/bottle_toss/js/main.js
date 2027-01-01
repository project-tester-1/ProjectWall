(() => {
  'use strict';
  const c = document.getElementById('c');
  const ctx = c.getContext('2d');

  const BOTTLES = {
    spring: {
      label: 'BOTTLE: SPRING',
      glass: 'rgba(218, 240, 255, 0.34)',
      rim: 'rgba(255, 255, 255, 0.72)',
      water: 'rgba(56, 189, 248, 0.46)',
      waterTop: 'rgba(186, 230, 253, 0.68)',
      cap: '#2563eb',
      capDark: '#1e3a8a',
      band: 'rgba(16, 185, 129, 0.74)'
    },
    glass: {
      label: 'BOTTLE: MINERAL',
      glass: 'rgba(190, 242, 215, 0.36)',
      rim: 'rgba(236, 253, 245, 0.78)',
      water: 'rgba(45, 212, 191, 0.46)',
      waterTop: 'rgba(153, 246, 228, 0.68)',
      cap: '#b45309',
      capDark: '#78350f',
      band: 'rgba(245, 158, 11, 0.76)'
    },
    sport: {
      label: 'BOTTLE: SPORT',
      glass: 'rgba(226, 232, 240, 0.38)',
      rim: 'rgba(248, 250, 252, 0.80)',
      water: 'rgba(244, 63, 94, 0.48)',
      waterTop: 'rgba(254, 205, 211, 0.68)',
      cap: '#0f172a',
      capDark: '#020617',
      band: 'rgba(239, 68, 68, 0.80)'
    }
  };
  const STYLES = ['spring', 'glass', 'sport'];

  let styleKey = 'spring';
  let waterFrac = 0.35; // 0.05..0.90
  try {
    const savedWater = parseFloat(localStorage.getItem('pw_bottle_water'));
    if (!Number.isNaN(savedWater)) waterFrac = Math.max(0.05, Math.min(0.90, savedWater));
  } catch {}

  let autoMode = false;
  let muted = false;
  let speedScale = 1.0;
  let streak = 0;
  let best = 0;
  try {
    best = parseInt(localStorage.getItem('pw_bottle_best') || '0', 10) || 0;
  } catch {}

  let W = 1, H = 1, dpr = 1;
  let tableY = 500;
  let bottleH = 180, bottleW = 62;
  const bgImg = new Image();
  let bgReady = false;
  bgImg.onload = () => { bgReady = true; };
  bgImg.src = 'assets/table_bg.jpg';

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

  function playThud(heavy = false, win = false) {
    if (muted || !audioCtx || audioCtx.state !== 'running') return;
    try {
      const now = audioCtx.currentTime;
      const osc = audioCtx.createOscillator();
      const g = audioCtx.createGain();
      osc.type = 'sine';
      // Pitch lowers realistically as water fill increases
      const massPitch = 1.25 - waterFrac * 0.55;
      osc.frequency.setValueAtTime((heavy ? 135 : 195) * massPitch, now);
      osc.frequency.exponentialRampToValueAtTime(42, now + 0.085);
      g.gain.setValueAtTime(heavy ? 0.11 : 0.06, now);
      g.gain.exponentialRampToValueAtTime(0.001, now + 0.09);
      osc.connect(g); g.connect(audioCtx.destination);
      osc.start(now); osc.stop(now + 0.095);

      if (win) {
        [523.25, 659.25, 783.99].forEach((f, i) => {
          const o2 = audioCtx.createOscillator();
          const g2 = audioCtx.createGain();
          o2.type = 'triangle';
          o2.frequency.setValueAtTime(f, now + 0.04 + i * 0.045);
          g2.gain.setValueAtTime(0.045, now + 0.04 + i * 0.045);
          g2.gain.exponentialRampToValueAtTime(0.001, now + 0.22 + i * 0.045);
          o2.connect(g2); g2.connect(audioCtx.destination);
          o2.start(now + 0.04 + i * 0.045); o2.stop(now + 0.24 + i * 0.045);
        });
      }
    } catch {}
  }

  const streakEl = document.getElementById('streakVal');
  const bestEl = document.getElementById('bestVal');
  const waterEl = document.getElementById('waterVal');
  const modeBtn = document.getElementById('modeBtn');
  const bottleBtn = document.getElementById('bottleBtn');
  const muteBtn = document.getElementById('muteBtn');
  const hintPill = document.getElementById('hintPill');

  // Physical properties computed dynamically from waterFrac!
  function getPhysicsProps() {
    const mBottle = 0.24;
    const mWater = waterFrac * 1.15;
    const totalMass = mBottle + mWater;

    // Bottle local Y: -0.5*bottleH (cap) .. +0.5*bottleH (base).
    // Empty bottle CoM is near geometric center (0.0); water mass sits at (0.5 - 0.5*waterFrac) * bottleH.
    const waterCenterLocalY = (0.5 - 0.5 * waterFrac) * bottleH;
    const comLocalY = (mWater * waterCenterLocalY) / totalMass;

    // Moment of inertia around CoM: fluid shifts inertia & damping.
    // ~30-40% water yields optimal slosh rotational damping and lowest normalized CoM height.
    const distCoM = Math.abs(comLocalY);
    const inertia = (mBottle * (bottleH * bottleH) / 12) + mBottle * distCoM * distCoM
                  + (mWater * Math.pow(waterFrac * bottleH, 2) / 12) + mWater * Math.pow(waterCenterLocalY - comLocalY, 2);
    const sloshDamping = 4 * waterFrac * (1 - waterFrac); // peaks at 50%, strong around 25-45%, ~0 when empty/full
    const comHeightFromBase = (bottleH * 0.5) - comLocalY;
    const baseHalfW = bottleW * 0.44;
    // Tipping angle threshold: atan(baseHalfW / comHeightFromBase)
    const tipAngleMax = Math.atan2(baseHalfW, Math.max(18, comHeightFromBase)) * (1 + sloshDamping * 0.32);

    return { totalMass, comLocalY, inertia, sloshDamping, tipAngleMax, comHeightFromBase };
  }

  let bottle = {
    x: 0, y: 0, vx: 0, vy: 0,
    angle: 0, omega: 0,
    sloshAngle: 0, sloshVel: 0,
    state: 'idle', // idle | flying | settling
    autoTimer: 1.0,
    bounceCount: 0,
    banner: '', bannerLife: 0
  };
  let dragStart = null;
  let dragCurrent = null;
  let sparkles = [];

  function resize() {
    dpr = Math.min(1.25, window.devicePixelRatio || 1);
    W = Math.max(320, window.innerWidth);
    H = Math.max(240, window.innerHeight);
    c.width = Math.max(1, Math.round(W * dpr));
    c.height = Math.max(1, Math.round(H * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

    tableY = Math.round(H * 0.77);
    bottleH = Math.max(125, Math.min(220, Math.round(H * 0.27)));
    bottleW = Math.round(bottleH * 0.34);
    if (bottle.state === 'idle') {
      bottle.x = W * 0.5;
      bottle.y = tableY - bottleH * 0.5;
      bottle.angle = 0;
    }
  }

  function syncHud() {
    streakEl.textContent = String(streak);
    bestEl.textContent = String(best);
    waterEl.textContent = `${Math.round(waterFrac * 100)}%`;
    modeBtn.textContent = autoMode ? 'MODE: AUTO' : 'MODE: TOUCH / SWIPE';
    modeBtn.className = 'btn ' + (autoMode ? 'auto' : 'play');
    bottleBtn.textContent = BOTTLES[styleKey].label;
    muteBtn.textContent = muted ? 'SFX: OFF' : 'SFX: ON';
    hintPill.style.display = autoMode ? 'none' : 'block';
  }

  function launchBottle(vx, vy, omega) {
    const props = getPhysicsProps();
    bottle.x = Math.max(W * 0.18, Math.min(W * 0.82, bottle.x));
    if (bottle.y > tableY - bottleH * 0.5 - 2) bottle.y = tableY - bottleH * 0.5 - 2;
    // Heavier bottles need slightly more impulse / exhibit inertia scaling
    const massScale = 0.65 / Math.max(0.28, props.totalMass);
    bottle.vx = vx * (0.72 + 0.28 * massScale);
    bottle.vy = vy;
    bottle.omega = omega;
    bottle.state = 'flying';
    bottle.bounceCount = 0;
    bottle.sloshVel += omega * (0.28 * props.sloshDamping + 0.08);
    playThud(false, false);
  }

  function launchAutoFlip() {
    const props = getPhysicsProps();
    bottle.x = W * (0.44 + Math.random() * 0.12);
    bottle.angle = 0;
    const vy = -Math.sqrt(2 * 1650 * Math.min(H * 0.44, bottleH * 2.25));
    const airTime = (-2 * vy) / 1650;
    // Higher sloshDamping -> more forgiving landing; empty or full -> higher variance/miss chance
    const sweetFactor = props.sloshDamping;
    const landSuccess = Math.random() < (0.35 + sweetFactor * 0.52);
    const variance = landSuccess ? (Math.random() - 0.5) * 0.28 : (Math.random() - 0.5) * 1.65;
    const targetRot = Math.PI * 2 + variance;
    const omega = (targetRot / airTime) * (Math.random() < 0.5 ? 1 : -1);
    const vx = (W * 0.5 - bottle.x) * 0.45 + (Math.random() - 0.5) * 70;
    launchBottle(vx, vy, omega);
  }

  function isPointOnBottle(px, py) {
    const dx = px - bottle.x;
    const dy = py - bottle.y;
    const ca = Math.cos(-bottle.angle);
    const sa = Math.sin(-bottle.angle);
    const lx = dx * ca - dy * sa;
    const ly = dx * sa + dy * ca;
    return Math.abs(lx) <= bottleW * 0.72 && Math.abs(ly) <= bottleH * 0.58;
  }

  function applyTouchImpulse(px, py, vx, vy) {
    const props = getPhysicsProps();
    // Torque around bottle CoM: tau = r x F
    const comWorldX = bottle.x - Math.sin(bottle.angle) * props.comLocalY;
    const comWorldY = bottle.y + Math.cos(bottle.angle) * props.comLocalY;
    const rx = px - comWorldX;
    const ry = py - comWorldY;
    const torque = (rx * vy - ry * vx) * 0.12;
    const angularDelta = torque / Math.max(250, props.inertia * 0.08);

    bottle.vx += (vx * 0.65) / props.totalMass;
    bottle.vy += (vy * 0.75) / props.totalMass;
    if (bottle.vy > -180) bottle.vy = -340;
    bottle.omega += Math.max(-11, Math.min(11, angularDelta));
    bottle.sloshVel += angularDelta * 0.35;
    bottle.state = 'flying';
    bottle.bounceCount = 0;
    playThud(false, false);
  }

  function spawnSparkles(x, y, count = 14) {
    for (let i = 0; i < count; i++) {
      const a = -Math.PI + Math.random() * Math.PI;
      const spd = 45 + Math.random() * 140;
      sparkles.push({ x, y, vx: Math.cos(a) * spd, vy: Math.sin(a) * spd - 20, life: 1, r: 2 + Math.random() * 2.5 });
    }
    if (sparkles.length > 40) sparkles.splice(0, sparkles.length - 40);
  }

  modeBtn.onclick = () => { unlockAudio(); autoMode = !autoMode; bottle.autoTimer = 0.7; syncHud(); };
  bottleBtn.onclick = () => {
    unlockAudio();
    const idx = STYLES.indexOf(styleKey);
    styleKey = STYLES[(idx + 1) % STYLES.length];
    syncHud();
  };
  document.getElementById('waterDownBtn').onclick = () => {
    unlockAudio();
    waterFrac = Math.max(0.05, Math.round((waterFrac - 0.10) * 100) / 100);
    try { localStorage.setItem('pw_bottle_water', String(waterFrac)); } catch {}
    bottle.sloshVel += 1.6;
    syncHud();
  };
  document.getElementById('waterUpBtn').onclick = () => {
    unlockAudio();
    waterFrac = Math.min(0.90, Math.round((waterFrac + 0.10) * 100) / 100);
    try { localStorage.setItem('pw_bottle_water', String(waterFrac)); } catch {}
    bottle.sloshVel -= 1.6;
    syncHud();
  };
  document.getElementById('tossBtn').onclick = () => {
    unlockAudio();
    if (bottle.state !== 'flying') launchAutoFlip();
  };
  muteBtn.onclick = () => { unlockAudio(); muted = !muted; syncHud(); };

  // Unified PointerEvents (supports both mouse and touchscreen touch!)
  c.addEventListener('pointerdown', e => {
    unlockAudio();
    if (e.pointerType === 'touch') e.preventDefault();
    dragStart = { x: e.clientX, y: e.clientY, t: performance.now(), hitBottle: isPointOnBottle(e.clientX, e.clientY) };
    dragCurrent = { x: e.clientX, y: e.clientY };

    // Mid-air touch/click directly nudges the spinning bottle with real torque!
    if (bottle.state === 'flying' && dragStart.hitBottle) {
      if (autoMode) { autoMode = false; syncHud(); }
      applyTouchImpulse(e.clientX, e.clientY, (bottle.x - e.clientX) * 6, -420);
      dragStart = null;
      dragCurrent = null;
    }
  });

  window.addEventListener('pointermove', e => {
    if (!dragStart) return;
    dragCurrent = { x: e.clientX, y: e.clientY };
  });

  window.addEventListener('pointerup', e => {
    if (!dragStart) return;
    const dx = e.clientX - dragStart.x;
    const dy = e.clientY - dragStart.y;
    const dtMs = Math.max(40, performance.now() - dragStart.t);
    const hitBottle = dragStart.hitBottle;
    const startX = dragStart.x;
    const startY = dragStart.y;
    dragStart = null;
    dragCurrent = null;

    if (autoMode) { autoMode = false; syncHud(); }
    const dist = Math.hypot(dx, dy);
    if (dist > 22) {
      if (hitBottle) {
        // Direct touch-flick torque at contact point!
        const vx = Math.max(-520, Math.min(520, (dx / dtMs) * 480));
        const vy = Math.max(-1350, Math.min(-340, (dy / dtMs) * 780));
        applyTouchImpulse(startX, startY, vx, vy);
      } else {
        const power = Math.min(1.45, Math.max(0.62, (-dy / Math.max(120, H * 0.28))));
        const vy = -Math.sqrt(2 * 1650 * (bottleH * 1.9 * power));
        const vx = Math.max(-340, Math.min(340, (dx / dtMs) * 320));
        const spinDir = dx >= 0 ? 1 : -1;
        const props = getPhysicsProps();
        const inertiaFactor = 1.15 - Math.min(0.45, props.totalMass * 0.3);
        const omega = spinDir * (5.0 + power * 3.4) * inertiaFactor;
        launchBottle(vx, vy, omega);
      }
    } else if (hitBottle && bottle.state !== 'flying') {
      // Tap on top/bottom/side of resting bottle tips or nudges it!
      applyTouchImpulse(startX, startY, (bottle.x - startX) * 5, -360);
    } else if (bottle.state !== 'flying') {
      launchAutoFlip();
    }
  });

  function normAngle(a) {
    let r = a % (Math.PI * 2);
    if (r > Math.PI) r -= Math.PI * 2;
    if (r < -Math.PI) r += Math.PI * 2;
    return r;
  }

  function bottlePath(bw, bh) {
    const hw = bw * 0.5;
    const hh = bh * 0.5;
    const neckW = bw * 0.22;
    const shoulderY = -hh + bh * 0.22;
    const neckTopY = -hh + bh * 0.08;

    ctx.beginPath();
    ctx.moveTo(-hw + 6, hh);
    ctx.lineTo(hw - 6, hh);
    ctx.quadraticCurveTo(hw, hh, hw, hh - 7);
    ctx.lineTo(hw, shoulderY + 12);
    ctx.bezierCurveTo(hw, shoulderY - 4, neckW, shoulderY - 12, neckW, neckTopY);
    ctx.lineTo(-neckW, neckTopY);
    ctx.bezierCurveTo(-neckW, shoulderY - 12, -hw, shoulderY - 4, -hw, shoulderY + 12);
    ctx.lineTo(-hw, hh - 7);
    ctx.quadraticCurveTo(-hw, hh, -hw + 6, hh);
    ctx.closePath();
  }

  function drawRealisticBottle() {
    const theme = BOTTLES[styleKey];
    const bw = bottleW;
    const bh = bottleH;
    const hw = bw * 0.5;
    const hh = bh * 0.5;

    const heightAboveTable = Math.max(0, (tableY - hh) - bottle.y);
    const shadowScale = Math.max(0.32, 1 - heightAboveTable / (H * 0.65));
    const tiltSpread = Math.abs(Math.sin(bottle.angle)) * bh * 0.45 + bw * 0.65;
    ctx.save();
    ctx.translate(bottle.x + heightAboveTable * 0.22 + 10, tableY + 4);
    ctx.fillStyle = `rgba(28, 16, 6, ${(0.34 * shadowScale).toFixed(2)})`;
    ctx.beginPath();
    ctx.ellipse(0, 0, tiltSpread * shadowScale, Math.max(6, 12 * shadowScale), 0, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();

    ctx.save();
    ctx.translate(bottle.x, bottle.y);
    ctx.rotate(bottle.angle);

    ctx.save();
    bottlePath(bw, bh);
    ctx.clip();

    const glassGrad = ctx.createLinearGradient(-hw, 0, hw, 0);
    glassGrad.addColorStop(0, 'rgba(255, 255, 255, 0.42)');
    glassGrad.addColorStop(0.25, theme.glass);
    glassGrad.addColorStop(0.75, 'rgba(200, 225, 245, 0.16)');
    glassGrad.addColorStop(1, 'rgba(255, 255, 255, 0.36)');
    ctx.fillStyle = glassGrad;
    ctx.fillRect(-hw - 2, -hh, bw + 4, bh + 4);

    // Real water fill level (waterFrac) with sloshing wave
    ctx.save();
    const waterFillY = hh - bh * waterFrac;
    ctx.translate(0, waterFillY);
    ctx.rotate(-bottle.angle + bottle.sloshAngle);
    const waterGrad = ctx.createLinearGradient(0, -10, 0, bh);
    waterGrad.addColorStop(0, theme.waterTop);
    waterGrad.addColorStop(0.2, theme.water);
    waterGrad.addColorStop(1, 'rgba(14, 116, 144, 0.56)');
    ctx.fillStyle = waterGrad;
    ctx.beginPath();
    ctx.moveTo(-bh, 0);
    for (let x = -bh; x <= bh; x += 18) {
      const wave = Math.sin(x * 0.08 + performance.now() * 0.008) * Math.min(8, 1.5 + Math.abs(bottle.sloshVel) * 0.45);
      ctx.lineTo(x, wave);
    }
    ctx.lineTo(bh, bh * 1.4);
    ctx.lineTo(-bh, bh * 1.4);
    ctx.closePath();
    ctx.fill();
    ctx.restore();

    const lblTop = -hh + bh * 0.36;
    const lblH = bh * 0.25;
    const lblGrad = ctx.createLinearGradient(-hw, 0, hw, 0);
    lblGrad.addColorStop(0, 'rgba(255, 255, 255, 0.22)');
    lblGrad.addColorStop(0.25, theme.band);
    lblGrad.addColorStop(0.75, theme.band);
    lblGrad.addColorStop(1, 'rgba(15, 23, 42, 0.35)');
    ctx.fillStyle = lblGrad;
    ctx.fillRect(-hw, lblTop, bw, lblH);

    ctx.strokeStyle = 'rgba(255, 255, 255, 0.24)';
    ctx.lineWidth = 1.2;
    for (const ry of [hh - bh * 0.14, hh - bh * 0.24, -hh + bh * 0.31]) {
      ctx.beginPath();
      ctx.moveTo(-hw + 3, ry);
      ctx.quadraticCurveTo(0, ry + 3, hw - 3, ry);
      ctx.stroke();
    }

    ctx.fillStyle = 'rgba(255, 255, 255, 0.42)';
    ctx.beginPath();
    ctx.roundRect(-hw + 5, -hh + bh * 0.23, 5, bh * 0.68, 3);
    ctx.fill();

    ctx.fillStyle = 'rgba(255, 255, 255, 0.20)';
    ctx.beginPath();
    ctx.roundRect(hw - 8, -hh + bh * 0.25, 3, bh * 0.64, 2);
    ctx.fill();

    ctx.restore();

    bottlePath(bw, bh);
    ctx.strokeStyle = theme.rim;
    ctx.lineWidth = 1.6;
    ctx.stroke();

    const capW = bw * 0.48;
    const capH = bh * 0.085;
    const capY = -hh;
    const capGrad = ctx.createLinearGradient(-capW * 0.5, 0, capW * 0.5, 0);
    capGrad.addColorStop(0, theme.capDark);
    capGrad.addColorStop(0.35, theme.cap);
    capGrad.addColorStop(1, theme.capDark);
    ctx.fillStyle = capGrad;
    ctx.beginPath();
    ctx.roundRect(-capW * 0.5, capY, capW, capH, 3);
    ctx.fill();
    ctx.strokeStyle = 'rgba(255, 255, 255, 0.35)';
    ctx.lineWidth = 1;
    ctx.stroke();

    ctx.restore();
  }

  let lastTs = performance.now();
  function frame(now) {
    requestAnimationFrame(frame);
    const dt = Math.min(0.035, Math.max(0.001, (now - lastTs) / 1000)) * speedScale;
    lastTs = now;

    const props = getPhysicsProps();
    // Sloshing liquid spring damped by water fraction
    bottle.sloshVel += (-bottle.sloshAngle * (30 + waterFrac * 18) - bottle.sloshVel * (3.4 + props.sloshDamping * 2.4)) * dt;
    bottle.sloshAngle = Math.max(-0.60, Math.min(0.60, bottle.sloshAngle + bottle.sloshVel * dt));

    if (bottle.bannerLife > 0) bottle.bannerLife = Math.max(0, bottle.bannerLife - dt * 0.9);

    if (bottle.state === 'idle') {
      if (autoMode) {
        bottle.autoTimer -= dt;
        if (bottle.autoTimer <= 0) launchAutoFlip();
      }
    } else if (bottle.state === 'flying') {
      bottle.vy += 1650 * dt;
      bottle.x += bottle.vx * dt;
      bottle.y += bottle.vy * dt;
      bottle.angle += bottle.omega * dt;

      if (bottle.x < bottleW) { bottle.x = bottleW; bottle.vx = Math.abs(bottle.vx) * 0.68; }
      if (bottle.x > W - bottleW) { bottle.x = W - bottleW; bottle.vx = -Math.abs(bottle.vx) * 0.68; }

      const hw = bottleW * 0.5, hh = bottleH * 0.5;
      const extentY = Math.abs(Math.cos(bottle.angle)) * hh + Math.abs(Math.sin(bottle.angle)) * hw;
      if (bottle.y + extentY >= tableY) {
        bottle.y = tableY - extentY;
        const aNorm = normAngle(bottle.angle);

        // Physics-driven landing tolerance based on real Center of Mass height & fluid slosh damping!
        const upright = Math.abs(aNorm) < props.tipAngleMax;
        const capTipMax = Math.atan2(bottleW * 0.22, Math.max(20, bottleH - props.comHeightFromBase));
        const capDown = Math.abs(Math.abs(aNorm) - Math.PI) < capTipMax;

        // Fluid absorbs rotational energy on impact; empty or overly full bottles bounce/spin more!
        const impactRotAbsorbed = Math.abs(bottle.omega) * (1 - props.sloshDamping * 0.65);

        if ((upright || capDown) && impactRotAbsorbed < 5.6) {
          const targetA = upright ? 0 : Math.PI;
          bottle.angle = targetA + (aNorm - (upright ? 0 : Math.sign(aNorm) * Math.PI)) * 0.42;
          bottle.vx *= 0.25;
          bottle.vy = 0;
          bottle.omega = -normAngle(bottle.angle - targetA) * (4.2 + props.sloshDamping * 2.5);
          bottle.sloshVel += 3.2 * (0.4 + props.sloshDamping);
          bottle.state = 'settling';
          streak++;
          if (streak > best) {
            best = streak;
            try { localStorage.setItem('pw_bottle_best', String(best)); } catch {}
          }
          bottle.banner = capDown ? 'CAP LANDING!' : (streak > 1 ? `LANDED x${streak}!` : 'CLEAN LANDING!');
          bottle.bannerLife = 1.1;
          spawnSparkles(bottle.x, tableY - 4, 16);
          playThud(true, true);
          syncHud();
        } else {
          bottle.bounceCount++;
          // Empty bottles bounce higher; heavy/water-filled bottles thud and absorb energy
          const restitution = 0.48 - waterFrac * 0.22;
          bottle.vy = -Math.abs(bottle.vy) * Math.max(0.18, restitution);
          bottle.vx *= 0.65;
          bottle.omega *= (0.72 - props.sloshDamping * 0.22);
          bottle.sloshVel += (Math.random() - 0.5) * 4.5;
          playThud(false, false);

          if (Math.abs(bottle.vy) < 95 || bottle.bounceCount >= 3) {
            bottle.state = 'settling';
            bottle.vy = 0;
            bottle.vx *= 0.3;
            bottle.omega = 0;
            bottle.angle = aNorm >= 0 ? Math.PI * 0.5 : -Math.PI * 0.5;
            bottle.y = tableY - bottleW * 0.5;
            streak = 0;
            bottle.banner = 'TIPPED!';
            bottle.bannerLife = 0.75;
            syncHud();
          }
        }
      }
    } else if (bottle.state === 'settling') {
      const aNorm = normAngle(bottle.angle);
      const uprightTarget = Math.abs(aNorm) < props.tipAngleMax * 1.15;
      const capTarget = Math.abs(Math.abs(aNorm) - Math.PI) < 0.35;
      const targetA = uprightTarget ? 0 : (capTarget ? Math.PI : (aNorm >= 0 ? Math.PI * 0.5 : -Math.PI * 0.5));
      const diff = normAngle(targetA - bottle.angle);
      // Restoring torque scales inversely with CoM height!
      const restoreStiffness = 32 + (1 - Math.min(0.8, props.comHeightFromBase / bottleH)) * 28;
      bottle.omega += (diff * restoreStiffness - bottle.omega * (5.5 + props.sloshDamping * 2.5)) * dt;
      bottle.angle += bottle.omega * dt;
      bottle.vx *= Math.pow(0.85, dt * 60);
      bottle.x += bottle.vx * dt;

      const hw = bottleW * 0.5, hh = bottleH * 0.5;
      const extentY = Math.abs(Math.cos(bottle.angle)) * hh + Math.abs(Math.sin(bottle.angle)) * hw;
      bottle.y = tableY - extentY;

      if (Math.abs(diff) < 0.015 && Math.abs(bottle.omega) < 0.06) {
        bottle.angle = targetA;
        bottle.omega = 0;
        bottle.vx = 0;
        bottle.state = 'idle';
        bottle.autoTimer = 1.6;
      }
    }

    for (let i = sparkles.length - 1; i >= 0; i--) {
      const sp = sparkles[i];
      sp.vy += 320 * dt;
      sp.x += sp.vx * dt; sp.y += sp.vy * dt;
      sp.life -= dt * 1.5;
      if (sp.life <= 0) sparkles.splice(i, 1);
    }

    if (bgReady) {
      const imgAspect = bgImg.width / Math.max(1, bgImg.height);
      const winAspect = W / H;
      let dw = W, dh = H, dx = 0, dy = 0;
      if (winAspect > imgAspect) {
        dw = W; dh = W / imgAspect; dy = (H - dh) * 0.5;
      } else {
        dh = H; dw = H * imgAspect; dx = (W - dw) * 0.5;
      }
      ctx.drawImage(bgImg, dx, dy, dw, dh);
    } else {
      ctx.fillStyle = '#291f17';
      ctx.fillRect(0, 0, W, H);
    }

    if (dragStart && dragCurrent) {
      ctx.strokeStyle = 'rgba(251, 191, 36, 0.78)';
      ctx.lineWidth = 3;
      ctx.setLineDash([6, 6]);
      ctx.beginPath();
      ctx.moveTo(dragStart.x, dragStart.y);
      ctx.lineTo(dragCurrent.x, dragCurrent.y);
      ctx.stroke();
      ctx.setLineDash([]);
    }

    drawRealisticBottle();

    ctx.fillStyle = '#fde68a';
    for (const sp of sparkles) {
      ctx.globalAlpha = Math.max(0, sp.life);
      ctx.beginPath();
      ctx.arc(sp.x, sp.y, sp.r, 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.globalAlpha = 1;

    if (bottle.bannerLife > 0) {
      ctx.globalAlpha = Math.min(1, bottle.bannerLife);
      ctx.fillStyle = streak > 0 ? '#fef08a' : '#fda4af';
      ctx.font = '800 26px "Segoe UI", sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText(bottle.banner, bottle.x, Math.max(88, bottle.y - bottleH * 0.68));
      ctx.globalAlpha = 1;
    }
  }

  window.__pwInteractive = (spd) => {
    if (typeof spd === 'number' && !Number.isNaN(spd)) speedScale = Math.max(0.4, Math.min(2.2, spd));
  };
  window.__pwSetPerf = () => {};
  window.__pwResumeCheck = () => { lastTs = performance.now(); };

  window.addEventListener('resize', resize);
  resize();
  syncHud();
  requestAnimationFrame(frame);
})();

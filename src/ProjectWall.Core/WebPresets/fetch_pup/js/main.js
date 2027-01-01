(() => {
  'use strict';

  const canvas = document.getElementById('pupCanvas');
  const ctx = canvas.getContext('2d', { alpha: false });

  const BALL_THEMES = {
    lime:  { main: '#a3e635', shade: '#65a30d', stripe: '#f7fee7', glow: 'rgba(163, 230, 53, 0.35)' },
    coral: { main: '#fb7185', shade: '#e11d48', stripe: '#fff1f2', glow: 'rgba(251, 113, 133, 0.35)' },
    sky:   { main: '#38bdf8', shade: '#0284c7', stripe: '#f0f9ff', glow: 'rgba(56, 189, 248, 0.35)' },
    amber: { main: '#fbbf24', shade: '#d97706', stripe: '#fefce8', glow: 'rgba(251, 191, 36, 0.35)' }
  };

  const PUP_PRESETS = {
    sunny: {
      name: 'Sunny',
      coat: '#e5a94c',
      belly: '#fef3c7',
      earCol: '#c98229',
      tailCol: '#f6d28b',
      eye: '#451a03',
      collar: '#0ea5e9',
      tag: '#fde047',
      floppyEars: true,
      curledTail: false,
      spot: false
    },
    biscuit: {
      name: 'Biscuit',
      coat: '#d97a38',
      belly: '#fffbeb',
      earCol: '#b45309',
      tailCol: '#fffbeb',
      eye: '#292524',
      collar: '#10b981',
      tag: '#fef08a',
      floppyEars: false,
      curledTail: false,
      spot: true
    },
    pepper: {
      name: 'Pepper',
      coat: '#475569',
      belly: '#f8fafc',
      earCol: '#1e293b',
      tailCol: '#cbd5e1',
      eye: '#38bdf8',
      collar: '#e11d48',
      tag: '#e2e8f0',
      floppyEars: false,
      curledTail: true,
      spot: false
    }
  };

  const YARD_PRESETS = {
    meadow: {
      name: 'Golden Meadow',
      skyTop: '#38bdf8',
      skyMid: '#fde68a',
      skyBot: '#fed7aa',
      hillFar: '#6ee7b7',
      hillNear: '#34d399',
      groundTop: '#4ade80',
      groundBot: '#16a34a',
      houseWall: '#fef3c7',
      houseRoof: '#d97706',
      houseTrim: '#92400e',
      moteColor: 'rgba(254, 249, 195, 0.85)',
      isNight: false
    },
    coastal: {
      name: 'Coastal Boardwalk',
      skyTop: '#0284c7',
      skyMid: '#7dd3fc',
      skyBot: '#e0f2fe',
      hillFar: '#0ea5e9',
      hillNear: '#38bdf8',
      groundTop: '#e7c697',
      groundBot: '#c79f68',
      houseWall: '#f0f9ff',
      houseRoof: '#0d9488',
      houseTrim: '#0f766e',
      moteColor: 'rgba(224, 242, 254, 0.85)',
      isNight: false
    },
    sakura: {
      name: 'Lantern Cherry Park',
      skyTop: '#071521',
      skyMid: '#133146',
      skyBot: '#294c60',
      hillFar: '#163832',
      hillNear: '#1e4d40',
      groundTop: '#2d6a4f',
      groundBot: '#1b4332',
      houseWall: '#d6bfa9',
      houseRoof: '#7f1d1d',
      houseTrim: '#451a03',
      moteColor: 'rgba(251, 207, 232, 0.90)',
      isNight: true
    }
  };

  const config = {
    yardKey: 'meadow',
    pupKey: 'sunny',
    ballKey: 'lime',
    pupScale: 1.0,
    speed: 1.0,
    intensity: 1.0,
    cursorReactive: true,
    motesEnabled: true,
    sfxEnabled: true
  };

  let width = 1;
  let height = 1;
  let dpr = 1;

  function groundY() {
    return height * 0.78;
  }

  function homeX() {
    return width * 0.72;
  }

  function resize() {
    width = Math.max(1, window.innerWidth);
    height = Math.max(1, window.innerHeight);
    dpr = Math.min(window.devicePixelRatio || 1, 1.5);
    canvas.width = Math.max(1, Math.round(width * dpr));
    canvas.height = Math.max(1, Math.round(height * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    if (pup.grounded || pup.y > groundY() || pup.y === 0) {
      pup.y = groundY();
      if (pup.x <= 0 || pup.x > width - 36) pup.x = homeX() - 48;
    }
    if (!ball.active || ball.y > groundY() - ball.r) {
      ball.y = groundY() - ball.r;
    }
  }

  // Synthesized playful puppy yip & bounce SFX
  let audioCtx = null;
  function ensureAudio() {
    if (!config.sfxEnabled) return null;
    if (!audioCtx) {
      const Ctor = window.AudioContext || window.webkitAudioContext;
      if (Ctor) audioCtx = new Ctor();
    }
    if (audioCtx && audioCtx.state === 'suspended') {
      audioCtx.resume().catch(() => {});
    }
    return audioCtx;
  }

  function playYip(happy) {
    if (!config.sfxEnabled) return;
    const ac = ensureAudio();
    if (!ac || ac.state !== 'running') return;
    const now = ac.currentTime;
    const osc = ac.createOscillator();
    const gain = ac.createGain();
    osc.type = 'triangle';
    const base = happy ? 520 : 410;
    osc.frequency.setValueAtTime(base, now);
    osc.frequency.exponentialRampToValueAtTime(base * 1.48, now + 0.06);
    osc.frequency.exponentialRampToValueAtTime(base * 0.85, now + 0.13);
    gain.gain.setValueAtTime(0.065, now);
    gain.gain.exponentialRampToValueAtTime(0.0008, now + 0.15);
    osc.connect(gain);
    gain.connect(ac.destination);
    osc.start(now);
    osc.stop(now + 0.16);
  }

  function playBounce(vel) {
    if (!config.sfxEnabled) return;
    const ac = ensureAudio();
    if (!ac || ac.state !== 'running') return;
    const vol = Math.min(0.05, Math.abs(vel) * 0.00012);
    if (vol < 0.005) return;
    const now = ac.currentTime;
    const osc = ac.createOscillator();
    const gain = ac.createGain();
    osc.type = 'sine';
    osc.frequency.setValueAtTime(210, now);
    osc.frequency.exponentialRampToValueAtTime(95, now + 0.07);
    gain.gain.setValueAtTime(vol, now);
    gain.gain.exponentialRampToValueAtTime(0.0005, now + 0.08);
    osc.connect(gain);
    gain.connect(ac.destination);
    osc.start(now);
    osc.stop(now + 0.085);
  }

  // Ambient clouds, stars, fireflies/petals, and FX particles
  const stars = Array.from({ length: 48 }, () => ({
    x: Math.random(), y: Math.random() * 0.52, r: 0.7 + Math.random() * 1.3, phase: Math.random() * 6.28
  }));
  const clouds = Array.from({ length: 4 }, (_, i) => ({
    x: (i * 0.28 + 0.1), y: 0.14 + (i % 2) * 0.09, w: 95 + (i % 3) * 32, spd: 0.005 + i * 0.0015
  }));
  const motes = Array.from({ length: 28 }, () => ({
    x: Math.random(), y: 0.25 + Math.random() * 0.58, r: 1.8 + Math.random() * 2.2,
    phase: Math.random() * 6.28, vx: (Math.random() - 0.5) * 0.02, vy: (Math.random() - 0.5) * 0.015
  }));
  const fxParticles = [];

  function spawnFx(x, y, kind) {
    fxParticles.push({
      x,
      y,
      vx: (Math.random() - 0.5) * 36,
      vy: -30 - Math.random() * 30,
      life: 1.0,
      decay: kind === 'zzz' ? 0.45 : 0.95,
      kind,
      size: kind === 'heart' ? 7 : kind === 'zzz' ? 11 : 4
    });
  }

  const pointer = { x: 400, y: 400, movedAt: 0, active: false };

  const ball = {
    x: 420,
    y: 400,
    vx: 0,
    vy: 0,
    r: 9,
    rot: 0,
    active: false,
    heldByPup: false
  };

  const pup = {
    x: 500,
    y: 0,
    vx: 0,
    vy: 0,
    dir: -1,
    grounded: true,
    state: 'sit', // 'follow' | 'crouch' | 'chase' | 'return' | 'pet' | 'sleep' | 'sit'
    stride: 0,
    wagPhase: 0,
    blinkTimer: 2.2,
    blinkProgress: 0,
    petTimer: 0,
    sleepZTimer: 0,
    squash: 0
  };

  window.addEventListener('resize', resize);
  resize();
  ball.x = pup.x - 42;
  ball.y = groundY() - ball.r;

  const moodBadge = document.getElementById('moodBadge');
  function updateMoodBadge() {
    if (!moodBadge) return;
    if (pup.state === 'sleep') moodBadge.textContent = 'NAPPING';
    else if (pup.state === 'pet') moodBadge.textContent = 'LOVED';
    else if (pup.state === 'crouch') moodBadge.textContent = 'READY!';
    else if (pup.state === 'chase' || pup.state === 'return') moodBadge.textContent = 'FETCHING';
    else moodBadge.textContent = 'PLAYFUL';
  }

  function hideHint() {
    const hint = document.getElementById('hint');
    if (hint) hint.style.opacity = '0';
  }

  window.addEventListener('mousemove', (e) => {
    if (!config.cursorReactive) return;
    pointer.x = e.clientX;
    pointer.y = e.clientY;
    pointer.movedAt = performance.now();
    pointer.active = true;
    hideHint();
  });

  canvas.addEventListener('pointerdown', (e) => {
    hideHint();
    ensureAudio();
    const cx = e.clientX;
    const cy = e.clientY;
    pointer.x = cx;
    pointer.y = cy;
    pointer.movedAt = performance.now();
    pointer.active = true;

    const hitPupDist = Math.hypot(cx - pup.x, cy - (pup.y - 20 * config.pupScale));
    if (hitPupDist < 48 * config.pupScale) {
      pup.state = 'pet';
      pup.petTimer = 1.4;
      pup.squash = 0.22;
      playYip(true);
      for (let i = 0; i < 4; i++) {
        spawnFx(pup.x + (Math.random() - 0.5) * 28, pup.y - 34 * config.pupScale, 'heart');
      }
      return;
    }

    // Throw the ball!
    const startX = pup.x + pup.dir * 16;
    const startY = Math.min(groundY() - 36, pup.y - 32);
    const dx = cx - startX;
    const dy = cy - startY;
    const flightTime = 0.55 + Math.min(0.45, Math.abs(dx) / 900);
    ball.x = startX;
    ball.y = startY;
    ball.vx = dx / flightTime;
    ball.vy = (dy - 0.5 * 980 * flightTime * flightTime) / flightTime;
    ball.vy = Math.min(-240, Math.max(-760, ball.vy));
    ball.active = true;
    ball.heldByPup = false;
    pup.state = 'chase';
    playYip(false);
    for (let i = 0; i < 5; i++) spawnFx(cx, cy, 'spark');
  });

  function updateBallAndPup(dt, nowMs) {
    const gy = groundY();
    const r = ball.r * config.pupScale;
    const idleSec = (nowMs - pointer.movedAt) / 1000;

    // Ball physics
    if (ball.heldByPup) {
      ball.x = pup.x + pup.dir * 26 * config.pupScale;
      ball.y = pup.y - 20 * config.pupScale;
      ball.vx = 0;
      ball.vy = 0;
    } else if (ball.active) {
      ball.vy += 980 * dt;
      ball.x += ball.vx * dt;
      ball.y += ball.vy * dt;
      ball.rot += ball.vx * dt * 0.08;

      if (ball.x < r + 14) { ball.x = r + 14; ball.vx = Math.abs(ball.vx) * 0.72; }
      if (ball.x > width - r - 14) { ball.x = width - r - 14; ball.vx = -Math.abs(ball.vx) * 0.72; }
      if (ball.y >= gy - r) {
        ball.y = gy - r;
        if (Math.abs(ball.vy) > 65) {
          playBounce(ball.vy);
          ball.vy = -ball.vy * 0.58;
          ball.vx *= 0.82;
        } else {
          ball.vy = 0;
          ball.vx *= 0.92;
        }
      }
    }

    // Pup blinking & squash recovery
    pup.squash += (0 - pup.squash) * Math.min(1, dt * 10);
    pup.blinkTimer -= dt;
    if (pup.blinkTimer <= 0) {
      pup.blinkProgress += dt * 7.5;
      if (pup.blinkProgress >= Math.PI) {
        pup.blinkProgress = 0;
        pup.blinkTimer = 2.1 + Math.random() * 3.4;
      }
    }

    if (pup.state === 'pet') {
      pup.petTimer -= dt;
      pup.wagPhase += dt * 18;
      if (pup.petTimer <= 0) pup.state = 'sit';
      return;
    }

    // Pup jump gravity / ground clamp
    if (!pup.grounded) {
      pup.vy += 1100 * dt;
      pup.x += pup.vx * dt;
      pup.y += pup.vy * dt;
      pup.x = Math.max(36, Math.min(width - 36, pup.x));
      if (pup.y >= gy) {
        pup.y = gy;
        pup.vy = 0;
        pup.grounded = true;
        pup.squash = 0.22;
      }
    } else {
      pup.y = gy;
    }

    // Fetch state machine
    if (ball.active && !ball.heldByPup) {
      pup.state = 'chase';
      const dx = ball.x - pup.x;
      const dy = ball.y - (pup.y - 20 * config.pupScale);
      if (Math.abs(dx) > 6) pup.dir = dx > 0 ? 1 : -1;

      const sprintSpeed = 360 * config.speed;
      if (pup.grounded) {
        pup.vx = pup.dir * Math.min(sprintSpeed, Math.abs(dx) * 4.5 + 110);
        pup.x = Math.max(36, Math.min(width - 36, pup.x + pup.vx * dt));
        pup.stride += Math.abs(pup.vx) * dt * 0.1;

        // Leap mid-air to catch a bouncing ball!
        if (Math.abs(dx) < 88 && dy < -32 && dy > -145) {
          pup.grounded = false;
          pup.vy = -380;
          pup.vx = dx * 2.1;
          pup.squash = -0.18;
        }
      }

      if (Math.hypot(ball.x - (pup.x + pup.dir * 20 * config.pupScale), ball.y - (pup.y - 20 * config.pupScale)) < 32 * config.pupScale) {
        ball.heldByPup = true;
        pup.state = 'return';
        playYip(true);
        for (let i = 0; i < 5; i++) spawnFx(ball.x, ball.y, 'spark');
      }
      pup.wagPhase += dt * 16;
      return;
    }

    if (ball.heldByPup) {
      pup.state = 'return';
      const dropTarget = homeX() - 48;
      const dx = dropTarget - pup.x;
      if (Math.abs(dx) > 16) {
        pup.dir = dx > 0 ? 1 : -1;
        pup.vx = pup.dir * 240 * config.speed;
        if (pup.grounded) {
          pup.x += pup.vx * dt;
          pup.stride += Math.abs(pup.vx) * dt * 0.085;
        }
      } else if (pup.grounded) {
        ball.heldByPup = false;
        ball.active = false;
        ball.x = pup.x + pup.dir * 28 * config.pupScale;
        ball.y = gy - r;
        ball.vx = pup.dir * 45;
        ball.vy = -110;
        pup.state = 'sit';
        playBounce(180);
      }
      pup.wagPhase += dt * 14;
      return;
    }

    // Cursor follow / crouch / idle sleep
    const activeHover = pointer.active && idleSec < 6.0 && config.cursorReactive;
    if (activeHover) {
      const dx = pointer.x - pup.x;
      const dy = pointer.y - pup.y;
      const horiz = Math.abs(dx);
      if (horiz < 120 && dy < -50) {
        pup.state = 'crouch';
        if (horiz > 8) pup.dir = dx > 0 ? 1 : -1;
        pup.wagPhase += dt * 20;
      } else if (horiz > 44) {
        pup.state = 'follow';
        pup.dir = dx > 0 ? 1 : -1;
        const trotSpeed = 205 * config.speed;
        pup.vx = pup.dir * Math.min(trotSpeed, horiz * 2.2);
        if (pup.grounded) {
          pup.x = Math.max(36, Math.min(width - 36, pup.x + pup.vx * dt));
          pup.stride += Math.abs(pup.vx) * dt * 0.085;
        }
        pup.wagPhase += dt * 12;
      } else {
        pup.state = 'sit';
        pup.wagPhase += dt * 6.5;
      }
    } else {
      const napSpotX = homeX() - 46;
      const dx = napSpotX - pup.x;
      if (Math.abs(dx) > 16) {
        pup.state = 'follow';
        pup.dir = dx > 0 ? 1 : -1;
        pup.vx = pup.dir * 130 * config.speed;
        if (pup.grounded) {
          pup.x += pup.vx * dt;
          pup.stride += Math.abs(pup.vx) * dt * 0.08;
        }
        pup.wagPhase += dt * 7;
      } else {
        pup.state = 'sleep';
        pup.sleepZTimer -= dt;
        if (pup.sleepZTimer <= 0) {
          pup.sleepZTimer = 1.6;
          spawnFx(pup.x + pup.dir * 16 * config.pupScale, pup.y - 24 * config.pupScale, 'zzz');
        }
      }
    }
  }

  function drawRoundedRect(x, y, w, h, r) {
    ctx.beginPath();
    ctx.roundRect(x, y, w, h, r);
  }

  function drawYard(time, dt) {
    const yd = YARD_PRESETS[config.yardKey];
    const gy = groundY();
    const hx = homeX();

    // Sky gradient
    const skyG = ctx.createLinearGradient(0, 0, 0, gy);
    skyG.addColorStop(0, yd.skyTop);
    skyG.addColorStop(0.55, yd.skyMid);
    skyG.addColorStop(1, yd.skyBot);
    ctx.fillStyle = skyG;
    ctx.fillRect(0, 0, width, gy);

    if (yd.isNight) {
      for (const st of stars) {
        const a = 0.35 + 0.65 * Math.abs(Math.sin(time * 1.5 + st.phase));
        ctx.fillStyle = `rgba(248, 250, 252, ${a.toFixed(2)})`;
        ctx.beginPath();
        ctx.arc(st.x * width, st.y * gy, st.r, 0, Math.PI * 2);
        ctx.fill();
      }
      // Crescent moon
      ctx.fillStyle = '#fef9c3';
      ctx.beginPath();
      ctx.arc(width * 0.78, gy * 0.24, 24, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = yd.skyTop;
      ctx.beginPath();
      ctx.arc(width * 0.78 + 9, gy * 0.24 - 5, 21, 0, Math.PI * 2);
      ctx.fill();
    } else {
      // Soft glowing sun + drifting clouds
      ctx.fillStyle = 'rgba(254, 249, 195, 0.75)';
      ctx.beginPath();
      ctx.arc(width * 0.22, gy * 0.25, 32, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = 'rgba(255, 255, 255, 0.68)';
      for (const cl of clouds) {
        cl.x += cl.spd * dt;
        if (cl.x > 1.15) cl.x = -0.15;
        const cx = cl.x * width;
        const cy = cl.y * gy;
        ctx.beginPath();
        ctx.ellipse(cx, cy, cl.w * 0.45, 16, 0, 0, Math.PI * 2);
        ctx.ellipse(cx - cl.w * 0.22, cy + 5, cl.w * 0.28, 13, 0, 0, Math.PI * 2);
        ctx.ellipse(cx + cl.w * 0.22, cy + 4, cl.w * 0.30, 14, 0, 0, Math.PI * 2);
        ctx.fill();
      }
    }

    // Distant rolling hills or coastal ocean waves
    if (config.yardKey === 'coastal') {
      const seaTop = gy - height * 0.14;
      const seaG = ctx.createLinearGradient(0, seaTop, 0, gy);
      seaG.addColorStop(0, yd.hillFar);
      seaG.addColorStop(1, yd.hillNear);
      ctx.fillStyle = seaG;
      ctx.fillRect(0, seaTop, width, gy - seaTop);

      ctx.strokeStyle = 'rgba(255, 255, 255, 0.45)';
      ctx.lineWidth = 2;
      for (let wv = 0; wv < 3; wv++) {
        const wy = seaTop + 14 + wv * 18;
        ctx.beginPath();
        for (let x = 0; x <= width; x += 28) {
          const yOff = Math.sin(x * 0.02 + time * 1.8 + wv) * 3;
          if (x === 0) ctx.moveTo(x, wy + yOff);
          else ctx.lineTo(x, wy + yOff);
        }
        ctx.stroke();
      }
    } else {
      ctx.fillStyle = yd.hillFar;
      ctx.beginPath();
      ctx.moveTo(0, gy);
      for (let x = 0; x <= width; x += 40) {
        ctx.lineTo(x, gy - 58 - Math.sin(x * 0.0045 + 1.0) * 28);
      }
      ctx.lineTo(width, gy);
      ctx.closePath();
      ctx.fill();

      ctx.fillStyle = yd.hillNear;
      ctx.beginPath();
      ctx.moveTo(0, gy);
      for (let x = 0; x <= width; x += 40) {
        ctx.lineTo(x, gy - 32 - Math.cos(x * 0.006) * 20);
      }
      ctx.lineTo(width, gy);
      ctx.closePath();
      ctx.fill();
    }

    // Left scenic tree (leafy oak / palm / cherry blossom)
    const tx = width * 0.14;
    if (config.yardKey === 'coastal') {
      // Palm tree
      ctx.strokeStyle = '#92400e';
      ctx.lineWidth = 11;
      ctx.lineCap = 'round';
      ctx.beginPath();
      ctx.moveTo(tx, gy + 4);
      ctx.quadraticCurveTo(tx + 18, gy - 90, tx + 26, gy - 175);
      ctx.stroke();
      for (let k = -2; k <= 2; k++) {
        ctx.save();
        ctx.translate(tx + 26, gy - 175);
        ctx.rotate(k * 0.52 + Math.sin(time * 1.5 + k) * 0.05);
        ctx.fillStyle = k % 2 === 0 ? '#10b981' : '#059669';
        ctx.beginPath();
        ctx.ellipse(26, 0, 30, 8, 0.2, 0, Math.PI * 2);
        ctx.fill();
        ctx.restore();
      }
    } else {
      ctx.fillStyle = '#5c4033';
      drawRoundedRect(tx - 10, gy - 140, 20, 144, 6);
      ctx.fill();
      const crownCol = config.yardKey === 'sakura' ? ['#f472b6', '#fbcfe8', '#ec4899'] : ['#15803d', '#22c55e', '#16a34a'];
      const blobs = [[0, -165, 48, 0], [-36, -135, 36, 1], [38, -132, 34, 2], [-18, -195, 32, 1], [24, -185, 30, 2]];
      for (const [bx, by, br, ci] of blobs) {
        ctx.fillStyle = crownCol[ci];
        ctx.beginPath();
        ctx.arc(tx + bx, gy + by, br, 0, Math.PI * 2);
        ctx.fill();
      }
    }

    // Ground lawn / sandy boardwalk
    const grG = ctx.createLinearGradient(0, gy, 0, height);
    grG.addColorStop(0, yd.groundTop);
    grG.addColorStop(1, yd.groundBot);
    ctx.fillStyle = grG;
    ctx.fillRect(0, gy, width, height - gy);

    if (config.yardKey === 'coastal') {
      // Wooden boardwalk plank edge
      ctx.fillStyle = '#8b5e3c';
      ctx.fillRect(0, gy, width, 16);
      ctx.fillStyle = 'rgba(0,0,0,0.16)';
      for (let x = 0; x < width; x += 48) ctx.fillRect(x, gy, 2, 16);
    }

    // Cozy Doghouse / Beach Cabana / Garden Pavilion on right
    const dw = 104;
    const dh = 76;
    const dx = hx;
    const dy = gy - dh;

    // Lantern / porch glow beside pup house
    const lx = dx - 28;
    const ly = gy - 54;
    const lg = ctx.createRadialGradient(lx, ly, 3, lx, ly, 95);
    lg.addColorStop(0, 'rgba(254, 240, 138, 0.34)');
    lg.addColorStop(1, 'rgba(254, 240, 138, 0)');
    ctx.fillStyle = lg;
    ctx.beginPath();
    ctx.arc(lx, ly, 95, 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = yd.houseTrim;
    ctx.fillRect(lx - 2, ly, 4, gy - ly);
    ctx.fillStyle = '#fef08a';
    drawRoundedRect(lx - 7, ly - 10, 14, 14, 3);
    ctx.fill();

    // House body
    ctx.fillStyle = yd.houseWall;
    drawRoundedRect(dx, dy + 22, dw, dh - 20, 4);
    ctx.fill();
    // Pitched roof
    ctx.fillStyle = yd.houseRoof;
    ctx.beginPath();
    ctx.moveTo(dx - 12, dy + 26);
    ctx.lineTo(dx + dw * 0.5, dy - 10);
    ctx.lineTo(dx + dw + 12, dy + 26);
    ctx.closePath();
    ctx.fill();
    // Doorway arch
    ctx.fillStyle = '#1e293b';
    drawRoundedRect(dx + dw * 0.5 - 20, gy - 44, 40, 44, [20, 20, 0, 0]);
    ctx.fill();
    // Cozy sleeping mat in front
    ctx.fillStyle = '#f43f5e';
    ctx.beginPath();
    ctx.ellipse(dx - 46, gy + 6, 36, 9, 0, 0, Math.PI * 2);
    ctx.fill();

    // Ambient fireflies / blossom petals / sunlit pollen
    if (config.motesEnabled) {
      for (const mt of motes) {
        mt.x += mt.vx * dt;
        mt.y += mt.vy * dt;
        if (mt.x < -0.05) mt.x = 1.05;
        if (mt.x > 1.05) mt.x = -0.05;
        if (mt.y < 0.15) mt.y = 0.72;
        if (mt.y > 0.76) mt.y = 0.20;
        const pulse = 0.35 + 0.65 * Math.abs(Math.sin(time * 2.4 + mt.phase));
        ctx.save();
        ctx.globalAlpha = pulse * config.intensity;
        ctx.fillStyle = yd.moteColor;
        ctx.beginPath();
        ctx.arc(mt.x * width, mt.y * height, mt.r, 0, Math.PI * 2);
        ctx.fill();
        ctx.restore();
      }
    }
  }

  function drawPup(time) {
    const p = PUP_PRESETS[config.pupKey];
    const s = config.pupScale * 1.15;

    ctx.save();
    ctx.translate(pup.x, pup.y);

    if (pup.grounded) {
      ctx.fillStyle = 'rgba(0, 0, 0, 0.22)';
      ctx.beginPath();
      ctx.ellipse(0, 2, 26 * s, 5.5 * s, 0, 0, Math.PI * 2);
      ctx.fill();
    }

    ctx.scale(pup.dir * s, s);
    ctx.scale(1 + pup.squash, 1 - pup.squash);

    if (pup.state === 'sleep') {
      const breath = 1 + Math.sin(time * 2.2) * 0.04;
      ctx.scale(1, breath);
      ctx.fillStyle = p.coat;
      ctx.beginPath();
      ctx.ellipse(0, -11, 22, 12, 0, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = p.belly;
      ctx.beginPath();
      ctx.ellipse(12, -10, 11, 9, 0, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = p.earCol;
      ctx.beginPath();
      ctx.ellipse(9, -14, 4.5, 7, 0.3, 0, Math.PI * 2);
      ctx.fill();
      ctx.strokeStyle = '#334155';
      ctx.lineWidth = 1.6;
      ctx.beginPath();
      ctx.arc(14, -10, 2.4, 0.15, Math.PI - 0.15);
      ctx.stroke();
      ctx.restore();
      return;
    }

    const moving = pup.state === 'chase' || pup.state === 'follow' || pup.state === 'return';
    const crouch = pup.state === 'crouch';
    const sit = pup.state === 'sit' || pup.state === 'pet';
    const legSwing = moving ? Math.sin(pup.stride) * 7.5 : 0;

    // Wagging tail
    const wag = Math.sin(pup.wagPhase) * (crouch ? 11 : 8);
    ctx.strokeStyle = p.tailCol;
    ctx.lineWidth = 6.5;
    ctx.lineCap = 'round';
    ctx.beginPath();
    if (p.curledTail) {
      ctx.moveTo(-16, -18);
      ctx.bezierCurveTo(-28, -26 + wag * 0.3, -24, -38, -14, -32 + wag * 0.2);
    } else {
      ctx.moveTo(-16, sit ? -10 : -17);
      ctx.quadraticCurveTo(-26, -24 + wag * 0.5, -24, -34 + wag);
    }
    ctx.stroke();

    // Back legs
    ctx.fillStyle = p.earCol;
    drawRoundedRect(-14 - legSwing * 0.7, crouch ? -10 : -14, 6.5, crouch ? 10 : 14, 3);
    ctx.fill();
    drawRoundedRect(6 + legSwing * 0.7, crouch ? -10 : -14, 6.5, crouch ? 10 : 14, 3);
    ctx.fill();

    // Torso
    const bodyY = crouch ? -13 : (sit ? -16 : -18);
    ctx.fillStyle = p.coat;
    ctx.beginPath();
    ctx.ellipse(0, bodyY, crouch ? 20 : (sit ? 14 : 18), crouch ? 9.5 : (sit ? 13 : 11.5), sit ? -0.25 : (crouch ? 0.12 : 0), 0, Math.PI * 2);
    ctx.fill();

    if (p.spot) {
      ctx.fillStyle = p.belly;
      ctx.beginPath();
      ctx.ellipse(-4, bodyY + 3, 9, 6, 0, 0, Math.PI * 2);
      ctx.fill();
    }

    // Front legs
    ctx.fillStyle = p.belly;
    drawRoundedRect(-10 + legSwing, crouch ? -10 : -14, 6.5, crouch ? 10 : 14, 3);
    ctx.fill();
    drawRoundedRect(9 - legSwing, crouch ? -10 : -14, 6.5, crouch ? 10 : 14, 3);
    ctx.fill();

    // Head + Snout
    const headX = crouch ? 17 : (sit ? 10 : 15);
    const headY = crouch ? -20 : (sit ? -30 : -26);

    // Collar + brass tag
    ctx.strokeStyle = p.collar;
    ctx.lineWidth = 3.5;
    ctx.beginPath();
    ctx.moveTo(headX - 8, headY + 9);
    ctx.lineTo(headX + 6, headY + 10);
    ctx.stroke();
    ctx.fillStyle = p.tag;
    ctx.beginPath();
    ctx.arc(headX + 5, headY + 13, 3.0, 0, Math.PI * 2);
    ctx.fill();

    // Head base
    ctx.fillStyle = p.coat;
    ctx.beginPath();
    ctx.ellipse(headX, headY, 12.5, 11, 0, 0, Math.PI * 2);
    ctx.fill();

    // Snout
    ctx.fillStyle = p.belly;
    ctx.beginPath();
    ctx.ellipse(headX + 9, headY + 2.5, 7, 5.5, 0, 0, Math.PI * 2);
    ctx.fill();

    // Nose
    ctx.fillStyle = '#1e293b';
    ctx.beginPath();
    ctx.ellipse(headX + 14.5, headY + 0.5, 2.6, 2.0, 0, 0, Math.PI * 2);
    ctx.fill();

    // Ears
    ctx.fillStyle = p.earCol;
    if (p.floppyEars) {
      ctx.beginPath();
      ctx.ellipse(headX - 6, headY + 1, 4.5, 8.5, 0.25, 0, Math.PI * 2);
      ctx.fill();
    } else {
      for (const [ex, dx] of [[headX - 6, -3], [headX + 4, 3]]) {
        ctx.beginPath();
        ctx.moveTo(ex - 4, headY - 7);
        ctx.lineTo(ex + dx * 0.4, headY - 19);
        ctx.lineTo(ex + 4, headY - 7);
        ctx.closePath();
        ctx.fill();
      }
    }

    // Eyes
    const blinking = pup.blinkProgress > 0 && Math.sin(pup.blinkProgress) > 0.4;
    if (pup.state === 'pet' || blinking) {
      ctx.strokeStyle = '#1e293b';
      ctx.lineWidth = 1.8;
      ctx.beginPath();
      ctx.arc(headX + 3, headY - 2, 2.6, Math.PI + 0.2, -0.2);
      ctx.stroke();
    } else {
      ctx.fillStyle = p.eye;
      ctx.beginPath();
      ctx.arc(headX + 3.5, headY - 2.5, 2.8, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.beginPath();
      ctx.arc(headX + 4.3, headY - 3.3, 0.9, 0, Math.PI * 2);
      ctx.fill();
    }

    ctx.restore();
  }

  function drawBallAndFx(dt) {
    const bt = BALL_THEMES[config.ballKey];
    const r = ball.r * config.pupScale;

    if (!ball.heldByPup) {
      const distGround = Math.max(0, groundY() - ball.y - r);
      const shAlpha = Math.max(0.05, 0.26 - distGround * 0.0012);
      ctx.fillStyle = `rgba(0, 0, 0, ${shAlpha.toFixed(2)})`;
      ctx.beginPath();
      ctx.ellipse(ball.x, groundY() + 2, r * 1.1, r * 0.35, 0, 0, Math.PI * 2);
      ctx.fill();
    }

    ctx.save();
    ctx.translate(ball.x, ball.y);
    ctx.rotate(ball.rot);
    ctx.fillStyle = bt.main;
    ctx.beginPath();
    ctx.arc(0, 0, r, 0, Math.PI * 2);
    ctx.fill();
    ctx.strokeStyle = bt.stripe;
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.arc(-r * 0.35, 0, r * 0.65, -0.9, 0.9);
    ctx.stroke();
    ctx.fillStyle = 'rgba(255, 255, 255, 0.32)';
    ctx.beginPath();
    ctx.arc(-r * 0.32, -r * 0.32, r * 0.28, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();

    for (let i = fxParticles.length - 1; i >= 0; i--) {
      const fp = fxParticles[i];
      fp.x += fp.vx * dt;
      fp.y += fp.vy * dt;
      fp.life -= fp.decay * dt;
      if (fp.life <= 0) {
        fxParticles.splice(i, 1);
        continue;
      }
      ctx.save();
      ctx.globalAlpha = Math.max(0, Math.min(1, fp.life));
      if (fp.kind === 'heart') {
        ctx.fillStyle = '#fb7185';
        ctx.translate(fp.x, fp.y);
        const s = fp.size * 0.65;
        ctx.beginPath();
        ctx.moveTo(0, s);
        ctx.bezierCurveTo(-s * 2, -s * 0.5, -s, -s * 2.2, 0, -s * 0.8);
        ctx.bezierCurveTo(s, -s * 2.2, s * 2, -s * 0.5, 0, s);
        ctx.fill();
      } else if (fp.kind === 'zzz') {
        ctx.fillStyle = '#f8fafc';
        ctx.font = `700 ${Math.round(fp.size + (1 - fp.life) * 5)}px Segoe UI, sans-serif`;
        ctx.fillText('z', fp.x, fp.y);
      } else {
        ctx.fillStyle = bt.main;
        ctx.beginPath();
        ctx.arc(fp.x, fp.y, fp.size * fp.life, 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.restore();
    }
    ctx.globalAlpha = 1;
  }

  let lastTime = performance.now();
  let elapsed = 0;

  function animate(now) {
    requestAnimationFrame(animate);
    const dt = Math.max(0.001, Math.min((now - lastTime) / 1000, 0.05));
    lastTime = now;
    elapsed += dt;

    updateBallAndPup(dt, now);
    updateMoodBadge();

    drawYard(elapsed, dt);
    drawPup(elapsed);
    drawBallAndFx(dt);
  }

  requestAnimationFrame(animate);

  // Settings Panel Bindings
  const toggleSettingsBtn = document.getElementById('toggleSettingsBtn');
  const settingsPanel = document.getElementById('settingsPanel');
  const yardBtns = document.querySelectorAll('#yardGrid .preset-btn');
  const pupBtns = document.querySelectorAll('#pupGrid .preset-btn');
  const ballBtns = document.querySelectorAll('#ballGrid .ball-btn');
  const sizeSlider = document.getElementById('sizeSlider');
  const sizeValue = document.getElementById('sizeValue');
  const speedSlider = document.getElementById('speedSlider');
  const speedValue = document.getElementById('speedValue');
  const toggleMotesBtn = document.getElementById('toggleMotesBtn');
  const toggleSfxBtn = document.getElementById('toggleSfxBtn');
  let panelOpen = false;

  toggleSettingsBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    panelOpen = !panelOpen;
    settingsPanel.classList.toggle('open', panelOpen);
  });
  settingsPanel.addEventListener('pointerdown', (e) => e.stopPropagation());

  yardBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const k = btn.getAttribute('data-yard');
      if (YARD_PRESETS[k]) {
        config.yardKey = k;
        yardBtns.forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
      }
    });
  });

  pupBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const k = btn.getAttribute('data-pup');
      if (PUP_PRESETS[k]) {
        config.pupKey = k;
        pupBtns.forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
        playYip(true);
      }
    });
  });

  ballBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const k = btn.getAttribute('data-ball');
      if (BALL_THEMES[k]) {
        config.ballKey = k;
        ballBtns.forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
      }
    });
  });

  sizeSlider.addEventListener('input', (e) => {
    config.pupScale = parseFloat(e.target.value);
    sizeValue.textContent = config.pupScale.toFixed(2) + 'x';
  });

  speedSlider.addEventListener('input', (e) => {
    config.speed = parseFloat(e.target.value);
    speedValue.textContent = config.speed.toFixed(1) + 'x';
  });

  toggleMotesBtn.addEventListener('click', () => {
    config.motesEnabled = !config.motesEnabled;
    toggleMotesBtn.classList.toggle('on', config.motesEnabled);
  });

  toggleSfxBtn.addEventListener('click', () => {
    config.sfxEnabled = !config.sfxEnabled;
    toggleSfxBtn.classList.toggle('on', config.sfxEnabled);
    if (config.sfxEnabled) ensureAudio();
  });

  window.__pwInteractive = (speed, intensity, cursorReactive) => {
    if (typeof speed === 'number' && !Number.isNaN(speed)) {
      config.speed = Math.max(0.5, Math.min(1.8, speed));
      speedSlider.value = String(config.speed);
      speedValue.textContent = config.speed.toFixed(1) + 'x';
    }
    if (typeof intensity === 'number' && !Number.isNaN(intensity))
      config.intensity = Math.max(0.2, Math.min(2.0, intensity));
    if (typeof cursorReactive === 'boolean')
      config.cursorReactive = cursorReactive;
  };
})();

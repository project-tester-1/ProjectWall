(() => {
  'use strict';

  const canvas = document.getElementById('roomCanvas');
  const ctx = canvas.getContext('2d', { alpha: false });

  const LASERS = {
    emerald: { core: '#ecfdf5', mid: '#34d399', glow: 'rgba(16, 185, 129, 0.35)' },
    crimson: { core: '#fff1f2', mid: '#fb7185', glow: 'rgba(244, 63, 94, 0.35)' },
    amber:   { core: '#fffbeb', mid: '#fbbf24', glow: 'rgba(245, 158, 11, 0.35)' },
    cyan:    { core: '#f0f9ff', mid: '#38bdf8', glow: 'rgba(14, 165, 233, 0.35)' }
  };

  const CAT_PRESETS = {
    mochi: {
      name: 'Mochi',
      body: '#f6efe4',
      belly: '#fffaf2',
      patchA: '#d97736',
      patchB: '#3b3330',
      earInner: '#f4a5a5',
      eye: '#38bdf8',
      nose: '#f472b6',
      collar: '#e11d48',
      bell: '#fde047',
      tailWidth: 11.5,
      earScale: 1.0,
      tabby: false
    },
    kuro: {
      name: 'Kuro',
      body: '#1e222b',
      belly: '#f8fafc',
      patchA: '#11141a',
      patchB: '#f8fafc',
      earInner: '#cbd5e1',
      eye: '#34d399',
      nose: '#94a3b8',
      collar: '#f59e0b',
      bell: '#fef08a',
      tailWidth: 8.5,
      earScale: 1.08,
      tabby: false
    },
    yuzu: {
      name: 'Yuzu',
      body: '#e68a3e',
      belly: '#fef3c7',
      patchA: '#b45309',
      patchB: '#92400e',
      earInner: '#fda4af',
      eye: '#fbbf24',
      nose: '#fb7185',
      collar: '#0d9488',
      bell: '#fef9c3',
      tailWidth: 10.0,
      earScale: 1.04,
      tabby: true
    }
  };

  const ROOM_PRESETS = {
    loft: {
      name: 'Sunlit Botanical Loft',
      wallTop: '#f5efe6',
      wallBot: '#e8dfd1',
      wainscot: '#8fa893',
      wainscotDark: '#6f8974',
      trim: '#d6c8b6',
      floorTop: '#c29263',
      floorBot: '#9e6f45',
      rugA: '#c97b63',
      rugB: '#e9c496',
      wood: '#8b5a34',
      woodLight: '#b37a4c',
      sofa: '#d8cfc2',
      sofaShade: '#bfb3a3',
      skyTop: '#93c5fd',
      skyBot: '#fef3c7',
      accentGlow: 'rgba(253, 224, 71, 0.14)'
    },
    kyoto: {
      name: 'Kyoto Rain Study',
      wallTop: '#26303d',
      wallBot: '#1b232e',
      wainscot: '#3d332c',
      wainscotDark: '#29221d',
      trim: '#5b4636',
      floorTop: '#7a8a58',
      floorBot: '#5c6942',
      rugA: '#3b4f54',
      rugB: '#6a827d',
      wood: '#4d3627',
      woodLight: '#6e4e39',
      sofa: '#8c3b32',
      sofaShade: '#692a23',
      skyTop: '#0f172a',
      skyBot: '#1e3a5f',
      accentGlow: 'rgba(251, 191, 36, 0.16)'
    },
    attic: {
      name: 'Starlight Observatory Attic',
      wallTop: '#161b29',
      wallBot: '#0f131f',
      wainscot: '#232a3d',
      wainscotDark: '#171c2b',
      trim: '#3a4259',
      floorTop: '#3e352f',
      floorBot: '#29221e',
      rugA: '#334155',
      rugB: '#475569',
      wood: '#4f3b31',
      woodLight: '#735849',
      sofa: '#3b4973',
      sofaShade: '#283354',
      skyTop: '#050814',
      skyBot: '#172554',
      accentGlow: 'rgba(125, 211, 252, 0.14)'
    }
  };

  const config = {
    roomKey: 'loft',
    catKey: 'mochi',
    laserKey: 'emerald',
    catScale: 1.0,
    speed: 1.0,
    intensity: 1.0,
    cursorReactive: true,
    laserEnabled: true,
    sfxEnabled: true
  };

  let width = 1;
  let height = 1;
  let dpr = 1;
  let platforms = [];
  let sleepSpot = { x: 200, y: 400 };

  function buildPlatforms() {
    const floorY = height * 0.84;
    if (config.roomKey === 'loft') {
      platforms = [
        { id: 'floor', x: 0, y: floorY, w: width, isFloor: true },
        { id: 'sofa', x: width * 0.11, y: height * 0.72, w: width * 0.18, isBed: true },
        { id: 'table', x: width * 0.36, y: height * 0.76, w: width * 0.14 },
        { id: 'shelf1', x: width * 0.15, y: height * 0.44, w: width * 0.22 },
        { id: 'shelf2', x: width * 0.41, y: height * 0.35, w: width * 0.15 },
        { id: 'windowSill', x: width * 0.62, y: height * 0.59, w: width * 0.24, isBed: true }
      ];
      sleepSpot = { x: width * 0.20, y: height * 0.72 };
    } else if (config.roomKey === 'kyoto') {
      platforms = [
        { id: 'floor', x: 0, y: floorY, w: width, isFloor: true },
        { id: 'zabuton', x: width * 0.14, y: height * 0.80, w: width * 0.13, isBed: true },
        { id: 'chabudai', x: width * 0.31, y: height * 0.74, w: width * 0.17 },
        { id: 'alcove', x: width * 0.13, y: height * 0.47, w: width * 0.21 },
        { id: 'shojiSill', x: width * 0.55, y: height * 0.63, w: width * 0.29, isBed: true },
        { id: 'highBeam', x: width * 0.37, y: height * 0.36, w: width * 0.16 }
      ];
      sleepSpot = { x: width * 0.205, y: height * 0.80 };
    } else {
      platforms = [
        { id: 'floor', x: 0, y: floorY, w: width, isFloor: true },
        { id: 'daybed', x: width * 0.10, y: height * 0.73, w: width * 0.20, isBed: true },
        { id: 'desk', x: width * 0.66, y: height * 0.68, w: width * 0.21 },
        { id: 'shelfL', x: width * 0.14, y: height * 0.45, w: width * 0.19 },
        { id: 'skySill', x: width * 0.38, y: height * 0.55, w: width * 0.22, isBed: true },
        { id: 'rafter', x: width * 0.60, y: height * 0.38, w: width * 0.20 }
      ];
      sleepSpot = { x: width * 0.20, y: height * 0.73 };
    }
  }

  function resize() {
    width = Math.max(1, window.innerWidth);
    height = Math.max(1, window.innerHeight);
    dpr = Math.min(window.devicePixelRatio || 1, 1.5);
    canvas.width = Math.max(1, Math.round(width * dpr));
    canvas.height = Math.max(1, Math.round(height * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    buildPlatforms();
    if (cat.y > height * 0.86 || cat.y === 0) {
      cat.y = height * 0.84;
      cat.x = width * 0.48;
      cat.platId = 'floor';
    }
  }

  // Synthesized cute chirp / purr / bell SFX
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

  function playChirp(happy) {
    if (!config.sfxEnabled) return;
    const ac = ensureAudio();
    if (!ac || ac.state !== 'running') return;
    const now = ac.currentTime;
    const osc = ac.createOscillator();
    const gain = ac.createGain();
    osc.type = 'sine';
    const base = happy ? 640 : 520;
    osc.frequency.setValueAtTime(base, now);
    osc.frequency.exponentialRampToValueAtTime(base * 1.45, now + 0.08);
    osc.frequency.exponentialRampToValueAtTime(base * 1.15, now + 0.14);
    gain.gain.setValueAtTime(0.055, now);
    gain.gain.exponentialRampToValueAtTime(0.0008, now + 0.16);
    osc.connect(gain);
    gain.connect(ac.destination);
    osc.start(now);
    osc.stop(now + 0.17);
  }

  function playBellTinkle() {
    if (!config.sfxEnabled) return;
    const ac = ensureAudio();
    if (!ac || ac.state !== 'running') return;
    const now = ac.currentTime;
    const osc = ac.createOscillator();
    const gain = ac.createGain();
    osc.type = 'triangle';
    osc.frequency.setValueAtTime(1480 + Math.random() * 140, now);
    gain.gain.setValueAtTime(0.028, now);
    gain.gain.exponentialRampToValueAtTime(0.0006, now + 0.11);
    osc.connect(gain);
    gain.connect(ac.destination);
    osc.start(now);
    osc.stop(now + 0.12);
  }

  // Ambient particles (sun dust, rain drops, stars, hearts, zZz)
  const stars = Array.from({ length: 55 }, () => ({
    x: Math.random(), y: Math.random() * 0.55, r: 0.7 + Math.random() * 1.4, phase: Math.random() * 6.28
  }));
  const rainDrops = Array.from({ length: 42 }, () => ({
    x: Math.random(), y: Math.random(), len: 10 + Math.random() * 14, spd: 0.65 + Math.random() * 0.45
  }));
  const dustMotes = Array.from({ length: 24 }, () => ({
    x: Math.random(), y: Math.random() * 0.85, r: 1.0 + Math.random() * 1.8, vx: 0.01 + Math.random() * 0.015, phase: Math.random() * 6.28
  }));
  const fxParticles = [];
  const laserTrail = [];

  function spawnHeartOrSpark(x, y, kind) {
    fxParticles.push({
      x,
      y,
      vx: (Math.random() - 0.5) * 32,
      vy: -28 - Math.random() * 28,
      life: 1.0,
      decay: kind === 'zzz' ? 0.45 : 0.9,
      kind,
      size: kind === 'heart' ? 7 : kind === 'zzz' ? 11 : 4
    });
  }

  // Cat Entity & Platformer AI
  const cat = {
    x: 420,
    y: 420,
    vx: 0,
    vy: 0,
    dir: 1,
    grounded: true,
    platId: 'floor',
    state: 'sit', // 'chase' | 'jump' | 'pounce' | 'sit' | 'sleep' | 'pet'
    stride: 0,
    blinkTimer: 2.5,
    blinkProgress: 0,
    petTimer: 0,
    pounceCooldown: 0,
    sleepZTimer: 0,
    squash: 0
  };

  const pointer = { x: 640, y: 420, movedAt: 0, active: false };
  const laser = { x: 640, y: 420, alpha: 0, pulse: 0 };

  window.addEventListener('resize', resize);
  resize();

  const moodBadge = document.getElementById('moodBadge');
  function updateMoodBadge() {
    if (!moodBadge) return;
    if (cat.state === 'sleep') moodBadge.textContent = 'NAPPING';
    else if (cat.state === 'pet') moodBadge.textContent = 'PURRING';
    else if (cat.state === 'chase' || cat.state === 'jump' || cat.state === 'pounce') moodBadge.textContent = 'PLAYFUL';
    else moodBadge.textContent = 'COZY';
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

    const hitCatDist = Math.hypot(cx - cat.x, cy - (cat.y - 22 * config.catScale));
    if (hitCatDist < 48 * config.catScale) {
      cat.state = 'pet';
      cat.petTimer = 1.4;
      cat.squash = 0.22;
      playChirp(true);
      for (let i = 0; i < 4; i++) {
        spawnHeartOrSpark(cat.x + (Math.random() - 0.5) * 28, cat.y - 34 * config.catScale, 'heart');
      }
    } else {
      laser.pulse = 1.0;
      if (cat.state === 'sleep' || cat.state === 'sit') {
        cat.state = 'chase';
        playBellTinkle();
      }
      for (let i = 0; i < 5; i++) {
        spawnHeartOrSpark(cx, cy, 'spark');
      }
    }
  });

  function findSupportingPlatform(x, prevY, nextY) {
    let best = null;
    for (const p of platforms) {
      if (x >= p.x + 8 && x <= p.x + p.w - 8) {
        if (prevY <= p.y + 6 && nextY >= p.y) {
          if (!best || p.y < best.y) best = p;
        }
      }
    }
    return best;
  }

  function findNextStepPlatform(targetX, targetY) {
    const floorY = height * 0.84;
    if (targetY >= floorY - 22) {
      return platforms.find(p => p.isFloor) || platforms[0];
    }
    let best = null;
    let bestScore = 1e9;
    for (const p of platforms) {
      if (p.isFloor) continue;
      // Platform should help move closer vertically or horizontally to target
      const clampedX = Math.max(p.x + 24, Math.min(p.x + p.w - 24, targetX));
      const vertDist = Math.abs(p.y - targetY);
      const jumpHeightFromCat = cat.y - p.y;
      if (jumpHeightFromCat > height * 0.34) continue; // too high for a single leap
      const horizDist = Math.abs(clampedX - cat.x);
      const score = vertDist * 1.4 + horizDist * 0.35;
      if (score < bestScore) {
        bestScore = score;
        best = { plat: p, aimX: clampedX };
      }
    }
    return best;
  }

  function launchJump(targetX, targetY) {
    const dy = cat.y - targetY;
    const gravity = 1150;
    const apexBoost = Math.max(55, dy + 72);
    const vy = -Math.sqrt(2 * gravity * apexBoost);
    const timeUp = -vy / gravity;
    const fallDist = Math.max(10, (cat.y - apexBoost) < targetY ? targetY - (cat.y - apexBoost) : 12);
    const timeDown = Math.sqrt((2 * fallDist) / gravity);
    const totalT = Math.max(0.28, timeUp + timeDown);
    cat.vx = Math.max(-520, Math.min(520, (targetX - cat.x) / totalT));
    cat.vy = vy;
    cat.grounded = false;
    cat.state = 'jump';
    cat.squash = -0.18;
    if (Math.abs(cat.vx) > 10) cat.dir = cat.vx > 0 ? 1 : -1;
    playBellTinkle();
  }

  function updateCat(dt, nowMs) {
    const idleSec = (nowMs - pointer.movedAt) / 1000;
    const chasing = pointer.active && idleSec < 4.5 && config.cursorReactive;
    const targetLaserAlpha = (chasing && config.laserEnabled) ? 1.0 : 0.0;
    laser.alpha += (targetLaserAlpha - laser.alpha) * Math.min(1, dt * 6.0);
    laser.pulse = Math.max(0, laser.pulse - dt * 2.5);

    if (chasing) {
      const jitterX = Math.sin(nowMs * 0.017) * 4;
      const jitterY = Math.cos(nowMs * 0.023) * 4;
      laser.x += (pointer.x + jitterX - laser.x) * Math.min(1, dt * 16);
      laser.y += (pointer.y + jitterY - laser.y) * Math.min(1, dt * 16);
      if (laser.alpha > 0.25) {
        laserTrail.push({ x: laser.x, y: laser.y, life: 1.0 });
        if (laserTrail.length > 18) laserTrail.shift();
      }
    }

    for (let i = laserTrail.length - 1; i >= 0; i--) {
      laserTrail[i].life -= dt * 4.5;
      if (laserTrail[i].life <= 0) laserTrail.splice(i, 1);
    }

    cat.pounceCooldown = Math.max(0, cat.pounceCooldown - dt);
    cat.squash += (0 - cat.squash) * Math.min(1, dt * 10);

    // Blinking
    cat.blinkTimer -= dt;
    if (cat.blinkTimer <= 0) {
      cat.blinkProgress += dt * 7.5;
      if (cat.blinkProgress >= Math.PI) {
        cat.blinkProgress = 0;
        cat.blinkTimer = 2.0 + Math.random() * 3.5;
      }
    }

    if (cat.state === 'pet') {
      cat.petTimer -= dt;
      cat.vx *= 0.85;
      if (cat.petTimer <= 0) cat.state = chasing ? 'chase' : 'sit';
      return;
    }

    const gravity = 1150;
    if (!cat.grounded) {
      const prevY = cat.y;
      cat.vy += gravity * dt;
      cat.x += cat.vx * dt;
      cat.y += cat.vy * dt;
      cat.x = Math.max(36, Math.min(width - 36, cat.x));

      if (cat.vy > 0) {
        const landed = findSupportingPlatform(cat.x, prevY, cat.y);
        if (landed) {
          cat.y = landed.y;
          cat.vy = 0;
          cat.vx *= 0.4;
          cat.grounded = true;
          cat.platId = landed.id;
          cat.squash = 0.20;
          cat.state = chasing ? 'chase' : 'sit';
        }
      }
      return;
    }

    // Grounded movement
    const curPlat = platforms.find(p => p.id === cat.platId) || platforms[0];
    if (chasing) {
      const tx = pointer.x;
      const ty = pointer.y;
      const dx = tx - cat.x;
      const dy = ty - cat.y;
      const dist = Math.hypot(dx, dy);

      if (dist < 38 * config.catScale && cat.pounceCooldown <= 0) {
        cat.state = 'pounce';
        cat.pounceCooldown = 0.85;
        cat.squash = 0.24;
        playChirp(false);
        for (let i = 0; i < 6; i++) spawnHeartOrSpark(tx, ty, 'spark');
      } else if (dy < -42 && cat.pounceCooldown <= 0) {
        // Climb up onto nearest higher furniture step toward laser
        const step = findNextStepPlatform(tx, ty);
        if (step && step.plat && step.plat.id !== cat.platId) {
          if (Math.abs(step.aimX - cat.x) < 260) {
            launchJump(step.aimX, step.plat.y);
            return;
          }
        }
      } else if (dy > 44 && !curPlat.isFloor) {
        // Drop down from elevated platform when laser goes low
        const dropX = Math.max(curPlat.x - 18, Math.min(curPlat.x + curPlat.w + 18, tx));
        if (Math.abs(dx) < 120) {
          cat.grounded = false;
          cat.vy = -120;
          cat.vx = dx * 1.4;
          cat.state = 'jump';
          return;
        } else {
          // Walk toward edge first
          const moveDir = dropX > cat.x ? 1 : -1;
          cat.dir = moveDir;
          cat.vx = moveDir * 240 * config.speed;
        }
      }

      const maxSpeed = 290 * config.speed;
      if (Math.abs(dx) > 20) {
        cat.dir = dx > 0 ? 1 : -1;
        const desired = Math.max(-maxSpeed, Math.min(maxSpeed, dx * 3.4 * config.speed));
        cat.vx += (desired - cat.vx) * Math.min(1, dt * 8);
        cat.state = 'chase';
      } else {
        cat.vx *= 0.8;
        if (cat.state !== 'pounce') cat.state = 'sit';
      }

      const nextX = cat.x + cat.vx * dt;
      if (!curPlat.isFloor && (nextX < curPlat.x + 12 || nextX > curPlat.x + curPlat.w - 12)) {
        if (ty < curPlat.y - 30) {
          cat.vx = 0;
        } else {
          cat.grounded = false;
          cat.vy = -90;
          cat.state = 'jump';
        }
      } else {
        cat.x = Math.max(36, Math.min(width - 36, nextX));
      }
      cat.stride += Math.abs(cat.vx) * dt * 0.085;
    } else {
      // Idle: go to cozy bed / sofa / rug and nap
      if (idleSec >= 9.0) {
        cat.state = 'sleep';
        cat.vx *= 0.8;
        cat.sleepZTimer -= dt;
        if (cat.sleepZTimer <= 0) {
          cat.sleepZTimer = 1.65;
          spawnHeartOrSpark(cat.x + cat.dir * 16 * config.catScale, cat.y - 26 * config.catScale, 'zzz');
        }
      } else {
        const dx = sleepSpot.x - cat.x;
        const dy = sleepSpot.y - cat.y;
        if (Math.abs(dy) > 36 && Math.abs(dx) < 220 && curPlat.isFloor) {
          launchJump(sleepSpot.x, sleepSpot.y);
          return;
        }
        if (Math.abs(dx) > 18 && Math.abs(dy) < 30) {
          cat.dir = dx > 0 ? 1 : -1;
          cat.vx = cat.dir * 130 * config.speed;
          cat.x = Math.max(curPlat.x + 18, Math.min(curPlat.x + curPlat.w - 18, cat.x + cat.vx * dt));
          cat.stride += Math.abs(cat.vx) * dt * 0.08;
          cat.state = 'chase';
        } else {
          cat.vx *= 0.8;
          cat.state = 'sit';
        }
      }
    }
  }

  // Room Drawing Functions
  function drawRoundedRect(x, y, w, h, r) {
    ctx.beginPath();
    ctx.roundRect(x, y, w, h, r);
  }

  function drawPlant(px, py, scale, sway) {
    ctx.save();
    ctx.translate(px, py);
    ctx.scale(scale, scale);
    // Ceramic terracotta pot
    ctx.fillStyle = '#c96f4b';
    ctx.beginPath();
    ctx.moveTo(-14, -22);
    ctx.lineTo(14, -22);
    ctx.lineTo(10, 0);
    ctx.lineTo(-10, 0);
    ctx.closePath();
    ctx.fill();
    ctx.fillStyle = '#df8560';
    drawRoundedRect(-16, -26, 32, 6, 3);
    ctx.fill();

    // Lush swaying botanical leaves
    const leaves = [
      { ang: -0.65, len: 34, w: 8, col: '#4d7c5c' },
      { ang: -0.22, len: 42, w: 9, col: '#5c916c' },
      { ang: 0.24, len: 39, w: 8.5, col: '#416b4f' },
      { ang: 0.68, len: 30, w: 7.5, col: '#69a37a' }
    ];
    for (const lf of leaves) {
      ctx.save();
      ctx.translate(0, -24);
      ctx.rotate(lf.ang + sway * 0.04);
      ctx.fillStyle = lf.col;
      ctx.beginPath();
      ctx.moveTo(0, 0);
      ctx.quadraticCurveTo(-lf.w, -lf.len * 0.5, 0, -lf.len);
      ctx.quadraticCurveTo(lf.w, -lf.len * 0.5, 0, 0);
      ctx.fill();
      ctx.restore();
    }
    ctx.restore();
  }

  function drawBooks(bx, by, colors) {
    let curX = bx;
    for (let i = 0; i < colors.length; i++) {
      const bw = 11 + (i % 3) * 3;
      const bh = 32 + ((i * 7) % 14);
      ctx.fillStyle = colors[i];
      drawRoundedRect(curX, by - bh, bw, bh, 2);
      ctx.fill();
      ctx.fillStyle = 'rgba(255,255,255,0.22)';
      ctx.fillRect(curX + 2, by - bh + 6, bw - 4, 3);
      curX += bw + 2;
    }
  }

  function drawRoom(time, dt) {
    const rm = ROOM_PRESETS[config.roomKey];
    const floorY = height * 0.84;

    // Wall gradient
    const wGrad = ctx.createLinearGradient(0, 0, 0, floorY);
    wGrad.addColorStop(0, rm.wallTop);
    wGrad.addColorStop(1, rm.wallBot);
    ctx.fillStyle = wGrad;
    ctx.fillRect(0, 0, width, floorY);

    // Wainscot paneling
    const wainY = height * 0.64;
    ctx.fillStyle = rm.wainscot;
    ctx.fillRect(0, wainY, width, floorY - wainY);
    ctx.fillStyle = rm.trim;
    ctx.fillRect(0, wainY - 6, width, 8);
    ctx.fillStyle = rm.wainscotDark;
    const panelCount = 6;
    const pw = width / panelCount;
    for (let i = 0; i < panelCount; i++) {
      drawRoundedRect(i * pw + 18, wainY + 14, pw - 36, floorY - wainY - 26, 4);
      ctx.fill();
    }

    // Floor
    const fGrad = ctx.createLinearGradient(0, floorY, 0, height);
    fGrad.addColorStop(0, rm.floorTop);
    fGrad.addColorStop(1, rm.floorBot);
    ctx.fillStyle = fGrad;
    ctx.fillRect(0, floorY, width, height - floorY);
    ctx.fillStyle = 'rgba(0,0,0,0.12)';
    for (let y = floorY + 16; y < height; y += 20) {
      ctx.fillRect(0, y, width, 1.5);
    }

    // Woven center rug
    const rugX = width * 0.28;
    const rugW = width * 0.44;
    ctx.fillStyle = rm.rugA;
    drawRoundedRect(rugX, floorY + 12, rugW, height - floorY - 22, 10);
    ctx.fill();
    ctx.strokeStyle = rm.rugB;
    ctx.lineWidth = 3;
    drawRoundedRect(rugX + 10, floorY + 18, rugW - 20, height - floorY - 34, 6);
    ctx.stroke();

    const sway = Math.sin(time * 1.6);

    if (config.roomKey === 'loft') {
      // Conservatory Arched Window on right
      const wx = width * 0.63;
      const wy = height * 0.14;
      const ww = width * 0.22;
      const wh = height * 0.45;
      const skyG = ctx.createLinearGradient(wx, wy, wx, wy + wh);
      skyG.addColorStop(0, rm.skyTop);
      skyG.addColorStop(1, rm.skyBot);
      ctx.fillStyle = skyG;
      drawRoundedRect(wx, wy, ww, wh, [ww * 0.45, ww * 0.45, 4, 4]);
      ctx.fill();

      // Sun & soft golden sunbeam across the room
      ctx.fillStyle = 'rgba(254, 249, 195, 0.85)';
      ctx.beginPath();
      ctx.arc(wx + ww * 0.72, wy + wh * 0.24, 22, 0, Math.PI * 2);
      ctx.fill();

      ctx.save();
      ctx.fillStyle = rm.accentGlow;
      ctx.beginPath();
      ctx.moveTo(wx, wy + wh * 0.35);
      ctx.lineTo(wx + ww, wy + wh);
      ctx.lineTo(wx - width * 0.25, floorY + 30);
      ctx.lineTo(wx - width * 0.38, floorY + 30);
      ctx.closePath();
      ctx.fill();
      ctx.restore();

      // Window mullions & sill
      ctx.strokeStyle = '#f8f5f0';
      ctx.lineWidth = 7;
      drawRoundedRect(wx, wy, ww, wh, [ww * 0.45, ww * 0.45, 4, 4]);
      ctx.stroke();
      ctx.lineWidth = 4;
      ctx.beginPath();
      ctx.moveTo(wx + ww * 0.5, wy);
      ctx.lineTo(wx + ww * 0.5, wy + wh);
      ctx.moveTo(wx, wy + wh * 0.54);
      ctx.lineTo(wx + ww, wy + wh * 0.54);
      ctx.stroke();

      // Window sill
      ctx.fillStyle = rm.woodLight;
      drawRoundedRect(width * 0.62, height * 0.59, width * 0.24, 14, 4);
      ctx.fill();
      drawPlant(width * 0.81, height * 0.59, 0.9, sway);

      // Floating cedar shelves + books + potted plant
      ctx.fillStyle = rm.wood;
      drawRoundedRect(width * 0.15, height * 0.44, width * 0.22, 12, 4);
      ctx.fill();
      drawBooks(width * 0.17, height * 0.44, ['#c97b63', '#e9c496', '#6b8e78', '#5b7a9d', '#d97736']);
      drawPlant(width * 0.33, height * 0.44, 0.72, sway * 0.9);

      ctx.fillStyle = rm.wood;
      drawRoundedRect(width * 0.41, height * 0.35, width * 0.15, 11, 4);
      ctx.fill();
      drawBooks(width * 0.43, height * 0.35, ['#5c916c', '#d4a373', '#9d6b53']);

      // Boucle armchair
      const sx = width * 0.11, sy = height * 0.72, sw = width * 0.18;
      ctx.fillStyle = rm.sofaShade;
      drawRoundedRect(sx + 8, sy - 44, sw - 16, 48, 12);
      ctx.fill();
      ctx.fillStyle = rm.sofa;
      drawRoundedRect(sx, sy, sw, floorY - sy - 8, 10);
      ctx.fill();
      ctx.fillStyle = rm.wood;
      ctx.fillRect(sx + 12, floorY - 8, 8, 10);
      ctx.fillRect(sx + sw - 20, floorY - 8, 8, 10);

      // Low coffee table + mug
      const tx = width * 0.36, ty = height * 0.76, tw = width * 0.14;
      ctx.fillStyle = rm.woodLight;
      drawRoundedRect(tx, ty, tw, 10, 4);
      ctx.fill();
      ctx.fillStyle = rm.wood;
      ctx.fillRect(tx + 14, ty + 10, 7, floorY - ty - 10);
      ctx.fillRect(tx + tw - 21, ty + 10, 7, floorY - ty - 10);
      ctx.fillStyle = '#f8fafc';
      drawRoundedRect(tx + tw * 0.65, ty - 12, 12, 12, 2);
      ctx.fill();
    } else if (config.roomKey === 'kyoto') {
      // Shoji window with falling rain
      const wx = width * 0.56, wy = height * 0.18, ww = width * 0.27, wh = height * 0.45;
      const skyG = ctx.createLinearGradient(wx, wy, wx, wy + wh);
      skyG.addColorStop(0, rm.skyTop);
      skyG.addColorStop(1, rm.skyBot);
      ctx.fillStyle = skyG;
      ctx.fillRect(wx, wy, ww, wh);

      ctx.save();
      ctx.beginPath();
      ctx.rect(wx, wy, ww, wh);
      ctx.clip();
      ctx.strokeStyle = 'rgba(148, 163, 184, 0.45)';
      ctx.lineWidth = 1.2;
      for (const rd of rainDrops) {
        rd.y += rd.spd * dt;
        if (rd.y > 1.1) { rd.y = -0.1; rd.x = Math.random(); }
        const rx = wx + rd.x * ww;
        const ry = wy + rd.y * wh;
        ctx.beginPath();
        ctx.moveTo(rx, ry);
        ctx.lineTo(rx - 4, ry + rd.len);
        ctx.stroke();
      }
      ctx.restore();

      ctx.strokeStyle = rm.wood;
      ctx.lineWidth = 7;
      ctx.strokeRect(wx, wy, ww, wh);
      ctx.lineWidth = 3;
      for (let c = 1; c < 4; c++) {
        ctx.beginPath();
        ctx.moveTo(wx + (ww / 4) * c, wy);
        ctx.lineTo(wx + (ww / 4) * c, wy + wh);
        ctx.stroke();
      }
      for (let r = 1; r < 3; r++) {
        ctx.beginPath();
        ctx.moveTo(wx, wy + (wh / 3) * r);
        ctx.lineTo(wx + ww, wy + (wh / 3) * r);
        ctx.stroke();
      }

      // Sill
      ctx.fillStyle = rm.woodLight;
      drawRoundedRect(width * 0.55, height * 0.63, width * 0.29, 12, 3);
      ctx.fill();

      // Glowing hanging paper lantern
      const lx = width * 0.47, ly = height * 0.16;
      const lg = ctx.createRadialGradient(lx, ly + 22, 4, lx, ly + 22, 120);
      lg.addColorStop(0, 'rgba(254, 240, 138, 0.36)');
      lg.addColorStop(1, 'rgba(251, 191, 36, 0)');
      ctx.fillStyle = lg;
      ctx.beginPath();
      ctx.arc(lx, ly + 22, 120, 0, Math.PI * 2);
      ctx.fill();
      ctx.strokeStyle = '#94a3b8';
      ctx.lineWidth = 2;
      ctx.beginPath(); ctx.moveTo(lx, 0); ctx.lineTo(lx, ly); ctx.stroke();
      ctx.fillStyle = '#fef3c7';
      ctx.beginPath(); ctx.ellipse(lx, ly + 22, 18, 24, 0, 0, Math.PI * 2); ctx.fill();
      ctx.fillStyle = rm.wood;
      ctx.fillRect(lx - 10, ly - 3, 20, 5);
      ctx.fillRect(lx - 10, ly + 44, 20, 5);

      // Alcove shelf & high beam
      ctx.fillStyle = rm.wood;
      drawRoundedRect(width * 0.13, height * 0.47, width * 0.21, 12, 3);
      ctx.fill();
      drawPlant(width * 0.19, height * 0.47, 0.8, sway);
      drawBooks(width * 0.24, height * 0.47, ['#991b1b', '#d97706', '#334155', '#64748b']);

      ctx.fillStyle = rm.wood;
      drawRoundedRect(width * 0.37, height * 0.36, width * 0.16, 10, 3);
      ctx.fill();

      // Zabuton cushion & Chabudai table
      ctx.fillStyle = rm.sofa;
      drawRoundedRect(width * 0.14, height * 0.80, width * 0.13, floorY - height * 0.80, 10);
      ctx.fill();

      const cx = width * 0.31, cy = height * 0.74, cw = width * 0.17;
      ctx.fillStyle = rm.woodLight;
      drawRoundedRect(cx, cy, cw, 11, 4);
      ctx.fill();
      ctx.fillStyle = rm.wood;
      ctx.fillRect(cx + 16, cy + 11, 8, floorY - cy - 11);
      ctx.fillRect(cx + cw - 24, cy + 11, 8, floorY - cy - 11);
    } else {
      // Starlight Observatory Attic
      const wx = width * 0.39, wy = height * 0.12, ww = width * 0.20, wh = height * 0.43;
      const skyG = ctx.createLinearGradient(wx, wy, wx, wy + wh);
      skyG.addColorStop(0, rm.skyTop);
      skyG.addColorStop(1, rm.skyBot);
      ctx.fillStyle = skyG;
      drawRoundedRect(wx, wy, ww, wh, [ww * 0.5, ww * 0.5, 4, 4]);
      ctx.fill();

      ctx.save();
      drawRoundedRect(wx, wy, ww, wh, [ww * 0.5, ww * 0.5, 4, 4]);
      ctx.clip();
      for (const st of stars) {
        const a = 0.35 + 0.65 * Math.abs(Math.sin(time * 1.4 + st.phase));
        ctx.fillStyle = `rgba(224, 242, 254, ${a.toFixed(2)})`;
        ctx.beginPath();
        ctx.arc(wx + st.x * ww, wy + st.y * wh * 1.8, st.r, 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.fillStyle = '#fef9c3';
      ctx.beginPath();
      ctx.arc(wx + ww * 0.7, wy + wh * 0.26, 16, 0, Math.PI * 2);
      ctx.fill();
      ctx.restore();

      ctx.strokeStyle = rm.trim;
      ctx.lineWidth = 7;
      drawRoundedRect(wx, wy, ww, wh, [ww * 0.5, ww * 0.5, 4, 4]);
      ctx.stroke();

      // Window sill
      ctx.fillStyle = rm.woodLight;
      drawRoundedRect(width * 0.38, height * 0.55, width * 0.22, 12, 4);
      ctx.fill();

      // Shelves & daybed & observatory desk with warm lamp
      ctx.fillStyle = rm.wood;
      drawRoundedRect(width * 0.14, height * 0.45, width * 0.19, 11, 4);
      ctx.fill();
      drawBooks(width * 0.16, height * 0.45, ['#38bdf8', '#818cf8', '#f59e0b', '#e2e8f0']);
      drawPlant(width * 0.29, height * 0.45, 0.7, sway);

      ctx.fillStyle = rm.wood;
      drawRoundedRect(width * 0.60, height * 0.38, width * 0.20, 11, 4);
      ctx.fill();

      // Velvet daybed
      const dx = width * 0.10, dy = height * 0.73, dw = width * 0.20;
      ctx.fillStyle = rm.sofaShade;
      drawRoundedRect(dx + 6, dy - 32, dw - 12, 36, 10);
      ctx.fill();
      ctx.fillStyle = rm.sofa;
      drawRoundedRect(dx, dy, dw, floorY - dy - 6, 10);
      ctx.fill();

      // Desk + warm brass lamp
      const kx = width * 0.66, ky = height * 0.68, kw = width * 0.21;
      const lg = ctx.createRadialGradient(kx + kw * 0.72, ky - 26, 4, kx + kw * 0.72, ky - 26, 145);
      lg.addColorStop(0, 'rgba(253, 224, 71, 0.26)');
      lg.addColorStop(1, 'rgba(253, 224, 71, 0)');
      ctx.fillStyle = lg;
      ctx.beginPath();
      ctx.arc(kx + kw * 0.72, ky - 26, 145, 0, Math.PI * 2);
      ctx.fill();

      ctx.fillStyle = rm.woodLight;
      drawRoundedRect(kx, ky, kw, 11, 4);
      ctx.fill();
      ctx.fillStyle = rm.wood;
      ctx.fillRect(kx + 12, ky + 11, 8, floorY - ky - 11);
      ctx.fillRect(kx + kw - 20, ky + 11, 8, floorY - ky - 11);

      // Brass lamp
      ctx.fillStyle = '#d97706';
      ctx.fillRect(kx + kw * 0.72 - 8, ky - 4, 16, 4);
      ctx.fillRect(kx + kw * 0.72 - 2, ky - 26, 4, 22);
      ctx.fillStyle = '#fde68a';
      ctx.beginPath();
      ctx.moveTo(kx + kw * 0.72 - 14, ky - 22);
      ctx.lineTo(kx + kw * 0.72 + 14, ky - 22);
      ctx.lineTo(kx + kw * 0.72 + 8, ky - 36);
      ctx.lineTo(kx + kw * 0.72 - 8, ky - 36);
      ctx.closePath();
      ctx.fill();
    }

    // Subtle floating dust motes in all rooms
    for (const dm of dustMotes) {
      dm.x += dm.vx * dt;
      if (dm.x > 1.05) dm.x = -0.05;
      const a = 0.14 + 0.14 * Math.sin(time * 1.8 + dm.phase);
      ctx.fillStyle = `rgba(255, 250, 230, ${a.toFixed(2)})`;
      ctx.beginPath();
      ctx.arc(dm.x * width, dm.y * height, dm.r, 0, Math.PI * 2);
      ctx.fill();
    }
  }

  // Illustrated Cozy Cat Renderer
  function drawCat(time) {
    const c = CAT_PRESETS[config.catKey];
    const s = config.catScale * 1.15;

    ctx.save();
    ctx.translate(cat.x, cat.y);

    // Contact shadow on surface
    if (cat.grounded) {
      ctx.fillStyle = 'rgba(0, 0, 0, 0.22)';
      ctx.beginPath();
      ctx.ellipse(0, 1, 24 * s, 5 * s, 0, 0, Math.PI * 2);
      ctx.fill();
    }

    ctx.scale(cat.dir * s, s);
    const sx = 1 + cat.squash;
    const sy = 1 - cat.squash;
    ctx.scale(sx, sy);

    if (cat.state === 'sleep') {
      const breath = 1 + Math.sin(time * 2.2) * 0.04;
      ctx.scale(1, breath);

      // Curled sleeping body
      ctx.fillStyle = c.body;
      ctx.beginPath();
      ctx.ellipse(0, -11, 21, 12, 0, 0, Math.PI * 2);
      ctx.fill();

      // Coat patch
      ctx.fillStyle = c.patchA;
      ctx.beginPath();
      ctx.ellipse(-6, -13, 9, 6, -0.3, 0, Math.PI * 2);
      ctx.fill();

      // Tail curled over body
      ctx.strokeStyle = c.patchB;
      ctx.lineWidth = c.tailWidth * 0.72;
      ctx.lineCap = 'round';
      ctx.beginPath();
      ctx.moveTo(-16, -9);
      ctx.quadraticCurveTo(-22, -2, -2, -3);
      ctx.stroke();

      // Resting head tucked on paws
      ctx.fillStyle = c.body;
      ctx.beginPath();
      ctx.ellipse(12, -11, 11, 9.5, 0.1, 0, Math.PI * 2);
      ctx.fill();

      // Ears
      for (const ex of [6, 15]) {
        ctx.fillStyle = c.body;
        ctx.beginPath();
        ctx.moveTo(ex - 4, -18);
        ctx.lineTo(ex, -27 * c.earScale);
        ctx.lineTo(ex + 4, -18);
        ctx.closePath();
        ctx.fill();
      }
      // Closed sleepy eyes
      ctx.strokeStyle = '#334155';
      ctx.lineWidth = 1.6;
      ctx.beginPath();
      ctx.arc(14, -11, 2.5, 0.15, Math.PI - 0.15);
      ctx.stroke();
      ctx.restore();
      return;
    }

    const isMoving = cat.state === 'chase' || cat.state === 'jump';
    const isSit = cat.state === 'sit' || cat.state === 'pet';
    const legSwing = isMoving ? Math.sin(cat.stride) * 7 : 0;
    const bodyTilt = !cat.grounded ? Math.max(-0.35, Math.min(0.35, cat.vy * 0.0007)) : (isSit ? -0.25 : 0);

    ctx.save();
    ctx.rotate(bodyTilt);

    // Expressive swaying tail
    const tailWag = Math.sin(time * (isMoving ? 8 : 2.6)) * (isMoving ? 7 : 10);
    ctx.strokeStyle = c.body;
    ctx.lineWidth = c.tailWidth * 0.72;
    ctx.lineCap = 'round';
    ctx.beginPath();
    ctx.moveTo(-14, isSit ? -10 : -15);
    ctx.bezierCurveTo(-28, -16 + tailWag * 0.4, -32, -32 + tailWag, -24, -40 + tailWag * 0.7);
    ctx.stroke();
    ctx.strokeStyle = c.patchA;
    ctx.lineWidth = c.tailWidth * 0.42;
    ctx.beginPath();
    ctx.moveTo(-28, -28 + tailWag * 0.8);
    ctx.lineTo(-24, -40 + tailWag * 0.7);
    ctx.stroke();

    // Back legs
    ctx.fillStyle = c.patchB;
    drawRoundedRect(-14 - legSwing * 0.7, -14, 6.5, 14, 3);
    ctx.fill();
    drawRoundedRect(6 + legSwing * 0.7, -14, 6.5, 14, 3);
    ctx.fill();

    // Torso
    ctx.fillStyle = c.body;
    ctx.beginPath();
    ctx.ellipse(0, isSit ? -16 : -17, isSit ? 14 : 18, isSit ? 13 : 11, 0, 0, Math.PI * 2);
    ctx.fill();

    // Belly & coat markings
    ctx.fillStyle = c.belly;
    ctx.beginPath();
    ctx.ellipse(4, isSit ? -15 : -14, 10, 7, 0, 0, Math.PI * 2);
    ctx.fill();
    ctx.fillStyle = c.patchA;
    ctx.beginPath();
    ctx.ellipse(-6, -21, 7, 5, -0.2, 0, Math.PI * 2);
    ctx.fill();

    if (c.tabby) {
      ctx.strokeStyle = c.patchB;
      ctx.lineWidth = 2.0;
      for (const sxOff of [-8, -2, 4]) {
        ctx.beginPath();
        ctx.moveTo(sxOff, -27);
        ctx.lineTo(sxOff - 2, -20);
        ctx.stroke();
      }
    }

    // Front legs (or batting paw on pounce!)
    ctx.fillStyle = c.belly;
    if (cat.state === 'pounce') {
      drawRoundedRect(-9, -14, 6.5, 14, 3);
      ctx.fill();
      ctx.save();
      ctx.translate(10, -14);
      ctx.rotate(-0.95);
      drawRoundedRect(-3, 0, 6.5, 15, 3);
      ctx.fill();
      ctx.restore();
    } else {
      drawRoundedRect(-10 + legSwing, -14, 6.5, 14, 3);
      ctx.fill();
      drawRoundedRect(9 - legSwing, -14, 6.5, 14, 3);
      ctx.fill();
    }

    // Collar + bell
    const headX = isSit ? 9 : 14;
    const headY = isSit ? -29 : -24;
    ctx.strokeStyle = c.collar;
    ctx.lineWidth = 3.2;
    ctx.beginPath();
    ctx.moveTo(headX - 7, headY + 9);
    ctx.lineTo(headX + 6, headY + 10);
    ctx.stroke();
    ctx.fillStyle = c.bell;
    ctx.beginPath();
    ctx.arc(headX + 4, headY + 13, 3.0, 0, Math.PI * 2);
    ctx.fill();

    // Head
    ctx.fillStyle = c.body;
    ctx.beginPath();
    ctx.ellipse(headX, headY, 12.5, 11, 0, 0, Math.PI * 2);
    ctx.fill();

    // Ears
    const earTwitch = cat.state === 'chase' ? Math.sin(time * 12) * 1.2 : 0;
    for (const [ex, dx] of [[headX - 7, -4], [headX + 5, 4]]) {
      ctx.fillStyle = c.body;
      ctx.beginPath();
      ctx.moveTo(ex - 4.5, headY - 7);
      ctx.lineTo(ex + dx * 0.4, headY - 19 * c.earScale + earTwitch);
      ctx.lineTo(ex + 4.5, headY - 7);
      ctx.closePath();
      ctx.fill();

      ctx.fillStyle = c.earInner;
      ctx.beginPath();
      ctx.moveTo(ex - 2.3, headY - 8);
      ctx.lineTo(ex + dx * 0.3, headY - 15 * c.earScale + earTwitch);
      ctx.lineTo(ex + 2.3, headY - 8);
      ctx.closePath();
      ctx.fill();
    }

    // Eyes
    const blinking = cat.blinkProgress > 0 && Math.sin(cat.blinkProgress) > 0.4;
    if (cat.state === 'pet' || blinking) {
      ctx.strokeStyle = '#1e293b';
      ctx.lineWidth = 1.8;
      for (const ex of [headX - 3.5, headX + 5.5]) {
        ctx.beginPath();
        ctx.arc(ex, headY - 1, 2.6, Math.PI + 0.2, -0.2);
        ctx.stroke();
      }
    } else {
      for (const ex of [headX - 3.5, headX + 5.5]) {
        ctx.fillStyle = c.eye;
        ctx.beginPath();
        ctx.ellipse(ex, headY - 1.5, 2.6, 3.0, 0, 0, Math.PI * 2);
        ctx.fill();
        ctx.fillStyle = '#0f172a';
        ctx.beginPath();
        const pupilW = cat.state === 'chase' ? 1.8 : 1.1;
        ctx.ellipse(ex + 0.5, headY - 1.5, pupilW, 2.2, 0, 0, Math.PI * 2);
        ctx.fill();
        ctx.fillStyle = '#ffffff';
        ctx.beginPath();
        ctx.arc(ex - 0.5, headY - 2.5, 0.85, 0, Math.PI * 2);
        ctx.fill();
      }
    }

    // Cute nose & whiskers
    ctx.fillStyle = c.nose;
    ctx.beginPath();
    ctx.arc(headX + 2.5, headY + 2.2, 1.8, 0, Math.PI * 2);
    ctx.fill();

    ctx.strokeStyle = 'rgba(255, 255, 255, 0.55)';
    ctx.lineWidth = 1.0;
    for (const wy of [1, 3.5]) {
      ctx.beginPath();
      ctx.moveTo(headX + 8, headY + wy);
      ctx.lineTo(headX + 16, headY + wy - 1);
      ctx.moveTo(headX - 5, headY + wy);
      ctx.lineTo(headX - 13, headY + wy - 1);
      ctx.stroke();
    }

    ctx.restore();
    ctx.restore();
  }

  function drawLaserAndParticles(dt) {
    const las = LASERS[config.laserKey];

    // Laser trail & glowing dot
    if (laser.alpha > 0.02 && config.laserEnabled) {
      ctx.save();
      ctx.globalCompositeOperation = 'lighter';
      for (let i = 0; i < laserTrail.length; i++) {
        const tr = laserTrail[i];
        ctx.globalAlpha = tr.life * 0.45 * laser.alpha * config.intensity;
        ctx.fillStyle = las.mid;
        ctx.beginPath();
        ctx.arc(tr.x, tr.y, 2.4 * tr.life, 0, Math.PI * 2);
        ctx.fill();
      }

      const glowR = (16 + laser.pulse * 14) * config.catScale;
      const g = ctx.createRadialGradient(laser.x, laser.y, 1, laser.x, laser.y, glowR);
      g.addColorStop(0, las.core);
      g.addColorStop(0.28, las.mid);
      g.addColorStop(1, 'rgba(0,0,0,0)');
      ctx.globalAlpha = laser.alpha * config.intensity;
      ctx.fillStyle = g;
      ctx.beginPath();
      ctx.arc(laser.x, laser.y, glowR, 0, Math.PI * 2);
      ctx.fill();

      ctx.fillStyle = las.core;
      ctx.beginPath();
      ctx.arc(laser.x, laser.y, 3.5, 0, Math.PI * 2);
      ctx.fill();
      ctx.restore();
    }

    // Floating hearts, pounce sparks, and zZz
    for (let i = fxParticles.length - 1; i >= 0; i--) {
      const p = fxParticles[i];
      p.x += p.vx * dt;
      p.y += p.vy * dt;
      p.life -= p.decay * dt;
      if (p.life <= 0) {
        fxParticles.splice(i, 1);
        continue;
      }
      ctx.save();
      ctx.globalAlpha = Math.max(0, Math.min(1, p.life));
      if (p.kind === 'heart') {
        ctx.fillStyle = '#fb7185';
        ctx.translate(p.x, p.y);
        const s = p.size * 0.65;
        ctx.beginPath();
        ctx.moveTo(0, s);
        ctx.bezierCurveTo(-s * 2, -s * 0.5, -s, -s * 2.2, 0, -s * 0.8);
        ctx.bezierCurveTo(s, -s * 2.2, s * 2, -s * 0.5, 0, s);
        ctx.fill();
      } else if (p.kind === 'zzz') {
        ctx.fillStyle = '#e2e8f0';
        ctx.font = `700 ${Math.round(p.size + (1 - p.life) * 5)}px Segoe UI, sans-serif`;
        ctx.fillText('z', p.x, p.y);
      } else {
        ctx.fillStyle = las.mid;
        ctx.beginPath();
        ctx.arc(p.x, p.y, p.size * p.life, 0, Math.PI * 2);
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

    updateCat(dt, now);
    updateMoodBadge();

    drawRoom(elapsed, dt);
    drawCat(elapsed);
    drawLaserAndParticles(dt);
  }

  requestAnimationFrame(animate);

  // Settings Panel Bindings
  const toggleSettingsBtn = document.getElementById('toggleSettingsBtn');
  const settingsPanel = document.getElementById('settingsPanel');
  const roomBtns = document.querySelectorAll('#roomGrid .preset-btn');
  const catBtns = document.querySelectorAll('#catGrid .preset-btn');
  const laserBtns = document.querySelectorAll('#laserGrid .laser-btn');
  const sizeSlider = document.getElementById('sizeSlider');
  const sizeValue = document.getElementById('sizeValue');
  const speedSlider = document.getElementById('speedSlider');
  const speedValue = document.getElementById('speedValue');
  const toggleLaserBtn = document.getElementById('toggleLaserBtn');
  const toggleSfxBtn = document.getElementById('toggleSfxBtn');
  let panelOpen = false;

  toggleSettingsBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    panelOpen = !panelOpen;
    settingsPanel.classList.toggle('open', panelOpen);
  });
  settingsPanel.addEventListener('pointerdown', (e) => e.stopPropagation());

  roomBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const key = btn.getAttribute('data-room');
      if (ROOM_PRESETS[key]) {
        config.roomKey = key;
        buildPlatforms();
        cat.y = height * 0.84;
        cat.platId = 'floor';
        cat.grounded = true;
        roomBtns.forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
      }
    });
  });

  catBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const key = btn.getAttribute('data-cat');
      if (CAT_PRESETS[key]) {
        config.catKey = key;
        catBtns.forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
        playChirp(true);
      }
    });
  });

  laserBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const key = btn.getAttribute('data-laser');
      if (LASERS[key]) {
        config.laserKey = key;
        laserBtns.forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
      }
    });
  });

  sizeSlider.addEventListener('input', (e) => {
    config.catScale = parseFloat(e.target.value);
    sizeValue.textContent = config.catScale.toFixed(2) + 'x';
  });

  speedSlider.addEventListener('input', (e) => {
    config.speed = parseFloat(e.target.value);
    speedValue.textContent = config.speed.toFixed(1) + 'x';
  });

  toggleLaserBtn.addEventListener('click', () => {
    config.laserEnabled = !config.laserEnabled;
    toggleLaserBtn.classList.toggle('on', config.laserEnabled);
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

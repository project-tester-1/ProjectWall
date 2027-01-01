(() => {
  'use strict';

  const canvas = document.getElementById('hamsterCanvas');
  const ctx = canvas.getContext('2d', { alpha: false });

  const ROOM_THEMES = {
    dusk: {
      name: 'Dusk Room',
      wallA: '#d4a696',
      wallB: '#c89787',
      stripe: 'rgba(138, 86, 74, 0.15)',
      floorTop: '#9c7154',
      floorBot: '#745039',
      floorLine: 'rgba(68, 41, 27, 0.34)',
      skyTop: '#56648b',
      skyMid: '#9a7a8a',
      skyBot: '#f0b887',
      city: '#3d334c',
      sun: '#fef0b8',
      curtainA: '#b8685c',
      curtainB: '#9e5348',
      winFrame: '#6f4e3c',
      trayMain: '#97b8a8',
      trayRim: '#b2d1c1',
      trayShade: '#769787',
      bedTop: '#ecd3a4',
      bedBot: '#d3b37d',
      wire: 'rgba(226, 224, 220, 0.72)',
      wireRim: '#a8a29e',
      lampGlow: 'rgba(255, 220, 145, 0.34)',
      lampShade: '#f6d27a',
      moteColor: 'rgba(255, 236, 195, 0.55)',
      isNight: false
    },
    morning: {
      name: 'Morning Nursery',
      wallA: '#f0dfd2',
      wallB: '#e4cfbe',
      stripe: 'rgba(182, 145, 118, 0.14)',
      floorTop: '#b88964',
      floorBot: '#946847',
      floorLine: 'rgba(92, 58, 34, 0.25)',
      skyTop: '#5cb8f2',
      skyMid: '#a7ddf9',
      skyBot: '#eef9ff',
      city: '#7ea2b8',
      sun: '#fffbeb',
      curtainA: '#e0897b',
      curtainB: '#c96f62',
      winFrame: '#876049',
      trayMain: '#86c5b3',
      trayRim: '#a6decb',
      trayShade: '#62a391',
      bedTop: '#f5e1b6',
      bedBot: '#dfc189',
      wire: 'rgba(245, 244, 240, 0.78)',
      wireRim: '#94a3b8',
      lampGlow: 'rgba(254, 243, 199, 0.22)',
      lampShade: '#fde68a',
      moteColor: 'rgba(255, 252, 235, 0.65)',
      isNight: false
    },
    midnight: {
      name: 'Midnight Study',
      wallA: '#433852',
      wallB: '#352c44',
      stripe: 'rgba(24, 18, 36, 0.24)',
      floorTop: '#5c4135',
      floorBot: '#402c24',
      floorLine: 'rgba(26, 16, 12, 0.36)',
      skyTop: '#0d152a',
      skyMid: '#1e2c52',
      skyBot: '#394872',
      city: '#0b1020',
      sun: '#fef9c3',
      curtainA: '#6c4f78',
      curtainB: '#543c5e',
      winFrame: '#3d2c28',
      trayMain: '#5d8a82',
      trayRim: '#78a89f',
      trayShade: '#446b64',
      bedTop: '#c4a678',
      bedBot: '#a3855a',
      wire: 'rgba(203, 213, 225, 0.56)',
      wireRim: '#64748b',
      lampGlow: 'rgba(251, 191, 36, 0.42)',
      lampShade: '#fbbf24',
      moteColor: 'rgba(253, 230, 138, 0.52)',
      isNight: true
    }
  };

  const HAMSTER_PRESETS = {
    pip: {
      name: 'Pip',
      fur: '#e59243',
      furLight: '#f3ae63',
      furShade: '#c67228',
      belly: '#fcead2',
      hat: '#2d9d92',
      hatTrim: '#1f7a71',
      pom: '#fff8ef',
      scarfA: '#d94e4e',
      scarfB: '#f8fafc',
      cheek: '#f87171',
      paw: '#f5a9a9'
    },
    mochi: {
      name: 'Mochi',
      fur: '#f2e6d8',
      furLight: '#fffaf4',
      furShade: '#d8c3ac',
      belly: '#ffffff',
      hat: '#9b72cf',
      hatTrim: '#7e56b3',
      pom: '#fef9c3',
      scarfA: '#f472b6',
      scarfB: '#fff1f2',
      cheek: '#fda4af',
      paw: '#fbcfe8'
    },
    cocoa: {
      name: 'Cocoa',
      fur: '#8b5a3c',
      furLight: '#a97452',
      furShade: '#694028',
      belly: '#edd7be',
      hat: '#d99b26',
      hatTrim: '#b47b16',
      pom: '#fef3c7',
      scarfA: '#34a887',
      scarfB: '#ecfdf5',
      cheek: '#fb7185',
      paw: '#f4a5a5'
    }
  };

  const WHEEL_THEMES = {
    rose:  { rim: '#e99eb3', inner: '#f4bacb', spoke: 'rgba(244, 186, 203, 0.85)', stand: '#b57b8d' },
    mint:  { rim: '#6ee7b7', inner: '#a7f3d0', spoke: 'rgba(167, 243, 208, 0.85)', stand: '#3b9b78' },
    sky:   { rim: '#7dd3fc', inner: '#bae6fd', spoke: 'rgba(186, 230, 253, 0.85)', stand: '#3d8cb5' },
    honey: { rim: '#fcd34d', inner: '#fde68a', spoke: 'rgba(253, 230, 138, 0.85)', stand: '#b88b24' }
  };

  const config = {
    roomKey: 'dusk',
    hamKey: 'pip',
    wheelKey: 'rose',
    hamScale: 1.0,
    speed: 1.0,
    intensity: 1.0,
    cursorReactive: true,
    lampEnabled: true,
    sfxEnabled: true
  };

  let width = 1;
  let height = 1;
  let dpr = 1;
  let scene = {};

  function computeLayout() {
    const floorY = height * 0.86;
    const cageW = Math.min(width * 0.66, height * 1.12);
    const cageH = cageW * 0.56;
    const cageX = (width - cageW) * 0.48;
    const cageY = floorY - cageH;
    const trayH = cageH * 0.165;
    const bedY = floorY - trayH * 0.68;

    const wheelR = cageH * 0.365;
    const wheelX = cageX + cageW * 0.75;
    const wheelY = bedY - wheelR * 0.99;

    const houseW = cageW * 0.235;
    const houseH = cageH * 0.31;
    const houseX = cageX + cageW * 0.055;
    const houseY = bedY - houseH * 0.64;

    const bottleX = cageX + cageW * 0.35;
    const bottleTopY = cageY + cageH * 0.24;
    const bottleNozzleY = bedY - Math.max(34, cageH * 0.105);

    const dishX = cageX + cageW * 0.435;
    const dishY = bedY + 2;

    scene = {
      floorY, cageW, cageH, cageX, cageY, trayH, bedY,
      wheelR, wheelX, wheelY,
      houseW, houseH, houseX, houseY,
      bottleX, bottleTopY, bottleNozzleY,
      dishX, dishY
    };
  }

  function resize() {
    width = Math.max(1, window.innerWidth);
    height = Math.max(1, window.innerHeight);
    dpr = Math.min(window.devicePixelRatio || 1, 1.5);
    canvas.width = Math.max(1, Math.round(width * dpr));
    canvas.height = Math.max(1, Math.round(height * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    computeLayout();
    if (hamster.x === 0) {
      hamster.x = scene.wheelX;
      hamster.y = scene.wheelY + scene.wheelR * 0.62;
    } else {
      hamster.x = Math.max(scene.cageX + 30, Math.min(scene.cageX + scene.cageW - 30, hamster.x));
      if (hamster.state === 'running') {
        hamster.x = scene.wheelX;
        hamster.y = scene.wheelY + scene.wheelR * 0.62;
      } else {
        hamster.y = scene.bedY;
      }
    }
  }

  // Synthesized soft wheel click, cute squeak, water sip & seed crunch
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

  function playSqueak(pitchScale) {
    if (!config.sfxEnabled) return;
    const ac = ensureAudio();
    if (!ac || ac.state !== 'running') return;
    const now = ac.currentTime;
    const osc = ac.createOscillator();
    const gain = ac.createGain();
    osc.type = 'sine';
    const base = 980 * (pitchScale || 1);
    osc.frequency.setValueAtTime(base, now);
    osc.frequency.exponentialRampToValueAtTime(base * 1.38, now + 0.045);
    osc.frequency.exponentialRampToValueAtTime(base * 0.92, now + 0.10);
    gain.gain.setValueAtTime(0.045, now);
    gain.gain.exponentialRampToValueAtTime(0.0005, now + 0.11);
    osc.connect(gain);
    gain.connect(ac.destination);
    osc.start(now);
    osc.stop(now + 0.12);
  }

  function playSipBlip() {
    if (!config.sfxEnabled) return;
    const ac = ensureAudio();
    if (!ac || ac.state !== 'running') return;
    const now = ac.currentTime;
    const osc = ac.createOscillator();
    const gain = ac.createGain();
    osc.type = 'triangle';
    osc.frequency.setValueAtTime(520, now);
    osc.frequency.exponentialRampToValueAtTime(840, now + 0.055);
    gain.gain.setValueAtTime(0.032, now);
    gain.gain.exponentialRampToValueAtTime(0.0005, now + 0.065);
    osc.connect(gain);
    gain.connect(ac.destination);
    osc.start(now);
    osc.stop(now + 0.07);
  }

  function playCrunch() {
    if (!config.sfxEnabled) return;
    const ac = ensureAudio();
    if (!ac || ac.state !== 'running') return;
    const now = ac.currentTime;
    const osc = ac.createOscillator();
    const gain = ac.createGain();
    osc.type = 'square';
    osc.frequency.setValueAtTime(320, now);
    osc.frequency.exponentialRampToValueAtTime(140, now + 0.04);
    gain.gain.setValueAtTime(0.024, now);
    gain.gain.exponentialRampToValueAtTime(0.0005, now + 0.045);
    osc.connect(gain);
    gain.connect(ac.destination);
    osc.start(now);
    osc.stop(now + 0.05);
  }

  // Ambient dust motes, static bedding seeds, interactive dropped seeds, bubbles & FX
  const motes = Array.from({ length: 28 }, () => ({
    x: Math.random(),
    y: Math.random(),
    r: 1.0 + Math.random() * 1.8,
    vx: (Math.random() - 0.5) * 0.008,
    vy: -0.004 - Math.random() * 0.007,
    phase: Math.random() * Math.PI * 2
  }));

  const beddingMounds = Array.from({ length: 22 }, (_, i) => ({
    t: i / 21,
    amp: 0.4 + Math.random() * 0.65,
    phase: Math.random() * Math.PI * 2
  }));

  const beddingFlakes = Array.from({ length: 42 }, () => ({
    tx: 0.02 + Math.random() * 0.96,
    ty: 0.25 + Math.random() * 0.65,
    ang: (Math.random() - 0.5) * 1.2,
    w: 4 + Math.random() * 6
  }));

  const dishSeeds = Array.from({ length: 6 }, (_, i) => ({
    dx: -10 + i * 4,
    dy: (i % 2) * -2 - 2,
    rot: (i - 2.5) * 0.35
  }));

  const droppedSeeds = [];
  const fxParticles = [];
  const waterBubbles = [];
  let bottleDropY = 0;
  let bottleDropAlpha = 0;

  const pointer = { x: -999, y: -999, inside: false, lastActiveAt: performance.now() };

  const hamster = {
    x: 0,
    y: 0,
    vx: 0,
    facing: 1,
    state: 'running', // running | to_target | eating | drinking | to_wheel | nap | pet
    targetX: 0,
    nextActionAfterWalk: 'running',
    stateTimer: 0,
    runCycle: 0,
    wheelAngle: 0,
    wheelOmega: 3.4,
    wheelBoost: 0,
    blinkTimer: 2.2,
    blinkProgress: 0,
    cheekPuff: 0,
    petTimer: 0,
    idleCycles: 0,
    stepEmit: 0
  };

  function spawnFx(kind, x, y, vx, vy, size, decay) {
    fxParticles.push({ kind, x, y, vx, vy, size, life: 1.0, decay: decay || 0.9 });
  }

  function spawnWaterBubble() {
    waterBubbles.push({
      dx: (Math.random() - 0.5) * 10,
      dy: 0,
      r: 1.5 + Math.random() * 1.6,
      life: 1.0
    });
  }

  function updateMoodBadge() {
    const badge = document.getElementById('moodBadge');
    if (!badge) return;
    if (hamster.state === 'pet') badge.textContent = 'HAPPY';
    else if (hamster.state === 'eating') badge.textContent = 'MUNCHING';
    else if (hamster.state === 'drinking') badge.textContent = 'SIPPING';
    else if (hamster.state === 'nap') badge.textContent = 'NAPPING';
    else if (hamster.wheelBoost > 0.6) badge.textContent = 'SPRINTING';
    else badge.textContent = 'RUNNING';
  }

  function findNearestSeedIndex(fromX) {
    if (droppedSeeds.length === 0) return -1;
    let bestIdx = 0;
    let bestDist = Math.abs(droppedSeeds[0].x - fromX);
    for (let i = 1; i < droppedSeeds.length; i++) {
      const d = Math.abs(droppedSeeds[i].x - fromX);
      if (d < bestDist) {
        bestDist = d;
        bestIdx = i;
      }
    }
    return bestIdx;
  }

  function dropSeedAt(px, py) {
    const minX = scene.cageX + 26;
    const maxX = scene.cageX + scene.cageW - 26;
    const sx = Math.max(minX, Math.min(maxX, px));
    const sy = Math.max(scene.cageY + 24, Math.min(scene.bedY - 4, py));
    if (droppedSeeds.length >= 12) droppedSeeds.shift();
    droppedSeeds.push({
      x: sx,
      y: sy,
      vy: 0,
      rot: (Math.random() - 0.5) * 1.2,
      landed: false
    });
    if (hamster.state === 'nap' || hamster.state === 'running' || hamster.state === 'to_wheel' ||
        (hamster.state === 'to_target' && hamster.nextActionAfterWalk !== 'eating')) {
      const nearIdx = findNearestSeedIndex(hamster.x);
      hamster.state = 'to_target';
      hamster.targetX = nearIdx >= 0 ? droppedSeeds[nearIdx].x : sx;
      hamster.nextActionAfterWalk = 'eating';
      hamster.idleCycles = 0;
    }
  }

  function triggerPet() {
    hamster.state = 'pet';
    hamster.petTimer = 1.6;
    hamster.cheekPuff = 0.5;
    hamster.idleCycles = 0;
    playSqueak(1.15);
    for (let i = 0; i < 4; i++) {
      spawnFx(
        'heart',
        hamster.x + (Math.random() - 0.5) * 28,
        hamster.y - 28 * config.hamScale,
        (Math.random() - 0.5) * 22,
        -26 - Math.random() * 18,
        6 + Math.random() * 2.5,
        0.75
      );
    }
  }

  function triggerWaterDrink() {
    hamster.state = 'to_target';
    hamster.targetX = scene.bottleX;
    hamster.nextActionAfterWalk = 'drinking';
    hamster.idleCycles = 0;
    bottleDropAlpha = 1.0;
    bottleDropY = 0;
  }

  function triggerWheelSprint() {
    if (hamster.state === 'nap') {
      hamster.state = 'to_wheel';
      hamster.targetX = scene.wheelX;
    } else if (hamster.state === 'running') {
      hamster.wheelBoost = Math.min(3.8, hamster.wheelBoost + 2.2);
      playSqueak(1.0);
    } else {
      hamster.state = 'to_wheel';
      hamster.targetX = scene.wheelX;
      hamster.wheelBoost = 1.8;
    }
    hamster.idleCycles = 0;
  }

  window.addEventListener('pointermove', (e) => {
    pointer.x = e.clientX;
    pointer.y = e.clientY;
    pointer.inside = true;
    pointer.lastActiveAt = performance.now();
  });

  window.addEventListener('pointerleave', () => {
    pointer.inside = false;
  });

  canvas.addEventListener('pointerdown', (e) => {
    ensureAudio();
    const px = e.clientX;
    const py = e.clientY;
    pointer.lastActiveAt = performance.now();

    const hitR = 32 * config.hamScale;
    const hamCenterY = hamster.y - 16 * config.hamScale;
    if (Math.hypot(px - hamster.x, py - hamCenterY) <= hitR && hamster.state !== 'nap') {
      triggerPet();
      return;
    }

    if (Math.abs(px - scene.bottleX) <= 28 && py >= scene.cageY && py <= scene.bedY) {
      triggerWaterDrink();
      return;
    }

    if (Math.hypot(px - scene.wheelX, py - scene.wheelY) <= scene.wheelR * 1.05 && py < scene.bedY - 12) {
      triggerWheelSprint();
      return;
    }

    if (px >= scene.cageX && px <= scene.cageX + scene.cageW && py >= scene.cageY && py <= scene.floorY) {
      dropSeedAt(px, py);
      return;
    }

    // Outside cage click gently boosts wheel or wakes hamster
    if (hamster.state === 'nap') {
      triggerWheelSprint();
    } else {
      dropSeedAt(scene.dishX + (Math.random() - 0.5) * 40, scene.cageY + scene.cageH * 0.45);
    }
  });

  function updateSimulation(dt, now) {
    const speedMult = config.speed;

    // Update dropped seeds falling to bedding
    for (let i = 0; i < droppedSeeds.length; i++) {
      const s = droppedSeeds[i];
      if (!s.landed) {
        s.vy += 480 * dt;
        s.y += s.vy * dt;
        if (s.y >= scene.bedY - 2) {
          s.y = scene.bedY - 2;
          s.vy = 0;
          s.landed = true;
        }
      }
    }

    // Bottle drip animation
    if (bottleDropAlpha > 0) {
      bottleDropY += 90 * dt;
      bottleDropAlpha -= 1.4 * dt;
      if (bottleDropAlpha < 0) bottleDropAlpha = 0;
    } else if (Math.random() < 0.004 * dt * 60) {
      bottleDropAlpha = 0.85;
      bottleDropY = 0;
    }

    for (let i = waterBubbles.length - 1; i >= 0; i--) {
      const b = waterBubbles[i];
      b.dy -= 24 * dt;
      b.life -= 0.7 * dt;
      if (b.life <= 0) waterBubbles.splice(i, 1);
    }

    // Blinking
    hamster.blinkTimer -= dt;
    if (hamster.blinkTimer <= 0) {
      hamster.blinkProgress += dt * 7.5;
      if (hamster.blinkProgress >= Math.PI) {
        hamster.blinkProgress = 0;
        hamster.blinkTimer = 2.0 + Math.random() * 3.5;
      }
    }

    hamster.wheelBoost = Math.max(0, hamster.wheelBoost - dt * 0.65);
    hamster.cheekPuff = Math.max(0, hamster.cheekPuff - dt * 0.45);

    // Occasional spontaneous behaviors when idle in wheel
    const idleSec = (now - pointer.lastActiveAt) / 1000;

    if (hamster.state === 'running') {
      hamster.x = scene.wheelX;
      hamster.y = scene.wheelY + scene.wheelR * 0.62;
      hamster.facing = 1;

      const baseOmega = (3.2 + Math.sin(now * 0.0008) * 0.8) * speedMult;
      const targetOmega = baseOmega + hamster.wheelBoost * 2.1;
      hamster.wheelOmega += (targetOmega - hamster.wheelOmega) * Math.min(1, dt * 4);
      hamster.wheelAngle += hamster.wheelOmega * dt;
      hamster.runCycle += hamster.wheelOmega * 2.6 * dt;

      hamster.stepEmit += Math.abs(hamster.wheelOmega) * dt;
      if (hamster.stepEmit > 1.8) {
        hamster.stepEmit = 0;
        if (Math.random() < 0.45) {
          spawnFx(
            'crumb',
            hamster.x - 14 * config.hamScale,
            hamster.y - 3,
            -28 - Math.random() * 20,
            -12 - Math.random() * 16,
            1.8 + Math.random() * 1.4,
            1.6
          );
        }
      }

      if (droppedSeeds.length > 0) {
        const nearIdx = findNearestSeedIndex(hamster.x);
        hamster.state = 'to_target';
        hamster.targetX = droppedSeeds[nearIdx].x;
        hamster.nextActionAfterWalk = 'eating';
      } else {
        hamster.stateTimer += dt;
        if (hamster.stateTimer > 12 + Math.random() * 6) {
          hamster.stateTimer = 0;
          hamster.idleCycles++;
          if (idleSec > 26 && hamster.idleCycles >= 2) {
            hamster.state = 'to_target';
            hamster.targetX = scene.houseX + scene.houseW * 0.5;
            hamster.nextActionAfterWalk = 'nap';
          } else {
            hamster.state = 'to_target';
            hamster.targetX = scene.bottleX + 14 * config.hamScale;
            hamster.nextActionAfterWalk = 'drinking';
          }
        }
      }
    } else if (hamster.state === 'to_target' || hamster.state === 'to_wheel') {
      // Wheel coasts smoothly to a stop
      hamster.wheelOmega *= Math.max(0, 1 - dt * 2.2);
      hamster.wheelAngle += hamster.wheelOmega * dt;

      if (hamster.state === 'to_wheel' && droppedSeeds.length > 0) {
        const nearIdx = findNearestSeedIndex(hamster.x);
        hamster.state = 'to_target';
        hamster.targetX = droppedSeeds[nearIdx].x;
        hamster.nextActionAfterWalk = 'eating';
      } else if (hamster.state === 'to_target' && droppedSeeds.length > 0 && hamster.nextActionAfterWalk === 'eating') {
        const nearIdx = findNearestSeedIndex(hamster.x);
        hamster.targetX = droppedSeeds[nearIdx].x;
      } else if (hamster.state === 'to_target' && hamster.nextActionAfterWalk === 'drinking') {
        hamster.targetX = scene.bottleX + 14 * config.hamScale;
      }

      const dx = hamster.targetX - hamster.x;
      const moveSpeed = 145 * speedMult * config.hamScale;
      if (Math.abs(dx) > 4) {
        hamster.facing = dx >= 0 ? 1 : -1;
        hamster.x += Math.sign(dx) * Math.min(Math.abs(dx), moveSpeed * dt);
        hamster.y += (scene.bedY - hamster.y) * Math.min(1, dt * 8);
        hamster.runCycle += dt * 15 * speedMult;
      } else {
        hamster.x = hamster.targetX;
        hamster.y = scene.bedY;
        if (hamster.state === 'to_wheel') {
          hamster.state = 'running';
          hamster.stateTimer = 0;
        } else {
          hamster.state = hamster.nextActionAfterWalk;
          hamster.stateTimer = 0;
          if (hamster.state === 'drinking') {
            hamster.facing = -1;
          }
        }
      }
    } else if (hamster.state === 'eating') {
      hamster.wheelOmega *= Math.max(0, 1 - dt * 2.5);
      hamster.wheelAngle += hamster.wheelOmega * dt;
      hamster.y = scene.bedY;
      hamster.stateTimer += dt;
      hamster.cheekPuff = 0.9;

      if (Math.floor((hamster.stateTimer - dt) * 5) !== Math.floor(hamster.stateTimer * 5)) {
        playCrunch();
        spawnFx(
          'crumb',
          hamster.x + hamster.facing * 12 * config.hamScale,
          hamster.y - 10 * config.hamScale,
          (Math.random() - 0.5) * 35,
          -18 - Math.random() * 16,
          2.0,
          1.4
        );
      }

      if (hamster.stateTimer >= 0.55) {
        const nearIdx = findNearestSeedIndex(hamster.x);
        if (nearIdx >= 0) droppedSeeds.splice(nearIdx, 1);
        spawnFx(
          'heart',
          hamster.x,
          hamster.y - 28 * config.hamScale,
          (Math.random() - 0.5) * 14,
          -24,
          5.5,
          0.8
        );
        if (droppedSeeds.length > 0) {
          const nextIdx = findNearestSeedIndex(hamster.x);
          hamster.state = 'to_target';
          hamster.targetX = droppedSeeds[nextIdx].x;
          hamster.nextActionAfterWalk = 'eating';
        } else {
          hamster.state = 'to_wheel';
          hamster.targetX = scene.wheelX;
        }
      }
    } else if (hamster.state === 'drinking') {
      hamster.wheelOmega *= Math.max(0, 1 - dt * 2.5);
      hamster.wheelAngle += hamster.wheelOmega * dt;
      hamster.y = scene.bedY;
      hamster.stateTimer += dt;

      if (Math.floor((hamster.stateTimer - dt) * 2.2) !== Math.floor(hamster.stateTimer * 2.2)) {
        playSipBlip();
        spawnWaterBubble();
      }
      if (hamster.stateTimer >= 2.1) {
        hamster.state = 'to_wheel';
        hamster.targetX = scene.wheelX;
      }
    } else if (hamster.state === 'pet') {
      hamster.wheelOmega *= Math.max(0, 1 - dt * 2.5);
      hamster.wheelAngle += hamster.wheelOmega * dt;
      hamster.petTimer -= dt;
      if (hamster.petTimer <= 0) {
        if (Math.abs(hamster.x - scene.wheelX) < 12) {
          hamster.state = 'running';
        } else {
          hamster.state = 'to_wheel';
          hamster.targetX = scene.wheelX;
        }
      }
    } else if (hamster.state === 'nap') {
      hamster.wheelOmega *= Math.max(0, 1 - dt * 3);
      hamster.wheelAngle += hamster.wheelOmega * dt;
      hamster.stateTimer += dt;
      if (Math.floor((hamster.stateTimer - dt) * 1.1) !== Math.floor(hamster.stateTimer * 1.1)) {
        spawnFx(
          'zzz',
          scene.houseX + scene.houseW * 0.54,
          scene.houseY + scene.houseH * 0.44,
          10 + Math.random() * 8,
          -20,
          10,
          0.55
        );
      }
      if (hamster.stateTimer > 14 && droppedSeeds.length === 0) {
        hamster.state = 'to_wheel';
        hamster.targetX = scene.wheelX;
        hamster.idleCycles = 0;
      }
    }

    // FX particles
    for (let i = fxParticles.length - 1; i >= 0; i--) {
      const fp = fxParticles[i];
      fp.x += fp.vx * dt;
      fp.y += fp.vy * dt;
      fp.life -= fp.decay * dt;
      if (fp.life <= 0) fxParticles.splice(i, 1);
    }
  }

  function drawRoundedRect(x, y, w, h, r) {
    const rad = Math.min(r, w * 0.5, h * 0.5);
    ctx.beginPath();
    ctx.moveTo(x + rad, y);
    ctx.lineTo(x + w - rad, y);
    ctx.quadraticCurveTo(x + w, y, x + w, y + rad);
    ctx.lineTo(x + w, y + h - rad);
    ctx.quadraticCurveTo(x + w, y + h, x + w - rad, y + h);
    ctx.lineTo(x + rad, y + h);
    ctx.quadraticCurveTo(x, y + h, x, y + h - rad);
    ctx.lineTo(x, y + rad);
    ctx.quadraticCurveTo(x, y, x + rad, y);
    ctx.closePath();
  }

  function drawRoom(t) {
    const room = ROOM_THEMES[config.roomKey];
    const { floorY, cageX, cageY, cageW, cageH } = scene;

    // Striped wall background
    const wallGrad = ctx.createLinearGradient(0, 0, 0, floorY);
    wallGrad.addColorStop(0, room.wallA);
    wallGrad.addColorStop(1, room.wallB);
    ctx.fillStyle = wallGrad;
    ctx.fillRect(0, 0, width, floorY);

    ctx.fillStyle = room.stripe;
    const stripeStep = 22;
    for (let sx = 0; sx < width; sx += stripeStep) {
      ctx.fillRect(sx, 0, 10, floorY);
    }

    // Wooden floor / shelf tabletop
    const floorGrad = ctx.createLinearGradient(0, floorY, 0, height);
    floorGrad.addColorStop(0, room.floorTop);
    floorGrad.addColorStop(1, room.floorBot);
    ctx.fillStyle = floorGrad;
    ctx.fillRect(0, floorY, width, height - floorY);

    ctx.fillStyle = 'rgba(255, 255, 255, 0.14)';
    ctx.fillRect(0, floorY, width, 3);
    ctx.fillStyle = room.floorLine;
    for (let i = 1; i <= 3; i++) {
      const ly = floorY + (height - floorY) * (i * 0.28);
      ctx.fillRect(0, ly, width, 1.5);
    }

    // Top-left window
    const winW = Math.min(185, cageW * 0.28);
    const winH = winW * 1.05;
    const winX = Math.max(24, cageX + cageW * 0.015);
    const winY = Math.max(20, cageY - winH * 0.56);

    const skyGrad = ctx.createLinearGradient(0, winY, 0, winY + winH);
    skyGrad.addColorStop(0, room.skyTop);
    skyGrad.addColorStop(0.55, room.skyMid);
    skyGrad.addColorStop(1, room.skyBot);
    ctx.fillStyle = skyGrad;
    ctx.fillRect(winX, winY, winW, winH);

    // Sun / moon & skyline inside window
    if (room.isNight) {
      ctx.fillStyle = '#f8fafc';
      for (let i = 0; i < 12; i++) {
        const sx = winX + ((i * 47 + 19) % Math.max(20, winW - 16));
        const sy = winY + ((i * 31 + 11) % Math.max(20, winH * 0.55));
        ctx.globalAlpha = 0.4 + 0.4 * Math.sin(t * 2 + i);
        ctx.fillRect(sx, sy, 2, 2);
      }
      ctx.globalAlpha = 1;
    }

    ctx.fillStyle = room.sun;
    ctx.beginPath();
    ctx.arc(winX + winW * 0.68, winY + winH * 0.68, winW * 0.09, 0, Math.PI * 2);
    ctx.fill();

    // City / hill silhouettes
    ctx.fillStyle = room.city;
    const baseSkyY = winY + winH;
    const blocks = [
      [0.00, 0.20, 0.18], [0.16, 0.30, 0.15], [0.30, 0.22, 0.16],
      [0.48, 0.32, 0.14], [0.61, 0.24, 0.18], [0.78, 0.28, 0.22]
    ];
    for (const [bx, bh, bw] of blocks) {
      ctx.fillRect(winX + winW * bx, baseSkyY - winH * bh, winW * bw + 1, winH * bh);
    }

    // Window pane frame
    ctx.strokeStyle = room.winFrame;
    ctx.lineWidth = 6;
    ctx.strokeRect(winX, winY, winW, winH);
    ctx.lineWidth = 4;
    ctx.beginPath();
    ctx.moveTo(winX + winW * 0.5, winY);
    ctx.lineTo(winX + winW * 0.5, winY + winH);
    ctx.moveTo(winX, winY + winH * 0.5);
    ctx.lineTo(winX + winW, winY + winH * 0.5);
    ctx.stroke();

    // Curtains & rod
    ctx.fillStyle = room.winFrame;
    ctx.fillRect(winX - 28, winY - 8, winW + 56, 5);
    for (const side of [-1, 1]) {
      const cx = side < 0 ? winX - 22 : winX + winW - 14;
      const cw = 36;
      const ch = winH * 1.12;
      ctx.fillStyle = room.curtainA;
      ctx.fillRect(cx, winY - 4, cw, ch);
      ctx.fillStyle = room.curtainB;
      for (let f = 4; f < cw - 4; f += 10) {
        ctx.fillRect(cx + f, winY - 4, 4, ch);
      }
    }

    // Framed landscape picture on wall
    const picW = Math.min(92, cageW * 0.145);
    const picH = picW * 0.72;
    const picX = cageX + cageW * 0.305;
    const picY = Math.max(22, cageY - picH * 1.25);
    ctx.fillStyle = room.winFrame;
    ctx.fillRect(picX - 5, picY - 5, picW + 10, picH + 10);
    ctx.fillStyle = '#e7edf2';
    ctx.fillRect(picX, picY, picW, picH);
    ctx.fillStyle = '#c8d9c0';
    ctx.fillRect(picX + 4, picY + 4, picW - 8, picH - 8);
    ctx.fillStyle = '#87a878';
    ctx.beginPath();
    ctx.moveTo(picX + 4, picY + picH - 4);
    ctx.lineTo(picX + picW * 0.35, picY + picH * 0.48);
    ctx.lineTo(picX + picW * 0.68, picY + picH * 0.72);
    ctx.lineTo(picX + picW - 4, picY + picH * 0.56);
    ctx.lineTo(picX + picW - 4, picY + picH - 4);
    ctx.closePath();
    ctx.fill();
    ctx.fillStyle = '#f6c453';
    ctx.beginPath();
    ctx.arc(picX + picW * 0.76, picY + picH * 0.28, picW * 0.08, 0, Math.PI * 2);
    ctx.fill();

    // Floating shelf on top-right with books, jar & trailing plant
    const shelfW = Math.min(280, cageW * 0.42);
    const shelfX = cageX + cageW * 0.59;
    const shelfY = Math.max(68, cageY - cageH * 0.14);
    ctx.fillStyle = room.winFrame;
    ctx.fillRect(shelfX, shelfY, shelfW, 8);
    ctx.fillRect(shelfX + 14, shelfY + 8, 7, 14);
    ctx.fillRect(shelfX + shelfW - 21, shelfY + 8, 7, 14);

    // Cozy books
    const books = [
      { dx: 12, w: 12, h: 36, c: '#d97757', tilt: -0.08 },
      { dx: 27, w: 11, h: 42, c: '#e5b869', tilt: 0 },
      { dx: 40, w: 13, h: 34, c: '#c9a690', tilt: 0 },
      { dx: 55, w: 11, h: 40, c: '#8ab19b', tilt: 0 },
      { dx: 68, w: 10, h: 33, c: '#c07c7c', tilt: 0 }
    ];
    for (const bk of books) {
      ctx.save();
      ctx.translate(shelfX + bk.dx, shelfY);
      ctx.rotate(bk.tilt);
      ctx.fillStyle = bk.c;
      ctx.fillRect(0, -bk.h, bk.w, bk.h);
      ctx.fillStyle = 'rgba(255, 255, 255, 0.22)';
      ctx.fillRect(2, -bk.h + 5, bk.w - 4, 3);
      ctx.restore();
    }
    // Stacked horizontal books + ceramic jar
    ctx.fillStyle = '#5c7c89';
    ctx.fillRect(shelfX + shelfW * 0.36, shelfY - 9, 30, 9);
    ctx.fillStyle = '#d97757';
    ctx.fillRect(shelfX + shelfW * 0.37, shelfY - 17, 26, 8);

    const jarX = shelfX + shelfW * 0.56;
    ctx.fillStyle = '#f5f0ea';
    ctx.fillRect(jarX, shelfY - 24, 18, 24);
    ctx.fillStyle = '#c4a484';
    ctx.fillRect(jarX + 1, shelfY - 28, 16, 4);
    ctx.fillStyle = '#f4a5a5';
    ctx.fillRect(jarX + 4, shelfY - 17, 10, 9);

    // Trailing plant pot
    const potX = shelfX + shelfW * 0.78;
    ctx.fillStyle = '#b4623e';
    ctx.fillRect(potX, shelfY - 20, 26, 20);
    ctx.fillStyle = '#9c4e2d';
    ctx.fillRect(potX - 2, shelfY - 23, 30, 5);
    const leaves = [
      [-6, -24], [4, -27], [14, -28], [24, -24],
      [-5, -10], [-7, 2], [-3, 14], [1, 25],
      [25, -8], [27, 4], [24, 16]
    ];
    for (let i = 0; i < leaves.length; i++) {
      const [lx, ly] = leaves[i];
      const sway = Math.sin(t * 1.4 + i) * (ly > 0 ? 1.8 : 0.4);
      ctx.fillStyle = i % 2 === 0 ? '#689f63' : '#80b975';
      ctx.beginPath();
      ctx.arc(potX + lx + sway, shelfY + ly, 4.5, 0, Math.PI * 2);
      ctx.fill();
    }

    // Left mug on wooden table
    const mugX = Math.max(22, cageX - Math.min(54, width * 0.05));
    const mugW = 24;
    const mugH = 26;
    ctx.fillStyle = '#738e9c';
    ctx.fillRect(mugX, floorY - mugH, mugW, mugH);
    ctx.strokeStyle = '#738e9c';
    ctx.lineWidth = 3.5;
    ctx.beginPath();
    ctx.arc(mugX + mugW, floorY - mugH * 0.5, 6, -Math.PI * 0.5, Math.PI * 0.5);
    ctx.stroke();
    ctx.fillStyle = '#475569';
    ctx.fillRect(mugX + 2, floorY - mugH + 2, mugW - 4, 3);

    // Right floor/tabletop lamp
    const lampX = Math.min(width - 42, cageX + cageW + Math.min(52, width * 0.055));
    const lampTopY = cageY + cageH * 0.34;
    ctx.fillStyle = '#5c4d4a';
    ctx.fillRect(lampX - 18, floorY - 6, 36, 6);
    ctx.fillRect(lampX - 3, lampTopY, 6, floorY - lampTopY - 6);

    if (config.lampEnabled) {
      const glow = ctx.createRadialGradient(lampX, lampTopY + 12, 6, lampX, lampTopY + 18, cageH * 0.72);
      glow.addColorStop(0, room.lampGlow);
      glow.addColorStop(1, 'rgba(255, 220, 145, 0)');
      ctx.fillStyle = glow;
      ctx.beginPath();
      ctx.arc(lampX, lampTopY + 18, cageH * 0.72, 0, Math.PI * 2);
      ctx.fill();
    }

    ctx.fillStyle = config.lampEnabled ? room.lampShade : '#b8a99a';
    ctx.beginPath();
    ctx.moveTo(lampX - 15, lampTopY - 28);
    ctx.lineTo(lampX + 15, lampTopY - 28);
    ctx.lineTo(lampX + 27, lampTopY + 12);
    ctx.lineTo(lampX - 27, lampTopY + 12);
    ctx.closePath();
    ctx.fill();
  }

  function drawCageBack() {
    const room = ROOM_THEMES[config.roomKey];
    const { cageX, cageY, cageW, cageH, floorY, trayH } = scene;

    // Top handle
    ctx.strokeStyle = room.wireRim;
    ctx.lineWidth = 4;
    ctx.beginPath();
    ctx.moveTo(cageX + cageW * 0.43, cageY);
    ctx.lineTo(cageX + cageW * 0.43, cageY - 14);
    ctx.lineTo(cageX + cageW * 0.57, cageY - 14);
    ctx.lineTo(cageX + cageW * 0.57, cageY);
    ctx.stroke();

    // Vertical wire bars
    ctx.strokeStyle = room.wire;
    ctx.lineWidth = 2.1;
    const barGap = Math.max(11, cageW / 38);
    for (let bx = cageX + 8; bx <= cageX + cageW - 8; bx += barGap) {
      ctx.beginPath();
      ctx.moveTo(bx, cageY);
      ctx.lineTo(bx, floorY - trayH + 4);
      ctx.stroke();
    }

    // Horizontal rails
    ctx.strokeStyle = room.wireRim;
    ctx.lineWidth = 3.2;
    ctx.strokeRect(cageX, cageY, cageW, floorY - trayH - cageY + 4);
  }

  function drawCageProps() {
    const room = ROOM_THEMES[config.roomKey];
    const wt = WHEEL_THEMES[config.wheelKey];
    const {
      cageX, cageW, floorY, trayH, bedY,
      houseX, houseY, houseW, houseH,
      bottleX, bottleTopY, bottleNozzleY,
      dishX, dishY,
      wheelX, wheelY, wheelR
    } = scene;

    // Wooden cozy hamster house
    ctx.fillStyle = '#c49d74';
    ctx.fillRect(houseX, houseY, houseW, houseH * 0.72);
    ctx.fillStyle = '#b1875d';
    for (let py = 6; py < houseH * 0.70; py += 9) {
      ctx.fillRect(houseX, houseY + py, houseW, 2);
    }
    // Pitched roof
    ctx.fillStyle = '#8b4e3c';
    ctx.beginPath();
    ctx.moveTo(houseX - 10, houseY + 2);
    ctx.lineTo(houseX + houseW * 0.5, houseY - houseH * 0.44);
    ctx.lineTo(houseX + houseW + 10, houseY + 2);
    ctx.closePath();
    ctx.fill();
    ctx.fillStyle = '#6e3b2c';
    ctx.fillRect(houseX - 10, houseY, houseW + 20, 4);

    // Dark arched doorway
    const doorW = houseW * 0.38;
    const doorH = houseH * 0.42;
    const doorX = houseX + houseW * 0.5 - doorW * 0.5;
    const doorY = houseY + houseH * 0.72 - doorH;
    ctx.fillStyle = '#2d1c16';
    ctx.beginPath();
    ctx.moveTo(doorX, doorY + doorH);
    ctx.lineTo(doorX, doorY + doorW * 0.45);
    ctx.arc(doorX + doorW * 0.5, doorY + doorW * 0.45, doorW * 0.5, Math.PI, 0);
    ctx.lineTo(doorX + doorW, doorY + doorH);
    ctx.closePath();
    ctx.fill();

    // Seed dish
    ctx.fillStyle = '#e2e8f0';
    drawRoundedRect(dishX - 24, dishY - 12, 48, 14, 5);
    ctx.fill();
    ctx.fillStyle = '#cbd5e1';
    ctx.fillRect(dishX - 22, dishY - 4, 44, 4);
    for (const s of dishSeeds) {
      ctx.save();
      ctx.translate(dishX + s.dx, dishY - 12 + s.dy);
      ctx.rotate(s.rot);
      ctx.fillStyle = '#475569';
      ctx.beginPath();
      ctx.ellipse(0, 0, 3.6, 2.1, 0, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = '#f8fafc';
      ctx.fillRect(-1.5, -0.5, 3, 1);
      ctx.restore();
    }

    // Exercise wheel stand & back rim
    ctx.strokeStyle = wt.stand;
    ctx.lineWidth = 4;
    ctx.beginPath();
    ctx.moveTo(wheelX, wheelY);
    ctx.lineTo(wheelX - wheelR * 0.62, bedY + 4);
    ctx.moveTo(wheelX, wheelY);
    ctx.lineTo(wheelX + wheelR * 0.62, bedY + 4);
    ctx.stroke();

    // Wheel spinning spokes & ring
    ctx.save();
    ctx.translate(wheelX, wheelY);
    ctx.rotate(hamster.wheelAngle);

    ctx.strokeStyle = wt.spoke;
    ctx.lineWidth = 2;
    const spokes = 12;
    for (let i = 0; i < spokes; i++) {
      const a = (i / spokes) * Math.PI * 2;
      ctx.beginPath();
      ctx.moveTo(0, 0);
      ctx.lineTo(Math.cos(a) * wheelR, Math.sin(a) * wheelR);
      ctx.stroke();
    }

    // Outer wheel track & grip ticks
    ctx.strokeStyle = wt.rim;
    ctx.lineWidth = 6.5;
    ctx.beginPath();
    ctx.arc(0, 0, wheelR, 0, Math.PI * 2);
    ctx.stroke();

    ctx.strokeStyle = wt.inner;
    ctx.lineWidth = 2.5;
    ctx.beginPath();
    ctx.arc(0, 0, wheelR - 6, 0, Math.PI * 2);
    ctx.stroke();

    ctx.fillStyle = wt.stand;
    ctx.beginPath();
    ctx.arc(0, 0, 7, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();

    // Hanging water bottle (mounted to cage top rail with wire clip)
    const bW = Math.max(22, cageW * 0.045);
    const bH = Math.max(66, (bottleNozzleY - bottleTopY) * 0.72);
    const bY = bottleTopY + 12;
    ctx.strokeStyle = room.wireRim;
    ctx.lineWidth = 2.5;
    ctx.beginPath();
    ctx.moveTo(bottleX, scene.cageY);
    ctx.lineTo(bottleX, bY - 10);
    ctx.stroke();
    ctx.fillStyle = '#64748b';
    ctx.fillRect(bottleX - bW * 0.52, bY - 12, bW * 1.04, 12);
    ctx.fillStyle = 'rgba(203, 224, 238, 0.74)';
    ctx.fillRect(bottleX - bW * 0.5, bY, bW, bH);
    // Water inside bottle
    ctx.fillStyle = 'rgba(125, 185, 218, 0.65)';
    ctx.fillRect(bottleX - bW * 0.44, bY + bH * 0.28, bW * 0.88, bH * 0.70);
    // Bubbles inside water bottle
    ctx.fillStyle = 'rgba(255, 255, 255, 0.82)';
    for (const b of waterBubbles) {
      ctx.globalAlpha = Math.max(0, b.life);
      ctx.beginPath();
      ctx.arc(bottleX + b.dx, bY + bH - 8 + b.dy, b.r, 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.globalAlpha = 1;

    // Bottle nozzle
    ctx.fillStyle = '#94a3b8';
    ctx.fillRect(bottleX - bW * 0.26, bY + bH, bW * 0.52, 8);
    ctx.fillStyle = '#cbd5e1';
    ctx.fillRect(bottleX - 2.5, bY + bH + 8, 5, Math.max(12, bottleNozzleY - (bY + bH + 8)));
    if (bottleDropAlpha > 0) {
      ctx.globalAlpha = bottleDropAlpha;
      ctx.fillStyle = '#bae6fd';
      ctx.beginPath();
      ctx.arc(bottleX, bottleNozzleY + bottleDropY, 2.6, 0, Math.PI * 2);
      ctx.fill();
      ctx.globalAlpha = 1;
    }

    // Wavy bedding filling the tray
    ctx.fillStyle = room.bedTop;
    ctx.beginPath();
    ctx.moveTo(cageX + 2, floorY - 4);
    ctx.lineTo(cageX + 2, bedY);
    for (let i = 0; i < beddingMounds.length; i++) {
      const m = beddingMounds[i];
      const mx = cageX + 4 + m.t * (cageW - 8);
      const my = bedY + Math.sin(i * 1.4 + m.phase) * 5.5 * m.amp;
      ctx.lineTo(mx, my);
    }
    ctx.lineTo(cageX + cageW - 2, bedY);
    ctx.lineTo(cageX + cageW - 2, floorY - 4);
    ctx.closePath();
    ctx.fill();

    // Bedding texture flakes
    ctx.strokeStyle = room.bedBot;
    ctx.lineWidth = 1.6;
    for (const fl of beddingFlakes) {
      const fx = cageX + 8 + fl.tx * (cageW - 16);
      const fy = bedY + 3 + fl.ty * (trayH * 0.42);
      ctx.beginPath();
      ctx.moveTo(fx, fy);
      ctx.lineTo(fx + Math.cos(fl.ang) * fl.w, fy + Math.sin(fl.ang) * fl.w);
      ctx.stroke();
    }

    // Dropped sunflower seeds
    for (const s of droppedSeeds) {
      ctx.save();
      ctx.translate(s.x, s.y);
      ctx.rotate(s.rot);
      ctx.fillStyle = '#334155';
      ctx.beginPath();
      ctx.ellipse(0, 0, 4.2, 2.4, 0, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = '#f8fafc';
      ctx.fillRect(-2, -0.6, 4, 1.2);
      ctx.restore();
    }

    // Mint/sage plastic tray front
    ctx.fillStyle = room.trayMain;
    ctx.fillRect(cageX - 2, floorY - trayH * 0.56, cageW + 4, trayH * 0.56);
    ctx.fillStyle = room.trayRim;
    ctx.fillRect(cageX - 4, floorY - trayH * 0.62, cageW + 8, 7);
    ctx.fillStyle = room.trayShade;
    ctx.fillRect(cageX - 2, floorY - 6, cageW + 4, 6);
  }

  function drawHamster(t) {
    if (hamster.state === 'nap') {
      // Cozy sleeping face peeking slightly inside doorway
      const hx = scene.houseX + scene.houseW * 0.5;
      const hy = scene.bedY - 6;
      const h = HAMSTER_PRESETS[config.hamKey];
      ctx.save();
      ctx.translate(hx, hy);
      ctx.scale(config.hamScale * 0.8, config.hamScale * 0.8);
      ctx.fillStyle = h.fur;
      ctx.beginPath();
      ctx.ellipse(0, 0, 14, 10, 0, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = h.hat;
      ctx.beginPath();
      ctx.arc(0, -6, 11, Math.PI, 0);
      ctx.fill();
      ctx.fillStyle = h.pom;
      ctx.beginPath();
      ctx.arc(0, -17, 3.5, 0, Math.PI * 2);
      ctx.fill();
      ctx.restore();
      return;
    }

    const h = HAMSTER_PRESETS[config.hamKey];
    const s = config.hamScale;
    const isMoving = hamster.state === 'running' || hamster.state === 'to_target' || hamster.state === 'to_wheel';
    const bounce = isMoving ? Math.abs(Math.sin(hamster.runCycle)) * 3.0 : Math.sin(t * 3.2) * 0.8;
    const tilt = hamster.state === 'drinking' ? -0.78 : (hamster.state === 'eating' ? 0.16 : (hamster.state === 'running' ? -0.08 : 0));
    const standLift = hamster.state === 'drinking' ? 12 * s : 0;

    // Subtle ground shadow inside bedding
    if (hamster.state !== 'running') {
      ctx.fillStyle = 'rgba(0, 0, 0, 0.16)';
      ctx.beginPath();
      ctx.ellipse(hamster.x, scene.bedY + 2, 22 * s, 5 * s, 0, 0, Math.PI * 2);
      ctx.fill();
    }

    ctx.save();
    ctx.translate(hamster.x, hamster.y - bounce - standLift);
    ctx.scale(hamster.facing * s, s);
    ctx.rotate(tilt);

    // Tiny pink running paws
    const strideA = isMoving ? Math.sin(hamster.runCycle) * 7 : 0;
    const strideB = isMoving ? Math.sin(hamster.runCycle + Math.PI) * 7 : 0;
    ctx.fillStyle = h.paw;
    ctx.beginPath();
    ctx.ellipse(-13 + strideA, -3, 5.2, 3.1, 0, 0, Math.PI * 2);
    ctx.ellipse(11 + strideB, -3, 5.0, 3.1, 0, 0, Math.PI * 2);
    ctx.fill();

    // Plump oval hamster body
    ctx.fillStyle = h.fur;
    ctx.beginPath();
    ctx.ellipse(-3, -15, 22, 14.5, -0.04, 0, Math.PI * 2);
    ctx.fill();

    // Soft highlight & cream belly
    ctx.fillStyle = h.furLight;
    ctx.beginPath();
    ctx.ellipse(-6, -20, 15, 7, -0.06, 0, Math.PI * 2);
    ctx.fill();

    ctx.fillStyle = h.belly;
    ctx.beginPath();
    ctx.ellipse(-1, -7.5, 16, 6, 0, 0, Math.PI * 2);
    ctx.fill();

    // Cute rounded tail puff
    ctx.fillStyle = h.belly;
    ctx.beginPath();
    ctx.arc(-24, -13, 4.2, 0, Math.PI * 2);
    ctx.fill();

    // Front paws
    ctx.fillStyle = h.paw;
    ctx.beginPath();
    ctx.ellipse(9 - strideA * 0.7, -2.5, 4.6, 2.8, 0, 0, Math.PI * 2);
    ctx.fill();

    // Striped scarf around neck with fluttering tails
    ctx.fillStyle = h.scarfA;
    drawRoundedRect(3, -15, 17, 6.5, 3);
    ctx.fill();
    ctx.fillStyle = h.scarfB;
    ctx.fillRect(7, -15, 3.5, 6.5);
    ctx.fillRect(14, -15, 3.5, 6.5);

    const flutter = isMoving ? Math.sin(hamster.runCycle * 0.6) * 2.5 : Math.sin(t * 2.5) * 1.0;
    ctx.save();
    ctx.translate(4, -11);
    ctx.rotate(0.28 + flutter * 0.05);
    ctx.fillStyle = h.scarfA;
    drawRoundedRect(-11, -2.5, 12, 5.2, 2);
    ctx.fill();
    ctx.fillStyle = h.scarfB;
    ctx.fillRect(-7, -2.5, 3, 5.2);
    ctx.restore();

    // Plump hamster head
    const headX = 12;
    const headY = -20;
    const cheekExtra = hamster.cheekPuff * 2.4;

    ctx.fillStyle = h.fur;
    ctx.beginPath();
    ctx.ellipse(headX, headY, 13.5 + cheekExtra * 0.5, 12, 0, 0, Math.PI * 2);
    ctx.fill();

    // Lower cream face / muzzle
    ctx.fillStyle = h.belly;
    ctx.beginPath();
    ctx.ellipse(headX + 3.5, headY + 4.5, 9 + cheekExtra, 6.5, 0, 0, Math.PI * 2);
    ctx.fill();

    // Rosy blushing cheek
    ctx.fillStyle = h.cheek;
    ctx.globalAlpha = 0.72;
    ctx.beginPath();
    ctx.ellipse(headX + 1.5, headY + 4.2, 3.6 + cheekExtra * 0.6, 2.5, 0, 0, Math.PI * 2);
    ctx.fill();
    ctx.globalAlpha = 1;

    // Tiny pink nose & cute smile
    ctx.fillStyle = '#fb7185';
    ctx.beginPath();
    ctx.arc(headX + 11.5, headY + 2.2, 2.1, 0, Math.PI * 2);
    ctx.fill();

    ctx.strokeStyle = '#6b3e26';
    ctx.lineWidth = 1.4;
    ctx.beginPath();
    ctx.arc(headX + 8.5, headY + 4.6, 2.3, 0.1, Math.PI - 0.2);
    ctx.stroke();

    // Expressive shiny eyes (look gently toward cursor when reactive)
    let lookX = 0;
    let lookY = 0;
    if (config.cursorReactive && pointer.inside) {
      const dx = (pointer.x - hamster.x) * hamster.facing;
      const dy = pointer.y - (hamster.y - 20 * s);
      const len = Math.max(1, Math.hypot(dx, dy));
      lookX = Math.max(-0.9, Math.min(0.9, (dx / len) * 0.9));
      lookY = Math.max(-0.9, Math.min(0.9, (dy / len) * 0.9));
    }

    const blinking = hamster.blinkProgress > 0 && Math.sin(hamster.blinkProgress) > 0.35;
    if (hamster.state === 'pet' || blinking) {
      ctx.strokeStyle = '#1e1b18';
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.arc(headX + 5.5, headY - 1, 2.8, Math.PI + 0.2, -0.2);
      ctx.stroke();
    } else {
      ctx.fillStyle = '#181412';
      ctx.beginPath();
      ctx.arc(headX + 5.5, headY - 1.5, 3.3, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.beginPath();
      ctx.arc(headX + 6.3 + lookX * 0.6, headY - 2.4 + lookY * 0.6, 1.2, 0, Math.PI * 2);
      ctx.fill();
      ctx.beginPath();
      ctx.arc(headX + 4.5, headY - 0.3, 0.6, 0, Math.PI * 2);
      ctx.fill();
    }

    // Knit pom-pom beanie
    ctx.fillStyle = h.hat;
    ctx.beginPath();
    ctx.arc(headX - 1, headY - 8.5, 12.2, Math.PI, 0);
    ctx.closePath();
    ctx.fill();

    // Ribbed knit cuff
    ctx.fillStyle = h.hatTrim;
    drawRoundedRect(headX - 14, headY - 10.5, 26, 5.5, 2.5);
    ctx.fill();
    ctx.strokeStyle = 'rgba(255, 255, 255, 0.24)';
    ctx.lineWidth = 1.2;
    for (let rx = -10; rx <= 8; rx += 4.5) {
      ctx.beginPath();
      ctx.moveTo(headX + rx, headY - 10);
      ctx.lineTo(headX + rx, headY - 5.5);
      ctx.stroke();
    }

    // Fluffy white pom-pom
    ctx.fillStyle = h.pom;
    ctx.beginPath();
    ctx.arc(headX - 1, headY - 21.5, 4.4, 0, Math.PI * 2);
    ctx.fill();

    ctx.restore();
  }

  function drawFxAndMotes(t, dt) {
    const room = ROOM_THEMES[config.roomKey];

    // FX particles (hearts, crumbs, sleepy zzzs)
    for (let i = 0; i < fxParticles.length; i++) {
      const fp = fxParticles[i];
      ctx.save();
      ctx.globalAlpha = Math.max(0, Math.min(1, fp.life));
      if (fp.kind === 'heart') {
        ctx.fillStyle = '#fb7185';
        ctx.translate(fp.x, fp.y);
        const sz = fp.size * 0.62;
        ctx.beginPath();
        ctx.moveTo(0, sz);
        ctx.bezierCurveTo(-sz * 2, -sz * 0.5, -sz, -sz * 2.2, 0, -sz * 0.8);
        ctx.bezierCurveTo(sz, -sz * 2.2, sz * 2, -sz * 0.5, 0, sz);
        ctx.fill();
      } else if (fp.kind === 'zzz') {
        ctx.fillStyle = '#f8fafc';
        ctx.font = `700 ${Math.round(fp.size + (1 - fp.life) * 4)}px Segoe UI, sans-serif`;
        ctx.fillText('z', fp.x, fp.y);
      } else {
        ctx.fillStyle = '#e7c68d';
        ctx.beginPath();
        ctx.arc(fp.x, fp.y, fp.size * fp.life, 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.restore();
    }
    ctx.globalAlpha = 1;

    // Warm floating dust motes when lamp is enabled
    if (config.lampEnabled) {
      ctx.fillStyle = room.moteColor;
      for (let i = 0; i < motes.length; i++) {
        const m = motes[i];
        m.x += m.vx * dt;
        m.y += m.vy * dt;
        if (m.y < -0.02) { m.y = 1.02; m.x = Math.random(); }
        if (m.x < -0.02) m.x = 1.02;
        if (m.x > 1.02) m.x = -0.02;
        const pulse = 0.45 + 0.55 * Math.sin(t * 2.2 + m.phase);
        ctx.globalAlpha = pulse * 0.55 * config.intensity;
        ctx.beginPath();
        ctx.arc(m.x * width, m.y * height, m.r, 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.globalAlpha = 1;
    }
  }

  resize();
  window.addEventListener('resize', resize);

  let lastTime = performance.now();
  let elapsed = 0;

  document.addEventListener('visibilitychange', () => {
    if (!document.hidden) lastTime = performance.now();
  });

  function animate(now) {
    requestAnimationFrame(animate);
    const dt = Math.max(0.001, Math.min((now - lastTime) / 1000, 0.05));
    lastTime = now;
    elapsed += dt;

    updateSimulation(dt, now);
    updateMoodBadge();

    drawRoom(elapsed);
    drawCageBack();
    drawCageProps();
    drawHamster(elapsed);
    drawFxAndMotes(elapsed, dt);
  }

  requestAnimationFrame(animate);

  // Settings Panel Bindings
  const toggleSettingsBtn = document.getElementById('toggleSettingsBtn');
  const settingsPanel = document.getElementById('settingsPanel');
  const roomBtns = document.querySelectorAll('#roomGrid .preset-btn');
  const hamBtns = document.querySelectorAll('#hamsterGrid .preset-btn');
  const wheelBtns = document.querySelectorAll('#wheelGrid .wheel-btn');
  const sizeSlider = document.getElementById('sizeSlider');
  const sizeValue = document.getElementById('sizeValue');
  const speedSlider = document.getElementById('speedSlider');
  const speedValue = document.getElementById('speedValue');
  const toggleLampBtn = document.getElementById('toggleLampBtn');
  const toggleSfxBtn = document.getElementById('toggleSfxBtn');
  const hintEl = document.getElementById('hint');
  let panelOpen = false;

  setTimeout(() => {
    if (hintEl) hintEl.style.opacity = '0';
  }, 6500);

  toggleSettingsBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    panelOpen = !panelOpen;
    settingsPanel.classList.toggle('open', panelOpen);
  });
  settingsPanel.addEventListener('pointerdown', (e) => e.stopPropagation());

  roomBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const k = btn.getAttribute('data-room');
      if (ROOM_THEMES[k]) {
        config.roomKey = k;
        roomBtns.forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
      }
    });
  });

  hamBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const k = btn.getAttribute('data-ham');
      if (HAMSTER_PRESETS[k]) {
        config.hamKey = k;
        hamBtns.forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
        playSqueak(1.08);
      }
    });
  });

  wheelBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const k = btn.getAttribute('data-wheel');
      if (WHEEL_THEMES[k]) {
        config.wheelKey = k;
        wheelBtns.forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
      }
    });
  });

  sizeSlider.addEventListener('input', (e) => {
    config.hamScale = parseFloat(e.target.value);
    sizeValue.textContent = config.hamScale.toFixed(2) + 'x';
  });

  speedSlider.addEventListener('input', (e) => {
    config.speed = parseFloat(e.target.value);
    speedValue.textContent = config.speed.toFixed(1) + 'x';
  });

  toggleLampBtn.addEventListener('click', () => {
    config.lampEnabled = !config.lampEnabled;
    toggleLampBtn.classList.toggle('on', config.lampEnabled);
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

(() => {
  'use strict';

  const canvas = document.getElementById('dragonCanvas');
  const ctx = canvas.getContext('2d', { alpha: false });

  const THEMES = {
    // Volcanic Obsidian Armor + Glowing White-Orange Magma Cracks & Roaring Fire
    obsidian: {
      obsidianDeep: '#090607',
      obsidianMid: '#1b1214',
      obsidianLight: '#332022',
      crustEdge: '#ea580c',
      lavaGlow: '#fb923c',
      lavaHot: '#fef08a',
      lavaCore: '#ffffff',
      flameDeep: 'rgba(185, 28, 28, 0.76)',
      flameMid: 'rgba(249, 115, 22, 0.88)',
      flameHot: 'rgba(254, 240, 138, 0.96)',
      flameFade: 'rgba(185, 28, 28, 0)',
      ribbonBase: '#991b1b',
      ribbonMid: '#f97316',
      ribbonTip: '#fef08a',
      sparkGold: '#fde047'
    },
    inferno: {
      obsidianDeep: '#120506',
      obsidianMid: '#2c0d10',
      obsidianLight: '#4a181c',
      crustEdge: '#ef4444',
      lavaGlow: '#f97316',
      lavaHot: '#fde047',
      lavaCore: '#ffffff',
      flameDeep: 'rgba(153, 27, 27, 0.78)',
      flameMid: 'rgba(239, 68, 68, 0.88)',
      flameHot: 'rgba(253, 224, 71, 0.96)',
      flameFade: 'rgba(153, 27, 27, 0)',
      ribbonBase: '#7f1d1d',
      ribbonMid: '#ef4444',
      ribbonTip: '#fef08a',
      sparkGold: '#fef08a'
    },
    amber: {
      obsidianDeep: '#0d0905',
      obsidianMid: '#24180c',
      obsidianLight: '#3f2a15',
      crustEdge: '#f59e0b',
      lavaGlow: '#fbbf24',
      lavaHot: '#fef9c3',
      lavaCore: '#ffffff',
      flameDeep: 'rgba(180, 83, 9, 0.76)',
      flameMid: 'rgba(245, 158, 11, 0.88)',
      flameHot: 'rgba(254, 249, 195, 0.96)',
      flameFade: 'rgba(180, 83, 9, 0)',
      ribbonBase: '#92400e',
      ribbonMid: '#f59e0b',
      ribbonTip: '#ffffff',
      sparkGold: '#fef3c7'
    },
    bluefire: {
      obsidianDeep: '#050b12',
      obsidianMid: '#0e1d2e',
      obsidianLight: '#193552',
      crustEdge: '#38bdf8',
      lavaGlow: '#7dd3fc',
      lavaHot: '#fef9c3',
      lavaCore: '#ffffff',
      flameDeep: 'rgba(3, 105, 161, 0.76)',
      flameMid: 'rgba(56, 189, 248, 0.88)',
      flameHot: 'rgba(254, 249, 195, 0.96)',
      flameFade: 'rgba(3, 105, 161, 0)',
      ribbonBase: '#075985',
      ribbonMid: '#38bdf8',
      ribbonTip: '#fef9c3',
      sparkGold: '#fef08a'
    }
  };

  const config = {
    theme: THEMES.obsidian,
    speed: 1.0,
    scale: 1.0,
    intensity: 1.0,
    cursorReactive: true,
    embersEnabled: true
  };

  let solarSprite = null;
  let eyeSprite = null;
  let emberSprite = null;
  let bodyAuraSprite = null;
  let flamePuffSprite = null;
  let hornGrad = null;
  let clawGrad = null;

  function makeGlowSprite(size, innerCol, midCol, outerCol) {
    const off = document.createElement('canvas');
    off.width = size;
    off.height = size;
    const octx = off.getContext('2d');
    const half = size * 0.5;
    const grad = octx.createRadialGradient(half, half, 0, half, half, half);
    grad.addColorStop(0, innerCol);
    grad.addColorStop(0.28, midCol);
    grad.addColorStop(0.65, outerCol + '44');
    grad.addColorStop(1, outerCol + '00');
    octx.fillStyle = grad;
    octx.fillRect(0, 0, size, size);
    return off;
  }

  function rebuildThemeAssets() {
    const t = config.theme;

    hornGrad = ctx.createLinearGradient(8, 0, -40, 0);
    hornGrad.addColorStop(0, t.obsidianMid);
    hornGrad.addColorStop(0.35, t.obsidianLight);
    hornGrad.addColorStop(0.72, t.lavaGlow);
    hornGrad.addColorStop(1, t.lavaCore);

    clawGrad = ctx.createLinearGradient(0, 0, 18, 0);
    clawGrad.addColorStop(0, t.obsidianLight);
    clawGrad.addColorStop(0.55, t.crustEdge);
    clawGrad.addColorStop(1, t.lavaHot);

    solarSprite = makeGlowSprite(118, t.lavaCore, t.lavaHot, t.crustEdge);
    eyeSprite = makeGlowSprite(26, t.lavaCore, t.lavaHot, t.crustEdge);
    emberSprite = makeGlowSprite(28, t.lavaCore, t.sparkGold, t.crustEdge);
    bodyAuraSprite = makeGlowSprite(140, 'rgba(249, 115, 22, 0.25)', 'rgba(185, 28, 28, 0.14)', t.obsidianDeep);
    flamePuffSprite = makeGlowSprite(96, t.lavaHot, t.crustEdge, t.ribbonBase);
  }

  let width = Math.max(1, window.innerWidth);
  let height = Math.max(1, window.innerHeight);
  let dpr = Math.min(window.devicePixelRatio || 1, 1.5);

  function resizeCanvas() {
    width = Math.max(1, window.innerWidth);
    height = Math.max(1, window.innerHeight);
    dpr = Math.min(window.devicePixelRatio || 1, 1.5);
    canvas.width = Math.max(1, Math.round(width * dpr));
    canvas.height = Math.max(1, Math.round(height * dpr));
    canvas.style.width = width + 'px';
    canvas.style.height = height + 'px';
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.fillStyle = '#000000';
    ctx.fillRect(0, 0, width, height);
    radm = Math.max(40, Math.min(width, height) * 0.45);
  }

  const pointer = { x: width * 0.5, y: height * 0.5 };
  let lastPointerX = pointer.x;
  let lastPointerY = pointer.y;
  let chargeLevel = 0;
  let flareLevel = 0;
  let rushBoost = 0;
  let breathTimer = 0;
  let breathTargetX = pointer.x;
  let breathTargetY = pointer.y;
  let velLevel = 0;
  let prevHeadX = width * 0.5;
  let prevHeadY = height * 0.2;

  let radm = Math.max(40, Math.min(width, height) * 0.45);
  let frm = Math.random() * 10;
  let rad = 0;

  window.addEventListener('resize', resizeCanvas);
  resizeCanvas();
  rebuildThemeAssets();

  function hideHint() {
    const hint = document.getElementById('hint');
    if (hint) hint.style.opacity = '0';
  }

  function updatePointer(cx, cy) {
    const moveDist = Math.hypot(cx - lastPointerX, cy - lastPointerY);
    lastPointerX = cx;
    lastPointerY = cy;
    chargeLevel = Math.min(1, chargeLevel + moveDist * 0.0045);
    pointer.x = cx;
    pointer.y = cy;
    rad = 0;
    hideHint();
  }

  window.addEventListener('mousemove', (e) => {
    if (!config.cursorReactive) return;
    updatePointer(e.clientX, e.clientY);
  });

  window.addEventListener('touchmove', (e) => {
    if (!config.cursorReactive || e.touches.length === 0) return;
    updatePointer(e.touches[0].clientX, e.touches[0].clientY);
  }, { passive: true });

  const N = 36;
  const BASE_SCALE = 1.48;
  const elems = Array.from({ length: N }, () => ({
    x: width * 0.5,
    y: height * 0.2,
    angle: 0
  }));

  function renderScale() {
    return config.scale * BASE_SCALE;
  }

  function segLinkDist(i) {
    const u = i / (N - 1);
    return (13.0 - u * 5.2) * renderScale();
  }

  function bodyHalfWidth(u) {
    // Tapered neck -> muscular chest/shoulders -> sculpted waist -> tapering armored tail
    const baseNeck = 6.2 + Math.min(1, u / 0.22) * 3.2;
    const chest = Math.exp(-Math.pow((u - 0.26) / 0.12, 2)) * 5.2;
    const hip = Math.exp(-Math.pow((u - 0.52) / 0.09, 2)) * 2.4;
    const tailTaper = u > 0.26 ? (1.0 - Math.pow((u - 0.26) / 0.74, 1.06) * 0.62) : 1.0;
    return Math.max(3.6, baseNeck * tailTaper + chest + hip);
  }

  function stepIkChain(stepMix) {
    for (let i = 1; i < N; i++) {
      const cur = elems[i];
      const prev = elems[i - 1];
      const a = Math.atan2(cur.y - prev.y, cur.x - prev.x);
      const d = segLinkDist(i);
      cur.x += (prev.x - cur.x + Math.cos(a) * d) * stepMix;
      cur.y += (prev.y - cur.y + Math.sin(a) * d) * stepMix;

      const dx = cur.x - prev.x;
      const dy = cur.y - prev.y;
      const dist = Math.hypot(dx, dy);
      if (dist > 0.0001) {
        const clamped = Math.max(d * 0.96, Math.min(dist, d * 1.07));
        if (Math.abs(dist - clamped) > 0.001) {
          cur.x = prev.x + (dx / dist) * clamped;
          cur.y = prev.y + (dy / dist) * clamped;
        }
      }
      cur.angle = Math.atan2(prev.y - cur.y, prev.x - cur.x);
    }
  }

  function prewarmSpine() {
    for (let w = 0; w < 28; w++) {
      const head = elems[0];
      const ax = (Math.cos(3 * frm) * rad * width) / height;
      const ay = (Math.sin(4 * frm) * rad * height) / width;
      head.x += (ax + pointer.x - head.x) / 10;
      head.y += (ay + pointer.y - head.y) / 10;
      stepIkChain(0.25);
      if (rad < radm) rad++;
      frm += 0.003;
    }
  }
  prewarmSpine();

  const MAX_FLAMES = 220;
  const MAX_SPARKS = 130;
  const BREATH_DURATION = 0.82;
  const flames = [];
  const sparks = [];
  const fireDust = [];
  for (let i = 0; i < 42; i++) {
    fireDust.push({
      x: Math.random() * width,
      y: Math.random() * height,
      radius: Math.random() * 1.2 + 0.3,
      alpha: Math.random() * 0.25 + 0.05,
      speed: Math.random() * 0.16 + 0.05
    });
  }

  function spawnFlameTongue(x, y, vx, vy, length, widthPx, decay, curlBias, isBreath) {
    if (flames.length >= MAX_FLAMES)
      flames.shift();
    flames.push({
      x,
      y,
      vx,
      vy,
      length,
      width: widthPx,
      life: 1.0,
      decay: decay || (0.030 + Math.random() * 0.022),
      phase: Math.random() * Math.PI * 2,
      freq: 9 + Math.random() * 8,
      curl: curlBias || ((Math.random() - 0.5) * 0.7),
      isBreath: Boolean(isBreath)
    });
  }

  function spawnDiamondSpark(x, y, vx, vy, size, decay) {
    if (sparks.length >= MAX_SPARKS)
      sparks.shift();
    sparks.push({
      x,
      y,
      vx,
      vy,
      size,
      life: 1.0,
      decay: decay || (0.022 + Math.random() * 0.018),
      spin: Math.random() * 0.3 - 0.15
    });
  }

  function computeMouthPose(s) {
    const head = elems[0];
    const neck = elems[1];
    const midX = (head.x + neck.x) * 0.5;
    const midY = (head.y + neck.y) * 0.5;
    const headAng = Math.atan2(head.y - neck.y, head.x - neck.x);
    const snoutX = midX + Math.cos(headAng) * 31 * s;
    const snoutY = midY + Math.sin(headAng) * 31 * s;

    const dx = breathTargetX - snoutX;
    const dy = breathTargetY - snoutY;
    const dist = Math.hypot(dx, dy);
    let streamAng = headAng;
    if (dist > 18 * s) {
      const rawAim = Math.atan2(dy, dx);
      let diff = Math.atan2(Math.sin(rawAim - headAng), Math.cos(rawAim - headAng));
      diff = Math.max(-0.52, Math.min(0.52, diff));
      const blend = Math.min(1, (dist - 18 * s) / (44 * s));
      streamAng = headAng + diff * blend;
    }
    return { snoutX, snoutY, headAng, streamAng };
  }

  function getBreathEnvelope() {
    if (breathTimer <= 0) return 0;
    const elapsedBreath = BREATH_DURATION - breathTimer;
    const attack = Math.min(1, elapsedBreath / 0.08);
    const release = Math.min(1, breathTimer / 0.28);
    return Math.sin(attack * Math.PI * 0.5) * Math.pow(release, 0.72);
  }

  function emitMouthBreathStep(snoutX, snoutY, streamAng, s, env, burstCount) {
    if (!config.embersEnabled) return;
    for (let b = 0; b < burstCount; b++) {
      const isCore = b === 0 && Math.random() < 0.72;
      const spread = isCore ? 0.14 : 0.34;
      const coneAng = streamAng + (Math.random() - 0.5) * spread;
      const spd = (isCore ? 10.5 + Math.random() * 5.2 : 6.8 + Math.random() * 5.6) * (0.75 + s * 0.22);
      const len = (isCore ? 56 + Math.random() * 28 : 42 + Math.random() * 34) * s * (0.65 + 0.45 * env);
      const wid = (isCore ? 11 + Math.random() * 5 : 15 + Math.random() * 9) * s * (0.65 + 0.45 * env);
      spawnFlameTongue(
        snoutX + Math.cos(coneAng) * 4 * s,
        snoutY + Math.sin(coneAng) * 4 * s,
        Math.cos(coneAng) * spd,
        Math.sin(coneAng) * spd,
        len,
        wid,
        isCore ? 0.038 + Math.random() * 0.014 : 0.026 + Math.random() * 0.014,
        (Math.random() - 0.5) * 1.15,
        true
      );
    }
    if (Math.random() < 0.78) {
      const sparkAng = streamAng + (Math.random() - 0.5) * 0.42;
      const spd = 7.5 + Math.random() * 7.5;
      spawnDiamondSpark(
        snoutX + Math.cos(sparkAng) * 6 * s,
        snoutY + Math.sin(sparkAng) * 6 * s,
        Math.cos(sparkAng) * spd,
        Math.sin(sparkAng) * spd,
        (1.8 + Math.random() * 2.2) * s,
        0.024 + Math.random() * 0.018
      );
    }
  }

  // Click: dragon surges gently toward cursor and breathes a majestic fire stream from its mouth
  function triggerFireBreath(x, y) {
    flareLevel = 1.0;
    chargeLevel = 1.0;
    rushBoost = 1.0;
    breathTimer = BREATH_DURATION;
    breathTargetX = x;
    breathTargetY = y;
    const s = renderScale();
    const { snoutX, snoutY, streamAng } = computeMouthPose(s);
    emitMouthBreathStep(snoutX, snoutY, streamAng, s, 0.9, 8);
  }

  window.addEventListener('pointerdown', (e) => {
    if (e.target.closest('#settingsPanel') || e.target.closest('#toggleSettingsBtn'))
      return;
    if (config.cursorReactive) {
      pointer.x = e.clientX;
      pointer.y = e.clientY;
      rad = 0;
    }
    hideHint();
    triggerFireBreath(e.clientX, e.clientY);
  });

  function drawMajesticBreathBeam(snoutX, snoutY, streamAng, s, time, env) {
    if (env <= 0.01 || !config.embersEnabled) return;
    const t = config.theme;
    const pulse = 0.92 + 0.08 * Math.sin(time * 28);
    const len = 215 * s * env * pulse;
    const alpha = Math.min(1, env * config.intensity);

    ctx.save();
    ctx.globalCompositeOperation = 'lighter';
    ctx.translate(snoutX, snoutY);
    ctx.rotate(streamAng);

    // Muzzle flash right at the open jaws
    const flashSz = 62 * s * (0.65 + 0.5 * env) * pulse;
    ctx.globalAlpha = Math.min(1, 0.92 * alpha);
    ctx.drawImage(solarSprite, 8 * s - flashSz * 0.5, -flashSz * 0.5, flashSz, flashSz);

    // Outer roaring crimson-orange billowing plume
    const outerGrad = ctx.createLinearGradient(-4 * s, 0, len, 0);
    outerGrad.addColorStop(0, t.flameHot);
    outerGrad.addColorStop(0.24, t.flameMid);
    outerGrad.addColorStop(0.66, t.flameDeep);
    outerGrad.addColorStop(1, t.flameFade);

    const w1 = Math.sin(time * 19) * 5.5 * s;
    const w2 = Math.cos(time * 14 + 1.1) * 7.5 * s;
    ctx.fillStyle = outerGrad;
    ctx.globalAlpha = alpha * 0.74;
    ctx.beginPath();
    ctx.moveTo(-4 * s, -4.5 * s);
    ctx.bezierCurveTo(len * 0.25, -18 * s + w1, len * 0.65, -34 * s - w2, len, w1 * 0.6);
    ctx.bezierCurveTo(len * 0.65, 34 * s - w2, len * 0.25, 18 * s + w1, -4 * s, 4.5 * s);
    ctx.closePath();
    ctx.fill();

    // Mid radiant tangerine-gold torrent
    const midLen = len * 0.78;
    const midGrad = ctx.createLinearGradient(-2 * s, 0, midLen, 0);
    midGrad.addColorStop(0, t.lavaCore);
    midGrad.addColorStop(0.30, t.lavaHot);
    midGrad.addColorStop(0.72, t.flameMid);
    midGrad.addColorStop(1, t.flameFade);

    const mw = Math.sin(time * 24 + 0.7) * 3.8 * s;
    ctx.fillStyle = midGrad;
    ctx.globalAlpha = alpha * 0.88;
    ctx.beginPath();
    ctx.moveTo(-2 * s, -3.2 * s);
    ctx.bezierCurveTo(midLen * 0.28, -12 * s - mw, midLen * 0.68, -18 * s + mw, midLen, -mw * 0.4);
    ctx.bezierCurveTo(midLen * 0.68, 18 * s + mw, midLen * 0.28, 12 * s - mw, -2 * s, 3.2 * s);
    ctx.closePath();
    ctx.fill();

    // Inner blinding white-gold lance core
    const coreLen = len * 0.48;
    const coreGrad = ctx.createLinearGradient(0, 0, coreLen, 0);
    coreGrad.addColorStop(0, t.lavaCore);
    coreGrad.addColorStop(0.45, t.lavaHot);
    coreGrad.addColorStop(1, t.flameFade);

    const cw = Math.cos(time * 31) * 2.2 * s;
    ctx.fillStyle = coreGrad;
    ctx.globalAlpha = alpha * 0.96;
    ctx.beginPath();
    ctx.moveTo(0, -2.0 * s);
    ctx.quadraticCurveTo(coreLen * 0.42, -7.2 * s + cw, coreLen, cw * 0.5);
    ctx.quadraticCurveTo(coreLen * 0.42, 7.2 * s + cw, 0, 2.0 * s);
    ctx.closePath();
    ctx.fill();

    ctx.restore();
    ctx.globalAlpha = 1;
  }

  function renderFlameTongues(dtScale, time) {
    const t = config.theme;
    ctx.save();
    ctx.globalCompositeOperation = 'lighter';

    for (let i = flames.length - 1; i >= 0; i--) {
      const f = flames[i];
      f.vy -= (f.isBreath ? 0.045 : 0.08) * dtScale;
      f.vx += Math.sin(time * f.freq + f.phase) * 0.08 * dtScale + f.curl * 0.04 * dtScale;
      const drag = f.isBreath ? 0.972 : 0.962;
      f.vx *= drag;
      f.vy *= drag;
      f.x += f.vx * dtScale;
      f.y += f.vy * dtScale;
      f.life -= f.decay * dtScale;
      if (f.life <= 0) {
        flames.splice(i, 1);
        continue;
      }

      const spd = Math.hypot(f.vx, f.vy);
      const dirAng = spd > 0.25 ? Math.atan2(f.vy, f.vx) : -Math.PI * 0.5;
      const age = 1.0 - f.life;
      const expand = f.isBreath ? (1.0 + age * 0.72) : 1.0;
      const len = f.length * (0.45 + 0.65 * f.life) * expand;
      const wid = f.width * Math.sin(f.life * Math.PI * 0.85) * expand;
      const wave1 = Math.sin(time * f.freq + f.phase) * wid * 0.55;
      const wave2 = Math.cos(time * f.freq * 0.72 + f.phase) * wid * 0.45;
      const alpha = Math.min(1, Math.pow(f.life, 0.72) * config.intensity);

      ctx.save();
      ctx.translate(f.x, f.y);
      ctx.rotate(dirAng);

      // Soft volumetric halo puff (eliminates hard leaf borders)
      const puffW = len * 1.15;
      const puffH = wid * 2.8;
      ctx.globalAlpha = alpha * (f.isBreath ? 0.34 : 0.24);
      ctx.drawImage(flamePuffSprite, -puffW * 0.15, -puffH * 0.5, puffW, puffH);

      // Outer billowing flame gradient (smooth fade to transparent tip)
      const outerGrad = ctx.createLinearGradient(-len * 0.18, 0, len, wave1 * 0.5);
      outerGrad.addColorStop(0, t.flameMid);
      outerGrad.addColorStop(0.55, t.flameDeep);
      outerGrad.addColorStop(1, t.flameFade);
      ctx.fillStyle = outerGrad;
      ctx.globalAlpha = alpha * 0.78;
      ctx.beginPath();
      ctx.moveTo(-len * 0.18, 0);
      ctx.bezierCurveTo(len * 0.08, -wid * 1.05 + wave2, len * 0.54, -wid * 0.62 + wave1, len, wave1 * 0.85);
      ctx.bezierCurveTo(len * 0.54, wid * 0.62 + wave1, len * 0.08, wid * 1.05 + wave2, -len * 0.18, 0);
      ctx.closePath();
      ctx.fill();

      // Inner luminous white-gold flame tongue
      if (f.life > 0.18) {
        const innerLen = len * 0.68;
        const innerGrad = ctx.createLinearGradient(-len * 0.06, 0, innerLen, wave1 * 0.3);
        innerGrad.addColorStop(0, t.lavaCore);
        innerGrad.addColorStop(0.42, t.flameHot);
        innerGrad.addColorStop(1, t.flameFade);
        ctx.fillStyle = innerGrad;
        ctx.globalAlpha = alpha * 0.92;
        ctx.beginPath();
        ctx.moveTo(-len * 0.06, 0);
        ctx.quadraticCurveTo(innerLen * 0.38, -wid * 0.44 + wave2 * 0.5, innerLen, wave1 * 0.45);
        ctx.quadraticCurveTo(innerLen * 0.38, wid * 0.44 + wave2 * 0.5, -len * 0.06, 0);
        ctx.closePath();
        ctx.fill();
      }

      ctx.restore();
    }

    ctx.restore();
    ctx.globalAlpha = 1;
  }

  function renderDiamondSparks(dtScale) {
    const t = config.theme;
    ctx.save();
    ctx.globalCompositeOperation = 'lighter';

    for (let i = sparks.length - 1; i >= 0; i--) {
      const sp = sparks[i];
      sp.vy -= 0.03 * dtScale;
      sp.vx *= 0.975;
      sp.vy *= 0.975;
      sp.x += sp.vx * dtScale;
      sp.y += sp.vy * dtScale;
      sp.life -= sp.decay * dtScale;
      if (sp.life <= 0) {
        sparks.splice(i, 1);
        continue;
      }

      const alpha = Math.min(1, sp.life * 0.95 * config.intensity);
      const glowSz = sp.size * (1.8 + sp.life * 1.8);
      ctx.globalAlpha = alpha * 0.55;
      ctx.drawImage(emberSprite, sp.x - glowSz * 0.5, sp.y - glowSz * 0.5, glowSz, glowSz);

      const rLong = sp.size * (0.45 + sp.life * 0.75);
      const rShort = rLong * 0.42;
      ctx.save();
      ctx.translate(sp.x, sp.y);
      ctx.rotate(sp.spin * (1 - sp.life) * 8);
      ctx.fillStyle = t.sparkGold;
      ctx.globalAlpha = alpha;
      ctx.beginPath();
      ctx.moveTo(0, -rLong);
      ctx.lineTo(rShort, 0);
      ctx.lineTo(0, rLong);
      ctx.lineTo(-rShort, 0);
      ctx.closePath();
      ctx.fill();

      ctx.fillStyle = t.lavaCore;
      ctx.globalAlpha = alpha * 0.9;
      ctx.beginPath();
      ctx.moveTo(0, -rLong * 0.55);
      ctx.lineTo(rShort * 0.55, 0);
      ctx.lineTo(0, rLong * 0.55);
      ctx.lineTo(-rShort * 0.55, 0);
      ctx.closePath();
      ctx.fill();
      ctx.restore();
    }

    ctx.restore();
    ctx.globalAlpha = 1;
  }

  function fillTaperedCurve(x0, y0, cx, cy, x1, y1, w0, w1) {
    const dx = x1 - x0;
    const dy = y1 - y0;
    const len = Math.hypot(dx, dy) || 1;
    const nx = -dy / len;
    const ny = dx / len;

    ctx.beginPath();
    ctx.moveTo(x0 + nx * w0, y0 + ny * w0);
    ctx.quadraticCurveTo(cx + nx * (w0 + w1) * 0.5, cy + ny * (w0 + w1) * 0.5, x1 + nx * w1, y1 + ny * w1);
    ctx.lineTo(x1 - nx * w1, y1 - ny * w1);
    ctx.quadraticCurveTo(cx - nx * (w0 + w1) * 0.5, cy - ny * (w0 + w1) * 0.5, x0 - nx * w0, y0 - ny * w0);
    ctx.closePath();
    ctx.fill();
  }

  function toWorld(ox, oy, cosA, sinA, side, lx, ly, s) {
    return {
      x: ox + (lx * cosA - ly * side * sinA) * s,
      y: oy + (lx * sinA + ly * side * cosA) * s
    };
  }

  // Short clawed volcanic obsidian dragon forelimbs & hindlimbs trailing fire wisps
  function drawClawedLimbs(segIndex, limbScale, phaseOffset, s, time) {
    const cur = elems[segIndex];
    const prev = elems[segIndex - 1];
    const ax = (prev.x + cur.x) * 0.5;
    const ay = (prev.y + cur.y) * 0.5;
    const fwdAngle = Math.atan2(prev.y - cur.y, prev.x - cur.x);
    const cosA = Math.cos(fwdAngle);
    const sinA = Math.sin(fwdAngle);
    const stride = Math.sin(time * 4.4 * config.speed + phaseOffset) * 7.5;
    const t = config.theme;

    for (const side of [-1, 1]) {
      const sideStride = stride * side;
      const shoulder = toWorld(ax, ay, cosA, sinA, side, 2 * limbScale, 8 * limbScale, s);
      const elbow = toWorld(ax, ay, cosA, sinA, side, (-8 + sideStride * 0.5) * limbScale, 20 * limbScale, s);
      const wrist = toWorld(ax, ay, cosA, sinA, side, (7 + sideStride) * limbScale, 27 * limbScale, s);

      // Upper & lower armored obsidian limb segments + molten seam highlight
      ctx.fillStyle = t.obsidianMid;
      ctx.strokeStyle = t.crustEdge;
      ctx.lineWidth = 0.85 * s;
      ctx.globalAlpha = Math.min(1, config.intensity);
      fillTaperedCurve(shoulder.x, shoulder.y, (shoulder.x + elbow.x) * 0.5, (shoulder.y + elbow.y) * 0.5, elbow.x, elbow.y, 4.2 * limbScale * s, 2.8 * limbScale * s);
      fillTaperedCurve(elbow.x, elbow.y, (elbow.x + wrist.x) * 0.5, (elbow.y + wrist.y) * 0.5, wrist.x, wrist.y, 3.0 * limbScale * s, 2.1 * limbScale * s);

      ctx.beginPath();
      ctx.moveTo(shoulder.x, shoulder.y);
      ctx.lineTo(elbow.x, elbow.y);
      ctx.lineTo(wrist.x, wrist.y);
      ctx.stroke();

      // Elbow flame-spur wisp
      const spur = toWorld(ax, ay, cosA, sinA, side, (-18 + sideStride * 0.4) * limbScale, 25 * limbScale, s);
      ctx.fillStyle = t.ribbonMid;
      fillTaperedCurve(elbow.x, elbow.y, (elbow.x + spur.x) * 0.5, (elbow.y + spur.y) * 0.5, spur.x, spur.y, 1.8 * limbScale * s, 0.3 * s);

      // 3 hooked obsidian talons with glowing molten-gold claw tips
      for (let c = -1; c <= 1; c++) {
        const clawAng = fwdAngle + side * (0.45 + c * 0.32);
        const clawLen = (11.5 - Math.abs(c) * 2.2) * limbScale * s;
        const tipX = wrist.x + Math.cos(clawAng) * clawLen;
        const tipY = wrist.y + Math.sin(clawAng) * clawLen;
        const cGrad = ctx.createLinearGradient(wrist.x, wrist.y, tipX, tipY);
        cGrad.addColorStop(0, t.obsidianLight);
        cGrad.addColorStop(0.55, t.crustEdge);
        cGrad.addColorStop(1, t.lavaHot);
        ctx.fillStyle = cGrad;
        fillTaperedCurve(
          wrist.x,
          wrist.y,
          (wrist.x + tipX) * 0.5 + Math.cos(clawAng - side * 0.3) * 2 * s,
          (wrist.y + tipY) * 0.5 + Math.sin(clawAng - side * 0.3) * 2 * s,
          tipX,
          tipY,
          1.45 * limbScale * s,
          0.2 * s
        );
      }

      if (config.embersEnabled && Math.random() < (0.035 + velLevel * 0.05 + flareLevel * 0.12)) {
        spawnFlameTongue(
          elbow.x,
          elbow.y,
          -cosA * 1.4 + (Math.random() - 0.5) * 0.7,
          -sinA * 1.4 - 0.5,
          (14 + Math.random() * 10) * s,
          (5 + Math.random() * 3) * s,
          0.045,
          side * 0.4
        );
      }
    }
    ctx.globalAlpha = 1;
  }

  // Flowing lateral fire-mane ribbons hugging the wyrm's curve without cutting across bends
  function drawFlameRibbonStreamers(s, time) {
    const t = config.theme;
    const anchors = [
      { idx: 5, len: 50, spread: 20, width: 4.0, phase: 0.0 },
      { idx: 13, len: 56, spread: 24, width: 4.2, phase: 1.4 },
      { idx: 22, len: 44, spread: 16, width: 3.4, phase: 2.6 }
    ];

    for (const cfg of anchors) {
      const cur = elems[cfg.idx];
      const prev = elems[cfg.idx - 1];
      const next = elems[Math.min(N - 1, cfg.idx + 2)];
      const ax = (prev.x + cur.x) * 0.5;
      const ay = (prev.y + cur.y) * 0.5;
      const fwdAngle = Math.atan2(prev.y - cur.y, prev.x - cur.x);
      const backAngle = Math.atan2(cur.y - next.y, cur.x - next.x);
      let turnDiff = backAngle - fwdAngle;
      while (turnDiff > Math.PI) turnDiff -= Math.PI * 2;
      while (turnDiff < -Math.PI) turnDiff += Math.PI * 2;
      const lag = Math.max(-0.42, Math.min(0.42, turnDiff));

      const cosA = Math.cos(fwdAngle);
      const sinA = Math.sin(fwdAngle);
      const wave = Math.sin(time * 4.8 * config.speed + cfg.phase);
      const flare = 1.0 + flareLevel * 0.35 + velLevel * 0.18;

      for (const side of [-1, 1]) {
        const root = toWorld(ax, ay, cosA, sinA, side, 2, 7.2, s);
        const lagOffset = lag * side * 12;
        const c1 = toWorld(ax, ay, cosA, sinA, side, -cfg.len * 0.32, (cfg.spread * 0.85 + wave * 4 + lagOffset * 0.4) * flare, s);
        const c2 = toWorld(ax, ay, cosA, sinA, side, -cfg.len * 0.72, (cfg.spread * 0.52 - wave * 5 + lagOffset * 0.8) * flare, s);
        const tip = toWorld(ax, ay, cosA, sinA, side, -cfg.len * flare, (cfg.spread * 0.92 + wave * 7 + lagOffset) * flare, s);

        const grad = ctx.createLinearGradient(root.x, root.y, tip.x, tip.y);
        grad.addColorStop(0, t.ribbonMid);
        grad.addColorStop(0.45, t.ribbonTip);
        grad.addColorStop(0.78, t.ribbonBase);
        grad.addColorStop(1, 'rgba(185, 28, 28, 0.04)');

        const nx = -sinA * side;
        const ny = cosA * side;
        const bw = cfg.width * s;
        ctx.fillStyle = grad;
        ctx.globalAlpha = Math.min(1, 0.88 * config.intensity);
        ctx.beginPath();
        ctx.moveTo(root.x + nx * bw * 0.5, root.y + ny * bw * 0.5);
        ctx.bezierCurveTo(
          c1.x + nx * bw * 0.42, c1.y + ny * bw * 0.42,
          c2.x + nx * bw * 0.20, c2.y + ny * bw * 0.20,
          tip.x, tip.y
        );
        ctx.bezierCurveTo(
          c2.x - nx * bw * 0.16, c2.y - ny * bw * 0.16,
          c1.x - nx * bw * 0.34, c1.y - ny * bw * 0.34,
          root.x - nx * bw * 0.5, root.y - ny * bw * 0.5
        );
        ctx.closePath();
        ctx.fill();

        if (config.embersEnabled && Math.random() < (0.055 + velLevel * 0.08 + flareLevel * 0.14)) {
          spawnDiamondSpark(
            tip.x,
            tip.y,
            -cosA * (1.2 + velLevel * 1.4) + (Math.random() - 0.5) * 0.8,
            -sinA * (1.2 + velLevel * 1.4) - 0.4,
            (1.7 + Math.random() * 1.7) * s,
            0.026 + Math.random() * 0.018
          );
        }
      }
    }
    ctx.globalAlpha = 1;
  }

  // Multi-tiered volcanic obsidian scales with glowing molten magma cracks & dorsal flame mane
  function drawObsidianMagmaBody(s, time) {
    const intensity = config.intensity;
    const t = config.theme;

    ctx.save();
    ctx.globalCompositeOperation = 'lighter';
    for (let k = 4; k < N - 2; k += 5) {
      const seg = elems[k];
      const sz = 92 * s * (1.0 - (k / N) * 0.45);
      ctx.globalAlpha = Math.min(1, 0.44 * intensity);
      ctx.drawImage(bodyAuraSprite, seg.x - sz * 0.5, seg.y - sz * 0.5, sz, sz);
    }
    ctx.restore();

    for (let i = N - 1; i >= 2; i--) {
      const cur = elems[i];
      const prev = elems[i - 1];
      const midX = (prev.x + cur.x) * 0.5;
      const midY = (prev.y + cur.y) * 0.5;
      const fwdAngle = Math.atan2(prev.y - cur.y, prev.x - cur.x);
      const u = i / (N - 1);
      const hw = bodyHalfWidth(u) * s;
      const len = segLinkDist(i) * 1.18;
      const magmaPulse = 0.72 + 0.25 * Math.sin(time * 5.2 - i * 0.42) + velLevel * 0.18 + flareLevel * 0.28;

      ctx.save();
      ctx.translate(midX, midY);
      ctx.rotate(fwdAngle);

      // Glowing molten lava under-core beneath the cracked obsidian scales
      ctx.fillStyle = t.crustEdge;
      ctx.globalAlpha = Math.min(1, magmaPulse * intensity);
      ctx.beginPath();
      ctx.moveTo(len * 0.62, 0);
      ctx.quadraticCurveTo(len * 0.14, -hw * 1.05, -len * 0.54, -hw * 0.68);
      ctx.lineTo(-len * 0.34, 0);
      ctx.lineTo(-len * 0.54, hw * 0.68);
      ctx.quadraticCurveTo(len * 0.14, hw * 1.05, len * 0.62, 0);
      ctx.closePath();
      ctx.fill();

      // Tier 1: Outer jagged dark volcanic obsidian side plates + magma rim cracks
      for (const sy of [-1, 1]) {
        const pGrad = ctx.createLinearGradient(len * 0.46, sy * hw, -len * 0.48, 0);
        pGrad.addColorStop(0, t.obsidianLight);
        pGrad.addColorStop(0.45, t.obsidianMid);
        pGrad.addColorStop(1, t.obsidianDeep);
        ctx.fillStyle = pGrad;
        ctx.globalAlpha = Math.min(1, intensity);
        ctx.beginPath();
        ctx.moveTo(len * 0.46, sy * hw * 0.14);
        ctx.quadraticCurveTo(len * 0.14, sy * hw * 0.98, -len * 0.48, sy * hw * 0.68);
        ctx.quadraticCurveTo(-len * 0.20, sy * hw * 0.26, -len * 0.12, 0);
        ctx.closePath();
        ctx.fill();

        // Glowing hot magma crust rim along the scale bevel
        ctx.strokeStyle = t.lavaGlow;
        ctx.lineWidth = Math.max(0.75, 0.95 * s);
        ctx.globalAlpha = Math.min(1, magmaPulse * 0.85 * intensity);
        ctx.beginPath();
        ctx.moveTo(len * 0.42, sy * hw * 0.18);
        ctx.quadraticCurveTo(len * 0.12, sy * hw * 0.92, -len * 0.44, sy * hw * 0.66);
        ctx.stroke();

        // Branching glowing magma fissure crack etched across each obsidian plate
        if (i < N - 6) {
          ctx.strokeStyle = t.lavaHot;
          ctx.lineWidth = Math.max(0.55, 0.65 * s);
          ctx.globalAlpha = Math.min(1, magmaPulse * 0.72 * intensity);
          ctx.beginPath();
          ctx.moveTo(len * 0.08, sy * hw * 0.28);
          ctx.lineTo(-len * 0.08, sy * hw * 0.56);
          ctx.lineTo(-len * 0.24, sy * hw * 0.48);
          ctx.stroke();
        }
      }

      // Tier 2: Center interlocking dorsal obsidian ridge scale + molten core vein
      const cGrad = ctx.createLinearGradient(len * 0.58, 0, -len * 0.32, 0);
      cGrad.addColorStop(0, t.obsidianLight);
      cGrad.addColorStop(0.5, t.obsidianMid);
      cGrad.addColorStop(1, t.obsidianDeep);
      ctx.fillStyle = cGrad;
      ctx.globalAlpha = Math.min(1, intensity);
      ctx.beginPath();
      ctx.moveTo(len * 0.58, 0);
      ctx.quadraticCurveTo(len * 0.12, -hw * 0.44, -len * 0.32, 0);
      ctx.quadraticCurveTo(len * 0.12, hw * 0.44, len * 0.58, 0);
      ctx.closePath();
      ctx.fill();

      ctx.strokeStyle = t.crustEdge;
      ctx.lineWidth = Math.max(0.7, 0.85 * s);
      ctx.globalAlpha = Math.min(1, magmaPulse * 0.85 * intensity);
      ctx.stroke();

      // White-gold molten dorsal spine seam
      ctx.strokeStyle = t.lavaHot;
      ctx.lineWidth = Math.max(0.65, 0.85 * s);
      ctx.globalAlpha = Math.min(1, magmaPulse * 0.90 * intensity);
      ctx.beginPath();
      ctx.moveTo(len * 0.45, 0);
      ctx.lineTo(-len * 0.16, 0);
      ctx.stroke();

      // Swept fiery mane spikes along neck & upper back
      if (i >= 2 && i <= 16 && i % 2 === 0) {
        for (const sy of [-1, 1]) {
          const mGrad = ctx.createLinearGradient(0, sy * hw * 0.8, -len * 1.1, sy * hw * 1.6);
          mGrad.addColorStop(0, t.obsidianMid);
          mGrad.addColorStop(0.45, t.crustEdge);
          mGrad.addColorStop(1, t.lavaHot);
          ctx.fillStyle = mGrad;
          ctx.globalAlpha = Math.min(1, 0.92 * intensity);
          ctx.beginPath();
          ctx.moveTo(len * 0.18, sy * hw * 0.84);
          ctx.quadraticCurveTo(-len * 0.35, sy * hw * 1.72, -len * 1.05, sy * hw * 1.38);
          ctx.quadraticCurveTo(-len * 0.42, sy * hw * 1.14, -len * 0.14, sy * hw * 0.72);
          ctx.closePath();
          ctx.fill();
        }
      }

      ctx.restore();
    }
    ctx.globalAlpha = 1;
  }

  function drawMagmaFurnaceHeart(s, time) {
    const front = elems[7];
    const back = elems[10];
    const midX = (front.x + back.x) * 0.5;
    const midY = (front.y + back.y) * 0.5;
    const fwdAngle = Math.atan2(front.y - back.y, front.x - back.x);
    const t = config.theme;
    const pulse = 1.0 + 0.10 * Math.sin(time * 5.2) + velLevel * 0.24 + flareLevel * 0.36 + chargeLevel * 0.10;

    ctx.save();
    ctx.translate(midX, midY);
    ctx.rotate(fwdAngle);
    ctx.scale(s, s);

    ctx.save();
    ctx.globalCompositeOperation = 'lighter';
    const auraSz = 66 * pulse;
    ctx.globalAlpha = Math.min(1, (0.82 + velLevel * 0.14 + flareLevel * 0.15) * config.intensity);
    ctx.drawImage(solarSprite, -auraSz * 0.5, -auraSz * 0.5, auraSz, auraSz);

    for (const sy of [-1, 1]) {
      const flick = Math.sin(time * 9.0 + sy) * 2.2;
      ctx.fillStyle = t.flameMid;
      ctx.globalAlpha = Math.min(1, (0.74 + flareLevel * 0.24) * config.intensity);
      ctx.beginPath();
      ctx.moveTo(10 * pulse, sy * 2.5);
      ctx.quadraticCurveTo(-2 * pulse, sy * (15 + flick) * pulse, -22 * pulse, sy * (11 + flick * 0.6) * pulse);
      ctx.quadraticCurveTo(-10 * pulse, sy * 6.5 * pulse, -8 * pulse, sy * 1.5);
      ctx.closePath();
      ctx.fill();
    }
    ctx.restore();

    ctx.restore();
    ctx.globalAlpha = 1;
  }

  function drawFlameTailPlume(s, time) {
    const tail = elems[N - 1];
    const prev = elems[N - 2];
    const rootX = (prev.x + tail.x) * 0.5;
    const rootY = (prev.y + tail.y) * 0.5;
    const fwdAngle = Math.atan2(prev.y - tail.y, prev.x - tail.x);
    const cosA = Math.cos(fwdAngle);
    const sinA = Math.sin(fwdAngle);
    const wag = Math.sin(time * 6.5 * config.speed) * 5.0;
    const bloom = 1.0 + 0.12 * Math.sin(time * 7.2) + flareLevel * 0.26 + velLevel * 0.14;
    const t = config.theme;

    const plumes = [
      [(-42 - flareLevel * 10) * bloom, wag, -16 * bloom, -14 * bloom, -24 * bloom, 10 * bloom, 5.4 * bloom],
      [(-32 - flareLevel * 7) * bloom, (-11 + wag * 0.6) * bloom, -11 * bloom, -15 * bloom, -19 * bloom, -3 * bloom, 3.8 * bloom],
      [(-30 - flareLevel * 7) * bloom, (11 + wag * 0.6) * bloom, -11 * bloom, 3 * bloom, -19 * bloom, 15 * bloom, 3.8 * bloom]
    ];

    for (const [tx, ty, c1x, c1y, c2x, c2y, bw] of plumes) {
      const tip = toWorld(rootX, rootY, cosA, sinA, 1, tx, ty, s);
      const c1 = toWorld(rootX, rootY, cosA, sinA, 1, c1x, c1y, s);
      const c2 = toWorld(rootX, rootY, cosA, sinA, 1, c2x, c2y, s);
      const dx = tip.x - rootX;
      const dy = tip.y - rootY;
      const len = Math.hypot(dx, dy) || 1;
      const nx = -dy / len;
      const ny = dx / len;

      const grad = ctx.createLinearGradient(rootX, rootY, tip.x, tip.y);
      grad.addColorStop(0, t.obsidianLight);
      grad.addColorStop(0.28, t.crustEdge);
      grad.addColorStop(0.68, t.lavaHot);
      grad.addColorStop(1, t.lavaCore);

      ctx.fillStyle = grad;
      ctx.globalAlpha = Math.min(1, config.intensity);
      ctx.beginPath();
      ctx.moveTo(rootX + nx * bw * s, rootY + ny * bw * s);
      ctx.quadraticCurveTo(c1.x, c1.y, tip.x, tip.y);
      ctx.quadraticCurveTo(c2.x, c2.y, rootX - nx * bw * s, rootY - ny * bw * s);
      ctx.closePath();
      ctx.fill();
      ctx.strokeStyle = t.obsidianDeep;
      ctx.lineWidth = 0.85 * s;
      ctx.stroke();
    }

    if (config.embersEnabled) {
      if (Math.random() < (0.18 + velLevel * 0.16 + flareLevel * 0.28)) {
        spawnFlameTongue(
          tail.x,
          tail.y,
          -cosA * (2.0 + Math.random() * 2.2),
          -sinA * (2.0 + Math.random() * 2.2) - 0.5,
          (22 + Math.random() * 16) * s,
          (8 + Math.random() * 5) * s,
          0.038,
          (Math.random() - 0.5) * 0.8
        );
      }
      if (Math.random() < (0.20 + velLevel * 0.20 + flareLevel * 0.25)) {
        spawnDiamondSpark(
          tail.x - cosA * 18 * s,
          tail.y - sinA * 18 * s,
          -cosA * (1.4 + velLevel * 1.6) + (Math.random() - 0.5) * 1.0,
          -sinA * (1.4 + velLevel * 1.6) - 0.4,
          (2.0 + Math.random() * 2.2) * s,
          0.024 + Math.random() * 0.018
        );
      }
    }
    ctx.globalAlpha = 1;
  }

  // Intricate multi-layered Obsidian & Magma head with whiskers, antlers, fangs & fiery mane
  function drawMagmaDragonHead(s, time) {
    const head = elems[0];
    const neck = elems[1];
    const midX = (head.x + neck.x) * 0.5;
    const midY = (head.y + neck.y) * 0.5;
    const fwdAngle = Math.atan2(head.y - neck.y, head.x - neck.x);
    const t = config.theme;
    const whiskerWave = Math.sin(time * 5.2 * config.speed);

    ctx.save();
    ctx.translate(midX, midY);
    ctx.rotate(fwdAngle);
    ctx.scale(s, s);

    // 1. Long flowing golden-ember dragon whiskers from snout tips
    ctx.strokeStyle = t.lavaHot;
    ctx.lineWidth = 1.25;
    ctx.lineCap = 'round';
    ctx.globalAlpha = Math.min(1, 0.90 * config.intensity);
    for (const sy of [-1, 1]) {
      ctx.beginPath();
      ctx.moveTo(28, sy * 3.2);
      ctx.bezierCurveTo(
        18, sy * (16 + whiskerWave * 3.8),
        -4, sy * (24 - whiskerWave * 4.2),
        -28, sy * (18 + whiskerWave * 5.2)
      );
      ctx.stroke();
    }

    // 2. Multi-pronged blazing crown antlers + fiery mane tufts
    ctx.globalAlpha = Math.min(1, config.intensity);
    for (const sy of [-1, 1]) {
      // Main swept crown antler (obsidian base -> glowing molten tip)
      ctx.fillStyle = hornGrad;
      ctx.strokeStyle = t.obsidianDeep;
      ctx.lineWidth = 0.85;
      ctx.beginPath();
      ctx.moveTo(2, sy * 5.4);
      ctx.quadraticCurveTo(-13, sy * 17.5, -39, sy * 12.2);
      ctx.quadraticCurveTo(-21, sy * 11.2, -7, sy * 3.4);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();

      // Upper antler branch
      ctx.beginPath();
      ctx.moveTo(-4, sy * 8.4);
      ctx.quadraticCurveTo(-16, sy * 19.0, -28, sy * 19.2);
      ctx.quadraticCurveTo(-18, sy * 14.5, -10, sy * 8.0);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();

      // Fiery cheek-mane flame tufts
      ctx.fillStyle = t.crustEdge;
      ctx.beginPath();
      ctx.moveTo(9, sy * 7.2);
      ctx.quadraticCurveTo(-3, sy * 15.2, -18, sy * 14.2);
      ctx.quadraticCurveTo(-7, sy * 10.4, 2, sy * 5.0);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();

      // Sharp glowing molten fangs projecting subtly along upper snout jaw
      ctx.fillStyle = t.lavaHot;
      ctx.beginPath();
      ctx.moveTo(23, sy * 4.4);
      ctx.lineTo(21, sy * 6.8);
      ctx.lineTo(18.5, sy * 4.5);
      ctx.closePath();
      ctx.fill();
    }

    // 3. Molten magma under-glow beneath skull armor cracks
    ctx.fillStyle = t.crustEdge;
    ctx.beginPath();
    ctx.moveTo(34, 0);
    ctx.lineTo(29, -3.8);
    ctx.lineTo(20, -5.6);
    ctx.lineTo(14, -4.8);
    ctx.lineTo(7, -10.8);
    ctx.lineTo(-4, -9.8);
    ctx.lineTo(-12, -5.6);
    ctx.lineTo(-6, 0);
    ctx.lineTo(-12, 5.6);
    ctx.lineTo(-4, 9.8);
    ctx.lineTo(7, 10.8);
    ctx.lineTo(14, 4.8);
    ctx.lineTo(20, 5.6);
    ctx.lineTo(29, 3.8);
    ctx.closePath();
    ctx.fill();

    // 4. Cracked volcanic obsidian skull & brow plates
    for (const sy of [-1, 1]) {
      const sGrad = ctx.createLinearGradient(33, sy * 9, -10, 0);
      sGrad.addColorStop(0, t.obsidianLight);
      sGrad.addColorStop(0.55, t.obsidianMid);
      sGrad.addColorStop(1, t.obsidianDeep);
      ctx.fillStyle = sGrad;
      ctx.beginPath();
      ctx.moveTo(33, 0);
      ctx.lineTo(28, sy * 3.3);
      ctx.lineTo(19.5, sy * 5.0);
      ctx.lineTo(14, sy * 4.2);
      ctx.lineTo(7, sy * 9.8);
      ctx.lineTo(-3.5, sy * 9.0);
      ctx.lineTo(-10, sy * 4.8);
      ctx.lineTo(-4.5, 0);
      ctx.closePath();
      ctx.fill();

      ctx.strokeStyle = t.lavaGlow;
      ctx.lineWidth = 0.85;
      ctx.stroke();

      // Secondary brow ridge plate & glowing magma fissure across cheek
      ctx.fillStyle = t.obsidianMid;
      ctx.beginPath();
      ctx.moveTo(14, sy * 3.4);
      ctx.lineTo(8, sy * 8.6);
      ctx.lineTo(0, sy * 7.8);
      ctx.lineTo(4, sy * 3.2);
      ctx.closePath();
      ctx.fill();
      ctx.strokeStyle = t.crustEdge;
      ctx.lineWidth = 0.65;
      ctx.stroke();

      ctx.strokeStyle = t.lavaHot;
      ctx.lineWidth = 0.6;
      ctx.beginPath();
      ctx.moveTo(22, sy * 2.0);
      ctx.lineTo(16, sy * 3.4);
      ctx.lineTo(11, sy * 2.4);
      ctx.stroke();
    }

    // 5. Stepped obsidian snout bridge + glowing magma crown fissure
    ctx.fillStyle = t.obsidianMid;
    ctx.strokeStyle = t.lavaGlow;
    ctx.lineWidth = 0.8;
    ctx.beginPath();
    ctx.moveTo(32.5, 0);
    ctx.lineTo(26, -2.2);
    ctx.lineTo(16, -2.8);
    ctx.lineTo(5, -4.4);
    ctx.lineTo(-4, 0);
    ctx.lineTo(5, 4.4);
    ctx.lineTo(16, 2.8);
    ctx.lineTo(26, 2.2);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();

    // Glowing molten forehead diamond crest & smoking nostril vents
    ctx.fillStyle = t.lavaHot;
    ctx.beginPath();
    ctx.moveTo(10.5, 0);
    ctx.lineTo(4, -2.1);
    ctx.lineTo(-2, 0);
    ctx.lineTo(4, 2.1);
    ctx.closePath();
    ctx.fill();

    ctx.fillStyle = t.crustEdge;
    for (const ny of [-1.8, 1.8]) {
      ctx.beginPath();
      ctx.ellipse(27, ny, 1.25, 0.42, ny < 0 ? 0.25 : -0.25, 0, Math.PI * 2);
      ctx.fill();
    }

    // 6. Fierce blazing white-gold eyes
    const eyeGlowSize = 12.0;
    ctx.drawImage(eyeSprite, 8.2 - eyeGlowSize * 0.5, -6.0 - eyeGlowSize * 0.5, eyeGlowSize, eyeGlowSize);
    ctx.drawImage(eyeSprite, 8.2 - eyeGlowSize * 0.5, 6.0 - eyeGlowSize * 0.5, eyeGlowSize, eyeGlowSize);

    for (const ey of [-6.0, 6.0]) {
      ctx.save();
      ctx.translate(8.2, ey);
      ctx.rotate(ey < 0 ? -0.44 : 0.44);
      ctx.fillStyle = t.lavaHot;
      ctx.beginPath();
      ctx.ellipse(0, 0, 3.2, 1.08, 0, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = t.lavaCore;
      ctx.beginPath();
      ctx.ellipse(0.3, 0, 1.6, 0.52, 0, 0, Math.PI * 2);
      ctx.fill();
      ctx.restore();
    }

    ctx.restore();
    ctx.globalAlpha = 1;
  }

  let lastTime = performance.now();
  let elapsed = 0;

  function animate(now) {
    requestAnimationFrame(animate);
    const dt = Math.max(0.001, Math.min((now - lastTime) / 1000, 0.05));
    const dtScale = Math.max(0.01, Math.min((now - lastTime) / 16.6667, 2.5));
    lastTime = now;
    elapsed += dt;

    chargeLevel = Math.max(0, chargeLevel - dt * 0.75);
    flareLevel = Math.max(0, flareLevel - dt * 1.25);
    rushBoost = Math.max(0, rushBoost - dt * 1.85);
    breathTimer = Math.max(0, breathTimer - dt);

    ctx.fillStyle = '#000000';
    ctx.fillRect(0, 0, width, height);

    if (config.embersEnabled) {
      ctx.fillStyle = config.theme.sparkGold;
      for (let i = 0; i < fireDust.length; i++) {
        const d = fireDust[i];
        d.y -= d.speed * dtScale;
        if (d.y < -5) {
          d.y = height + 5;
          d.x = Math.random() * width;
        }
        ctx.globalAlpha = d.alpha;
        ctx.beginPath();
        ctx.arc(d.x, d.y, d.radius, 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.globalAlpha = 1;
    }

    const head = elems[0];
    if (!config.cursorReactive) {
      rad = radm;
      pointer.x += (width * 0.5 - pointer.x) * 0.05;
      pointer.y += (height * 0.5 - pointer.y) * 0.05;
    }

    const moveSpeed = config.speed * 0.325;
    const ax = (Math.cos(3 * frm) * rad * width) / height;
    const ay = (Math.sin(4 * frm) * rad * height) / width;
    const followGain = Math.min(0.62, (0.1 + rushBoost * 0.24) * moveSpeed * dtScale);
    head.x += (ax + pointer.x - head.x) * followGain;
    head.y += (ay + pointer.y - head.y) * followGain;

    const stepMix = Math.min(0.75, (0.25 + rushBoost * 0.26) * dtScale);
    stepIkChain(stepMix);

    const instSpeed = Math.hypot(head.x - prevHeadX, head.y - prevHeadY) / Math.max(0.25, dtScale);
    prevHeadX = head.x;
    prevHeadY = head.y;
    const targetVel = Math.min(1, instSpeed / 12.0);
    velLevel += (targetVel - velLevel) * Math.min(1, dt * 6.0);

    if (rad < radm) rad += dtScale;
    frm += 0.003 * moveSpeed * dtScale;
    if (rad > 60) {
      pointer.x += (width * 0.5 - pointer.x) * 0.05;
      pointer.y += (height * 0.5 - pointer.y) * 0.05;
    }

    const s = renderScale();
    const breathEnv = getBreathEnvelope();
    const mouthPose = computeMouthPose(s);

    // Roaring Fire Breath stream from mouth toward clicked point
    if (breathTimer > 0 && config.embersEnabled) {
      emitMouthBreathStep(mouthPose.snoutX, mouthPose.snoutY, mouthPose.streamAng, s, breathEnv, 3);
    }

    // Subtle living fire tongues & diamond embers along the obsidian wyrm
    if (config.embersEnabled) {
      if (Math.random() < (0.24 + velLevel * 0.18)) {
        const segIdx = Math.floor(Math.random() * (N - 4)) + 2;
        const seg = elems[segIdx];
        const prev = elems[segIdx - 1];
        const backAng = Math.atan2(seg.y - prev.y, seg.x - prev.x);
        spawnFlameTongue(
          seg.x + (Math.random() - 0.5) * 14 * s,
          seg.y + (Math.random() - 0.5) * 14 * s,
          Math.cos(backAng) * (1.2 + Math.random() * 1.4),
          Math.sin(backAng) * (1.2 + Math.random() * 1.4) - 0.6,
          (18 + Math.random() * 14) * s,
          (6.5 + Math.random() * 4.5) * s,
          0.038 + Math.random() * 0.02,
          (Math.random() - 0.5) * 0.7,
          false
        );
      }

      if (Math.random() < (0.18 + velLevel * 0.14)) {
        const seg = elems[Math.floor(Math.random() * (N - 2)) + 1];
        const ang = Math.random() * Math.PI * 2;
        const spd = 0.6 + Math.random() * 1.4;
        spawnDiamondSpark(
          seg.x + (Math.random() - 0.5) * 24 * s,
          seg.y + (Math.random() - 0.5) * 24 * s,
          Math.cos(ang) * spd,
          Math.sin(ang) * spd - 0.4,
          (2.0 + Math.random() * 2.0) * s,
          0.022 + Math.random() * 0.018
        );
      }
    }

    drawFlameRibbonStreamers(s, elapsed);
    drawClawedLimbs(19, 0.78, 1.4, s, elapsed);
    drawClawedLimbs(9, 1.0, 0.0, s, elapsed);
    drawObsidianMagmaBody(s, elapsed);
    drawMagmaFurnaceHeart(s, elapsed);
    drawFlameTailPlume(s, elapsed);
    drawMagmaDragonHead(s, elapsed);
    drawMajesticBreathBeam(mouthPose.snoutX, mouthPose.snoutY, mouthPose.streamAng, s, elapsed, breathEnv);

    renderFlameTongues(dtScale, elapsed);
    renderDiamondSparks(dtScale);
  }

  requestAnimationFrame(animate);

  const toggleSettingsBtn = document.getElementById('toggleSettingsBtn');
  const settingsPanel = document.getElementById('settingsPanel');
  const speedSlider = document.getElementById('speedSlider');
  const speedValue = document.getElementById('speedValue');
  const sizeSlider = document.getElementById('sizeSlider');
  const sizeValue = document.getElementById('sizeValue');
  const toggleEmbersBtn = document.getElementById('toggleEmbersBtn');
  const themeBtns = document.querySelectorAll('.theme-btn');
  let panelOpen = false;

  toggleSettingsBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    panelOpen = !panelOpen;
    settingsPanel.classList.toggle('open', panelOpen);
  });

  settingsPanel.addEventListener('pointerdown', (e) => e.stopPropagation());

  themeBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const selected = btn.getAttribute('data-theme');
      if (THEMES[selected]) {
        config.theme = THEMES[selected];
        rebuildThemeAssets();
      }
      themeBtns.forEach((b) => b.classList.remove('active'));
      btn.classList.add('active');
    });
  });

  speedSlider.addEventListener('input', (e) => {
    config.speed = parseFloat(e.target.value);
    speedValue.textContent = config.speed.toFixed(1) + 'x';
  });

  sizeSlider.addEventListener('input', (e) => {
    config.scale = parseFloat(e.target.value);
    sizeValue.textContent = config.scale.toFixed(2) + 'x';
  });

  toggleEmbersBtn.addEventListener('click', () => {
    config.embersEnabled = !config.embersEnabled;
    toggleEmbersBtn.classList.toggle('on', config.embersEnabled);
  });

  window.__pwInteractive = (speed, intensity, cursorReactive) => {
    if (typeof speed === 'number' && !Number.isNaN(speed)) {
      config.speed = Math.max(0.4, Math.min(2.2, speed));
      speedSlider.value = String(config.speed);
      speedValue.textContent = config.speed.toFixed(1) + 'x';
    }
    if (typeof intensity === 'number' && !Number.isNaN(intensity))
      config.intensity = Math.max(0.2, Math.min(2.0, intensity));
    if (typeof cursorReactive === 'boolean')
      config.cursorReactive = cursorReactive;
  };
})();

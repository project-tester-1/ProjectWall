(() => {
  'use strict';

  const canvas = document.getElementById('dragonCanvas');
  const ctx = canvas.getContext('2d', { alpha: false });

  const THEMES = {
    storm: {
      armorDeep: '#09152e',
      armorMid: '#18346c',
      armorBright: '#2957a8',
      bevel: '#67a6ff',
      bevelBright: '#a5ccff',
      plasmaCore: '#ffffff',
      plasmaBright: '#f0abfc',
      plasmaMid: '#a855f7',
      plasmaDeep: '#5b21b6',
      membraneInner: 'rgba(192, 118, 255, 0.88)',
      membraneViolet: 'rgba(139, 92, 246, 0.78)',
      membraneBlue: 'rgba(59, 130, 246, 0.72)',
      membraneOuter: 'rgba(30, 64, 175, 0.62)',
      wingVein: 'rgba(243, 212, 255, 0.72)',
      accentCore: '#ffffff',
      accentGold: '#fde047',
      accentTip: '#fef08a',
      boltOuter: '#a855f7',
      boltMid: '#fde047',
      spark: '#fde047'
    },
    cobalt: {
      armorDeep: '#061528',
      armorMid: '#0e4973',
      armorBright: '#0284c7',
      bevel: '#38bdf8',
      bevelBright: '#bae6fd',
      plasmaCore: '#ffffff',
      plasmaBright: '#bae6fd',
      plasmaMid: '#38bdf8',
      plasmaDeep: '#0369a1',
      membraneInner: 'rgba(125, 211, 252, 0.85)',
      membraneViolet: 'rgba(56, 189, 248, 0.76)',
      membraneBlue: 'rgba(14, 165, 233, 0.68)',
      membraneOuter: 'rgba(3, 105, 161, 0.56)',
      wingVein: 'rgba(224, 242, 254, 0.70)',
      accentCore: '#ffffff',
      accentGold: '#e0f2fe',
      accentTip: '#bae6fd',
      boltOuter: '#0ea5e9',
      boltMid: '#7dd3fc',
      spark: '#bae6fd'
    },
    violet: {
      armorDeep: '#0f0c29',
      armorMid: '#2e1b69',
      armorBright: '#4f46e5',
      bevel: '#818cf8',
      bevelBright: '#c4b5fd',
      plasmaCore: '#ffffff',
      plasmaBright: '#fae8ff',
      plasmaMid: '#c084fc',
      plasmaDeep: '#6b21a8',
      membraneInner: 'rgba(216, 180, 254, 0.88)',
      membraneViolet: 'rgba(168, 85, 247, 0.80)',
      membraneBlue: 'rgba(99, 102, 241, 0.70)',
      membraneOuter: 'rgba(67, 56, 202, 0.58)',
      wingVein: 'rgba(250, 232, 255, 0.72)',
      accentCore: '#ffffff',
      accentGold: '#fef08a',
      accentTip: '#fde047',
      boltOuter: '#9333ea',
      boltMid: '#fef08a',
      spark: '#fde047'
    },
    abyss: {
      armorDeep: '#060c1a',
      armorMid: '#1e3a8a',
      armorBright: '#1d4ed8',
      bevel: '#60a5fa',
      bevelBright: '#bfdbfe',
      plasmaCore: '#ffffff',
      plasmaBright: '#c7d2fe',
      plasmaMid: '#6366f1',
      plasmaDeep: '#312e81',
      membraneInner: 'rgba(129, 140, 248, 0.82)',
      membraneViolet: 'rgba(79, 70, 229, 0.74)',
      membraneBlue: 'rgba(37, 99, 235, 0.68)',
      membraneOuter: 'rgba(23, 37, 84, 0.58)',
      wingVein: 'rgba(224, 231, 255, 0.65)',
      accentCore: '#ffffff',
      accentGold: '#facc15',
      accentTip: '#fef08a',
      boltOuter: '#3b82f6',
      boltMid: '#facc15',
      spark: '#facc15'
    }
  };

  const config = {
    theme: THEMES.storm,
    speed: 1.0,
    scale: 1.0,
    intensity: 1.0,
    cursorReactive: true,
    lightningEnabled: true
  };

  let sparkSprite = null;
  let eyeSprite = null;
  let coreSprite = null;
  let tailSprite = null;
  let hornGrad = null;
  let tailSpearGrad = null;
  let coreGemGrad = null;

  function makeGlowSprite(size, innerCol, midCol, outerCol) {
    const off = document.createElement('canvas');
    off.width = size;
    off.height = size;
    const octx = off.getContext('2d');
    const half = size * 0.5;
    const grad = octx.createRadialGradient(half, half, 0, half, half, half);
    grad.addColorStop(0, innerCol);
    grad.addColorStop(0.28, midCol);
    grad.addColorStop(0.62, outerCol + '44');
    grad.addColorStop(1, outerCol + '00');
    octx.fillStyle = grad;
    octx.fillRect(0, 0, size, size);
    return off;
  }

  function rebuildThemeAssets() {
    const t = config.theme;

    hornGrad = ctx.createLinearGradient(8, 0, -34, 0);
    hornGrad.addColorStop(0, t.armorDeep);
    hornGrad.addColorStop(0.45, t.armorBright);
    hornGrad.addColorStop(0.78, t.bevel);
    hornGrad.addColorStop(1, t.accentTip);

    coreGemGrad = ctx.createRadialGradient(0, 0, 1, 0, 0, 16);
    coreGemGrad.addColorStop(0, t.plasmaCore);
    coreGemGrad.addColorStop(0.32, t.plasmaBright);
    coreGemGrad.addColorStop(0.68, t.plasmaMid);
    coreGemGrad.addColorStop(1, t.plasmaDeep);

    tailSpearGrad = ctx.createLinearGradient(0, 0, -30, 0);
    tailSpearGrad.addColorStop(0, t.plasmaMid);
    tailSpearGrad.addColorStop(0.38, t.accentGold);
    tailSpearGrad.addColorStop(1, t.accentCore);

    sparkSprite = makeGlowSprite(30, t.accentCore, t.spark, t.boltOuter);
    eyeSprite = makeGlowSprite(24, t.accentCore, t.accentGold, t.accentGold);
    coreSprite = makeGlowSprite(76, t.plasmaCore, t.plasmaMid, t.plasmaDeep);
    tailSprite = makeGlowSprite(54, t.accentCore, t.accentGold, t.boltOuter);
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
  let surgeLevel = 0;
  let rushBoost = 0;
  let strikeTimer = 0;
  let restrikeCooldown = 0;
  let strikeTargetX = pointer.x;
  let strikeTargetY = pointer.y;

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

  const N = 34;
  const elems = Array.from({ length: N }, () => ({
    x: width * 0.5,
    y: height * 0.2,
    angle: 0
  }));

  const BASE_SCALE = 1.5;

  function renderScale() {
    return config.scale * BASE_SCALE;
  }

  function segLinkDist(i) {
    // Smoothly decreasing spacing along body & tail scaled to new 1.5x default baseline
    const u = i / (N - 1);
    return (13.6 - u * 6.0) * renderScale();
  }

  function bodyHalfWidth(u) {
    // Smooth organic taper: sleek neck near head -> widest muscular chest core -> tapered tail
    const baseNeck = 5.4 + Math.min(1, u / 0.22) * 3.8;
    const chest = Math.exp(-Math.pow((u - 0.28) / 0.11, 2)) * 7.0;
    const hip = Math.exp(-Math.pow((u - 0.50) / 0.09, 2)) * 2.0;
    const tailTaper = u > 0.28 ? (1.0 - Math.pow((u - 0.28) / 0.72, 1.05) * 0.64) : 1.0;
    return Math.max(3.3, baseNeck * tailTaper + chest + hip);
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
        const clamped = Math.max(d * 0.96, Math.min(dist, d * 1.08));
        if (Math.abs(dist - clamped) > 0.001) {
          cur.x = prev.x + (dx / dist) * clamped;
          cur.y = prev.y + (dy / dist) * clamped;
        }
      }
      cur.angle = Math.atan2(prev.y - cur.y, prev.x - cur.x);
    }
  }

  // Exact same IK pre-warm and Lissajous + exponential cursor tracking movement style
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

  const MAX_PARTICLES = 120;
  const MAX_ARCS = 44;
  const STRIKE_DURATION = 0.54;
  const particles = [];
  const activeArcs = [];
  const stars = [];
  for (let i = 0; i < 60; i++) {
    stars.push({
      x: Math.random() * width,
      y: Math.random() * height,
      radius: Math.random() * 1.15 + 0.25,
      alpha: Math.random() * 0.28 + 0.05,
      speed: Math.random() * 0.14 + 0.04
    });
  }

  function pushParticle(p) {
    if (particles.length >= MAX_PARTICLES)
      particles.shift();
    particles.push(p);
  }

  function spawnElectricSpark(x, y, vx, vy, radius, decay) {
    pushParticle({
      x,
      y,
      vx,
      vy,
      radius,
      life: 1.0,
      decay: decay || (0.032 + Math.random() * 0.025)
    });
  }

  function buildJaggedPolyline(x1, y1, x2, y2, displacement, segments, leadDirX, leadDirY) {
    const dx = x2 - x1;
    const dy = y2 - y1;
    const dist = Math.hypot(dx, dy) || 1;
    const nx = -dy / dist;
    const ny = dx / dist;
    const hasLead = typeof leadDirX === 'number' && typeof leadDirY === 'number';
    const leadPull = hasLead ? Math.min(dist * 0.28, 70) : 0;
    const pts = [{ x: x1, y: y1 }];
    let drift = 0;
    for (let i = 1; i < segments; i++) {
      const t = i / segments;
      const env = Math.sin(t * Math.PI);
      const leadWeight = hasLead ? Math.pow(1 - t, 1.8) * t * 3.2 : 0;
      drift = drift * 0.55 + (Math.random() - 0.5) * displacement * 0.65;
      const micro = (Math.random() - 0.5) * displacement * 0.55;
      const offset = (drift + micro) * (0.25 + 0.85 * env);
      pts.push({
        x: x1 + dx * t + nx * offset + (hasLead ? leadDirX * leadPull * leadWeight : 0),
        y: y1 + dy * t + ny * offset + (hasLead ? leadDirY * leadPull * leadWeight : 0)
      });
    }
    pts.push({ x: x2, y: y2 });
    return pts;
  }

  function spawnForkedArc(x1, y1, x2, y2, displacement, thickness, lifeSec, branches, leadDirX, leadDirY) {
    if (!config.lightningEnabled) return;
    if (activeArcs.length >= MAX_ARCS)
      activeArcs.shift();

    const dist = Math.hypot(x2 - x1, y2 - y1);
    if (dist < 4) return;
    const segs = Math.max(8, Math.min(28, Math.round(dist / 15)));
    const trunk = buildJaggedPolyline(x1, y1, x2, y2, displacement, segs, leadDirX, leadDirY);
    const subBranches = [];
    const baseAngle = Math.atan2(y2 - y1, x2 - x1);
    const branchCount = branches || 0;

    for (let b = 0; b < branchCount; b++) {
      const idx = Math.max(1, Math.min(trunk.length - 2, Math.floor(trunk.length * (0.20 + Math.random() * 0.58))));
      const origin = trunk[idx];
      const side = Math.random() < 0.5 ? -1 : 1;
      const bAng = baseAngle + side * (0.28 + Math.random() * 0.52);
      const bLen = dist * (0.24 + Math.random() * 0.34);
      const bEndX = origin.x + Math.cos(bAng) * bLen;
      const bEndY = origin.y + Math.sin(bAng) * bLen;
      const bSegs = Math.max(5, Math.round(segs * 0.5));
      const bPts = buildJaggedPolyline(origin.x, origin.y, bEndX, bEndY, displacement * 0.52, bSegs);
      subBranches.push({ pts: bPts, scale: 0.62 });

      // Secondary fine fork splitting off larger primary branches
      if (bPts.length >= 4 && Math.random() < 0.65) {
        const subOrigin = bPts[Math.floor(bPts.length * (0.35 + Math.random() * 0.3))];
        const subAng = bAng + (Math.random() < 0.5 ? -1 : 1) * (0.32 + Math.random() * 0.45);
        const subLen = bLen * (0.42 + Math.random() * 0.25);
        subBranches.push({
          pts: buildJaggedPolyline(
            subOrigin.x,
            subOrigin.y,
            subOrigin.x + Math.cos(subAng) * subLen,
            subOrigin.y + Math.sin(subAng) * subLen,
            displacement * 0.3,
            Math.max(3, Math.round(bSegs * 0.55))
          ),
          scale: 0.38
        });
      }
    }

    activeArcs.push({
      trunk,
      branches: subBranches,
      thickness,
      life: lifeSec,
      maxLife: lifeSec
    });
  }

  function strokePolyline(pts) {
    ctx.beginPath();
    ctx.moveTo(pts[0].x, pts[0].y);
    for (let i = 1; i < pts.length; i++)
      ctx.lineTo(pts[i].x, pts[i].y);
    ctx.stroke();
  }

  function renderForkedArc(arc) {
    const t = config.theme;
    const frac = Math.max(0, arc.life / arc.maxLife);
    const flicker = 0.76 + 0.24 * Math.random();
    const alpha = Math.min(1, Math.pow(frac, 0.55) * flicker * config.intensity);

    ctx.save();
    ctx.globalCompositeOperation = 'lighter';
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';

    const drawSet = (pts, widthScale) => {
      ctx.strokeStyle = t.boltOuter;
      ctx.globalAlpha = Math.min(1, alpha * 0.36);
      ctx.lineWidth = arc.thickness * 4.2 * widthScale;
      strokePolyline(pts);

      ctx.strokeStyle = t.plasmaMid;
      ctx.globalAlpha = Math.min(1, alpha * 0.65);
      ctx.lineWidth = arc.thickness * 2.1 * widthScale;
      strokePolyline(pts);

      ctx.strokeStyle = t.boltMid;
      ctx.globalAlpha = Math.min(1, alpha * 0.96);
      ctx.lineWidth = arc.thickness * 1.05 * widthScale;
      strokePolyline(pts);

      ctx.strokeStyle = t.accentCore;
      ctx.globalAlpha = Math.min(1, alpha);
      ctx.lineWidth = Math.max(0.65, arc.thickness * 0.42 * widthScale);
      strokePolyline(pts);
    };

    drawSet(arc.trunk, 1.0);
    for (let i = 0; i < arc.branches.length; i++)
      drawSet(arc.branches[i].pts, arc.branches[i].scale);

    ctx.restore();
    ctx.globalAlpha = 1;
  }

  function computeSnoutPose(s) {
    const head = elems[0];
    const neck = elems[1];
    const midX = (head.x + neck.x) * 0.5;
    const midY = (head.y + neck.y) * 0.5;
    const headAng = Math.atan2(head.y - neck.y, head.x - neck.x);
    const cosA = Math.cos(headAng);
    const sinA = Math.sin(headAng);
    return {
      snoutX: midX + cosA * 32 * s,
      snoutY: midY + sinA * 32 * s,
      headAng,
      cosA,
      sinA
    };
  }

  function emitMouthLightningStrike(s, isInitial) {
    if (!config.lightningEnabled) return;
    const pose = computeSnoutPose(s);
    const dx = strikeTargetX - pose.snoutX;
    const dy = strikeTargetY - pose.snoutY;
    const rawDist = Math.hypot(dx, dy);

    let endX = strikeTargetX;
    let endY = strikeTargetY;
    let boltAng = pose.headAng;
    if (rawDist <= 34 * s) {
      const forwardLen = (210 + Math.random() * 90) * s;
      endX = pose.snoutX + pose.cosA * forwardLen;
      endY = pose.snoutY + pose.sinA * forwardLen;
    } else {
      boltAng = Math.atan2(dy, dx);
    }

    const boltDist = Math.hypot(endX - pose.snoutX, endY - pose.snoutY);
    const disp = Math.min(44 * s, Math.max(16 * s, boltDist * 0.11));

    // Main blazing thunderlance from open jaws
    spawnForkedArc(
      pose.snoutX,
      pose.snoutY,
      endX,
      endY,
      disp,
      isInitial ? 2.3 : 1.8,
      isInitial ? 0.18 : 0.13,
      isInitial ? 3 : 2,
      pose.cosA,
      pose.sinA
    );

    // Braided secondary plasma leaders weaving around the main strike
    const leaderCount = isInitial ? 2 : 1;
    for (let l = 0; l < leaderCount; l++) {
      const jx = (Math.random() - 0.5) * 18 * s;
      const jy = (Math.random() - 0.5) * 18 * s;
      spawnForkedArc(
        pose.snoutX,
        pose.snoutY,
        endX + jx,
        endY + jy,
        disp * 1.25,
        1.15,
        0.12 + Math.random() * 0.05,
        1,
        pose.cosA,
        pose.sinA
      );
    }

    // Directional forward lightning forks & electric sparks at the strike endpoint (no circle)
    if (isInitial) {
      for (let f = 0; f < 3; f++) {
        const fAng = boltAng + (Math.random() - 0.5) * 1.15;
        const fLen = (48 + Math.random() * 68) * s;
        spawnForkedArc(
          endX,
          endY,
          endX + Math.cos(fAng) * fLen,
          endY + Math.sin(fAng) * fLen,
          14 * s,
          1.25,
          0.14 + Math.random() * 0.05,
          1
        );
      }
    }

    const sparkCount = isInitial ? 16 : 6;
    for (let i = 0; i < sparkCount; i++) {
      const fromMouth = i < sparkCount * 0.45;
      const sx = fromMouth ? pose.snoutX : endX;
      const sy = fromMouth ? pose.snoutY : endY;
      const ang = fromMouth
        ? boltAng + (Math.random() - 0.5) * 0.65
        : boltAng + (Math.random() - 0.5) * 1.7;
      const spd = (fromMouth ? 4.8 : 2.6) + Math.random() * 5.6;
      spawnElectricSpark(
        sx,
        sy,
        Math.cos(ang) * spd,
        Math.sin(ang) * spd,
        (Math.random() * 1.6 + 0.85) * s,
        0.028 + Math.random() * 0.022
      );
    }
  }

  function triggerBurst(x, y) {
    surgeLevel = 1.0;
    chargeLevel = 1.0;
    rushBoost = 1.0;
    strikeTimer = STRIKE_DURATION;
    restrikeCooldown = 0.055;
    strikeTargetX = x;
    strikeTargetY = y;
    emitMouthLightningStrike(renderScale(), true);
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
    triggerBurst(e.clientX, e.clientY);
  });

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

  // Transform a wing-local point (lx = forward along body, ly = outward from spine) to world coords
  function toWorld(ox, oy, cosA, sinA, side, lx, ly, s) {
    return {
      x: ox + (lx * cosA - ly * side * sinA) * s,
      y: oy + (lx * sinA + ly * side * cosA) * s
    };
  }

  function drawPelvicFins(segIndex, time) {
    const cur = elems[segIndex];
    const prev = elems[segIndex - 1];
    const anchorX = (prev.x + cur.x) * 0.5;
    const anchorY = (prev.y + cur.y) * 0.5;
    const fwdAngle = Math.atan2(prev.y - cur.y, prev.x - cur.x);
    const cosA = Math.cos(fwdAngle);
    const sinA = Math.sin(fwdAngle);
    const sway = Math.sin(time * 3.8 * config.speed + 0.9) * 2.5;
    const s = renderScale();
    const t = config.theme;

    for (const side of [-1, 1]) {
      const root = toWorld(anchorX, anchorY, cosA, sinA, side, 6, 7.5, s);
      const t0 = toWorld(anchorX, anchorY, cosA, sinA, side, -2, 36 + sway, s);
      const n0 = toWorld(anchorX, anchorY, cosA, sinA, side, -11, 24 + sway * 0.7, s);
      const t1 = toWorld(anchorX, anchorY, cosA, sinA, side, -22, 33 + sway, s);
      const n1 = toWorld(anchorX, anchorY, cosA, sinA, side, -25, 20 + sway * 0.5, s);
      const t2 = toWorld(anchorX, anchorY, cosA, sinA, side, -34, 21 + sway * 0.4, s);
      const back = toWorld(anchorX, anchorY, cosA, sinA, side, -24, 6.5, s);

      ctx.beginPath();
      ctx.moveTo(root.x, root.y);
      ctx.lineTo(t0.x, t0.y);
      ctx.lineTo(n0.x, n0.y);
      ctx.lineTo(t1.x, t1.y);
      ctx.lineTo(n1.x, n1.y);
      ctx.lineTo(t2.x, t2.y);
      ctx.lineTo(back.x, back.y);
      ctx.closePath();

      const fGrad = ctx.createLinearGradient(root.x, root.y, t0.x, t0.y);
      fGrad.addColorStop(0, t.membraneViolet);
      fGrad.addColorStop(0.5, t.membraneBlue);
      fGrad.addColorStop(1, t.membraneOuter);
      ctx.fillStyle = fGrad;
      ctx.globalAlpha = Math.min(1, 0.92 * config.intensity);
      ctx.fill();

      ctx.strokeStyle = t.bevel;
      ctx.lineWidth = 1.0 * s;
      ctx.globalAlpha = Math.min(1, 0.72 * config.intensity);
      ctx.stroke();

      for (const tip of [t0, t1, t2]) {
        ctx.fillStyle = t.armorBright;
        ctx.globalAlpha = Math.min(1, 0.92 * config.intensity);
        fillTaperedCurve(root.x, root.y, (root.x + tip.x) * 0.5, (root.y + tip.y) * 0.5, tip.x, tip.y, 1.9 * s, 0.45 * s);
      }
    }
    ctx.globalAlpha = 1;
  }

  function drawMainWings(segIndex, time) {
    const cur = elems[segIndex];
    const prev = elems[segIndex - 1];
    const anchorX = (prev.x + cur.x) * 0.5;
    const anchorY = (prev.y + cur.y) * 0.5;
    const fwdAngle = Math.atan2(prev.y - cur.y, prev.x - cur.x);
    const cosA = Math.cos(fwdAngle);
    const sinA = Math.sin(fwdAngle);
    const flapSpeed = (3.8 + chargeLevel * 0.75) * config.speed;
    const flap = Math.sin(time * flapSpeed);
    const sweep = flap * (8.5 + surgeLevel * 4.0);
    const lift = flap * (4.5 + surgeLevel * 2.0);
    const s = renderScale();
    const intensity = config.intensity;
    const t = config.theme;

    for (const side of [-1, 1]) {
      // Smoothly angled aerodynamic wing arm (no harsh 90-degree elbow kink)
      const shoulder = toWorld(anchorX, anchorY, cosA, sinA, side, 8, 10, s);
      const elbow = toWorld(anchorX, anchorY, cosA, sinA, side, 15 + lift * 0.5, 34, s);
      const wrist = toWorld(anchorX, anchorY, cosA, sinA, side, 30 + lift, 58 + sweep * 0.25, s);
      const thumbClaw = toWorld(anchorX, anchorY, cosA, sinA, side, 48 + lift * 1.1, 52 + sweep * 0.2, s);
      const spur1 = toWorld(anchorX, anchorY, cosA, sinA, side, 43 + lift, 67 + sweep * 0.2, s);
      const spur2 = toWorld(anchorX, anchorY, cosA, sinA, side, 33 + lift, 74 + sweep * 0.2, s);

      const tips = [
        toWorld(anchorX, anchorY, cosA, sinA, side, -42 + sweep, 142, s), // Outer leading wingtip
        toWorld(anchorX, anchorY, cosA, sinA, side, -64 + sweep * 0.85, 108, s),
        toWorld(anchorX, anchorY, cosA, sinA, side, -68 + sweep * 0.65, 76, s),
        toWorld(anchorX, anchorY, cosA, sinA, side, -52 + sweep * 0.4, 46, s)
      ];
      const ctrls = [
        toWorld(anchorX, anchorY, cosA, sinA, side, 16 + lift * 0.5 + sweep * 0.4, 108, s),
        toWorld(anchorX, anchorY, cosA, sinA, side, -10 + sweep * 0.4, 92, s),
        toWorld(anchorX, anchorY, cosA, sinA, side, -18 + sweep * 0.3, 74, s),
        toWorld(anchorX, anchorY, cosA, sinA, side, -14 + sweep * 0.2, 56, s)
      ];
      const bayNotches = [
        toWorld(anchorX, anchorY, cosA, sinA, side, -34 + sweep * 0.75, 118, s),
        toWorld(anchorX, anchorY, cosA, sinA, side, -42 + sweep * 0.6, 89, s),
        toWorld(anchorX, anchorY, cosA, sinA, side, -39 + sweep * 0.45, 62, s)
      ];
      const bodyAttach = toWorld(anchorX, anchorY, cosA, sinA, side, -34, 10, s);

      // 1. Scalloped plasma membrane (15% royal-violet inner -> 80% storm-cobalt outer)
      ctx.beginPath();
      ctx.moveTo(shoulder.x, shoulder.y);
      ctx.quadraticCurveTo((shoulder.x + elbow.x) * 0.5, (shoulder.y + elbow.y) * 0.5, elbow.x, elbow.y);
      ctx.quadraticCurveTo((elbow.x + wrist.x) * 0.5, (elbow.y + wrist.y) * 0.5, wrist.x, wrist.y);
      ctx.quadraticCurveTo(ctrls[0].x, ctrls[0].y, tips[0].x, tips[0].y);

      for (let i = 0; i < tips.length - 1; i++) {
        const notch = bayNotches[i];
        ctx.quadraticCurveTo(
          (tips[i].x + notch.x) * 0.5,
          (tips[i].y + notch.y) * 0.5,
          notch.x,
          notch.y
        );
        ctx.quadraticCurveTo(
          (notch.x + tips[i + 1].x) * 0.5,
          (notch.y + tips[i + 1].y) * 0.5,
          tips[i + 1].x,
          tips[i + 1].y
        );
      }

      ctx.quadraticCurveTo(
        (tips[3].x + bodyAttach.x) * 0.5,
        (tips[3].y + bodyAttach.y) * 0.5,
        bodyAttach.x,
        bodyAttach.y
      );
      ctx.closePath();

      const memGrad = ctx.createRadialGradient(
        wrist.x * 0.55 + shoulder.x * 0.45,
        wrist.y * 0.55 + shoulder.y * 0.45,
        8 * s,
        wrist.x,
        wrist.y,
        118 * s
      );
      memGrad.addColorStop(0, t.membraneInner);
      memGrad.addColorStop(0.32, t.membraneViolet);
      memGrad.addColorStop(0.62, t.membraneBlue);
      memGrad.addColorStop(1, t.membraneOuter);
      ctx.fillStyle = memGrad;
      ctx.globalAlpha = Math.min(1, (0.94 + surgeLevel * 0.1) * intensity);
      ctx.fill();

      // Luminous inner plasma veins clipped to membrane
      ctx.save();
      ctx.clip();
      ctx.globalCompositeOperation = 'lighter';
      ctx.strokeStyle = t.wingVein;
      ctx.lineCap = 'round';
      for (let v = 0; v < 4; v++) {
        const target = tips[v];
        const midX = (wrist.x + target.x) * 0.5 + Math.sin(time * 6.5 + v * 2.1) * 4 * s;
        const midY = (wrist.y + target.y) * 0.5 + Math.cos(time * 5.8 + v * 1.7) * 4 * s;
        ctx.lineWidth = (v === 0 ? 1.6 : 1.15) * s;
        ctx.globalAlpha = Math.min(1, (0.48 + chargeLevel * 0.32 + surgeLevel * 0.25) * intensity);
        ctx.beginPath();
        ctx.moveTo(shoulder.x, shoulder.y);
        ctx.lineTo((wrist.x + shoulder.x) * 0.5, (wrist.y + shoulder.y) * 0.5);
        ctx.lineTo(midX, midY);
        ctx.lineTo(target.x, target.y);
        ctx.stroke();
      }
      ctx.restore();

      // Scalloped trailing edge rim highlight
      ctx.beginPath();
      ctx.moveTo(tips[0].x, tips[0].y);
      for (let i = 0; i < tips.length - 1; i++) {
        const notch = bayNotches[i];
        ctx.lineTo(notch.x, notch.y);
        ctx.lineTo(tips[i + 1].x, tips[i + 1].y);
      }
      ctx.strokeStyle = t.bevelBright;
      ctx.globalAlpha = Math.min(1, 0.78 * intensity);
      ctx.lineWidth = 1.4 * s;
      ctx.stroke();

      // Energized yellow-gold outer wingtip blade flare (5% accent)
      const tipFlare = ctx.createLinearGradient(ctrls[0].x, ctrls[0].y, tips[0].x, tips[0].y);
      tipFlare.addColorStop(0, 'rgba(253, 224, 71, 0)');
      tipFlare.addColorStop(0.55, t.accentGold);
      tipFlare.addColorStop(1, t.accentCore);
      ctx.strokeStyle = tipFlare;
      ctx.globalAlpha = Math.min(1, (0.85 + surgeLevel * 0.2) * intensity);
      ctx.lineWidth = 3.2 * s;
      ctx.beginPath();
      ctx.moveTo(ctrls[0].x, ctrls[0].y);
      ctx.quadraticCurveTo(
        (ctrls[0].x + tips[0].x) * 0.5,
        (ctrls[0].y + tips[0].y) * 0.5,
        tips[0].x,
        tips[0].y
      );
      ctx.stroke();

      // 2. Sculpted armored wing-finger spars + gold-tipped claws
      for (let i = 0; i < tips.length; i++) {
        const fGrad = ctx.createLinearGradient(wrist.x, wrist.y, tips[i].x, tips[i].y);
        fGrad.addColorStop(0, t.armorMid);
        fGrad.addColorStop(0.65, t.armorBright);
        fGrad.addColorStop(0.88, t.bevel);
        fGrad.addColorStop(1, i === 0 ? t.accentGold : t.accentTip);
        ctx.fillStyle = fGrad;
        ctx.globalAlpha = Math.min(1, 0.98 * intensity);
        fillTaperedCurve(wrist.x, wrist.y, ctrls[i].x, ctrls[i].y, tips[i].x, tips[i].y, 3.3 * s, 0.7 * s);

        ctx.beginPath();
        ctx.moveTo(wrist.x, wrist.y);
        ctx.quadraticCurveTo(ctrls[i].x, ctrls[i].y, tips[i].x, tips[i].y);
        ctx.strokeStyle = t.bevelBright;
        ctx.globalAlpha = Math.min(1, 0.65 * intensity);
        ctx.lineWidth = 0.85 * s;
        ctx.stroke();
      }

      // 3. Muscular dark-cobalt wing arm (shoulder -> elbow -> wrist) + wrist claws
      const armGrad = ctx.createLinearGradient(shoulder.x, shoulder.y, wrist.x, wrist.y);
      armGrad.addColorStop(0, t.armorDeep);
      armGrad.addColorStop(0.45, t.armorMid);
      armGrad.addColorStop(1, t.armorBright);
      ctx.fillStyle = armGrad;
      ctx.globalAlpha = Math.min(1, intensity);
      fillTaperedCurve(shoulder.x, shoulder.y, (shoulder.x + elbow.x) * 0.5, (shoulder.y + elbow.y) * 0.5, elbow.x, elbow.y, 6.2 * s, 4.2 * s);
      fillTaperedCurve(elbow.x, elbow.y, (elbow.x + wrist.x) * 0.5, (elbow.y + wrist.y) * 0.5, wrist.x, wrist.y, 4.4 * s, 3.6 * s);

      ctx.beginPath();
      ctx.moveTo(shoulder.x, shoulder.y);
      ctx.lineTo(elbow.x, elbow.y);
      ctx.lineTo(wrist.x, wrist.y);
      ctx.strokeStyle = t.bevel;
      ctx.globalAlpha = Math.min(1, 0.78 * intensity);
      ctx.lineWidth = 1.2 * s;
      ctx.stroke();

      // Wrist thumb claw + leading barbs + armored wrist knuckle cap
      for (const [clawPt, baseW, goldTip] of [[thumbClaw, 2.8, true], [spur1, 1.8, false], [spur2, 1.5, false]]) {
        const cGrad = ctx.createLinearGradient(wrist.x, wrist.y, clawPt.x, clawPt.y);
        cGrad.addColorStop(0, t.armorBright);
        cGrad.addColorStop(0.65, t.bevel);
        cGrad.addColorStop(1, goldTip ? t.accentTip : t.bevelBright);
        ctx.fillStyle = cGrad;
        ctx.globalAlpha = Math.min(1, intensity);
        fillTaperedCurve(wrist.x, wrist.y, (wrist.x + clawPt.x) * 0.5, (wrist.y + clawPt.y) * 0.5, clawPt.x, clawPt.y, baseW * s, 0.35 * s);
      }

      // Layered shoulder armor guard plates + glowing wrist energy node
      const shGuardTip = toWorld(anchorX, anchorY, cosA, sinA, side, -16, 26, s);
      ctx.fillStyle = t.armorMid;
      ctx.strokeStyle = t.bevelBright;
      ctx.lineWidth = 0.85 * s;
      ctx.globalAlpha = Math.min(1, intensity);
      ctx.beginPath();
      ctx.moveTo(shoulder.x + cosA * 5 * s, shoulder.y + sinA * 5 * s);
      ctx.lineTo(elbow.x, elbow.y);
      ctx.lineTo(shGuardTip.x, shGuardTip.y);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();

      ctx.fillStyle = t.plasmaBright;
      ctx.beginPath();
      ctx.arc(wrist.x, wrist.y, 2.1 * s, 0, Math.PI * 2);
      ctx.fill();

      if (config.lightningEnabled && strikeTimer > 0) {
        if (Math.random() < 0.18) {
          spawnForkedArc(ctrls[0].x, ctrls[0].y, tips[0].x, tips[0].y, 13 * s, 1.35, 0.10, 1);
          const ang = Math.atan2(tips[0].y - ctrls[0].y, tips[0].x - ctrls[0].x) + (Math.random() - 0.5) * 0.9;
          const spd = 2.2 + Math.random() * 2.8;
          spawnElectricSpark(tips[0].x, tips[0].y, Math.cos(ang) * spd, Math.sin(ang) * spd, 1.5 * s);
        }
        if (Math.random() < 0.12) {
          const idx = Math.floor(Math.random() * 3);
          spawnForkedArc(tips[idx].x, tips[idx].y, tips[idx + 1].x, tips[idx + 1].y, 10 * s, 1.05, 0.09, 1);
        }
      }
    }
    ctx.globalAlpha = 1;
  }

  function drawArmoredBody(s, time) {
    const intensity = config.intensity;
    const t = config.theme;

    for (let i = N - 2; i >= 2; i--) {
      const cur = elems[i];
      const prev = elems[i - 1];
      const midX = (prev.x + cur.x) * 0.5;
      const midY = (prev.y + cur.y) * 0.5;
      const fwdAngle = Math.atan2(prev.y - cur.y, prev.x - cur.x);
      const u = i / (N - 1);
      const hw = bodyHalfWidth(u) * s;
      const len = segLinkDist(i) * 1.12; // crisp visible separation ridge between plates without detaching

      ctx.save();
      ctx.translate(midX, midY);
      ctx.rotate(fwdAngle);

      // Dark underlap shadow for sharp backward-swept V-chevron
      ctx.fillStyle = '#030816';
      ctx.globalAlpha = Math.min(1, 0.95 * intensity);
      ctx.beginPath();
      ctx.moveTo(len * 0.66, 0);
      ctx.lineTo(-len * 0.72, -hw * 1.08);
      ctx.lineTo(-len * 0.22, 0);
      ctx.lineTo(-len * 0.72, hw * 1.08);
      ctx.closePath();
      ctx.fill();

      // Top/Left sunlit cobalt sharp chevron wedge
      const gTop = ctx.createLinearGradient(len * 0.55, -hw, -len * 0.65, 0);
      gTop.addColorStop(0, t.armorBright);
      gTop.addColorStop(0.55, t.armorMid);
      gTop.addColorStop(1, t.armorDeep);
      ctx.fillStyle = gTop;
      ctx.globalAlpha = Math.min(1, intensity);
      ctx.beginPath();
      ctx.moveTo(len * 0.62, 0);
      ctx.lineTo(-len * 0.02, -hw * 0.68);
      ctx.lineTo(-len * 0.68, -hw * 1.02);
      ctx.lineTo(-len * 0.18, 0);
      ctx.closePath();
      ctx.fill();

      // Bottom/Right shaded midnight-navy sharp chevron wedge
      const gBot = ctx.createLinearGradient(len * 0.55, hw, -len * 0.65, 0);
      gBot.addColorStop(0, t.armorMid);
      gBot.addColorStop(0.6, t.armorDeep);
      gBot.addColorStop(1, '#040a18');
      ctx.fillStyle = gBot;
      ctx.beginPath();
      ctx.moveTo(len * 0.62, 0);
      ctx.lineTo(-len * 0.02, hw * 0.68);
      ctx.lineTo(-len * 0.68, hw * 1.02);
      ctx.lineTo(-len * 0.18, 0);
      ctx.closePath();
      ctx.fill();

      // Crisp electric-blue chevron edge bevels
      ctx.strokeStyle = t.bevel;
      ctx.lineWidth = Math.max(0.7, 0.9 * s);
      ctx.globalAlpha = Math.min(1, 0.72 * intensity);
      ctx.beginPath();
      ctx.moveTo(-len * 0.68, -hw * 1.02);
      ctx.lineTo(-len * 0.02, -hw * 0.68);
      ctx.lineTo(len * 0.62, 0);
      ctx.lineTo(-len * 0.02, hw * 0.68);
      ctx.lineTo(-len * 0.68, hw * 1.02);
      ctx.stroke();

      // 15% Secondary royal-violet plasma chevron tucked inside sharp V-groove + etched armor runes
      const pulse = 0.70 + 0.24 * Math.sin(time * 5.2 - i * 0.38) + surgeLevel * 0.24;
      ctx.fillStyle = t.plasmaMid;
      ctx.globalAlpha = Math.min(1, pulse * intensity);
      ctx.beginPath();
      ctx.moveTo(-len * 0.12, 0);
      ctx.lineTo(-len * 0.54, -hw * 0.72);
      ctx.lineTo(-len * 0.68, -hw * 0.58);
      ctx.lineTo(-len * 0.28, 0);
      ctx.lineTo(-len * 0.68, hw * 0.58);
      ctx.lineTo(-len * 0.54, hw * 0.72);
      ctx.closePath();
      ctx.fill();

      if (i < N - 7) {
        ctx.strokeStyle = t.plasmaBright;
        ctx.lineWidth = Math.max(0.5, 0.62 * s);
        ctx.globalAlpha = Math.min(1, pulse * 0.72 * intensity);
        for (const sy of [-1, 1]) {
          ctx.beginPath();
          ctx.moveTo(len * 0.12, sy * hw * 0.24);
          ctx.lineTo(-len * 0.18, sy * hw * 0.56);
          ctx.lineTo(-len * 0.42, sy * hw * 0.52);
          ctx.stroke();
        }
      }

      // Inner layered dorsal keel plate + ridge highlight
      ctx.fillStyle = t.armorDeep;
      ctx.strokeStyle = t.bevelBright;
      ctx.lineWidth = Math.max(0.65, 0.8 * s);
      ctx.globalAlpha = Math.min(1, 0.90 * intensity);
      ctx.beginPath();
      ctx.moveTo(len * 0.56, 0);
      ctx.lineTo(len * 0.08, -hw * 0.34);
      ctx.lineTo(-len * 0.22, 0);
      ctx.lineTo(len * 0.08, hw * 0.34);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();

      ctx.beginPath();
      ctx.moveTo(len * 0.52, 0);
      ctx.lineTo(-len * 0.12, 0);
      ctx.strokeStyle = t.accentCore;
      ctx.lineWidth = Math.max(0.55, 0.7 * s);
      ctx.globalAlpha = Math.min(1, 0.62 * intensity);
      ctx.stroke();

      ctx.restore();

      if (config.lightningEnabled && strikeTimer > 0 && i % 7 === 0 && Math.random() < 0.12) {
        const nextIdx = Math.min(i + 4, N - 1);
        spawnForkedArc(cur.x, cur.y, elems[nextIdx].x, elems[nextIdx].y, 10 * s, 1.0, 0.08, 0);
      }
    }
    ctx.globalAlpha = 1;
  }

  function drawChestStormCore(s, time) {
    // Embedded cleanly flush inside the muscular chest torso (between seg 8 and 10)
    const front = elems[7];
    const back = elems[10];
    const cx = (front.x + back.x) * 0.5;
    const cy = (front.y + back.y) * 0.5;
    const fwdAngle = Math.atan2(front.y - back.y, front.x - back.x);
    const t = config.theme;
    const pulse = 1.0 + 0.12 * Math.sin(time * 5.5) + surgeLevel * 0.25 + chargeLevel * 0.10;

    ctx.save();
    ctx.translate(cx, cy);
    ctx.rotate(fwdAngle);
    ctx.scale(s, s);

    // Soft additive violet plasma aura over the chest
    ctx.save();
    ctx.globalCompositeOperation = 'lighter';
    const auraSz = 42 * pulse;
    ctx.globalAlpha = Math.min(1, (0.65 + surgeLevel * 0.30) * config.intensity);
    ctx.drawImage(coreSprite, -auraSz * 0.5, -auraSz * 0.5, auraSz, auraSz);
    ctx.restore();

    // Flush recessed dark-blue chest collar frame (fits cleanly inside torso width!)
    ctx.fillStyle = t.armorDeep;
    ctx.strokeStyle = t.bevel;
    ctx.lineWidth = 1.0;
    ctx.globalAlpha = Math.min(1, config.intensity);
    ctx.beginPath();
    ctx.moveTo(18, 0);
    ctx.lineTo(6, -10.5);
    ctx.lineTo(-10, -9.5);
    ctx.lineTo(-18, 0);
    ctx.lineTo(-10, 9.5);
    ctx.lineTo(6, 10.5);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();

    // Faceted luminous violet diamond crystal + white-hot core
    ctx.fillStyle = coreGemGrad;
    ctx.beginPath();
    ctx.moveTo(13.5, 0);
    ctx.lineTo(0, -6.5);
    ctx.lineTo(-13.5, 0);
    ctx.lineTo(0, 6.5);
    ctx.closePath();
    ctx.fill();
    ctx.strokeStyle = t.plasmaBright;
    ctx.lineWidth = 0.8;
    ctx.stroke();

    ctx.fillStyle = t.plasmaCore;
    ctx.globalAlpha = Math.min(1, (0.90 + surgeLevel * 0.10) * config.intensity);
    ctx.beginPath();
    ctx.moveTo(8.5, 0);
    ctx.lineTo(0, -3.0);
    ctx.lineTo(-8.5, 0);
    ctx.lineTo(0, 3.0);
    ctx.closePath();
    ctx.fill();

    ctx.restore();

    if (config.lightningEnabled && strikeTimer > 0 && Math.random() < 0.16) {
      const side = Math.random() < 0.5 ? -1 : 1;
      const shoulderAng = fwdAngle + side * Math.PI * 0.5;
      const endX = cx + Math.cos(shoulderAng) * (22 * s);
      const endY = cy + Math.sin(shoulderAng) * (22 * s);
      spawnForkedArc(cx, cy, endX, endY, 9 * s, 1.1, 0.09, 1);
      spawnElectricSpark(endX, endY, Math.cos(shoulderAng) * 2.2, Math.sin(shoulderAng) * 2.2, 1.35 * s);
    }
    ctx.globalAlpha = 1;
  }

  function drawTailSpear(s, time) {
    const tail = elems[N - 1];
    const prev = elems[N - 2];
    const fwdAngle = Math.atan2(prev.y - tail.y, prev.x - tail.x);
    const t = config.theme;

    ctx.save();
    ctx.translate(tail.x, tail.y);
    ctx.rotate(fwdAngle);
    ctx.scale(s, s);

    ctx.save();
    ctx.globalCompositeOperation = 'lighter';
    const glowSz = 38 + Math.sin(time * 8) * 3 + surgeLevel * 14;
    ctx.globalAlpha = Math.min(1, (0.65 + surgeLevel * 0.32) * config.intensity);
    ctx.drawImage(tailSprite, -15 - glowSz * 0.5, -glowSz * 0.5, glowSz, glowSz);
    ctx.restore();

    // Swept dark-cobalt forked barb collar
    ctx.globalAlpha = Math.min(1, config.intensity);
    ctx.fillStyle = t.armorMid;
    ctx.strokeStyle = t.bevel;
    ctx.lineWidth = 0.9;
    for (const sy of [-1, 1]) {
      ctx.beginPath();
      ctx.moveTo(4, 0);
      ctx.lineTo(-5, sy * 10.5);
      ctx.lineTo(-15, sy * 8.5);
      ctx.lineTo(-9, sy * 3.0);
      ctx.lineTo(-2, 0);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();
    }

    // Beveled glowing white-gold diamond spearhead with dark inner facet
    ctx.fillStyle = tailSpearGrad;
    ctx.beginPath();
    ctx.moveTo(0, 0);
    ctx.lineTo(-11, -7.2);
    ctx.lineTo(-32, 0);
    ctx.lineTo(-11, 7.2);
    ctx.closePath();
    ctx.fill();
    ctx.strokeStyle = t.accentCore;
    ctx.lineWidth = 1.0;
    ctx.stroke();

    ctx.fillStyle = t.armorDeep;
    ctx.globalAlpha = Math.min(1, 0.72 * config.intensity);
    ctx.beginPath();
    ctx.moveTo(-6, 0);
    ctx.lineTo(-12.5, -3.5);
    ctx.lineTo(-24, 0);
    ctx.lineTo(-12.5, 3.5);
    ctx.closePath();
    ctx.fill();
    ctx.strokeStyle = t.accentGold;
    ctx.lineWidth = 0.7;
    ctx.stroke();

    ctx.restore();

    if (config.lightningEnabled && strikeTimer > 0 && Math.random() < 0.22) {
      const tipX = tail.x - Math.cos(fwdAngle) * (28 * s);
      const tipY = tail.y - Math.sin(fwdAngle) * (28 * s);
      const ang = fwdAngle + Math.PI + (Math.random() - 0.5) * 1.3;
      const endX = tipX + Math.cos(ang) * (18 * s);
      const endY = tipY + Math.sin(ang) * (18 * s);
      spawnForkedArc(tail.x, tail.y, endX, endY, 8 * s, 1.15, 0.10, 1);
      spawnElectricSpark(tipX, tipY, Math.cos(ang) * 2.8, Math.sin(ang) * 2.8, 1.45 * s);
    }
    ctx.globalAlpha = 1;
  }

  function drawDragonHead(s) {
    const head = elems[0];
    const neck = elems[1];
    const midX = (head.x + neck.x) * 0.5;
    const midY = (head.y + neck.y) * 0.5;
    const fwdAngle = Math.atan2(head.y - neck.y, head.x - neck.x);
    const t = config.theme;

    ctx.save();
    ctx.translate(midX, midY);
    ctx.rotate(fwdAngle);
    ctx.scale(s, s);

    // 1. Three-tiered swept-back sculpted horn pairs (temple blades, mid horns, long gold-tipped fangs)
    ctx.strokeStyle = t.bevelBright;
    ctx.lineWidth = 0.75;
    ctx.globalAlpha = Math.min(1, config.intensity);
    for (const sy of [-1, 1]) {
      // Long lower swept horns with pale gold-ivory tips
      const longHornGrad = ctx.createLinearGradient(0, 0, -40, sy * 14);
      longHornGrad.addColorStop(0, t.armorDeep);
      longHornGrad.addColorStop(0.5, t.armorMid);
      longHornGrad.addColorStop(0.82, t.bevel);
      longHornGrad.addColorStop(1, t.accentTip);
      ctx.fillStyle = longHornGrad;
      ctx.beginPath();
      ctx.moveTo(-2, sy * 5.2);
      ctx.quadraticCurveTo(-18, sy * 15.5, -40, sy * 11.5);
      ctx.quadraticCurveTo(-22, sy * 10.5, -8, sy * 3.2);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();

      // Mid sweeping jaw horns
      ctx.fillStyle = hornGrad;
      ctx.beginPath();
      ctx.moveTo(4, sy * 7.2);
      ctx.quadraticCurveTo(-9, sy * 19.5, -27, sy * 18.0);
      ctx.quadraticCurveTo(-13, sy * 14.2, -3, sy * 5.5);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();

      // Forward cheek/temple spikes
      ctx.fillStyle = t.armorBright;
      ctx.beginPath();
      ctx.moveTo(11, sy * 7.4);
      ctx.quadraticCurveTo(0, sy * 15.0, -14, sy * 15.0);
      ctx.quadraticCurveTo(-4, sy * 11.2, 4, sy * 5.6);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();
    }

    // 2. Dark recessed cranium/jaw base
    ctx.fillStyle = '#030816';
    ctx.beginPath();
    ctx.moveTo(35, 0);
    ctx.lineTo(31, -3.2);
    ctx.lineTo(23, -5.6);
    ctx.lineTo(17, -4.8);
    ctx.lineTo(10, -11.4);
    ctx.lineTo(-2, -10.8);
    ctx.lineTo(-13, -6.2);
    ctx.lineTo(-8, 0);
    ctx.lineTo(-13, 6.2);
    ctx.lineTo(-2, 10.8);
    ctx.lineTo(10, 11.4);
    ctx.lineTo(17, 4.8);
    ctx.lineTo(23, 5.6);
    ctx.lineTo(31, 3.2);
    ctx.closePath();
    ctx.fill();

    // 3. Stepped left/right brow & cheek armor plates (distinct chisel snout -> pinched bridge -> flared brows)
    for (const sy of [-1, 1]) {
      const sGrad = ctx.createLinearGradient(34, sy * 10, -12, 0);
      sGrad.addColorStop(0, sy < 0 ? t.bevel : t.armorBright);
      sGrad.addColorStop(0.45, sy < 0 ? t.armorBright : t.armorMid);
      sGrad.addColorStop(1, t.armorDeep);
      ctx.fillStyle = sGrad;
      ctx.beginPath();
      ctx.moveTo(34, 0);
      ctx.lineTo(30, sy * 3.0);
      ctx.lineTo(22.5, sy * 5.2);
      ctx.lineTo(16.5, sy * 4.4);
      ctx.lineTo(9.5, sy * 10.6);
      ctx.lineTo(-1.5, sy * 10.0);
      ctx.lineTo(-10.5, sy * 5.2);
      ctx.lineTo(-5.0, 0);
      ctx.closePath();
      ctx.fill();

      ctx.strokeStyle = t.bevel;
      ctx.lineWidth = 0.85;
      ctx.stroke();

      // Secondary brow ridge plate over the eye socket
      ctx.fillStyle = t.armorMid;
      ctx.beginPath();
      ctx.moveTo(15, sy * 3.6);
      ctx.lineTo(9, sy * 9.5);
      ctx.lineTo(1, sy * 8.6);
      ctx.lineTo(5, sy * 3.4);
      ctx.closePath();
      ctx.fill();
      ctx.strokeStyle = t.bevelBright;
      ctx.lineWidth = 0.7;
      ctx.stroke();

      // Etched glowing violet storm-rune fissure along cheek armor
      ctx.strokeStyle = t.plasmaBright;
      ctx.lineWidth = 0.62;
      ctx.beginPath();
      ctx.moveTo(20, sy * 2.2);
      ctx.lineTo(13, sy * 3.8);
      ctx.lineTo(7, sy * 2.8);
      ctx.stroke();
    }

    // 4. Sculpted narrow nasal bridge & forehead diamond crown plate
    ctx.fillStyle = t.armorMid;
    ctx.strokeStyle = t.bevelBright;
    ctx.lineWidth = 0.85;
    ctx.beginPath();
    ctx.moveTo(34.5, 0);
    ctx.lineTo(29.5, -2.0);
    ctx.lineTo(22, -3.2);
    ctx.lineTo(16, -2.2);
    ctx.lineTo(6, -4.4);
    ctx.lineTo(-3, -2.8);
    ctx.lineTo(-7, 0);
    ctx.lineTo(-3, 2.8);
    ctx.lineTo(6, 4.4);
    ctx.lineTo(16, 2.2);
    ctx.lineTo(22, 3.2);
    ctx.lineTo(29.5, 2.0);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();

    // Nostril slits & center cranial ridge
    ctx.fillStyle = '#020612';
    for (const ny of [-1.8, 1.8]) {
      ctx.beginPath();
      ctx.ellipse(27.5, ny, 1.3, 0.42, ny < 0 ? 0.25 : -0.25, 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.beginPath();
    ctx.moveTo(33.5, 0);
    ctx.lineTo(-5, 0);
    ctx.strokeStyle = t.bevelBright;
    ctx.lineWidth = 0.95;
    ctx.stroke();

    // 5. Fierce slanted glowing yellow-gold eyes tucked under the brow plates (5% accent)
    const eyeGlowSize = 11.0;
    ctx.drawImage(eyeSprite, 8.2 - eyeGlowSize * 0.5, -6.4 - eyeGlowSize * 0.5, eyeGlowSize, eyeGlowSize);
    ctx.drawImage(eyeSprite, 8.2 - eyeGlowSize * 0.5, 6.4 - eyeGlowSize * 0.5, eyeGlowSize, eyeGlowSize);

    for (const ey of [-6.4, 6.4]) {
      ctx.save();
      ctx.translate(8.2, ey);
      ctx.rotate(ey < 0 ? -0.45 : 0.45);
      ctx.fillStyle = t.accentGold;
      ctx.beginPath();
      ctx.ellipse(0, 0, 3.3, 1.05, 0, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = t.accentCore;
      ctx.beginPath();
      ctx.ellipse(0.4, 0, 1.5, 0.45, 0, 0, Math.PI * 2);
      ctx.fill();
      ctx.restore();
    }

    ctx.restore();

    // Horn-to-horn lightning crackle only during active click strike
    if (config.lightningEnabled && strikeTimer > 0 && Math.random() < 0.24) {
      const cosA = Math.cos(fwdAngle);
      const sinA = Math.sin(fwdAngle);
      const hL = toWorld(midX, midY, cosA, sinA, -1, -38, 12, s);
      const hR = toWorld(midX, midY, cosA, sinA, 1, -38, 12, s);
      spawnForkedArc(hL.x, hL.y, hR.x, hR.y, 10 * s, 1.05, 0.08, 1);
    }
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
    surgeLevel = Math.max(0, surgeLevel - dt * 1.45);
    rushBoost = Math.max(0, rushBoost - dt * 1.85);
    strikeTimer = Math.max(0, strikeTimer - dt);

    ctx.fillStyle = '#000000';
    ctx.fillRect(0, 0, width, height);

    ctx.fillStyle = '#94a3b8';
    for (let i = 0; i < stars.length; i++) {
      const star = stars[i];
      star.y -= star.speed * dtScale;
      if (star.y < -5) {
        star.y = height + 5;
        star.x = Math.random() * width;
      }
      ctx.globalAlpha = star.alpha;
      ctx.beginPath();
      ctx.arc(star.x, star.y, star.radius, 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.globalAlpha = 1;

    // Exact same cursor follow + Lissajous figure-8 idle flight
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

    if (rad < radm) rad += dtScale;
    frm += 0.003 * moveSpeed * dtScale;
    if (rad > 60) {
      pointer.x += (width * 0.5 - pointer.x) * 0.05;
      pointer.y += (height * 0.5 - pointer.y) * 0.05;
    }

    const s = renderScale();

    if (strikeTimer > 0 && config.lightningEnabled) {
      restrikeCooldown -= dt;
      if (restrikeCooldown <= 0) {
        restrikeCooldown = 0.055 + Math.random() * 0.03;
        emitMouthLightningStrike(s, false);
      }
    }

    if (Math.random() < (0.28 + chargeLevel * 0.24 + surgeLevel * 0.35)) {
      const emitIdx = Math.random() < 0.55 ? 9 : (Math.random() < 0.5 ? N - 1 : Math.floor(Math.random() * 14) + 4);
      const seg = elems[emitIdx];
      const ang = Math.random() * Math.PI * 2;
      const spd = 1.1 + Math.random() * 2.4;
      spawnElectricSpark(
        seg.x + (Math.random() - 0.5) * 16 * s,
        seg.y + (Math.random() - 0.5) * 16 * s,
        Math.cos(ang) * spd,
        Math.sin(ang) * spd,
        (Math.random() * 1.3 + 0.65) * s,
        0.028 + Math.random() * 0.022
      );
    }

    drawPelvicFins(16, elapsed);
    drawMainWings(9, elapsed);
    drawArmoredBody(s, elapsed);
    drawChestStormCore(s, elapsed);
    drawTailSpear(s, elapsed);
    drawDragonHead(s);

    if (strikeTimer > 0 && config.lightningEnabled) {
      const pose = computeSnoutPose(s);
      const env = Math.min(1, strikeTimer / 0.24);
      const flashSz = 56 * s * (0.65 + 0.45 * Math.random()) * env;
      ctx.save();
      ctx.globalCompositeOperation = 'lighter';
      ctx.globalAlpha = Math.min(1, 0.88 * env * config.intensity);
      ctx.drawImage(coreSprite, pose.snoutX - flashSz * 0.5, pose.snoutY - flashSz * 0.5, flashSz, flashSz);
      ctx.restore();
    }

    // Crisp additive directional electric sparks (hot core + velocity streak)
    ctx.save();
    ctx.globalCompositeOperation = 'lighter';
    ctx.lineCap = 'round';
    for (let i = particles.length - 1; i >= 0; i--) {
      const p = particles[i];
      p.x += p.vx * dtScale;
      p.y += p.vy * dtScale;
      p.vx *= 0.96;
      p.vy *= 0.96;
      p.life -= p.decay * dtScale;
      if (p.life <= 0) {
        particles.splice(i, 1);
        continue;
      }
      const alpha = Math.min(1, p.life * 0.92 * config.intensity);
      const dSize = p.radius * (0.4 + p.life * 0.8) * 3.6;
      ctx.globalAlpha = alpha * 0.72;
      ctx.drawImage(sparkSprite, p.x - dSize * 0.5, p.y - dSize * 0.5, dSize, dSize);

      const spd = Math.hypot(p.vx, p.vy);
      if (spd > 0.35) {
        const tailLen = Math.min(14 * s, spd * 2.6) * p.life;
        const nx = p.vx / spd;
        const ny = p.vy / spd;
        ctx.strokeStyle = config.theme.accentGold;
        ctx.globalAlpha = alpha * 0.85;
        ctx.lineWidth = Math.max(0.8, p.radius * 0.65);
        ctx.beginPath();
        ctx.moveTo(p.x - nx * tailLen, p.y - ny * tailLen);
        ctx.lineTo(p.x + nx * 1.5, p.y + ny * 1.5);
        ctx.stroke();

        ctx.strokeStyle = config.theme.accentCore;
        ctx.globalAlpha = alpha;
        ctx.lineWidth = Math.max(0.5, p.radius * 0.3);
        ctx.stroke();
      }
    }
    ctx.restore();
    ctx.globalAlpha = 1;

    for (let i = activeArcs.length - 1; i >= 0; i--) {
      const arc = activeArcs[i];
      arc.life -= dt;
      if (arc.life <= 0) {
        activeArcs.splice(i, 1);
        continue;
      }
      if (config.lightningEnabled)
        renderForkedArc(arc);
    }
  }

  requestAnimationFrame(animate);

  const toggleSettingsBtn = document.getElementById('toggleSettingsBtn');
  const settingsPanel = document.getElementById('settingsPanel');
  const speedSlider = document.getElementById('speedSlider');
  const speedValue = document.getElementById('speedValue');
  const sizeSlider = document.getElementById('sizeSlider');
  const sizeValue = document.getElementById('sizeValue');
  const toggleLightningBtn = document.getElementById('toggleLightningBtn');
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

  toggleLightningBtn.addEventListener('click', () => {
    config.lightningEnabled = !config.lightningEnabled;
    toggleLightningBtn.classList.toggle('on', config.lightningEnabled);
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

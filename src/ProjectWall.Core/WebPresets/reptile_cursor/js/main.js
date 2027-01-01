(() => {
  'use strict';

  const canvas = document.getElementById('c');
  const ctx = canvas.getContext('2d', { alpha: false });
  const toggleSettingsBtn = document.getElementById('toggleSettingsBtn');
  const settingsPanel = document.getElementById('settingsPanel');
  const formBadge = document.getElementById('formBadge');
  const versionBtns = document.querySelectorAll('.version-btn');
  const speedSlider = document.getElementById('speedSlider');
  const speedValue = document.getElementById('speedValue');
  const sizeSlider = document.getElementById('sizeSlider');
  const sizeValue = document.getElementById('sizeValue');
  const toggleFxBtn = document.getElementById('toggleFxBtn');
  const toggleDartBtn = document.getElementById('toggleDartBtn');
  const toggleCrackBtn = document.getElementById('toggleCrackBtn');
  const togglePersistCrackBtn = document.getElementById('togglePersistCrackBtn');
  const testJumpBtn = document.getElementById('testJumpBtn');
  const clearCrackBtn = document.getElementById('clearCrackBtn');

  function syncCrackActionState() {
    if (clearCrackBtn) {
      clearCrackBtn.disabled = !activeCrack;
    }
  }

  const VERSIONS = {
    ghost: {
      id: 'ghost',
      badge: 'GHOST ALBINO',
      accentHex: '#cbd5e1',
      underShadow: '#05070c',
      plateTopA: '#f8fafc',
      plateTopB: '#d8dee9',
      plateTopC: '#64748b',
      plateBotA: '#cbd5e1',
      plateBotB: '#475569',
      plateBotC: '#0f172a',
      headTopA: '#f8fafc',
      headTopB: '#cbd5e1',
      headBotA: '#94a3b8',
      headBotB: '#334155',
      bevel: '#f8fafc',
      bevelSoft: 'rgba(226, 232, 240, 0.72)',
      membraneTint: '#94a3b8',
      keel: '#ffffff',
      spiracle: '#090d16',
      legOuter: '#0b0f17',
      legFemur: '#cbd5e1',
      legTibia: '#94a3b8',
      legHighlight: '#ffffff',
      claw: '#1e293b',
      jointBand: '#0f172a',
      antDark: '#334155',
      antLight: '#e2e8f0',
      eyeIris: '#334155',
      eyePupil: '#020617',
      eyeGleam: '#ffffff',
      dustTint: '#cbd5e1',
      rippleTint: '#94a3b8',
      fangBase: '#475569',
      fangTip: '#0f172a',
      hasOcularEyes: false,
      hasThornySpines: false,
      hasCarapaceSheen: true
    },
    ocular: {
      id: 'ocular',
      badge: 'OCULAR CREEPER',
      accentHex: '#e11d48',
      underShadow: '#060408',
      plateTopA: '#e7e5e4',
      plateTopB: '#78716c',
      plateTopC: '#292524',
      plateBotA: '#57534e',
      plateBotB: '#26212b',
      plateBotC: '#0b0810',
      headTopA: '#d6d3d1',
      headTopB: '#57534e',
      headBotA: '#44403c',
      headBotB: '#1c1917',
      bevel: '#e7e5e4',
      bevelSoft: 'rgba(214, 211, 209, 0.58)',
      membraneTint: '#881337',
      keel: '#d6d3d1',
      spiracle: '#0c0a09',
      legOuter: '#0c0a0f',
      legFemur: '#57534e',
      legTibia: '#a8a29e',
      legHighlight: '#e7e5e4',
      claw: '#1c1917',
      jointBand: '#09090b',
      antDark: '#292524',
      antLight: '#a8a29e',
      eyeIris: '#9f1239',
      eyePupil: '#09040a',
      eyeGleam: '#ffffff',
      dustTint: '#a8a29e',
      rippleTint: '#be123c',
      fangBase: '#44403c',
      fangTip: '#0c0a09',
      hasOcularEyes: true,
      hasThornySpines: true,
      hasCarapaceSheen: false
    },
    tiger: {
      id: 'tiger',
      badge: 'TIGER JUNGLE',
      accentHex: '#eab308',
      underShadow: '#090302',
      plateTopA: '#6b2316',
      plateTopB: '#3c120b',
      plateTopC: '#1a0705',
      plateBotA: '#4a170e',
      plateBotB: '#230a06',
      plateBotC: '#0d0302',
      headTopA: '#dc2626',
      headTopB: '#7f1d1d',
      headBotA: '#991b1b',
      headBotB: '#3b0a0a',
      bevel: '#d97706',
      bevelSoft: 'rgba(217, 119, 6, 0.65)',
      membraneTint: '#92400e',
      keel: '#fbbf24',
      spiracle: '#120402',
      legOuter: '#140903',
      legFemur: '#ca8a04',
      legTibia: '#facc15',
      legHighlight: '#fef08a',
      claw: '#1c1917',
      jointBand: '#1c0f05',
      antDark: '#450a0a',
      antLight: '#dc2626',
      eyeIris: '#d97706',
      eyePupil: '#0c0402',
      eyeGleam: '#ffffff',
      dustTint: '#d6b88d',
      rippleTint: '#ca8a04',
      fangBase: '#7f1d1d',
      fangTip: '#0f0503',
      hasOcularEyes: false,
      hasThornySpines: false,
      hasCarapaceSheen: true
    },
    jewel: {
      id: 'jewel',
      badge: 'JEWEL SCARAB',
      accentHex: '#10b981',
      underShadow: '#020c09',
      plateTopA: '#10b981',
      plateTopB: '#047857',
      plateTopC: '#064e3b',
      plateBotA: '#059669',
      plateBotB: '#064e3b',
      plateBotC: '#022219',
      headTopA: '#34d399',
      headTopB: '#059669',
      headBotA: '#047857',
      headBotB: '#022c22',
      bevel: '#6ee7b7',
      bevelSoft: 'rgba(110, 231, 183, 0.68)',
      membraneTint: '#0f766e',
      keel: '#d97706',
      spiracle: '#021a14',
      legOuter: '#060919',
      legFemur: '#4338ca',
      legTibia: '#06b6d4',
      legHighlight: '#67e8f9',
      claw: '#0f172a',
      jointBand: '#1e1b4b',
      antDark: '#064e3b',
      antLight: '#34d399',
      eyeIris: '#d97706',
      eyePupil: '#021a14',
      eyeGleam: '#ffffff',
      dustTint: '#6ee7b7',
      rippleTint: '#0d9488',
      fangBase: '#065f46',
      fangTip: '#04120e',
      hasOcularEyes: false,
      hasThornySpines: false,
      hasCarapaceSheen: true
    }
  };

  const STORAGE_KEY = 'pw.armored_centipede.v2';

  const config = {
    versionKey: 'ghost',
    theme: VERSIONS.ghost,
    speed: 1.0,
    scale: 1.0,
    intensity: 1.0,
    cursorReactive: true,
    fxEnabled: true,
    dartEnabled: true,
    crackEnabled: true,
    persistCrack: false
  };

  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (raw) {
      const saved = JSON.parse(raw);
      if (saved && typeof saved === 'object') {
        if (typeof saved.versionKey === 'string' && VERSIONS[saved.versionKey]) {
          config.versionKey = saved.versionKey;
          config.theme = VERSIONS[saved.versionKey];
        }
        if (typeof saved.speed === 'number') config.speed = Math.max(0.4, Math.min(2.2, saved.speed));
        if (typeof saved.scale === 'number') config.scale = Math.max(0.6, Math.min(1.6, saved.scale));
        if (typeof saved.fxEnabled === 'boolean') config.fxEnabled = saved.fxEnabled;
        if (typeof saved.dartEnabled === 'boolean') config.dartEnabled = saved.dartEnabled;
        if (typeof saved.crackEnabled === 'boolean') config.crackEnabled = saved.crackEnabled;
        if (typeof saved.persistCrack === 'boolean') config.persistCrack = saved.persistCrack;
      }
    }
  } catch {
  }

  let openPanelOnStart = false;
  let cleanCapture = false;
  let crackOnStart = false;
  if (window.location && window.location.hash) {
    const parts = window.location.hash.replace('#', '').split(',');
    for (const part of parts) {
      if (VERSIONS[part]) {
        config.versionKey = part;
        config.theme = VERSIONS[part];
      } else if (part === 'panel') {
        openPanelOnStart = true;
      } else if (part === 'clean') {
        cleanCapture = true;
      } else if (part === 'crack') {
        crackOnStart = true;
      }
    }
  }

  function saveState() {
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify({
        versionKey: config.versionKey,
        speed: config.speed,
        scale: config.scale,
        fxEnabled: config.fxEnabled,
        dartEnabled: config.dartEnabled,
        crackEnabled: config.crackEnabled,
        persistCrack: config.persistCrack
      }));
    } catch {
    }
  }

  let dustSprite = null;
  let plateGradTop = null;
  let plateGradBot = null;
  let headGradTop = null;
  let headGradBot = null;
  let fangGrad = null;
  let ocularIrisGrad = null;

  function makeSoftDustSprite(size, innerCol, outerCol) {
    const off = document.createElement('canvas');
    off.width = size;
    off.height = size;
    const octx = off.getContext('2d');
    const half = size * 0.5;
    const grad = octx.createRadialGradient(half, half, 0, half, half, half);
    grad.addColorStop(0, innerCol);
    grad.addColorStop(0.45, outerCol + '66');
    grad.addColorStop(1, outerCol + '00');
    octx.fillStyle = grad;
    octx.fillRect(0, 0, size, size);
    return off;
  }

  function rebuildThemeAssets() {
    const t = config.theme;

    plateGradTop = ctx.createLinearGradient(12, -22, -14, 0);
    plateGradTop.addColorStop(0, t.plateTopA);
    plateGradTop.addColorStop(0.55, t.plateTopB);
    plateGradTop.addColorStop(1, t.plateTopC);

    plateGradBot = ctx.createLinearGradient(12, 22, -14, 0);
    plateGradBot.addColorStop(0, t.plateBotA);
    plateGradBot.addColorStop(0.58, t.plateBotB);
    plateGradBot.addColorStop(1, t.plateBotC);

    headGradTop = ctx.createLinearGradient(26, -15, -12, 0);
    headGradTop.addColorStop(0, t.headTopA);
    headGradTop.addColorStop(0.65, t.headTopB);
    headGradTop.addColorStop(1, t.plateTopC);

    headGradBot = ctx.createLinearGradient(26, 15, -12, 0);
    headGradBot.addColorStop(0, t.headBotA);
    headGradBot.addColorStop(0.65, t.headBotB);
    headGradBot.addColorStop(1, t.plateBotC);

    fangGrad = ctx.createLinearGradient(0, 0, 26, 0);
    fangGrad.addColorStop(0, t.fangBase);
    fangGrad.addColorStop(0.65, t.fangTip);
    fangGrad.addColorStop(1, '#050505');

    ocularIrisGrad = ctx.createRadialGradient(0, 0, 1, 0, 0, 9);
    ocularIrisGrad.addColorStop(0, '#fecdd3');
    ocularIrisGrad.addColorStop(0.38, '#e11d48');
    ocularIrisGrad.addColorStop(0.76, '#881337');
    ocularIrisGrad.addColorStop(1, '#3b0718');

    dustSprite = makeSoftDustSprite(22, '#ffffff', t.dustTint);
  }

  let width = 1;
  let height = 1;
  let dpr = 1;

  // Baked offscreen layer for ultra-realistic broken laptop LCD glass effect
  const crackCanvas = document.createElement('canvas');
  const crackCtx = crackCanvas.getContext('2d');
  let activeCrack = null;
  let screenShake = 0;

  function resize() {
    const prevW = width;
    const prevH = height;
    dpr = Math.min(window.devicePixelRatio || 1, 1.25);
    width = Math.max(1, window.innerWidth);
    height = Math.max(1, window.innerHeight);
    canvas.width = Math.max(1, Math.round(width * dpr));
    canvas.height = Math.max(1, Math.round(height * dpr));
    canvas.style.width = width + 'px';
    canvas.style.height = height + 'px';
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';
    ctx.fillStyle = '#000000';
    ctx.fillRect(0, 0, width, height);

    crackCanvas.width = canvas.width;
    crackCanvas.height = canvas.height;
    crackCtx.setTransform(dpr, 0, 0, dpr, 0, 0);
    crackCtx.lineCap = 'round';
    crackCtx.lineJoin = 'round';

    if (activeCrack) {
      const rx = prevW > 1 ? activeCrack.nx : 0.5;
      const ry = prevH > 1 ? activeCrack.ny : 0.48;
      renderBrokenLcdLayer(rx * width, ry * height, activeCrack.seed);
    }
  }

  function makeRng(seed) {
    let a = seed >>> 0;
    return () => {
      a = (a + 0x6d2b79f5) | 0;
      let t = Math.imul(a ^ (a >>> 15), 1 | a);
      t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
      return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
  }

  function clamp(v, lo, hi) {
    return v < lo ? lo : (v > hi ? hi : v);
  }

  function renderBrokenLcdLayer(ix, iy, seed) {
    const rng = makeRng(seed);
    const minDim = Math.min(width, height);
    const cctx = crackCtx;

    cctx.clearRect(0, 0, width, height);

    // 1. Subtle diagonal ambient glass glare across the dark display (keeps most of screen dark & usable)
    const glareGrad = cctx.createLinearGradient(width * 0.05, 0, width * 0.84, height * 0.88);
    glareGrad.addColorStop(0, 'rgba(214, 228, 246, 0.028)');
    glareGrad.addColorStop(0.24, 'rgba(196, 214, 236, 0.012)');
    glareGrad.addColorStop(0.52, 'rgba(0, 0, 0, 0)');
    glareGrad.addColorStop(0.82, 'rgba(176, 198, 226, 0.008)');
    glareGrad.addColorStop(1, 'rgba(0, 0, 0, 0)');
    cctx.fillStyle = glareGrad;
    cctx.fillRect(0, 0, width, height);

    // 2. Distribute 3 natural impact points (1 primary center strike + 2 asymmetric secondary points)
    const padX = Math.max(90, width * 0.14);
    const padY = Math.max(70, height * 0.14);
    const signX = rng() < 0.5 ? -1 : 1;
    const signY = rng() < 0.5 ? -1 : 1;
    const impacts = [
      {
        x: ix,
        y: iy,
        rayCount: 15 + ((rng() * 4) | 0),
        maxReach: Math.max(210, minDim * 0.54),
        thickScale: 1.0,
        hoopSteps: 7,
        coreR: 7.5
      },
      {
        x: clamp(ix + signX * width * (0.14 + rng() * 0.11), padX, width - padX),
        y: clamp(iy + signY * height * (0.10 + rng() * 0.12), padY, height - padY),
        rayCount: 10 + ((rng() * 3) | 0),
        maxReach: Math.max(120, minDim * 0.30),
        thickScale: 0.78,
        hoopSteps: 5,
        coreR: 5.2
      },
      {
        x: clamp(ix - signX * width * (0.15 + rng() * 0.12), padX, width - padX),
        y: clamp(iy - signY * height * (0.08 + rng() * 0.12), padY, height - padY),
        rayCount: 7 + ((rng() * 3) | 0),
        maxReach: Math.max(85, minDim * 0.19),
        thickScale: 0.65,
        hoopSteps: 3,
        coreR: 4.0
      }
    ];

    const fractureSegments = [];
    const shardPolys = [];
    const intersections = [];

    function pointOnRay(ray, targetR) {
      if (targetR <= 0) return ray.pts[0];
      const pts = ray.pts;
      for (let k = 1; k < pts.length; k++) {
        if (pts[k].r >= targetR) {
          const a = pts[k - 1];
          const b = pts[k];
          const span = Math.max(0.001, b.r - a.r);
          const f = (targetR - a.r) / span;
          return { x: a.x + (b.x - a.x) * f, y: a.y + (b.y - a.y) * f };
        }
      }
      return null;
    }

    for (let impIdx = 0; impIdx < impacts.length; impIdx++) {
      const imp = impacts[impIdx];
      const primaryRays = [];
      let angleCursor = rng() * Math.PI * 2;
      const rawAngles = [];
      for (let i = 0; i < imp.rayCount; i++) {
        const stepAng = ((Math.PI * 2) / imp.rayCount) * (0.54 + rng() * 0.92);
        angleCursor += stepAng;
        rawAngles.push(angleCursor);
      }
      rawAngles.sort((a, b) => a - b);

      for (let i = 0; i < imp.rayCount; i++) {
        const baseAng = rawAngles[i];
        const tierRoll = rng();
        let rayLen;
        let baseThick;
        if (tierRoll < 0.30) {
          rayLen = imp.maxReach * (0.72 + rng() * 0.44);
          baseThick = (1.22 + rng() * 0.28) * imp.thickScale;
        } else if (tierRoll < 0.72) {
          rayLen = imp.maxReach * (0.36 + rng() * 0.32);
          baseThick = (0.92 + rng() * 0.26) * imp.thickScale;
        } else {
          rayLen = imp.maxReach * (0.14 + rng() * 0.20);
          baseThick = (0.68 + rng() * 0.22) * imp.thickScale;
        }

        const pts = [{ x: imp.x, y: imp.y, r: 0 }];
        let cx = imp.x;
        let cy = imp.y;
        let ang = baseAng;
        let distWalked = 0;

        while (distWalked < rayLen) {
          const stepLen = 5.0 + rng() * 8.5;
          distWalked += stepLen;
          const u = Math.min(1, distWalked / rayLen);

          if (rng() < 0.24) {
            ang += (rng() - 0.5) * 0.36;
          } else {
            ang += (rng() - 0.5) * 0.13;
          }

          const nx = cx + Math.cos(ang) * stepLen;
          const ny = cy + Math.sin(ang) * stepLen;
          const thick = Math.max(0.22, baseThick * Math.pow(1 - u * 0.84, 1.15));

          fractureSegments.push({
            x0: cx,
            y0: cy,
            x1: nx,
            y1: ny,
            w: thick,
            rMid: distWalked - stepLen * 0.5,
            maxReach: imp.maxReach,
            tier: 1
          });
          pts.push({ x: nx, y: ny, r: distWalked });

          if (u > 0.10 && u < 0.84 && rng() < (u < 0.45 ? 0.22 : 0.12)) {
            const branchSide = rng() < 0.5 ? -1 : 1;
            let bAng = ang + branchSide * (0.28 + rng() * 0.54);
            const bLen = (rayLen - distWalked) * (0.26 + rng() * 0.44);
            let bx = nx;
            let by = ny;
            let bWalked = 0;
            const bBaseW = Math.max(0.36, thick * 0.72);

            if (impIdx <= 1 && rng() < 0.25) {
              intersections.push({ x: nx, y: ny, r: 18 + rng() * 24, tint: rng() });
            }

            while (bWalked < bLen && bLen > 12) {
              const bStep = 5.0 + rng() * 7.5;
              bWalked += bStep;
              const bu = Math.min(1, bWalked / bLen);
              bAng += (rng() - 0.5) * 0.18;
              const bnx = bx + Math.cos(bAng) * bStep;
              const bny = by + Math.sin(bAng) * bStep;
              const bw = Math.max(0.20, bBaseW * (1 - bu * 0.74));

              fractureSegments.push({
                x0: bx,
                y0: by,
                x1: bnx,
                y1: bny,
                w: bw,
                rMid: distWalked + bWalked * 0.5,
                maxReach: imp.maxReach,
                tier: 2
              });

              if (bu > 0.15 && bu < 0.80 && rng() < 0.14) {
                const tAng = bAng + (rng() < 0.5 ? -1 : 1) * (0.34 + rng() * 0.65);
                const tLen = 8 + rng() * 22;
                const midX = bnx + Math.cos(tAng) * tLen * 0.52;
                const midY = bny + Math.sin(tAng) * tLen * 0.52;
                const endX = midX + Math.cos(tAng + (rng() - 0.5) * 0.35) * tLen * 0.48;
                const endY = midY + Math.sin(tAng + (rng() - 0.5) * 0.35) * tLen * 0.48;
                fractureSegments.push({ x0: bnx, y0: bny, x1: midX, y1: midY, w: 0.32, rMid: distWalked + bWalked, maxReach: imp.maxReach, tier: 3 });
                fractureSegments.push({ x0: midX, y0: midY, x1: endX, y1: endY, w: 0.22, rMid: distWalked + bWalked + tLen * 0.5, maxReach: imp.maxReach, tier: 3 });
              }

              bx = bnx;
              by = bny;
            }
          }

          cx = nx;
          cy = ny;
        }

        primaryRays.push({ angle: baseAng, len: rayLen, pts });
      }

      const hoopRadiiAll = [15, 26, 42, 64, 92, 126, 168];
      const hoopCount = Math.min(hoopRadiiAll.length, imp.hoopSteps);
      for (let hIdx = 0; hIdx < hoopCount; hIdx++) {
        const baseR = hoopRadiiAll[hIdx] * Math.max(0.84, Math.min(1.26, minDim / 900)) * imp.thickScale;
        const connectChance = hIdx <= 2 ? 0.80 : (hIdx <= 4 ? 0.52 : 0.24);

        for (let i = 0; i < imp.rayCount; i++) {
          const rayA = primaryRays[i];
          const rayB = primaryRays[(i + 1) % imp.rayCount];
          const rA = baseR * (0.86 + rng() * 0.28);
          const rB = baseR * (0.86 + rng() * 0.28);
          const pA = pointOnRay(rayA, rA);
          const pB = pointOnRay(rayB, rB);
          if (!pA || !pB) continue;

          if (hIdx >= 1 && hIdx <= 4 && rng() < 0.40) {
            const rPrev = hoopRadiiAll[hIdx - 1] * Math.max(0.84, Math.min(1.26, minDim / 900)) * imp.thickScale * (0.9 + rng() * 0.2);
            const p0 = pointOnRay(rayA, rPrev) || { x: imp.x, y: imp.y };
            const p1 = pointOnRay(rayB, rPrev) || { x: imp.x, y: imp.y };
            shardPolys.push({
              poly: [p0, pA, pB, p1],
              cx: (p0.x + pA.x + pB.x + p1.x) * 0.25,
              cy: (p0.y + pA.y + pB.y + p1.y) * 0.25,
              impX: imp.x,
              impY: imp.y,
              radius: baseR,
              tiltAng: rng() * Math.PI * 2,
              glint: 0.018 + rng() * 0.040,
              refractShift: (rng() < 0.5 ? -1 : 1) * (1.6 + rng() * 2.4),
              bleedTint: rng()
            });
          }

          if (rng() > connectChance) continue;

          const steps = 4 + ((rng() * 3) | 0);
          const partialStop = hIdx >= 4 && rng() < 0.35 ? (0.45 + rng() * 0.4) : 1.0;
          const bow = (rng() - 0.5) * 0.16;
          let prevPt = pA;
          const dx = pB.x - pA.x;
          const dy = pB.y - pA.y;
          const segSpan = Math.hypot(dx, dy);
          if (segSpan < 3) continue;
          const perpX = -dy / segSpan;
          const perpY = dx / segSpan;

          for (let sIdx = 1; sIdx <= steps; sIdx++) {
            const f = (sIdx / steps) * partialStop;
            const jitter = (sIdx === steps && partialStop === 1.0) ? 0 : (rng() - 0.5) * Math.min(4.0, segSpan * 0.12);
            const arch = Math.sin(f * Math.PI) * segSpan * bow;
            const nextPt = {
              x: pA.x + dx * f + perpX * (arch + jitter),
              y: pA.y + dy * f + perpY * (arch + jitter)
            };
            const hoopW = Math.max(0.24, (hIdx <= 2 ? 0.78 : 0.54) * imp.thickScale * (0.82 + rng() * 0.34));
            fractureSegments.push({
              x0: prevPt.x,
              y0: prevPt.y,
              x1: nextPt.x,
              y1: nextPt.y,
              w: hoopW,
              rMid: baseR,
              maxReach: imp.maxReach,
              tier: 2
            });
            prevPt = nextPt;
          }
        }
      }
    }

    // 3. Build vertical damaged LCD pixel columns anchored to impact points & fracture intersections
    const colPalette = [
      { rgb: '240, 248, 255', kind: 'white' },
      { rgb: '96, 165, 250', kind: 'blue' },
      { rgb: '56, 189, 248', kind: 'cyan' },
      { rgb: '167, 139, 250', kind: 'purple' },
      { rgb: '34, 211, 238', kind: 'cyan' },
      { rgb: '129, 140, 248', kind: 'blue' },
      { rgb: '192, 132, 252', kind: 'purple' }
    ];
    const vCols = [];
    const colCounts = [13, 6, 4];
    const colSpreads = [48, 30, 18];

    for (let impIdx = 0; impIdx < impacts.length; impIdx++) {
      const imp = impacts[impIdx];
      const count = colCounts[impIdx];
      const spread = colSpreads[impIdx];
      for (let c = 0; c < count; c++) {
        const offset = (rng() - 0.5) * 2 * spread;
        const x = Math.round(clamp(imp.x + offset, 4, width - 4)) + 0.5;
        const spanRoll = rng();
        let y0 = 0;
        let y1 = height;
        let anchorDrop = false;
        if (spanRoll < 0.52) {
          y0 = clamp(imp.y + (rng() - 0.5) * 26, 0, height - 20);
          y1 = height;
          anchorDrop = true;
        } else if (spanRoll < 0.72) {
          y0 = 0;
          y1 = clamp(imp.y + (rng() - 0.5) * 26, 20, height);
          anchorDrop = true;
        } else if (spanRoll < 0.84) {
          const halfH = 70 + rng() * (height * 0.34);
          y0 = clamp(imp.y - halfH * 0.35, 0, height);
          y1 = clamp(imp.y + halfH * 0.65, 0, height);
          anchorDrop = true;
        }

        const isBright = rng() < 0.28;
        const spec = colPalette[(rng() * colPalette.length) | 0];
        const w = isBright ? (0.85 + rng() * 0.75) : (0.55 + rng() * 0.55);
        const alpha = isBright ? (0.44 + rng() * 0.36) : (0.10 + rng() * 0.20);
        const hasSplit = rng() < 0.55;
        const splitY = imp.y + (rng() - 0.5) * 75;
        const splitAlphaMul = 0.35 + rng() * 0.45;
        const hasRgbCompanion = rng() < 0.36;
        const companionSpec = colPalette[(rng() * colPalette.length) | 0];

        vCols.push({
          x, y0, y1, w,
          rgb: spec.rgb,
          alpha,
          isBright,
          anchorDrop,
          anchorY: imp.y,
          hasSplit,
          splitY,
          splitAlphaMul,
          hasRgbCompanion,
          companionRgb: companionSpec.rgb,
          seedOffset: rng() * 100
        });
      }
    }

    function drawVerticalColumn(targetCtx, col, xShift, alphaScale) {
      const x = col.x + xShift;
      const top = col.y0;
      const bot = col.y1;
      if (bot - top < 4) return;

      const aMain = col.alpha * alphaScale;
      if (col.hasSplit && col.splitY > top + 8 && col.splitY < bot - 8) {
        targetCtx.strokeStyle = `rgba(${col.rgb}, ${aMain.toFixed(3)})`;
        targetCtx.lineWidth = col.w;
        targetCtx.beginPath();
        targetCtx.moveTo(x, top);
        targetCtx.lineTo(x, col.splitY);
        targetCtx.stroke();

        targetCtx.strokeStyle = `rgba(${col.rgb}, ${(aMain * col.splitAlphaMul).toFixed(3)})`;
        targetCtx.lineWidth = Math.max(0.45, col.w * 0.85);
        targetCtx.beginPath();
        targetCtx.moveTo(x, col.splitY + 1);
        targetCtx.lineTo(x, bot);
        targetCtx.stroke();
      } else {
        targetCtx.strokeStyle = `rgba(${col.rgb}, ${aMain.toFixed(3)})`;
        targetCtx.lineWidth = col.w;
        targetCtx.beginPath();
        targetCtx.moveTo(x, top);
        targetCtx.lineTo(x, bot);
        targetCtx.stroke();
      }

      if (col.hasRgbCompanion) {
        targetCtx.strokeStyle = `rgba(${col.companionRgb}, ${(aMain * 0.52).toFixed(3)})`;
        targetCtx.lineWidth = 0.65;
        targetCtx.beginPath();
        targetCtx.moveTo(x + 1.25, top);
        targetCtx.lineTo(x + 1.25, bot);
        targetCtx.stroke();
      }
    }

    // Draw base LCD damaged vertical columns (with natural pixel intensity variation ticks)
    for (let i = 0; i < vCols.length; i++) {
      const col = vCols[i];
      drawVerticalColumn(cctx, col, 0, 1.0);

      // Subtle subpixel noise/breaks along damaged columns so they look like LCD matrix failures
      const tickCount = col.isBright ? 10 : 5;
      const span = col.y1 - col.y0;
      for (let t = 0; t < tickCount; t++) {
        const ty = col.y0 + rng() * span;
        const th = 2 + rng() * 14;
        if (rng() < 0.45) {
          cctx.fillStyle = 'rgba(0, 0, 0, 0.55)';
          cctx.fillRect(col.x - 1, ty, col.w + 2, th * 0.5);
        } else {
          cctx.fillStyle = `rgba(${col.rgb}, ${(col.alpha * 0.95).toFixed(3)})`;
          cctx.fillRect(col.x - col.w * 0.5, ty, col.w, th);
        }
      }

      if (col.anchorDrop) {
        const dotG = cctx.createRadialGradient(col.x, col.anchorY, 0.3, col.x, col.anchorY, 2.2);
        dotG.addColorStop(0, `rgba(${col.rgb}, ${(col.alpha * 0.65).toFixed(3)})`);
        dotG.addColorStop(1, 'rgba(0, 0, 0, 0)');
        cctx.fillStyle = dotG;
        cctx.beginPath();
        cctx.arc(col.x, col.anchorY, 2.2, 0, Math.PI * 2);
        cctx.fill();
      }
    }

    // 4. Tilted glass shards: optical refraction of underlying vertical columns + facet reflections + shard bleed
    for (let i = 0; i < shardPolys.length; i++) {
      const sh = shardPolys[i];
      cctx.save();
      cctx.beginPath();
      cctx.moveTo(sh.poly[0].x, sh.poly[0].y);
      for (let k = 1; k < sh.poly.length; k++) {
        cctx.lineTo(sh.poly[k].x, sh.poly[k].y);
      }
      cctx.closePath();
      cctx.clip();

      // Refract nearby vertical LCD pixel columns through tilted cracked cover glass
      for (let c = 0; c < vCols.length; c++) {
        const col = vCols[c];
        if (Math.abs(col.x - sh.cx) < 85) {
          drawVerticalColumn(cctx, col, sh.refractShift, 0.42);
        }
      }

      // Subtle oblique glass reflection on tilted facet
      const gLen = 26 + sh.radius * 0.36;
      const g = cctx.createLinearGradient(
        sh.cx - Math.cos(sh.tiltAng) * gLen,
        sh.cy - Math.sin(sh.tiltAng) * gLen,
        sh.cx + Math.cos(sh.tiltAng) * gLen,
        sh.cy + Math.sin(sh.tiltAng) * gLen
      );
      g.addColorStop(0, `rgba(218, 232, 248, ${sh.glint.toFixed(4)})`);
      g.addColorStop(0.55, `rgba(150, 172, 202, ${(sh.glint * 0.24).toFixed(4)})`);
      g.addColorStop(1, 'rgba(0, 0, 0, 0)');
      cctx.fillStyle = g;
      cctx.fillRect(sh.cx - gLen * 1.4, sh.cy - gLen * 1.4, gLen * 2.8, gLen * 2.8);

      // Subtle bruised LCD bleeding trapped inside inner shards
      if (sh.radius < 78 && sh.bleedTint < 0.65) {
        const bleedDist = Math.max(0, 1 - sh.radius / 84);
        const bleedR = 34 + sh.radius * 0.48;
        const bg = cctx.createRadialGradient(sh.impX, sh.impY, 1, sh.impX, sh.impY, bleedR);
        if (sh.bleedTint < 0.22) {
          bg.addColorStop(0, `rgba(59, 130, 246, ${(0.24 * bleedDist).toFixed(3)})`);
          bg.addColorStop(0.45, `rgba(29, 78, 216, ${(0.09 * bleedDist).toFixed(3)})`);
          bg.addColorStop(1, 'rgba(0, 0, 0, 0)');
        } else if (sh.bleedTint < 0.44) {
          bg.addColorStop(0, `rgba(139, 92, 246, ${(0.22 * bleedDist).toFixed(3)})`);
          bg.addColorStop(0.45, `rgba(91, 33, 182, ${(0.08 * bleedDist).toFixed(3)})`);
          bg.addColorStop(1, 'rgba(0, 0, 0, 0)');
        } else {
          bg.addColorStop(0, `rgba(232, 244, 255, ${(0.26 * bleedDist).toFixed(3)})`);
          bg.addColorStop(0.42, `rgba(34, 211, 238, ${(0.08 * bleedDist).toFixed(3)})`);
          bg.addColorStop(1, 'rgba(0, 0, 0, 0)');
        }
        cctx.fillStyle = bg;
        cctx.fillRect(sh.impX - bleedR, sh.impY - bleedR, bleedR * 2, bleedR * 2);
      }

      cctx.restore();
    }

    // 5. Subtle localized LCD bleeding at impact centers & selected fracture intersections
    for (let impIdx = 0; impIdx < impacts.length; impIdx++) {
      const imp = impacts[impIdx];
      const scaleR = impIdx === 0 ? 1.0 : (impIdx === 1 ? 0.68 : 0.48);
      const specs = [
        { ox: 6 * scaleR, oy: -4 * scaleR, r: 54 * scaleR, c0: 'rgba(37, 99, 235, 0.17)', c1: 'rgba(30, 64, 175, 0.06)' },
        { ox: -7 * scaleR, oy: 5 * scaleR, r: 50 * scaleR, c0: 'rgba(124, 58, 237, 0.15)', c1: 'rgba(88, 28, 135, 0.05)' },
        { ox: 0, oy: 0, r: 38 * scaleR, c0: 'rgba(238, 246, 255, 0.25)', c1: 'rgba(56, 189, 248, 0.07)' }
      ];
      for (let sIdx = 0; sIdx < specs.length; sIdx++) {
        const sp = specs[sIdx];
        const gx = imp.x + sp.ox;
        const gy = imp.y + sp.oy;
        const g = cctx.createRadialGradient(gx, gy, 1, gx, gy, sp.r);
        g.addColorStop(0, sp.c0);
        g.addColorStop(0.38, sp.c1);
        g.addColorStop(1, 'rgba(0, 0, 0, 0)');
        cctx.fillStyle = g;
        cctx.beginPath();
        cctx.arc(gx, gy, sp.r, 0, Math.PI * 2);
        cctx.fill();
      }
    }

    for (let i = 0; i < intersections.length && i < 4; i++) {
      const it = intersections[i];
      const g = cctx.createRadialGradient(it.x, it.y, 0.5, it.x, it.y, it.r);
      const col = it.tint < 0.35 ? '59, 130, 246' : (it.tint < 0.7 ? '139, 92, 246' : '34, 211, 238');
      g.addColorStop(0, `rgba(${col}, 0.14)`);
      g.addColorStop(0.45, `rgba(${col}, 0.045)`);
      g.addColorStop(1, 'rgba(0, 0, 0, 0)');
      cctx.fillStyle = g;
      cctx.beginPath();
      cctx.arc(it.x, it.y, it.r, 0, Math.PI * 2);
      cctx.fill();
    }

    // 6. Micro RGB pixel distortion clusters wedged near impact fractures
    const subpixelPalette = [
      'rgba(96, 165, 250, 0.48)',
      'rgba(167, 139, 250, 0.44)',
      'rgba(34, 211, 238, 0.42)',
      'rgba(236, 244, 255, 0.52)'
    ];
    for (let impIdx = 0; impIdx < impacts.length; impIdx++) {
      const imp = impacts[impIdx];
      const clusters = impIdx === 0 ? 6 : 3;
      for (let cluster = 0; cluster < clusters; cluster++) {
        const cAng = rng() * Math.PI * 2;
        const cRad = 8 + rng() * (impIdx === 0 ? 44 : 24);
        const px = Math.round(imp.x + Math.cos(cAng) * cRad);
        const py = Math.round(imp.y + Math.sin(cAng) * cRad);
        const cols = 3 + ((rng() * 6) | 0);
        const rows = 2 + ((rng() * 4) | 0);
        for (let r = 0; r < rows; r++) {
          for (let c = 0; c < cols; c++) {
            if (rng() < 0.36) continue;
            cctx.fillStyle = rng() < 0.24
              ? 'rgba(2, 4, 8, 0.88)'
              : subpixelPalette[(c + r + cluster) % subpixelPalette.length];
            cctx.fillRect(px + c * 2, py + r * 2, 1.3, 1.4);
          }
        }
      }
    }

    // 7. Multi-depth fine glass fracture rendering
    const lightX = -0.64;
    const lightY = -0.77;

    cctx.strokeStyle = 'rgba(0, 0, 0, 0.88)';
    for (let i = 0; i < fractureSegments.length; i++) {
      const seg = fractureSegments[i];
      cctx.lineWidth = seg.w * 1.45 + 0.50;
      cctx.beginPath();
      cctx.moveTo(seg.x0 + 0.8, seg.y0 + 0.8);
      cctx.lineTo(seg.x1 + 0.8, seg.y1 + 0.8);
      cctx.stroke();
    }

    for (let i = 0; i < fractureSegments.length; i++) {
      const seg = fractureSegments[i];
      if (seg.w < 0.44) continue;
      const dx = seg.x1 - seg.x0;
      const dy = seg.y1 - seg.y0;
      const len = Math.hypot(dx, dy) || 1;
      const nx = -dy / len;
      const ny = dx / len;
      const wallAlpha = clamp((seg.rMid < 95 ? 0.30 : 0.17) * (seg.w / 1.15), 0.08, 0.32);
      cctx.strokeStyle = `rgba(156, 178, 206, ${wallAlpha.toFixed(3)})`;
      cctx.lineWidth = Math.max(0.28, seg.w * 0.50);
      cctx.beginPath();
      cctx.moveTo(seg.x0 + nx * 1.1, seg.y0 + ny * 1.1);
      cctx.lineTo(seg.x1 + nx * 1.1, seg.y1 + ny * 1.1);
      cctx.stroke();
    }

    for (let i = 0; i < fractureSegments.length; i++) {
      const seg = fractureSegments[i];
      const dx = seg.x1 - seg.x0;
      const dy = seg.y1 - seg.y0;
      const len = Math.hypot(dx, dy) || 1;
      const nx = -dy / len;
      const ny = dx / len;
      const lightFacing = Math.abs(nx * lightX + ny * lightY);
      const centerProximity = clamp(1 - seg.rMid / 120, 0, 1);
      const distFade = clamp(1.06 - seg.rMid / (seg.maxReach * 1.20), 0.36, 1.0);
      const tierBoost = seg.tier === 1 ? 1.0 : (seg.tier === 2 ? 0.84 : 0.66);
      const edgeAlpha = clamp((0.20 + lightFacing * 0.56 + centerProximity * 0.22) * distFade * tierBoost, 0.12, 0.88);

      cctx.strokeStyle = (lightFacing > 0.58 && seg.rMid < 130) || centerProximity > 0.55
        ? `rgba(242, 247, 255, ${edgeAlpha.toFixed(3)})`
        : `rgba(198, 210, 228, ${edgeAlpha.toFixed(3)})`;
      cctx.lineWidth = seg.w;
      cctx.beginPath();
      cctx.moveTo(seg.x0, seg.y0);
      cctx.lineTo(seg.x1, seg.y1);
      cctx.stroke();
    }

    // 8. Jagged opaque dead-crystal puncture cores & fine glass powder specks at each impact
    for (let impIdx = 0; impIdx < impacts.length; impIdx++) {
      const imp = impacts[impIdx];
      const corePts = [];
      const coreSteps = 12;
      for (let k = 0; k < coreSteps; k++) {
        const a = (k / coreSteps) * Math.PI * 2;
        const r = imp.coreR * (0.48 + rng() * 0.72);
        corePts.push({ x: imp.x + Math.cos(a) * r, y: imp.y + Math.sin(a) * r });
      }
      cctx.fillStyle = '#020306';
      cctx.beginPath();
      cctx.moveTo(corePts[0].x, corePts[0].y);
      for (let k = 1; k < corePts.length; k++) {
        cctx.lineTo(corePts[k].x, corePts[k].y);
      }
      cctx.closePath();
      cctx.fill();

      cctx.strokeStyle = 'rgba(226, 236, 248, 0.50)';
      cctx.lineWidth = 0.7;
      cctx.stroke();

      const glintCount = impIdx === 0 ? 18 : 9;
      for (let k = 0; k < glintCount; k++) {
        const a = rng() * Math.PI * 2;
        const r = imp.coreR * 0.65 + Math.pow(rng(), 1.4) * (impIdx === 0 ? 28 : 16);
        const gx = imp.x + Math.cos(a) * r;
        const gy = imp.y + Math.sin(a) * r;
        cctx.fillStyle = `rgba(232, 241, 252, ${(0.22 + rng() * 0.45).toFixed(2)})`;
        cctx.beginPath();
        cctx.arc(gx, gy, 0.40 + rng() * 0.56, 0, Math.PI * 2);
        cctx.fill();
      }
    }
  }

  function triggerScreenCrack(ix, iy) {
    const seed = ((Math.random() * 0x7fffffff) | 0) ^ (Date.now() & 0x7fffffff);
    const nx = clamp(ix / Math.max(1, width), 0.25, 0.75);
    const ny = clamp(iy / Math.max(1, height), 0.25, 0.75);
    activeCrack = {
      nx,
      ny,
      seed,
      life: 11.2,
      maxLife: 11.2,
      flash: 1.0
    };
    renderBrokenLcdLayer(nx * width, ny * height, seed);
    screenShake = 1.0;
    syncCrackActionState();
  }

  function clearScreenCrack() {
    activeCrack = null;
    crackCtx.clearRect(0, 0, width, height);
    syncCrackActionState();
  }

  window.addEventListener('resize', resize);
  resize();
  rebuildThemeAssets();

  const pointer = { x: width * 0.72, y: height * 0.34 };
  let lastMouseX = pointer.x;
  let lastMouseY = pointer.y;
  let mouseStillMs = 0;
  const IDLE_PATROL_MS = 4500;

  let lungeBoost = 0;
  let jawFlare = 0;
  let jawSnapTimer = 0;

  function hideHint() {
    const hint = document.getElementById('hint');
    if (hint) hint.style.opacity = '0';
  }

  // 22-segment centipede spine initialized in a natural organic S-curve
  const N = 22;
  const BASE_SCALE = 1.22;
  const elems = Array.from({ length: N }, (_, i) => {
    const u = i / (N - 1);
    const sx = width * 0.62 - i * 22.5 * BASE_SCALE;
    const sy = height * 0.50 + Math.sin(u * Math.PI * 2.15) * 86;
    return {
      x: sx,
      y: sy,
      vx: sx,
      vy: sy,
      z: 0,
      vScale: BASE_SCALE,
      angle: 0,
      blinkTimer: 2.0 + (i * 0.37) % 4.5,
      blinkPhase: 0
    };
  });

  for (let i = 1; i < N; i++) {
    elems[i].angle = Math.atan2(elems[i - 1].y - elems[i].y, elems[i - 1].x - elems[i].x);
  }
  elems[0].angle = elems[1].angle;

  let headHeading = Math.atan2(pointer.y - elems[0].y, pointer.x - elems[0].x);
  let currentSpeed = 0;
  let gaitDist = 0;
  let twitchTimer = 1.8 + Math.random() * 2.4;
  let twitchBurst = 0;
  let twitchPause = 0;

  // Idle state machine: 'none' (tracking cursor) | 'roam' | 'coil' | 'probe' | 'stalk'
  let wasPatrol = false;
  let idleMode = 'roam';
  let idleStateTimer = 4.2;
  let idleStateElapsed = 0;
  let idleTargetX = width * 0.25;
  let idleTargetY = height * 0.28;
  let idleCoilSign = 1;
  let idlePerimeterSign = 1;
  let idleProbeLookSign = 1;
  let stalkBurstStarted = false;

  // Ballistic cursor-gap leap state
  let jumping = false;
  let jumpT = 0;
  let jumpDur = 0.42;
  let jumpCooldown = 0;
  let jumpStartX = elems[0].x;
  let jumpStartY = elems[0].y;
  let jumpEndX = elems[0].x;
  let jumpEndY = elems[0].y;
  let jumpPeakZ = 60;

  // Jump-at-screen glass impact state
  let faceJumping = false;
  let faceElapsed = 0;
  let faceDur = 1.34;
  let faceImpactFired = false;
  let faceTargetX = width * 0.5;
  let faceTargetY = height * 0.48;
  let faceScale = 1.0;
  const SCREEN_JUMP_INTERVAL = 12.0;
  let faceJumpTimer = SCREEN_JUMP_INTERVAL;

  // Twin spring-simulated 14-segment beaded antennae initialized in graceful forward curves
  const ANT_SEGS = 14;
  const antennae = [-1, 1].map((side) => {
    const h = elems[0];
    return Array.from({ length: ANT_SEGS }, (_, j) => {
      const u = j / (ANT_SEGS - 1);
      const a = h.angle + side * (0.34 + Math.sin(u * Math.PI * 0.85) * 0.32);
      const r = (24 + j * 6.2) * BASE_SCALE;
      return { x: h.x + Math.cos(a) * r, y: h.y + Math.sin(a) * r };
    });
  });

  const cerciAngles = [Math.PI - 0.34, Math.PI + 0.34];

  function renderScale() {
    return config.scale * BASE_SCALE;
  }

  function segLinkDist(i) {
    const u = i / (N - 1);
    if (i === 1) return 15.0 * renderScale();
    const rhythm = i % 2 === 0 ? 1.05 : 0.95;
    return (20.0 - u * 4.4) * rhythm * renderScale();
  }

  function segHalfWidth(i) {
    const u = (i - 1) / (N - 2);
    const collar = i === 1 ? -2.2 : 0;
    const arch = Math.sin(Math.pow(u, 0.78) * Math.PI) * 5.8;
    const base = 13.8 - u * 4.5;
    const rhythm = (i >= 2 && i <= N - 3) ? (i % 2 === 0 ? 0.7 : -0.5) : 0;
    return Math.max(6.4, base + arch + collar + rhythm);
  }

  const FIRST_LEG_SEG = 2;
  const LAST_LEG_SEG = N - 3;
  const LEG_PAIR_COUNT = LAST_LEG_SEG - FIRST_LEG_SEG + 1;
  const legData = Array.from({ length: LEG_PAIR_COUNT * 2 }, () => ({
    coxaX: 0, coxaY: 0,
    kneeX: 0, kneeY: 0,
    ankleX: 0, ankleY: 0,
    footX: 0, footY: 0,
    ribAX: 0, ribAY: 0,
    ribBX: 0, ribBY: 0,
    side: 1,
    segIdx: 2
  }));

  const MAX_DUST = 85;
  const MAX_RIPPLES = 12;
  const dustParticles = [];
  const skitterRipples = [];
  const ambientMotes = Array.from({ length: 42 }, () => ({
    x: Math.random() * width,
    y: Math.random() * height,
    r: Math.random() * 1.1 + 0.25,
    a: Math.random() * 0.16 + 0.03,
    vx: (Math.random() - 0.5) * 0.18,
    vy: -Math.random() * 0.14 - 0.03
  }));

  function spawnDust(x, y, vx, vy, radius, decay) {
    if (!config.fxEnabled) return;
    if (dustParticles.length >= MAX_DUST) dustParticles.shift();
    dustParticles.push({
      x, y, vx, vy, radius,
      life: 1.0,
      decay: decay || (0.03 + Math.random() * 0.024)
    });
  }

  function spawnSkitterRipple(x, y, maxR) {
    if (!config.fxEnabled) return;
    if (skitterRipples.length >= MAX_RIPPLES) skitterRipples.shift();
    skitterRipples.push({ x, y, r: 6, maxR, life: 1.0 });
  }

  function triggerDartSnap(x, y) {
    lungeBoost = 1.0;
    twitchBurst = 0.45;
    twitchPause = 0;
    jawFlare = 1.0;
    jawSnapTimer = 0.28;
    const s = renderScale();
    const head = elems[0];

    if (config.fxEnabled) {
      spawnSkitterRipple(x, y, 48 * s);
      const mx = head.vx + Math.cos(head.angle) * 26 * s;
      const my = head.vy + Math.sin(head.angle) * 26 * s;
      for (let i = 0; i < 12; i++) {
        const ang = Math.random() * Math.PI * 2;
        const spd = 0.9 + Math.random() * 2.4;
        const sx = i < 6 ? mx : x;
        const sy = i < 6 ? my : y;
        spawnDust(sx, sy, Math.cos(ang) * spd, Math.sin(ang) * spd, (1.1 + Math.random() * 1.3) * s, 0.032 + Math.random() * 0.02);
      }
    }
  }

  function startFaceJump() {
    if (faceJumping) return;
    jumping = false;
    faceJumping = true;
    faceElapsed = 0;
    faceImpactFired = false;
    faceTargetX = width * (0.43 + Math.random() * 0.14);
    faceTargetY = height * (0.41 + Math.random() * 0.14);
    headHeading = Math.atan2(faceTargetY - elems[0].y, faceTargetX - elems[0].x);
    jawFlare = 0.88;
  }

  function pickIdleWaypoint(preferEdge) {
    const padX = clamp(width * 0.11, 56, 150);
    const padY = clamp(height * 0.11, 56, 130);
    const head = elems[0];

    if (preferEdge) {
      const cx = width * 0.5;
      const cy = height * 0.5;
      const curTheta = Math.atan2(head.y - cy, head.x - cx);
      if (Math.random() < 0.16) idlePerimeterSign *= -1;
      const nextTheta = curTheta + idlePerimeterSign * (0.75 + Math.random() * 0.95);
      const rx = Math.max(80, width * 0.5 - padX);
      const ry = Math.max(70, height * 0.5 - padY);
      idleTargetX = clamp(cx + Math.cos(nextTheta) * rx * (0.86 + Math.random() * 0.14), padX, Math.max(padX, width - padX));
      idleTargetY = clamp(cy + Math.sin(nextTheta) * ry * (0.86 + Math.random() * 0.14), padY, Math.max(padY, height - padY));
    } else {
      idleTargetX = padX + Math.random() * Math.max(20, width - padX * 2);
      idleTargetY = padY + Math.random() * Math.max(20, height - padY * 2);
    }
  }

  function enterIdleState(mode) {
    idleMode = mode;
    idleStateElapsed = 0;
    stalkBurstStarted = false;

    if (mode === 'roam') {
      idleStateTimer = 3.8 + Math.random() * 2.8;
      pickIdleWaypoint(Math.random() < 0.72);
    } else if (mode === 'coil') {
      idleStateTimer = 2.6 + Math.random() * 2.0;
      idleCoilSign = Math.random() < 0.5 ? -1 : 1;
    } else if (mode === 'probe') {
      idleStateTimer = 1.3 + Math.random() * 1.1;
      idleProbeLookSign = Math.random() < 0.5 ? -1 : 1;
      jawFlare = Math.max(jawFlare, 0.32);
    } else if (mode === 'stalk') {
      idleStateTimer = 2.4 + Math.random() * 1.5;
      pickIdleWaypoint(false);
    }
  }

  function onMovePointer(cx, cy) {
    if (Math.abs(cx - lastMouseX) > 1.2 || Math.abs(cy - lastMouseY) > 1.2) {
      mouseStillMs = 0;
      wasPatrol = false;
    }
    lastMouseX = cx;
    lastMouseY = cy;
    pointer.x = cx;
    pointer.y = cy;
    hideHint();
  }

  window.addEventListener('mousemove', (e) => {
    if (!config.cursorReactive) return;
    onMovePointer(e.clientX, e.clientY);
  });

  window.addEventListener('touchmove', (e) => {
    if (!config.cursorReactive || e.touches.length === 0) return;
    onMovePointer(e.touches[0].clientX, e.touches[0].clientY);
  }, { passive: true });

  window.addEventListener('pointerdown', (e) => {
    if (e.target.closest('#settingsPanel') || e.target.closest('#toggleSettingsBtn'))
      return;
    if (config.cursorReactive) {
      onMovePointer(e.clientX, e.clientY);
    }
    triggerDartSnap(e.clientX, e.clientY);
  });

  function wrapAngle(a) {
    return a - 2 * Math.PI * Math.floor(a / (2 * Math.PI) + 0.5);
  }

  function stepSpineAndAppendages(dt, render) {
    const s = renderScale();
    const patrol = !config.cursorReactive || mouseStillMs > IDLE_PATROL_MS;
    const head = elems[0];
    const timeSec = performance.now() * 0.001;

    twitchBurst = Math.max(0, twitchBurst - dt);
    twitchPause = Math.max(0, twitchPause - dt);
    jumpCooldown = Math.max(0, jumpCooldown - dt);

    if (render && config.crackEnabled && !faceJumping && !jumping) {
      faceJumpTimer -= dt;
      if (faceJumpTimer <= 0) {
        faceJumpTimer = SCREEN_JUMP_INTERVAL;
        startFaceJump();
      }
    }

    if (patrol && !wasPatrol) {
      enterIdleState(currentSpeed < 48 ? 'probe' : 'roam');
    }
    wasPatrol = patrol;

    let airborneMode = false;
    let airborneTuck = 0;
    let scrabbleIntensity = 0;
    let antSweepRate = 3.2;
    let antSweepAmp = 0.08;
    let breathAmt = 0;

    if (faceJumping) {
      faceElapsed += dt;
      const p = faceElapsed / faceDur;
      airborneMode = true;

      if (p < 0.16) {
        const u = p / 0.16;
        faceScale = 1.0 - Math.sin(u * Math.PI) * 0.08;
        elems[0].z = u * 10 * s;
        airborneTuck = 0.25 * u;
        const aimAng = Math.atan2(faceTargetY - head.y, faceTargetX - head.x);
        const diff = wrapAngle(aimAng - headHeading);
        headHeading = wrapAngle(headHeading + clamp(diff, -14 * dt, 14 * dt));
        head.angle = headHeading;
      } else if (p < 0.43) {
        const u = (p - 0.16) / 0.27;
        const ease = u * u * (0.42 + 0.58 * u);
        const prevX = head.x;
        const prevY = head.y;
        head.x += (faceTargetX - head.x) * Math.min(1, dt * (8 + ease * 18));
        head.y += (faceTargetY - head.y) * Math.min(1, dt * (8 + ease * 18));
        gaitDist += Math.hypot(head.x - prevX, head.y - prevY) * 0.7;
        faceScale = 1.0 + ease * 2.55;
        elems[0].z = ease * 112 * s;
        airborneTuck = Math.sin(u * Math.PI * 0.75) * 0.85;
        head.angle = headHeading;
      } else if (p < 0.67) {
        const u = (p - 0.43) / 0.24;
        head.x += (faceTargetX - head.x) * Math.min(1, dt * 16);
        head.y += (faceTargetY - head.y) * Math.min(1, dt * 16);
        faceScale = 3.55 - u * 0.22;
        elems[0].z = 112 * s;
        airborneTuck = 0.15;
        scrabbleIntensity = 1.0;
        if (!faceImpactFired) {
          faceImpactFired = true;
          jawFlare = 1.0;
          jawSnapTimer = 0.36;
          if (config.crackEnabled) {
            triggerScreenCrack(faceTargetX, faceTargetY);
          } else {
            screenShake = 0.7;
          }
          if (config.fxEnabled) {
            spawnSkitterRipple(faceTargetX, faceTargetY, 96 * s);
          }
        }
      } else if (p < 1.0) {
        const u = (p - 0.67) / 0.33;
        const ease = 1 - Math.pow(1 - u, 2.3);
        faceScale = 3.33 - ease * 2.33;
        elems[0].z = (1 - ease) * 112 * s;
        airborneTuck = (1 - u) * 0.4;
      } else {
        faceJumping = false;
        faceScale = 1.0;
        elems[0].z = 0;
        currentSpeed = 0;
        jumpCooldown = 0.9;
        if (patrol) {
          enterIdleState('roam');
        }
        if (config.fxEnabled) {
          spawnSkitterRipple(head.x, head.y, 64 * s);
        }
      }

      for (let i = 1; i < N; i++) {
        const prev = elems[i - 1];
        const cur = elems[i];
        const segD = segLinkDist(i);
        const ndx = prev.x - cur.x;
        const ndy = prev.y - cur.y;
        const nd = Math.hypot(ndx, ndy) || 1;
        cur.x = prev.x - (ndx / nd) * segD;
        cur.y = prev.y - (ndy / nd) * segD;
        cur.angle = Math.atan2(prev.y - cur.y, prev.x - cur.x);
        cur.z = elems[0].z * Math.max(0.25, 1 - i / (N * 1.15));
      }

      antSweepRate = 8.4;
      antSweepAmp = 0.20;
    } else if (jumping) {
      airborneMode = true;
      jumpT += dt / jumpDur;
      if (jumpT >= 1) {
        jumping = false;
        jumpT = 0;
        jumpCooldown = 0.78;
        head.x = jumpEndX;
        head.y = jumpEndY;
        currentSpeed = 32;
        for (let i = 0; i < N; i++) elems[i].z = 0;
        jawFlare = Math.max(jawFlare, 0.65);
        if (config.fxEnabled) {
          spawnSkitterRipple(head.x, head.y, 56 * s);
          for (let i = 0; i < 10; i++) {
            const ang = Math.random() * Math.PI * 2;
            const spd = 0.8 + Math.random() * 2.0;
            spawnDust(head.x, head.y, Math.cos(ang) * spd, Math.sin(ang) * spd, (1.0 + Math.random() * 1.1) * s, 0.032);
          }
        }
      } else {
        const ease = 1 - Math.pow(1 - jumpT, 2.1);
        const prevX = head.x;
        const prevY = head.y;
        head.x = jumpStartX + (jumpEndX - jumpStartX) * ease;
        head.y = jumpStartY + (jumpEndY - jumpStartY) * ease;
        gaitDist += Math.hypot(head.x - prevX, head.y - prevY) * 0.45;
        const arc = Math.sin(jumpT * Math.PI);
        airborneTuck = Math.pow(arc, 0.65);
        head.angle = headHeading;

        for (let i = 0; i < N; i++) {
          const segPhase = clamp(jumpT - i * 0.013, 0, 1);
          elems[i].z = Math.sin(segPhase * Math.PI) * jumpPeakZ;
        }
        for (let i = 1; i < N; i++) {
          const prev = elems[i - 1];
          const cur = elems[i];
          const segD = segLinkDist(i) * (1 - 0.07 * airborneTuck);
          let ang = Math.atan2(prev.y - cur.y, prev.x - cur.x);
          const bendDiff = wrapAngle(ang - prev.angle);
          if (Math.abs(bendDiff) > 0.34) {
            ang = wrapAngle(prev.angle + Math.sign(bendDiff) * 0.34);
          }
          cur.x = prev.x - Math.cos(ang) * segD;
          cur.y = prev.y - Math.sin(ang) * segD;
          cur.angle = Math.atan2(prev.y - cur.y, prev.x - cur.x);
        }
      }
      antSweepRate = 7.2;
      antSweepAmp = 0.14;
    } else {
      for (let i = 0; i < N; i++) elems[i].z = 0;
      faceScale = 1.0;

      const sprintMul = config.dartEnabled ? (twitchBurst > 0 ? 1.44 : 1.0) : 0.85;
      const baseCruise = (610 + lungeBoost * 400) * sprintMul * config.speed * Math.min(1.25, 0.82 + config.scale * 0.18);
      let tx = pointer.x;
      let ty = pointer.y;
      let targetSpd = 0;
      let turnSpeed = (9.2 + lungeBoost * 4.2 + (twitchBurst > 0 ? 3.2 : 0)) * config.speed;

      if (patrol) {
        idleStateTimer -= dt;
        idleStateElapsed += dt;

        if (idleMode === 'roam') {
          tx = idleTargetX;
          ty = idleTargetY;
          const dist = Math.hypot(tx - head.x, ty - head.y);
          targetSpd = baseCruise * 0.48;
          turnSpeed = 5.4 * config.speed;
          antSweepRate = 4.5;
          antSweepAmp = 0.13;

          if (dist < 42 * s || idleStateTimer <= 0) {
            const roll = Math.random();
            if (roll < 0.44) enterIdleState('coil');
            else if (roll < 0.74) enterIdleState('probe');
            else enterIdleState('stalk');
          }
        } else if (idleMode === 'coil') {
          targetSpd = 0;
          breathAmt = Math.sin(timeSec * 1.65);
          antSweepRate = 2.0;
          antSweepAmp = 0.08;
          // Apply gentle curling bend while decelerating into a resting C-coil
          if (currentSpeed > 26) {
            headHeading = wrapAngle(headHeading + idleCoilSign * 1.55 * config.speed * dt);
          }
          if (idleStateTimer <= 0) {
            enterIdleState(Math.random() < 0.68 ? 'probe' : 'stalk');
          }
        } else if (idleMode === 'probe') {
          targetSpd = 0;
          antSweepRate = 7.4;
          antSweepAmp = 0.24;
          const neckAng = elems[1].angle;
          const scanGoal = wrapAngle(neckAng + Math.sin(idleStateElapsed * 2.5 * config.speed) * 0.34 * idleProbeLookSign);
          const scanDiff = wrapAngle(scanGoal - headHeading);
          headHeading = wrapAngle(headHeading + clamp(scanDiff, -2.4 * dt, 2.4 * dt));
          if (idleStateTimer <= 0) {
            enterIdleState(Math.random() < 0.56 ? 'stalk' : 'roam');
          }
        } else {
          tx = idleTargetX;
          ty = idleTargetY;
          const dist = Math.hypot(tx - head.x, ty - head.y);
          turnSpeed = 6.8 * config.speed;

          if (idleStateElapsed < 1.35) {
            targetSpd = baseCruise * 0.23;
            antSweepRate = 6.2;
            antSweepAmp = 0.19;
          } else {
            if (!stalkBurstStarted) {
              stalkBurstStarted = true;
              twitchBurst = 0.42;
              jawFlare = Math.max(jawFlare, 0.55);
              if (config.crackEnabled && faceJumpTimer <= 0.8 && Math.hypot(width * 0.5 - head.x, height * 0.48 - head.y) < minDimLimit() * 0.48) {
                faceJumpTimer = SCREEN_JUMP_INTERVAL;
                startFaceJump();
              }
            }
            targetSpd = baseCruise * 1.15;
            antSweepRate = 7.8;
            antSweepAmp = 0.16;
          }

          if (dist < 36 * s || idleStateTimer <= 0) {
            enterIdleState(Math.random() < 0.52 ? 'coil' : 'roam');
          }
        }

        if (idleMode === 'roam' || idleMode === 'stalk') {
          const dx = tx - head.x;
          const dy = ty - head.y;
          const dist = Math.hypot(dx, dy);
          if (dist > 8 * s) {
            const desiredAng = Math.atan2(dy, dx);
            const angDiff = wrapAngle(desiredAng - headHeading);
            headHeading = wrapAngle(headHeading + clamp(angDiff, -turnSpeed * dt, turnSpeed * dt));
          }
        }
      } else {
        // Active cursor pursuit: approach cleanly and settle beside cursor without rolling/orbiting
        if (render && config.dartEnabled) {
          twitchTimer -= dt;
          if (twitchTimer <= 0) {
            const ptrDist = Math.hypot(pointer.x - head.x, pointer.y - head.y);
            if (ptrDist > 42 * s && ptrDist < 160 * s && Math.random() < 0.32) {
              twitchPause = 0.20 + Math.random() * 0.18;
              jawFlare = Math.max(jawFlare, 0.72);
            } else if (ptrDist > 48 * s) {
              twitchBurst = 0.34 + Math.random() * 0.28;
              jawFlare = Math.max(jawFlare, 0.55);
            }
            twitchTimer = 1.6 + Math.random() * 2.4;
          }
        }

        const rawDx = tx - head.x;
        const rawDy = ty - head.y;
        const rawDist = Math.hypot(rawDx, rawDy);
        const settleRadius = 26 * s;

        if (rawDist <= settleRadius) {
          // Settled calmly near cursor: stop locomotion and subtly orient head/antennae toward cursor
          targetSpd = 0;
          breathAmt = Math.sin(timeSec * 1.9);
          antSweepRate = 2.8;
          antSweepAmp = 0.12;
          if (rawDist > 6 * s) {
            const lookAng = Math.atan2(rawDy, rawDx);
            const neckRel = wrapAngle(lookAng - elems[1].angle);
            const clampedGoal = wrapAngle(elems[1].angle + clamp(neckRel, -0.45, 0.45));
            const lookDiff = wrapAngle(clampedGoal - headHeading);
            headHeading = wrapAngle(headHeading + clamp(lookDiff, -3.2 * dt, 3.2 * dt));
          }
        } else {
          const desiredAng = Math.atan2(rawDy, rawDx);
          const angDiff = wrapAngle(desiredAng - headHeading);
          headHeading = wrapAngle(headHeading + clamp(angDiff, -turnSpeed * dt, turnSpeed * dt));

          if (twitchPause > 0 && rawDist < 120 * s) {
            targetSpd = 18 * config.speed;
            antSweepRate = 7.4;
            antSweepAmp = 0.22;
          } else {
            const approachRatio = clamp((rawDist - settleRadius) / (86 * s), 0, 1);
            targetSpd = Math.min(baseCruise, Math.max(54 * config.speed, rawDist * 5.6 * config.speed)) * (0.28 + 0.72 * approachRatio);
            antSweepRate = 6.2;
            antSweepAmp = 0.15;
          }
        }
      }

      if (!jumping && !faceJumping) {
        const accelRate = targetSpd < currentSpeed ? 16.5 : 13.5;
        currentSpeed += (targetSpd - currentSpeed) * Math.min(1, dt * accelRate);
        if (targetSpd === 0 && currentSpeed < 4.5) currentSpeed = 0;

        const moveStep = currentSpeed * dt;
        const moveRatio = Math.min(1, currentSpeed / 160);
        const waveYaw = Math.sin(gaitDist * 0.056) * 0.18 * moveRatio;
        const moveAng = headHeading + waveYaw;

        head.x += Math.cos(moveAng) * moveStep;
        head.y += Math.sin(moveAng) * moveStep;
        head.angle = headHeading;
        gaitDist += moveStep;

        const speedFactor = Math.min(1.35, currentSpeed / 220);
        for (let i = 1; i < N; i++) {
          const prev = elems[i - 1];
          const cur = elems[i];
          const segD = segLinkDist(i);

          let ang = Math.atan2(prev.y - cur.y, prev.x - cur.x);
          const bendDiff = wrapAngle(ang - prev.angle);
          const maxBend = 0.36;
          if (Math.abs(bendDiff) > maxBend) {
            ang = wrapAngle(prev.angle + Math.sign(bendDiff) * maxBend);
          }

          const lateralWave = Math.sin(gaitDist * 0.056 - i * 0.44) * 2.2 * s * Math.min(1.1, speedFactor);
          const perpX = -Math.sin(ang);
          const perpY = Math.cos(ang);

          cur.x = prev.x - Math.cos(ang) * segD + perpX * lateralWave * dt * 18;
          cur.y = prev.y - Math.sin(ang) * segD + perpY * lateralWave * dt * 18;

          const ndx = prev.x - cur.x;
          const ndy = prev.y - cur.y;
          const nd = Math.hypot(ndx, ndy) || 1;
          cur.x = prev.x - (ndx / nd) * segD;
          cur.y = prev.y - (ndy / nd) * segD;
          cur.angle = Math.atan2(prev.y - cur.y, prev.x - cur.x);
        }
      }
    }

    // Update blink timers and compute unified 3D-projected visual positions for spine, legs & head
    const anchorX = head.x;
    const anchorY = head.y;
    for (let i = 0; i < N; i++) {
      const seg = elems[i];
      if (i > 0) {
        if (seg.blinkPhase > 0) {
          seg.blinkPhase -= dt * 4.5;
          if (seg.blinkPhase < 0) seg.blinkPhase = 0;
        } else {
          seg.blinkTimer -= dt;
          if (seg.blinkTimer <= 0) {
            seg.blinkPhase = 1.0;
            seg.blinkTimer = 2.8 + Math.random() * 5.2;
          }
        }
      }

      if (faceJumping) {
        seg.vx = anchorX + (seg.x - anchorX) * faceScale;
        seg.vy = anchorY + (seg.y - anchorY) * faceScale;
        seg.vScale = s * faceScale;
      } else {
        seg.vx = seg.x;
        seg.vy = seg.y - seg.z * 0.72;
        seg.vScale = s * (1 + seg.z * 0.0038) * (1 + breathAmt * 0.014);
      }
    }

    // Sensory antennae (continuously probing even when body is settled or coiled)
    const hCos = Math.cos(head.angle);
    const hSin = Math.sin(head.angle);
    const hPerpX = -hSin;
    const hPerpY = hCos;
    const headVS = head.vScale;
    for (let sideIdx = 0; sideIdx < 2; sideIdx++) {
      const side = sideIdx === 0 ? -1 : 1;
      const chain = antennae[sideIdx];
      chain[0].x = head.vx + hCos * 23 * headVS + hPerpX * side * 6.2 * headVS;
      chain[0].y = head.vy + hSin * 23 * headVS + hPerpY * side * 6.2 * headVS;

      for (let j = 1; j < ANT_SEGS; j++) {
        const pNode = chain[j - 1];
        const cNode = chain[j];
        const u = j / (ANT_SEGS - 1);
        const curveOut = side * (0.28 + Math.sin(u * Math.PI * 0.85) * 0.34);
        const sway = Math.sin(timeSec * antSweepRate - u * 2.5 + side * 1.45) * (antSweepAmp * 0.55 + u * antSweepAmp);
        const targetAng = head.angle + curveOut + sway;
        const linkLen = (7.4 - u * 2.4) * headVS;
        const gx = pNode.x + Math.cos(targetAng) * linkLen;
        const gy = pNode.y + Math.sin(targetAng) * linkLen;
        cNode.x += (gx - cNode.x) * Math.min(1, dt * (28 - j * 1.1));
        cNode.y += (gy - cNode.y) * Math.min(1, dt * (28 - j * 1.1));
        const adx = cNode.x - pNode.x;
        const ady = cNode.y - pNode.y;
        const ad = Math.hypot(adx, ady) || 1;
        cNode.x = pNode.x + (adx / ad) * linkLen;
        cNode.y = pNode.y + (ady / ad) * linkLen;
      }
    }

    const tail = elems[N - 1];
    for (let sideIdx = 0; sideIdx < 2; sideIdx++) {
      const side = sideIdx === 0 ? -1 : 1;
      const targetCercus = wrapAngle(tail.angle + Math.PI + side * 0.34);
      const diff = wrapAngle(targetCercus - cerciAngles[sideIdx]);
      cerciAngles[sideIdx] = wrapAngle(cerciAngles[sideIdx] + diff * Math.min(1, dt * 13));
    }

    // Metachronal wave across 36 multi-jointed legs (with mid-air leg tuck & glass scrabble)
    const speedFactor = Math.min(1.35, currentSpeed / 220);
    const gaitActivity = scrabbleIntensity > 0
      ? scrabbleIntensity * 0.85
      : (airborneMode ? 0.14 : (currentSpeed < 6 ? 0 : Math.min(1.15, speedFactor)));
    const stridePhaseBase = gaitDist * 0.145 + (scrabbleIntensity > 0 ? timeSec * 19.0 : 0);
    const strideAmp = (gaitActivity <= 0.01 ? 0 : (3.0 + gaitActivity * 11.0)) * s;
    const liftAmp = gaitActivity * 4.8 * s;

    let legWrite = 0;
    for (let i = FIRST_LEG_SEG; i <= LAST_LEG_SEG; i++) {
      const seg = elems[i];
      const segS = seg.vScale;
      const u = (i - FIRST_LEG_SEG) / Math.max(1, LAST_LEG_SEG - FIRST_LEG_SEG);
      const hw = segHalfWidth(i) * segS;
      const cosA = Math.cos(seg.angle);
      const sinA = Math.sin(seg.angle);
      const rx = -sinA;
      const ry = cosA;

      const tuckScale = 1 - airborneTuck * 0.48;
      const reach = (25 + Math.sin(u * Math.PI) * 12.0 - u * 2.0) * segS * tuckScale;
      const sweepOffset = (0.42 - u * 1.18 - airborneTuck * 0.45) * reach;

      for (let side = -1; side <= 1; side += 2) {
        const ld = legData[legWrite++];
        ld.side = side;
        ld.segIdx = i;

        const phi = stridePhaseBase - i * 0.58 + (side > 0 ? Math.PI : 0);
        const strideF = Math.sin(phi) * strideAmp * (segS / s);
        const swingLift = Math.max(0, Math.cos(phi)) * liftAmp * (segS / s);

        const sockX = seg.vx + rx * side * (hw * 0.72);
        const sockY = seg.vy + ry * side * (hw * 0.72);
        ld.coxaX = sockX;
        ld.coxaY = sockY;

        const ftFwd = sweepOffset - reach * 0.36 + strideF;
        ld.footX = sockX + rx * side * (reach * 1.02) + cosA * ftFwd;
        ld.footY = sockY + ry * side * (reach * 1.02) + sinA * ftFwd - swingLift;

        const kneeFwd = reach * (0.26 - u * 0.14) + strideF * 0.35;
        const ankleFwd = sweepOffset * 0.52 - reach * 0.10 + strideF * 0.72;
        const liftY = swingLift * 0.42;

        ld.kneeX = sockX + rx * side * (reach * 0.48) + cosA * kneeFwd;
        ld.kneeY = sockY + ry * side * (reach * 0.48) + sinA * kneeFwd - liftY;

        ld.ankleX = sockX + rx * side * (reach * 0.84) + cosA * ankleFwd;
        ld.ankleY = sockY + ry * side * (reach * 0.84) + sinA * ankleFwd - liftY * 1.35;

        ld.ribAX = sockX + rx * side * (hw * 0.74) + cosA * (11.5 * segS);
        ld.ribAY = sockY + ry * side * (hw * 0.74) + sinA * (11.5 * segS);
        ld.ribBX = sockX + rx * side * (hw * 0.66) - cosA * (10.5 * segS);
        ld.ribBY = sockY + ry * side * (hw * 0.66) - sinA * (10.5 * segS);
      }
    }
  }

  function minDimLimit() {
    return Math.min(width, height);
  }

  function fillTaperedSegment(x0, y0, x1, y1, w0, w1) {
    const dx = x1 - x0;
    const dy = y1 - y0;
    const len = Math.hypot(dx, dy) || 1;
    const nx = -dy / len;
    const ny = dx / len;
    ctx.beginPath();
    ctx.moveTo(x0 + nx * w0, y0 + ny * w0);
    ctx.lineTo(x1 + nx * w1, y1 + ny * w1);
    ctx.lineTo(x1 - nx * w1, y1 - ny * w1);
    ctx.lineTo(x0 - nx * w0, y0 - ny * w0);
    ctx.closePath();
    ctx.fill();
  }

  function drawGroundShadow(s) {
    let avgZ = 0;
    for (let i = 0; i < N; i++) avgZ += elems[i].z;
    avgZ /= N;

    const shadowAlpha = Math.max(0.10, 0.42 - avgZ * 0.0028);
    ctx.save();
    ctx.globalAlpha = shadowAlpha;
    ctx.strokeStyle = '#010308';
    ctx.lineWidth = Math.max(10 * s, (22 - avgZ * 0.07) * s);
    ctx.beginPath();
    for (let i = 0; i < N; i++) {
      const pt = elems[i];
      const sx = pt.x + pt.z * 0.44;
      const sy = pt.y + 7 * s + pt.z * 0.68;
      if (i === 0) ctx.moveTo(sx, sy);
      else ctx.lineTo(sx, sy);
    }
    ctx.stroke();

    if (avgZ < 45 * s) {
      ctx.lineWidth = 2.0 * s;
      ctx.beginPath();
      for (let i = 0; i < legData.length; i++) {
        const ld = legData[i];
        const seg = elems[ld.segIdx];
        const offX = seg.z * 0.44;
        const offY = 7 * s + seg.z * 0.68;
        ctx.moveTo(seg.x + offX, seg.y + offY);
        ctx.lineTo(ld.footX + offX, ld.footY + (seg.y - seg.vy) + offY);
      }
      ctx.stroke();
    }
    ctx.restore();
  }

  function drawWalkingLegs() {
    const t = config.theme;
    const intensity = config.intensity;

    if (t.hasThornySpines) {
      ctx.strokeStyle = t.legOuter;
      ctx.lineWidth = 3.0 * elems[0].vScale;
      ctx.globalAlpha = Math.min(1, intensity);
      ctx.beginPath();
      for (let i = 0; i < legData.length; i++) {
        const ld = legData[i];
        ctx.moveTo(ld.coxaX, ld.coxaY);
        ctx.lineTo(ld.ribAX, ld.ribAY);
        ctx.moveTo(ld.coxaX, ld.coxaY);
        ctx.lineTo(ld.ribBX, ld.ribBY);
      }
      ctx.stroke();

      ctx.strokeStyle = t.bevel;
      ctx.lineWidth = 1.15 * elems[0].vScale;
      ctx.globalAlpha = Math.min(1, 0.82 * intensity);
      ctx.stroke();
    }

    ctx.globalAlpha = Math.min(1, intensity);

    ctx.fillStyle = t.legOuter;
    for (let i = 0; i < legData.length; i++) {
      const ld = legData[i];
      const ls = elems[ld.segIdx].vScale;
      const wCoxa = (t.hasThornySpines ? 2.5 : 3.3) * ls;
      const wKnee = (t.hasThornySpines ? 1.7 : 2.35) * ls;
      const wAnkle = (t.hasThornySpines ? 1.1 : 1.45) * ls;
      fillTaperedSegment(ld.coxaX, ld.coxaY, ld.kneeX, ld.kneeY, wCoxa, wKnee);
      fillTaperedSegment(ld.kneeX, ld.kneeY, ld.ankleX, ld.ankleY, wKnee * 0.95, wAnkle);
      fillTaperedSegment(ld.ankleX, ld.ankleY, ld.footX, ld.footY, wAnkle * 0.9, 0.25 * ls);
    }

    ctx.fillStyle = t.legFemur;
    for (let i = 0; i < legData.length; i++) {
      const ld = legData[i];
      const ls = elems[ld.segIdx].vScale;
      const wCoxa = (t.hasThornySpines ? 1.4 : 2.15) * ls;
      const wKnee = (t.hasThornySpines ? 0.95 : 1.4) * ls;
      fillTaperedSegment(ld.coxaX, ld.coxaY, ld.kneeX, ld.kneeY, wCoxa, wKnee);
    }

    ctx.fillStyle = t.legTibia;
    for (let i = 0; i < legData.length; i++) {
      const ld = legData[i];
      const ls = elems[ld.segIdx].vScale;
      const wKnee = (t.hasThornySpines ? 0.92 : 1.32) * ls;
      const wAnkle = (t.hasThornySpines ? 0.55 : 0.85) * ls;
      fillTaperedSegment(ld.kneeX, ld.kneeY, ld.ankleX, ld.ankleY, wKnee, wAnkle);
    }

    const headVS = elems[0].vScale;
    ctx.strokeStyle = t.claw;
    ctx.globalAlpha = Math.min(1, 0.96 * intensity);
    ctx.lineWidth = 1.25 * headVS;
    ctx.beginPath();
    for (let i = 0; i < legData.length; i++) {
      const ld = legData[i];
      ctx.moveTo(ld.ankleX, ld.ankleY);
      ctx.lineTo(ld.footX, ld.footY);
    }
    ctx.stroke();

    ctx.strokeStyle = t.bevelSoft;
    ctx.globalAlpha = Math.min(1, 0.42 * intensity);
    ctx.lineWidth = 0.6 * headVS;
    ctx.stroke();

    ctx.strokeStyle = t.legHighlight;
    ctx.globalAlpha = Math.min(1, 0.58 * intensity);
    ctx.lineWidth = 0.78 * headVS;
    ctx.beginPath();
    for (let i = 0; i < legData.length; i++) {
      const ld = legData[i];
      ctx.moveTo(ld.coxaX, ld.coxaY);
      ctx.lineTo(ld.kneeX, ld.kneeY);
      ctx.lineTo(ld.ankleX, ld.ankleY);
    }
    ctx.stroke();

    ctx.fillStyle = t.jointBand;
    ctx.globalAlpha = Math.min(1, 0.94 * intensity);
    ctx.beginPath();
    for (let i = 0; i < legData.length; i++) {
      const ld = legData[i];
      const ls = elems[ld.segIdx].vScale;
      const rKnee = 1.55 * ls;
      const rAnkle = 1.15 * ls;
      ctx.moveTo(ld.kneeX + rKnee, ld.kneeY);
      ctx.arc(ld.kneeX, ld.kneeY, rKnee, 0, Math.PI * 2);
      ctx.moveTo(ld.ankleX + rAnkle, ld.ankleY);
      ctx.arc(ld.ankleX, ld.ankleY, rAnkle, 0, Math.PI * 2);
    }
    ctx.fill();
    ctx.globalAlpha = 1;
  }

  function drawTerminalTailCerci() {
    const t = config.theme;
    const tail = elems[N - 1];
    const prev = elems[N - 2];
    const ts = tail.vScale;
    const mx = (tail.vx + prev.vx) * 0.5;
    const my = (tail.vy + prev.vy) * 0.5;

    for (let sideIdx = 0; sideIdx < 2; sideIdx++) {
      const side = sideIdx === 0 ? -1 : 1;
      const baseAng = cerciAngles[sideIdx];
      const sockX = tail.vx - Math.sin(tail.angle) * side * 3.8 * ts;
      const sockY = tail.vy + Math.cos(tail.angle) * side * 3.8 * ts;

      const a1 = baseAng + side * 0.24;
      const j1x = sockX + Math.cos(a1) * 28 * ts;
      const j1y = sockY + Math.sin(a1) * 28 * ts;

      const a2 = baseAng - side * 0.06;
      const j2x = j1x + Math.cos(a2) * 34 * ts;
      const j2y = j1y + Math.sin(a2) * 34 * ts;

      const a3 = baseAng - side * 0.34;
      const tipX = j2x + Math.cos(a3) * 32 * ts;
      const tipY = j2y + Math.sin(a3) * 32 * ts;

      ctx.globalAlpha = Math.min(1, config.intensity);
      ctx.fillStyle = t.legOuter;
      fillTaperedSegment(sockX, sockY, j1x, j1y, 4.4 * ts, 3.1 * ts);
      fillTaperedSegment(j1x, j1y, j2x, j2y, 3.1 * ts, 1.95 * ts);
      fillTaperedSegment(j2x, j2y, tipX, tipY, 1.95 * ts, 0.4 * ts);

      ctx.fillStyle = t.legFemur;
      fillTaperedSegment(sockX, sockY, j1x, j1y, 2.7 * ts, 1.9 * ts);
      ctx.fillStyle = t.legTibia;
      fillTaperedSegment(j1x, j1y, j2x, j2y, 1.85 * ts, 1.1 * ts);
      ctx.fillStyle = t.claw;
      fillTaperedSegment(j2x, j2y, tipX, tipY, 1.0 * ts, 0.25 * ts);

      ctx.strokeStyle = t.bevelSoft;
      ctx.globalAlpha = Math.min(1, 0.50 * config.intensity);
      ctx.lineWidth = 0.65 * ts;
      ctx.beginPath();
      ctx.moveTo(j2x, j2y);
      ctx.lineTo(tipX, tipY);
      ctx.stroke();

      ctx.strokeStyle = t.legHighlight;
      ctx.globalAlpha = Math.min(1, 0.55 * config.intensity);
      ctx.lineWidth = 0.78 * ts;
      ctx.beginPath();
      ctx.moveTo(sockX, sockY);
      ctx.lineTo(j1x, j1y);
      ctx.lineTo(j2x, j2y);
      ctx.stroke();

      ctx.fillStyle = t.jointBand;
      ctx.globalAlpha = Math.min(1, config.intensity);
      ctx.beginPath();
      ctx.arc(j1x, j1y, 2.1 * ts, 0, Math.PI * 2);
      ctx.arc(j2x, j2y, 1.5 * ts, 0, Math.PI * 2);
      ctx.fill();
    }

    ctx.save();
    ctx.translate(mx, my);
    ctx.rotate(tail.angle);
    ctx.scale(ts, ts);
    ctx.fillStyle = plateGradTop;
    ctx.strokeStyle = t.bevel;
    ctx.lineWidth = 0.90;
    ctx.beginPath();
    ctx.moveTo(10, 0);
    ctx.quadraticCurveTo(4, -8.2, -9, -5.2);
    ctx.lineTo(-14, 0);
    ctx.lineTo(-9, 5.2);
    ctx.quadraticCurveTo(4, 8.2, 10, 0);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();
    ctx.restore();
    ctx.globalAlpha = 1;
  }

  function drawDorsalTergitePlates(baseScale) {
    const t = config.theme;
    const intensity = config.intensity;

    for (let i = N - 2; i >= 1; i--) {
      const cur = elems[i];
      const prev = elems[i - 1];
      const mx = (cur.vx + prev.vx) * 0.5;
      const my = (cur.vy + prev.vy) * 0.5;
      const ang = Math.atan2(prev.vy - cur.vy, prev.vx - cur.vx);
      const hw = segHalfWidth(i);
      const len = segLinkDist(i) / baseScale;
      const segS = (cur.vScale + prev.vScale) * 0.5;

      ctx.save();
      ctx.translate(mx, my);
      ctx.rotate(ang);
      ctx.scale(segS, segS);

      if (t.hasOcularEyes) {
        ctx.fillStyle = t.underShadow;
        ctx.globalAlpha = Math.min(1, 0.96 * intensity);
        ctx.beginPath();
        ctx.moveTo(len * 0.70, 0);
        ctx.quadraticCurveTo(len * 0.08, -hw * 1.18, -len * 0.64, -hw * 0.68);
        ctx.lineTo(-len * 0.72, 0);
        ctx.lineTo(-len * 0.64, hw * 0.68);
        ctx.quadraticCurveTo(len * 0.08, hw * 1.18, len * 0.70, 0);
        ctx.closePath();
        ctx.fill();

        ctx.fillStyle = plateGradTop;
        ctx.globalAlpha = Math.min(1, intensity);
        ctx.beginPath();
        ctx.moveTo(len * 0.62, 0);
        ctx.quadraticCurveTo(len * 0.06, -hw * 1.06, -len * 0.58, -hw * 0.58);
        ctx.lineTo(-len * 0.62, 0);
        ctx.closePath();
        ctx.fill();

        ctx.fillStyle = plateGradBot;
        ctx.beginPath();
        ctx.moveTo(len * 0.62, 0);
        ctx.quadraticCurveTo(len * 0.06, hw * 1.06, -len * 0.58, hw * 0.58);
        ctx.lineTo(-len * 0.62, 0);
        ctx.closePath();
        ctx.fill();

        ctx.strokeStyle = t.bevel;
        ctx.lineWidth = 1.0;
        ctx.globalAlpha = Math.min(1, 0.74 * intensity);
        ctx.beginPath();
        ctx.moveTo(len * 0.62, 0);
        ctx.quadraticCurveTo(len * 0.06, -hw * 1.06, -len * 0.58, -hw * 0.58);
        ctx.lineTo(-len * 0.62, 0);
        ctx.lineTo(-len * 0.58, hw * 0.58);
        ctx.quadraticCurveTo(len * 0.06, hw * 1.06, len * 0.62, 0);
        ctx.stroke();

        if (i >= 2) {
          const eyeR = Math.max(4.8, hw * 0.60);
          const blinkOpen = cur.blinkPhase > 0
            ? Math.max(0.06, Math.abs(Math.cos(cur.blinkPhase * Math.PI)))
            : 1.0;

          ctx.fillStyle = '#07040a';
          ctx.globalAlpha = Math.min(1, intensity);
          ctx.beginPath();
          ctx.ellipse(0, 0, eyeR * 1.18, eyeR * 1.04 * blinkOpen, 0, 0, Math.PI * 2);
          ctx.fill();

          if (blinkOpen > 0.14) {
            ctx.save();
            ctx.beginPath();
            ctx.ellipse(0, 0, eyeR, eyeR * blinkOpen, 0, 0, Math.PI * 2);
            ctx.clip();

            ctx.fillStyle = '#f5f5f4';
            ctx.fillRect(-eyeR, -eyeR, eyeR * 2, eyeR * 2);

            ctx.strokeStyle = 'rgba(190, 18, 60, 0.45)';
            ctx.lineWidth = 0.65;
            ctx.beginPath();
            ctx.moveTo(-eyeR, -eyeR * 0.28);
            ctx.lineTo(-eyeR * 0.36, -eyeR * 0.10);
            ctx.moveTo(eyeR, eyeR * 0.32);
            ctx.lineTo(eyeR * 0.40, eyeR * 0.14);
            ctx.stroke();

            const toPtrAng = Math.atan2(pointer.y - my, pointer.x - mx) - ang;
            const gazeDist = eyeR * 0.22;
            ctx.translate(Math.cos(toPtrAng) * gazeDist, Math.sin(toPtrAng) * gazeDist * blinkOpen);

            ctx.fillStyle = ocularIrisGrad;
            ctx.beginPath();
            ctx.arc(0, 0, eyeR * 0.68, 0, Math.PI * 2);
            ctx.fill();

            ctx.fillStyle = '#09040a';
            ctx.beginPath();
            ctx.arc(0, 0, eyeR * (0.34 + lungeBoost * 0.10), 0, Math.PI * 2);
            ctx.fill();

            ctx.fillStyle = '#ffffff';
            ctx.beginPath();
            ctx.arc(-eyeR * 0.19, -eyeR * 0.21, Math.max(1.1, eyeR * 0.17), 0, Math.PI * 2);
            ctx.fill();
            ctx.restore();
          }

          ctx.strokeStyle = '#a8a29e';
          ctx.lineWidth = 0.78;
          ctx.globalAlpha = Math.min(1, 0.72 * intensity);
          ctx.beginPath();
          ctx.ellipse(0, 0, eyeR * 1.06, eyeR * 0.96 * blinkOpen, 0, 0, Math.PI * 2);
          ctx.stroke();
        }
      } else {
        ctx.fillStyle = t.underShadow;
        ctx.globalAlpha = Math.min(1, 0.98 * intensity);
        ctx.beginPath();
        ctx.moveTo(len * 0.82, 0);
        ctx.quadraticCurveTo(len * 0.78, -hw * 0.96, len * 0.24, -hw * 1.08);
        ctx.quadraticCurveTo(-len * 0.28, -hw * 1.14, -len * 0.66, -hw * 1.02);
        ctx.quadraticCurveTo(-len * 0.42, -hw * 0.36, -len * 0.28, 0);
        ctx.quadraticCurveTo(-len * 0.42, hw * 0.36, -len * 0.66, hw * 1.02);
        ctx.quadraticCurveTo(-len * 0.28, hw * 1.14, len * 0.24, hw * 1.08);
        ctx.quadraticCurveTo(len * 0.78, hw * 0.96, len * 0.82, 0);
        ctx.closePath();
        ctx.fill();

        ctx.fillStyle = t.membraneTint;
        ctx.globalAlpha = Math.min(1, 0.45 * intensity);
        ctx.beginPath();
        ctx.moveTo(-len * 0.22, 0);
        ctx.quadraticCurveTo(-len * 0.36, -hw * 0.44, -len * 0.58, -hw * 0.68);
        ctx.lineTo(-len * 0.64, -hw * 0.52);
        ctx.quadraticCurveTo(-len * 0.42, -hw * 0.26, -len * 0.32, 0);
        ctx.quadraticCurveTo(-len * 0.42, hw * 0.26, -len * 0.64, hw * 0.52);
        ctx.lineTo(-len * 0.58, hw * 0.68);
        ctx.quadraticCurveTo(-len * 0.36, hw * 0.44, -len * 0.22, 0);
        ctx.closePath();
        ctx.fill();

        ctx.fillStyle = plateGradTop;
        ctx.globalAlpha = Math.min(1, intensity);
        ctx.beginPath();
        ctx.moveTo(len * 0.74, 0);
        ctx.quadraticCurveTo(len * 0.70, -hw * 0.88, len * 0.18, -hw * 0.98);
        ctx.quadraticCurveTo(-len * 0.30, -hw * 1.05, -len * 0.60, -hw * 0.94);
        ctx.quadraticCurveTo(-len * 0.38, -hw * 0.34, -len * 0.24, 0);
        ctx.closePath();
        ctx.fill();

        ctx.fillStyle = plateGradBot;
        ctx.beginPath();
        ctx.moveTo(len * 0.74, 0);
        ctx.quadraticCurveTo(len * 0.70, hw * 0.88, len * 0.18, hw * 0.98);
        ctx.quadraticCurveTo(-len * 0.30, hw * 1.05, -len * 0.60, hw * 0.94);
        ctx.quadraticCurveTo(-len * 0.38, hw * 0.34, -len * 0.24, 0);
        ctx.closePath();
        ctx.fill();

        ctx.strokeStyle = t.bevel;
        ctx.lineWidth = 0.92;
        ctx.globalAlpha = Math.min(1, 0.74 * intensity);
        ctx.beginPath();
        ctx.moveTo(-len * 0.60, -hw * 0.94);
        ctx.quadraticCurveTo(-len * 0.30, -hw * 1.05, len * 0.18, -hw * 0.98);
        ctx.quadraticCurveTo(len * 0.70, -hw * 0.88, len * 0.74, 0);
        ctx.quadraticCurveTo(len * 0.70, hw * 0.88, len * 0.18, hw * 0.98);
        ctx.quadraticCurveTo(-len * 0.30, hw * 1.05, -len * 0.60, hw * 0.94);
        ctx.stroke();

        ctx.strokeStyle = t.bevelSoft;
        ctx.lineWidth = 0.65;
        ctx.globalAlpha = Math.min(1, 0.50 * intensity);
        for (const sy of [-1, 1]) {
          ctx.beginPath();
          ctx.moveTo(len * 0.42, sy * hw * 0.64);
          ctx.quadraticCurveTo(-len * 0.04, sy * hw * 0.80, -len * 0.44, sy * hw * 0.74);
          ctx.stroke();
        }

        ctx.fillStyle = t.spiracle;
        ctx.globalAlpha = Math.min(1, 0.82 * intensity);
        for (const sy of [-1, 1]) {
          ctx.beginPath();
          ctx.ellipse(0, sy * hw * 0.72, 1.8, 0.85, 0, 0, Math.PI * 2);
          ctx.fill();
        }

        if (t.hasCarapaceSheen) {
          ctx.fillStyle = 'rgba(255, 255, 255, 0.18)';
          ctx.globalAlpha = Math.min(1, intensity);
          ctx.beginPath();
          ctx.moveTo(len * 0.44, -hw * 0.18);
          ctx.quadraticCurveTo(len * 0.08, -hw * 0.72, -len * 0.32, -hw * 0.62);
          ctx.quadraticCurveTo(len * 0.02, -hw * 0.50, len * 0.44, -hw * 0.18);
          ctx.closePath();
          ctx.fill();
        }

        ctx.fillStyle = t.plateTopC;
        ctx.strokeStyle = t.bevelSoft;
        ctx.lineWidth = 0.72;
        ctx.globalAlpha = Math.min(1, 0.88 * intensity);
        ctx.beginPath();
        ctx.moveTo(len * 0.54, 0);
        ctx.lineTo(len * 0.10, -hw * 0.28);
        ctx.lineTo(-len * 0.18, 0);
        ctx.lineTo(len * 0.10, hw * 0.28);
        ctx.closePath();
        ctx.fill();
        ctx.stroke();

        ctx.strokeStyle = t.keel;
        ctx.lineWidth = 0.68;
        ctx.globalAlpha = Math.min(1, 0.56 * intensity);
        ctx.beginPath();
        ctx.moveTo(len * 0.50, 0);
        ctx.lineTo(-len * 0.10, 0);
        ctx.stroke();
      }

      ctx.restore();
    }
    ctx.globalAlpha = 1;
  }

  function drawAntennaeAndHead() {
    const t = config.theme;
    const head = elems[0];
    const hs = head.vScale;
    const intensity = config.intensity;

    for (let sideIdx = 0; sideIdx < 2; sideIdx++) {
      const chain = antennae[sideIdx];
      ctx.globalAlpha = Math.min(1, intensity);
      for (let j = 0; j < chain.length - 1; j++) {
        const a = chain[j];
        const b = chain[j + 1];
        const u = j / (chain.length - 1);
        const w0 = (2.7 - u * 1.9) * hs;
        const w1 = (2.4 - u * 1.95) * hs;
        ctx.fillStyle = j % 2 === 0 ? t.antLight : t.antDark;
        fillTaperedSegment(a.x, a.y, b.x, b.y, w0, w1);

        ctx.strokeStyle = t.bevelSoft;
        ctx.lineWidth = 0.62 * hs;
        ctx.beginPath();
        ctx.moveTo(a.x, a.y);
        ctx.lineTo(b.x, b.y);
        ctx.stroke();
      }
    }

    ctx.save();
    ctx.translate(head.vx, head.vy);
    ctx.rotate(head.angle);
    ctx.scale(hs, hs);

    const flareAng = jawFlare * 0.38;

    for (const sy of [-1, 1]) {
      ctx.strokeStyle = t.antLight;
      ctx.lineWidth = 1.1;
      ctx.beginPath();
      ctx.moveTo(21, sy * 2.5);
      ctx.quadraticCurveTo(27, sy * 4.5, 29, sy * 1.6);
      ctx.stroke();
    }

    for (const sy of [-1, 1]) {
      ctx.save();
      ctx.translate(15, sy * 8.2);
      ctx.rotate(sy * flareAng);

      ctx.fillStyle = t.fangBase;
      ctx.strokeStyle = t.bevelSoft;
      ctx.lineWidth = 0.85;
      ctx.beginPath();
      ctx.moveTo(-2, 0);
      ctx.quadraticCurveTo(10, sy * 8.4, 18, sy * 4.8);
      ctx.quadraticCurveTo(11, sy * 2.0, 2, -sy * 1.6);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();

      ctx.fillStyle = fangGrad;
      ctx.beginPath();
      ctx.moveTo(15, sy * 4.6);
      ctx.quadraticCurveTo(24, sy * 2.8, 28, -sy * 1.6);
      ctx.quadraticCurveTo(20, sy * 0.6, 13.5, sy * 1.8);
      ctx.closePath();
      ctx.fill();
      ctx.strokeStyle = '#94a3b8';
      ctx.lineWidth = 0.6;
      ctx.stroke();

      if (jawSnapTimer > 0) {
        ctx.fillStyle = 'rgba(255, 255, 255, 0.82)';
        ctx.beginPath();
        ctx.arc(27.5, -sy * 1.5, 1.1, 0, Math.PI * 2);
        ctx.fill();
      }

      ctx.restore();
    }

    for (const sy of [-1, 1]) {
      ctx.fillStyle = t.headBotB;
      ctx.strokeStyle = t.bevelSoft;
      ctx.lineWidth = 0.72;
      ctx.beginPath();
      ctx.moveTo(-1, sy * 9.5);
      ctx.quadraticCurveTo(-11, sy * 15.5, -20, sy * 13.5);
      ctx.quadraticCurveTo(-12, sy * 10.5, -6, sy * 5.8);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();
    }

    ctx.fillStyle = t.underShadow;
    ctx.beginPath();
    ctx.moveTo(26, 0);
    ctx.quadraticCurveTo(22, -9.5, 10, -13.8);
    ctx.quadraticCurveTo(-2, -14.2, -13, -8.5);
    ctx.lineTo(-10, 0);
    ctx.lineTo(-13, 8.5);
    ctx.quadraticCurveTo(-2, 14.2, 10, 13.8);
    ctx.quadraticCurveTo(22, 9.5, 26, 0);
    ctx.closePath();
    ctx.fill();

    ctx.fillStyle = headGradTop;
    ctx.beginPath();
    ctx.moveTo(24.5, 0);
    ctx.quadraticCurveTo(20.5, -8.8, 9.5, -12.8);
    ctx.quadraticCurveTo(-2, -13.2, -11, -7.2);
    ctx.lineTo(-7.5, 0);
    ctx.closePath();
    ctx.fill();

    ctx.fillStyle = headGradBot;
    ctx.beginPath();
    ctx.moveTo(24.5, 0);
    ctx.quadraticCurveTo(20.5, 8.8, 9.5, 12.8);
    ctx.quadraticCurveTo(-2, 13.2, -11, 7.2);
    ctx.lineTo(-7.5, 0);
    ctx.closePath();
    ctx.fill();

    ctx.strokeStyle = t.bevel;
    ctx.lineWidth = 0.92;
    ctx.beginPath();
    ctx.moveTo(24.5, 0);
    ctx.quadraticCurveTo(20.5, -8.8, 9.5, -12.8);
    ctx.quadraticCurveTo(-2, -13.2, -11, -7.2);
    ctx.lineTo(-7.5, 0);
    ctx.lineTo(-11, 7.2);
    ctx.quadraticCurveTo(-2, 13.2, 9.5, 12.8);
    ctx.quadraticCurveTo(20.5, 8.8, 24.5, 0);
    ctx.stroke();

    ctx.strokeStyle = t.bevelSoft;
    ctx.lineWidth = 0.72;
    ctx.beginPath();
    ctx.moveTo(-7.5, 0);
    ctx.lineTo(4, 0);
    ctx.lineTo(15, -6.5);
    ctx.moveTo(4, 0);
    ctx.lineTo(15, 6.5);
    ctx.stroke();

    if (t.hasCarapaceSheen) {
      ctx.fillStyle = 'rgba(255, 255, 255, 0.22)';
      ctx.beginPath();
      ctx.ellipse(9, -5.5, 7.5, 2.6, -0.35, 0, Math.PI * 2);
      ctx.fill();
    }

    if (t.hasOcularEyes) {
      const crownR = 6.2;
      ctx.fillStyle = '#f5f5f4';
      ctx.beginPath();
      ctx.arc(3, 0, crownR, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = ocularIrisGrad;
      ctx.beginPath();
      ctx.arc(3.8, 0, crownR * 0.66, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = '#09040a';
      ctx.beginPath();
      ctx.arc(4.2, 0, crownR * 0.34, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = '#ffffff';
      ctx.beginPath();
      ctx.arc(2.4, -1.8, 1.3, 0, Math.PI * 2);
      ctx.fill();
    }

    for (const ey of [-8.8, 8.8]) {
      ctx.fillStyle = t.eyeIris;
      ctx.beginPath();
      ctx.ellipse(12, ey, 2.8, 1.55, ey < 0 ? -0.38 : 0.38, 0, Math.PI * 2);
      ctx.fill();

      ctx.fillStyle = t.eyePupil;
      ctx.beginPath();
      ctx.ellipse(12.2, ey, 1.9, 1.0, ey < 0 ? -0.38 : 0.38, 0, Math.PI * 2);
      ctx.fill();

      ctx.fillStyle = t.eyeGleam;
      ctx.beginPath();
      ctx.arc(13.0, ey - Math.sign(ey) * 0.4, 0.75, 0, Math.PI * 2);
      ctx.fill();
    }

    ctx.restore();
    ctx.globalAlpha = 1;
  }

  for (let w = 0; w < 14; w++) {
    stepSpineAndAppendages(0.032, false);
  }

  if (crackOnStart) {
    triggerScreenCrack(width * 0.5, height * 0.48);
  }

  let lastT = performance.now();

  function animate(now) {
    requestAnimationFrame(animate);
    const dt = Math.max(0.001, Math.min((now - lastT) / 1000, 0.05));
    const dtScale = Math.max(0.01, Math.min((now - lastT) / 16.6667, 2.5));
    lastT = now;

    mouseStillMs += dt * 1000;
    lungeBoost = Math.max(0, lungeBoost - dt * 1.7);
    jawFlare = Math.max(0, jawFlare - dt * 2.8);
    jawSnapTimer = Math.max(0, jawSnapTimer - dt);
    screenShake = Math.max(0, screenShake - dt * 3.6);

    stepSpineAndAppendages(dt, true);

    ctx.fillStyle = '#000000';
    ctx.fillRect(0, 0, width, height);

    ctx.save();
    if (screenShake > 0.01) {
      const mag = screenShake * 8.5;
      ctx.translate((Math.random() - 0.5) * mag, (Math.random() - 0.5) * mag);
    }

    const t = config.theme;
    const s = renderScale();

    ctx.fillStyle = t.dustTint;
    for (let i = 0; i < ambientMotes.length; i++) {
      const mt = ambientMotes[i];
      mt.x += mt.vx * dtScale;
      mt.y += mt.vy * dtScale;
      if (mt.y < -5) {
        mt.y = height + 5;
        mt.x = Math.random() * width;
      }
      if (mt.x < -5) mt.x = width + 5;
      if (mt.x > width + 5) mt.x = -5;
      ctx.globalAlpha = mt.a;
      ctx.beginPath();
      ctx.arc(mt.x, mt.y, mt.r, 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.globalAlpha = 1;

    if (config.fxEnabled && !jumping && !faceJumping && currentSpeed > 110 && Math.random() < 0.35) {
      const pick = legData[Math.floor(Math.random() * legData.length)];
      spawnDust(
        pick.footX,
        pick.footY,
        (Math.random() - 0.5) * 0.75,
        (Math.random() - 0.5) * 0.75,
        (0.75 + Math.random() * 0.75) * s,
        0.028 + Math.random() * 0.02
      );
    }

    for (let i = skitterRipples.length - 1; i >= 0; i--) {
      const rg = skitterRipples[i];
      rg.r += (rg.maxR - rg.r) * Math.min(1, dt * 8.0);
      rg.life -= dt * 2.4;
      if (rg.life <= 0) {
        skitterRipples.splice(i, 1);
        continue;
      }
      ctx.strokeStyle = t.rippleTint;
      ctx.globalAlpha = Math.min(1, rg.life * 0.42 * config.intensity);
      ctx.lineWidth = 1.3 * s;
      ctx.beginPath();
      ctx.arc(rg.x, rg.y, rg.r, 0, Math.PI * 2);
      ctx.stroke();
    }
    ctx.globalAlpha = 1;

    drawGroundShadow(s);
    drawWalkingLegs();
    drawTerminalTailCerci();
    drawDorsalTergitePlates(s);
    drawAntennaeAndHead();

    for (let i = dustParticles.length - 1; i >= 0; i--) {
      const p = dustParticles[i];
      p.x += p.vx * dtScale;
      p.y += p.vy * dtScale;
      p.vx *= 0.94;
      p.vy *= 0.94;
      p.life -= p.decay * dtScale;
      if (p.life <= 0) {
        dustParticles.splice(i, 1);
        continue;
      }
      const dSize = p.radius * (0.6 + p.life * 0.8) * 3.2;
      ctx.globalAlpha = Math.min(1, p.life * 0.55 * config.intensity);
      ctx.drawImage(dustSprite, p.x - dSize * 0.5, p.y - dSize * 0.5, dSize, dSize);
    }
    ctx.globalAlpha = 1;

    // Embedded broken laptop LCD glass overlay rendered above creature so damage sits physically in front glass
    if (activeCrack) {
      if (!config.persistCrack && !crackOnStart) {
        activeCrack.life -= dt;
      }
      activeCrack.flash = Math.max(0, activeCrack.flash - dt * 5.2);

      if (activeCrack.life <= 0 && !config.persistCrack && !crackOnStart) {
        clearScreenCrack();
      } else {
        const crackAlpha = config.persistCrack || crackOnStart
          ? 1.0
          : clamp(activeCrack.life / 1.5, 0, 1);
        ctx.save();
        ctx.globalAlpha = crackAlpha;
        ctx.drawImage(crackCanvas, 0, 0, width, height);

        // Brief subtle backlight flicker strictly around impact point at moment of strike
        if (activeCrack.flash > 0.01) {
          const ix = activeCrack.nx * width;
          const iy = activeCrack.ny * height;
          const fg = ctx.createRadialGradient(ix, iy, 2, ix, iy, 76);
          fg.addColorStop(0, `rgba(224, 238, 255, ${(activeCrack.flash * 0.22).toFixed(3)})`);
          fg.addColorStop(0.45, `rgba(96, 165, 250, ${(activeCrack.flash * 0.08).toFixed(3)})`);
          fg.addColorStop(1, 'rgba(0, 0, 0, 0)');
          ctx.fillStyle = fg;
          ctx.beginPath();
          ctx.arc(ix, iy, 76, 0, Math.PI * 2);
          ctx.fill();
        }
        ctx.restore();
      }
    }

    ctx.restore();
  }

  let panelOpen = openPanelOnStart;
  if (panelOpen) {
    settingsPanel.style.transition = 'none';
    settingsPanel.classList.add('open');
  }
  if (cleanCapture) {
    const h = document.getElementById('hint');
    if (h) h.style.display = 'none';
    toggleSettingsBtn.style.display = 'none';
    settingsPanel.style.display = 'none';
  }

  function applyVersion(key, emitSwitchMotion) {
    if (!VERSIONS[key]) return;
    config.versionKey = key;
    config.theme = VERSIONS[key];
    rebuildThemeAssets();

    formBadge.textContent = config.theme.badge;
    formBadge.style.color = config.theme.accentHex;
    formBadge.style.borderColor = config.theme.accentHex + '55';
    formBadge.style.background = config.theme.accentHex + '22';
    toggleFxBtn.style.backgroundColor = config.fxEnabled ? config.theme.accentHex : '';
    toggleDartBtn.style.backgroundColor = config.dartEnabled ? config.theme.accentHex : '';
    toggleCrackBtn.style.backgroundColor = config.crackEnabled ? config.theme.accentHex : '';
    togglePersistCrackBtn.style.backgroundColor = config.persistCrack ? config.theme.accentHex : '';

    versionBtns.forEach((btn) => {
      btn.classList.toggle('active', btn.getAttribute('data-version') === key);
    });

    if (emitSwitchMotion && config.fxEnabled) {
      lungeBoost = Math.max(lungeBoost, 0.55);
      jawFlare = 0.65;
      spawnSkitterRipple(elems[0].vx, elems[0].vy, 64 * renderScale());
    }
    saveState();
  }

  function syncUiFromConfig() {
    speedSlider.value = String(config.speed);
    speedValue.textContent = config.speed.toFixed(1) + 'x';
    sizeSlider.value = String(config.scale);
    sizeValue.textContent = config.scale.toFixed(2) + 'x';
    toggleFxBtn.classList.toggle('on', config.fxEnabled);
    toggleDartBtn.classList.toggle('on', config.dartEnabled);
    toggleCrackBtn.classList.toggle('on', config.crackEnabled);
    togglePersistCrackBtn.classList.toggle('on', config.persistCrack);
    syncCrackActionState();
    applyVersion(config.versionKey, false);
  }

  syncUiFromConfig();

  toggleSettingsBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    panelOpen = !panelOpen;
    settingsPanel.classList.toggle('open', panelOpen);
    hideHint();
  });

  settingsPanel.addEventListener('pointerdown', (e) => e.stopPropagation());
  settingsPanel.addEventListener('mousedown', (e) => e.stopPropagation());

  versionBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const ver = btn.getAttribute('data-version');
      if (ver) applyVersion(ver, true);
    });
  });

  speedSlider.addEventListener('input', (e) => {
    config.speed = parseFloat(e.target.value);
    speedValue.textContent = config.speed.toFixed(1) + 'x';
    saveState();
  });

  sizeSlider.addEventListener('input', (e) => {
    config.scale = parseFloat(e.target.value);
    sizeValue.textContent = config.scale.toFixed(2) + 'x';
    saveState();
  });

  toggleFxBtn.addEventListener('click', () => {
    config.fxEnabled = !config.fxEnabled;
    toggleFxBtn.classList.toggle('on', config.fxEnabled);
    toggleFxBtn.style.backgroundColor = config.fxEnabled ? config.theme.accentHex : '';
    saveState();
  });

  toggleDartBtn.addEventListener('click', () => {
    config.dartEnabled = !config.dartEnabled;
    toggleDartBtn.classList.toggle('on', config.dartEnabled);
    toggleDartBtn.style.backgroundColor = config.dartEnabled ? config.theme.accentHex : '';
    saveState();
  });

  toggleCrackBtn.addEventListener('click', () => {
    config.crackEnabled = !config.crackEnabled;
    toggleCrackBtn.classList.toggle('on', config.crackEnabled);
    toggleCrackBtn.style.backgroundColor = config.crackEnabled ? config.theme.accentHex : '';
    if (!config.crackEnabled && activeCrack && !config.persistCrack) {
      clearScreenCrack();
    }
    saveState();
  });

  togglePersistCrackBtn.addEventListener('click', () => {
    config.persistCrack = !config.persistCrack;
    togglePersistCrackBtn.classList.toggle('on', config.persistCrack);
    togglePersistCrackBtn.style.backgroundColor = config.persistCrack ? config.theme.accentHex : '';
    saveState();
  });

  testJumpBtn.addEventListener('click', () => {
    hideHint();
    if (!config.crackEnabled) {
      config.crackEnabled = true;
      toggleCrackBtn.classList.add('on');
      toggleCrackBtn.style.backgroundColor = config.theme.accentHex;
      saveState();
    }
    faceJumpTimer = SCREEN_JUMP_INTERVAL;
    startFaceJump();
  });

  clearCrackBtn.addEventListener('click', () => {
    crackOnStart = false;
    clearScreenCrack();
  });

  window.addEventListener('keydown', (e) => {
    const keys = { '1': 'ghost', '2': 'ocular', '3': 'tiger', '4': 'jewel' };
    if (keys[e.key]) {
      applyVersion(keys[e.key], true);
    } else if (e.key === 'r' || e.key === 'R') {
      const order = ['ghost', 'ocular', 'tiger', 'jewel'];
      const next = order[(order.indexOf(config.versionKey) + 1) % order.length];
      applyVersion(next, true);
    } else if (e.key === 'j' || e.key === 'J') {
      if (!config.crackEnabled) {
        config.crackEnabled = true;
        toggleCrackBtn.classList.add('on');
        toggleCrackBtn.style.backgroundColor = config.theme.accentHex;
        saveState();
      }
      faceJumpTimer = SCREEN_JUMP_INTERVAL;
      startFaceJump();
    } else if (e.key === 'c' || e.key === 'C') {
      crackOnStart = false;
      clearScreenCrack();
    }
  });

  window.__pwInteractive = (speed, intensity, cursorReactive) => {
    if (typeof speed === 'number' && !Number.isNaN(speed)) {
      config.speed = Math.max(0.4, Math.min(2.2, speed));
      speedSlider.value = String(config.speed);
      speedValue.textContent = config.speed.toFixed(1) + 'x';
    }
    if (typeof intensity === 'number' && !Number.isNaN(intensity)) {
      config.intensity = Math.max(0.2, Math.min(2.0, intensity));
    }
    if (typeof cursorReactive === 'boolean') {
      config.cursorReactive = cursorReactive;
    }
  };

  requestAnimationFrame(animate);
})();

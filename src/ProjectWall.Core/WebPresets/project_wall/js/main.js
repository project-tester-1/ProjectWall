(() => {
  'use strict';

  const canvas = document.getElementById('c');
  const ctx = canvas.getContext('2d', { alpha: false });

  const PARTICLE_COUNT = 4400;
  const EXTRUDE_LAYERS = 16;
  const EXTRUDE_DEPTH = 46;
  const STORAGE_KEY = 'pw_project_wall_text';

  let W = 1, H = 1, dpr = 1;

  let activeText = 'PROJECT WALL';
  try {
    const saved = localStorage.getItem(STORAGE_KEY);
    if (saved && saved.trim().length > 0) activeText = saved.trim().slice(0, 28);
  } catch {}

  function wrapLines(str) {
    if (str.length <= 14 || !str.includes(' ')) return [str];
    const mid = Math.floor(str.length / 2);
    let bestSplit = -1;
    let bestDist = 999;
    for (let i = 0; i < str.length; i++) {
      if (str[i] === ' ') {
        const d = Math.abs(i - mid);
        if (d < bestDist) { bestDist = d; bestSplit = i; }
      }
    }
    if (bestSplit <= 0 || bestSplit >= str.length - 1) return [str];
    return [str.slice(0, bestSplit), str.slice(bestSplit + 1)];
  }

  // Offscreen layered 3D typography canvases + volumetric particle sampling
  const TEXT_W = 1040;
  const TEXT_H = 340;
  const sliceCanvases = [];
  let frontFaceCanvas = null;

  function build3DSlices(lines, fontSize) {
    sliceCanvases.length = 0;
    for (let l = 0; l < EXTRUDE_LAYERS; l++) {
      const f = l / (EXTRUDE_LAYERS - 1); // 0 = back, 1 = near front
      const sc = document.createElement('canvas');
      sc.width = TEXT_W;
      sc.height = TEXT_H;
      const sctx = sc.getContext('2d');
      sctx.textAlign = 'center';
      sctx.textBaseline = 'middle';
      sctx.font = `900 ${fontSize}px "Segoe UI", Arial, sans-serif`;

      const r = Math.round(14 + f * 72);
      const g = Math.round(42 + f * 126);
      const b = Math.round(122 + f * 133);
      sctx.fillStyle = `rgb(${r},${g},${b})`;
      sctx.strokeStyle = `rgb(${Math.min(255, r + 28)},${Math.min(255, g + 35)},255)`;
      sctx.lineWidth = 2.5;

      if (lines.length === 1) {
        sctx.fillText(lines[0], TEXT_W * 0.5, TEXT_H * 0.5);
        sctx.strokeText(lines[0], TEXT_W * 0.5, TEXT_H * 0.5);
      } else {
        const gap = fontSize * 1.12;
        sctx.fillText(lines[0], TEXT_W * 0.5, TEXT_H * 0.5 - gap * 0.5);
        sctx.strokeText(lines[0], TEXT_W * 0.5, TEXT_H * 0.5 - gap * 0.5);
        sctx.fillText(lines[1], TEXT_W * 0.5, TEXT_H * 0.5 + gap * 0.5);
        sctx.strokeText(lines[1], TEXT_W * 0.5, TEXT_H * 0.5 + gap * 0.5);
      }
      sliceCanvases.push(sc);
    }

    // Crisp illuminated starlight-white front face with bevel rim
    frontFaceCanvas = document.createElement('canvas');
    frontFaceCanvas.width = TEXT_W;
    frontFaceCanvas.height = TEXT_H;
    const fctx = frontFaceCanvas.getContext('2d');
    fctx.textAlign = 'center';
    fctx.textBaseline = 'middle';
    fctx.font = `900 ${fontSize}px "Segoe UI", Arial, sans-serif`;

    const grad = fctx.createLinearGradient(0, TEXT_H * 0.2, 0, TEXT_H * 0.8);
    grad.addColorStop(0, '#ffffff');
    grad.addColorStop(0.5, '#dbeafe');
    grad.addColorStop(1, '#93c5fd');

    fctx.shadowColor = 'rgba(147, 197, 253, 0.85)';
    fctx.shadowBlur = 14;
    fctx.fillStyle = grad;
    fctx.strokeStyle = '#ffffff';
    fctx.lineWidth = 2.0;

    if (lines.length === 1) {
      fctx.fillText(lines[0], TEXT_W * 0.5, TEXT_H * 0.5);
      fctx.strokeText(lines[0], TEXT_W * 0.5, TEXT_H * 0.5);
    } else {
      const gap = fontSize * 1.12;
      fctx.fillText(lines[0], TEXT_W * 0.5, TEXT_H * 0.5 - gap * 0.5);
      fctx.strokeText(lines[0], TEXT_W * 0.5, TEXT_H * 0.5 - gap * 0.5);
      fctx.fillText(lines[1], TEXT_W * 0.5, TEXT_H * 0.5 + gap * 0.5);
      fctx.strokeText(lines[1], TEXT_W * 0.5, TEXT_H * 0.5 + gap * 0.5);
    }
  }

  function sampleVolumetricText(raw) {
    const label = (raw || '').trim() || 'PROJECT WALL';
    const lines = wrapLines(label);
    const off = document.createElement('canvas');
    off.width = TEXT_W;
    off.height = TEXT_H;
    const octx = off.getContext('2d');
    octx.clearRect(0, 0, TEXT_W, TEXT_H);
    octx.fillStyle = '#ffffff';
    octx.textAlign = 'center';
    octx.textBaseline = 'middle';

    const maxChars = Math.max(...lines.map(l => l.length));
    let fontSize = lines.length > 1
      ? Math.min(108, Math.floor(880 / Math.max(4, maxChars * 0.68)))
      : Math.min(124, Math.floor(920 / Math.max(4, maxChars * 0.68)));
    fontSize = Math.max(48, fontSize);
    octx.font = `900 ${fontSize}px "Segoe UI", Arial, sans-serif`;

    if (lines.length === 1) {
      octx.fillText(lines[0], TEXT_W * 0.5, TEXT_H * 0.5);
    } else {
      const gap = fontSize * 1.12;
      octx.fillText(lines[0], TEXT_W * 0.5, TEXT_H * 0.5 - gap * 0.5);
      octx.fillText(lines[1], TEXT_W * 0.5, TEXT_H * 0.5 + gap * 0.5);
    }

    build3DSlices(lines, fontSize);

    const img = octx.getImageData(0, 0, TEXT_W, TEXT_H).data;
    const edges = [];
    const interiors = [];

    for (let y = 1; y < TEXT_H - 1; y += 2) {
      for (let x = 1; x < TEXT_W - 1; x += 2) {
        const a = img[(y * TEXT_W + x) * 4 + 3];
        if (a <= 135) continue;
        const nL = img[(y * TEXT_W + (x - 2)) * 4 + 3] <= 135;
        const nR = img[(y * TEXT_W + (x + 2)) * 4 + 3] <= 135;
        const nU = img[((y - 2) * TEXT_W + x) * 4 + 3] <= 135;
        const nD = img[((y + 2) * TEXT_W + x) * 4 + 3] <= 135;
        const px = (x - TEXT_W * 0.5) * 0.78;
        const py = (y - TEXT_H * 0.5) * 0.78;
        if (nL || nR || nU || nD) edges.push({ x: px, y: py });
        else interiors.push({ x: px, y: py });
      }
    }

    if (edges.length === 0 && interiors.length === 0) return [];
    const frontPool = interiors.length > 0 ? interiors : edges;
    const wallPool = edges.length > 0 ? edges : interiors;

    const result = [];
    for (let i = 0; i < PARTICLE_COUNT; i++) {
      const role = i % 10;
      if (role < 6) {
        // Sharp front-bevel starlight sparkles
        const pool = role < 3 ? wallPool : frontPool;
        const pt = pool[(i * 7) % pool.length];
        result.push({
          x: pt.x + (Math.random() - 0.5) * 0.8,
          y: pt.y + (Math.random() - 0.5) * 0.8,
          z: EXTRUDE_DEPTH * 0.5 + (Math.random() - 0.5) * 2,
          tier: (i % 3 === 0) ? 0 : 1
        });
      } else {
        // Deep extruded side highlights
        const pt = wallPool[(i * 11) % wallPool.length];
        const zSlice = ((i % 9) / 8) - 0.5;
        result.push({
          x: pt.x,
          y: pt.y,
          z: zSlice * EXTRUDE_DEPTH,
          tier: zSlice > 0 ? 2 : 3
        });
      }
    }
    return result;
  }

  function resize() {
    dpr = Math.min(1.25, window.devicePixelRatio || 1);
    W = Math.max(1, window.innerWidth);
    H = Math.max(1, window.innerHeight);
    canvas.width = Math.max(1, Math.round(W * dpr));
    canvas.height = Math.max(1, Math.round(H * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.fillStyle = '#000000';
    ctx.fillRect(0, 0, W, H);
  }
  window.addEventListener('resize', resize);
  resize();

  const SPRITE_COLORS = ['#ffffff', '#dbeafe', '#93c5fd', '#60a5fa', '#2563eb'];
  function makePointSprite(hex) {
    const s = 16;
    const off = document.createElement('canvas');
    off.width = s; off.height = s;
    const octx = off.getContext('2d');
    const h = s * 0.5;
    const g = octx.createRadialGradient(h, h, 0, h, h, h);
    g.addColorStop(0, '#ffffff');
    g.addColorStop(0.28, hex);
    g.addColorStop(0.65, hex + '44');
    g.addColorStop(1, hex + '00');
    octx.fillStyle = g;
    octx.fillRect(0, 0, s, s);
    return off;
  }
  const sprites = SPRITE_COLORS.map(makePointSprite);

  const initialTextPts = sampleVolumetricText(activeText);
  const particles = [];
  const goldenAngle = Math.PI * (3 - Math.sqrt(5));
  for (let i = 0; i < PARTICLE_COUNT; i++) {
    const y = 1 - (i / (PARTICLE_COUNT - 1)) * 2;
    const radAtY = Math.sqrt(Math.max(0, 1 - y * y));
    const theta = goldenAngle * i;
    const sx = Math.cos(theta) * radAtY;
    const sz = Math.sin(theta) * radAtY;
    const sy = y;

    const tp = initialTextPts[i] || { x: sx * 120, y: sy * 60, z: sz * 20, tier: 1 };
    const colorTier = (i % 9 === 0) ? 0 : (i % 4 === 0 ? 1 : (i % 3 === 0 ? 2 : (i % 2 === 0 ? 3 : 4)));

    particles.push({
      x: (Math.random() - 0.5) * 4,
      y: (Math.random() - 0.5) * 4,
      z: (Math.random() - 0.5) * 4,
      sx, sy, sz,
      tx: tp.x, ty: tp.y, tz: tp.z,
      textTier: tp.tier,
      baseTier: colorTier,
      phase: Math.random() * Math.PI * 2,
      size: 0.95 + Math.random() * 1.4,
      twinkleSpd: 1.5 + Math.random() * 3.0
    });
  }

  function applyCustomText(newText) {
    const clean = (newText || '').trim().slice(0, 28) || 'PROJECT WALL';
    activeText = clean;
    try { localStorage.setItem(STORAGE_KEY, activeText); } catch {}
    const inputEl = document.getElementById('customText');
    if (inputEl && inputEl.value !== activeText) inputEl.value = activeText;

    const pts = sampleVolumetricText(activeText);
    for (let i = 0; i < particles.length; i++) {
      const tp = pts[i];
      if (!tp) continue;
      particles[i].tx = tp.x;
      particles[i].ty = tp.y;
      particles[i].tz = tp.z;
      particles[i].textTier = tp.tier;
    }
  }

  let mode = 'auto';
  const hudDrawer = document.getElementById('hudDrawer');
  const modeBtns = Array.from(document.querySelectorAll('.mode-row .btn'));
  const customInput = document.getElementById('customText');
  const keypadEl = document.getElementById('keypad');
  customInput.value = activeText;

  document.getElementById('hudToggle').onclick = () => hudDrawer.classList.toggle('open');
  for (const b of modeBtns) {
    b.onclick = () => {
      mode = b.dataset.mode;
      for (const ob of modeBtns) ob.classList.toggle('on', ob === b);
    };
  }

  document.getElementById('applyTextBtn').onclick = () => {
    applyCustomText(customInput.value);
    if (mode === 'sphere' || mode === 'waves') {
      mode = 'text';
      for (const ob of modeBtns) ob.classList.toggle('on', ob.dataset.mode === 'text');
    }
  };
  document.getElementById('resetTextBtn').onclick = () => {
    customInput.value = 'PROJECT WALL';
    applyCustomText('PROJECT WALL');
  };
  customInput.addEventListener('keydown', e => {
    if (e.key === 'Enter') {
      e.preventDefault();
      document.getElementById('applyTextBtn').click();
    }
  });

  const KEY_ROWS = [
    ['1','2','3','4','5','6','7','8','9','0'],
    ['Q','W','E','R','T','Y','U','I','O','P'],
    ['A','S','D','F','G','H','J','K','L'],
    ['Z','X','C','V','B','N','M','DEL'],
    ['SPACE','CLEAR','SET']
  ];
  for (const row of KEY_ROWS) {
    const rDiv = document.createElement('div');
    rDiv.className = 'k-row';
    for (const k of row) {
      const kb = document.createElement('button');
      kb.className = 'k-btn' + (k.length > 1 ? ' wide' : '');
      kb.textContent = k;
      kb.onclick = () => {
        if (k === 'DEL') customInput.value = customInput.value.slice(0, -1);
        else if (k === 'CLEAR') customInput.value = '';
        else if (k === 'SPACE') { if (customInput.value.length < 28) customInput.value += ' '; }
        else if (k === 'SET') document.getElementById('applyTextBtn').click();
        else if (customInput.value.length < 28) customInput.value += k;
      };
      rDiv.appendChild(kb);
    }
    keypadEl.appendChild(rDiv);
  }
  document.getElementById('kbdToggleBtn').onclick = () => keypadEl.classList.toggle('open');

  let mx = W * 0.5, my = H * 0.5;
  let targetYaw = 0.22, targetPitch = -0.10;
  let yaw = 0.22, pitch = -0.10;
  let pulsePower = 0;
  let pulseX = W * 0.5, pulseY = H * 0.5;

  window.addEventListener('mousemove', e => {
    mx = e.clientX;
    my = e.clientY;
    targetYaw = ((mx / W) - 0.5) * 0.78;
    targetPitch = ((my / H) - 0.5) * 0.44;
  });

  window.addEventListener('mousedown', e => {
    if (e.target.closest('.hud-corner')) return;
    pulsePower = 1.0;
    pulseX = e.clientX;
    pulseY = e.clientY;
  });

  const startTime = performance.now();
  let lastTime = startTime;

  function computeWeights(elapsed) {
    if (mode === 'sphere') return { sphere: 1, waves: 0, text: 0 };
    if (mode === 'waves')  return { sphere: 0, waves: 1, text: 0 };
    if (mode === 'text')   return { sphere: 0, waves: 0, text: 1 };

    if (elapsed < 1.1) {
      const k = Math.max(0, 1 - elapsed / 1.1);
      return { sphere: 1 - k * k, waves: 0, text: 0 };
    }

    const cyc = (elapsed - 1.1) % 15.0;
    if (cyc < 2.2) {
      const s = Math.max(0, Math.min(1, cyc / 2.2));
      const sm = s * s * (3 - 2 * s);
      return { sphere: 1 - sm, waves: sm, text: 0 };
    }
    if (cyc < 5.5) return { sphere: 0, waves: 1, text: 0 };
    if (cyc < 7.0) {
      const s = (cyc - 5.5) / 1.5;
      const sm = s * s * (3 - 2 * s);
      return { sphere: sm, waves: 1 - sm, text: 0 };
    }
    if (cyc < 8.7) {
      const s = (cyc - 7.0) / 1.7;
      const sm = s * s * (3 - 2 * s);
      return { sphere: 1 - sm, waves: 0, text: sm };
    }
    if (cyc < 13.3) return { sphere: 0, waves: 0, text: 1 };
    const s = (cyc - 13.3) / 1.7;
    const sm = s * s * (3 - 2 * s);
    return { sphere: sm, waves: 0, text: 1 - sm };
  }

  function renderExtruded3DText(rotY, rotX, textScale, solidAlpha, fov) {
    if (solidAlpha <= 0.02 || sliceCanvases.length === 0 || !frontFaceCanvas) return;

    const cy = Math.cos(rotY), sy = Math.sin(rotY);
    const cx = Math.cos(rotX), sx = Math.sin(rotX);
    const centerX = W * 0.5;
    const centerY = H * 0.5;
    const drawW = TEXT_W * 0.78 * textScale;
    const drawH = TEXT_H * 0.78 * textScale;

    // Perspective foreshortening from 3D rotation
    const scaleX = Math.max(0.28, Math.abs(cy));
    const scaleY = Math.max(0.45, Math.abs(cx));
    const skewY = -sy * sx * 0.35;

    ctx.save();
    ctx.globalCompositeOperation = 'source-over';

    // Draw back-to-front extruded 3D layers
    for (let l = 0; l < EXTRUDE_LAYERS; l++) {
      const f = l / (EXTRUDE_LAYERS - 1);
      const localZ = (f - 0.5) * EXTRUDE_DEPTH * textScale;

      // Rotate center point (0, 0, localZ)
      const x1 = -localZ * sy;
      const z1 = localZ * cy;
      const y2 = -z1 * sx;
      const z2 = z1 * cx;

      const persp = fov / Math.max(120, fov + z2 + 120);
      const sxPos = centerX + x1 * persp;
      const syPos = centerY + y2 * persp;

      ctx.save();
      ctx.globalAlpha = solidAlpha * (0.65 + f * 0.35);
      ctx.translate(sxPos, syPos);
      ctx.transform(scaleX * persp, skewY, 0, scaleY * persp, 0, 0);
      ctx.drawImage(sliceCanvases[l], -drawW * 0.5, -drawH * 0.5, drawW, drawH);
      ctx.restore();
    }

    // Crisp luminous front face at +EXTRUDE_DEPTH * 0.5
    {
      const localZ = EXTRUDE_DEPTH * 0.5 * textScale;
      const x1 = -localZ * sy;
      const z1 = localZ * cy;
      const y2 = -z1 * sx;
      const z2 = z1 * cx;
      const persp = fov / Math.max(120, fov + z2 + 120);

      ctx.save();
      ctx.globalAlpha = solidAlpha;
      ctx.translate(centerX + x1 * persp, centerY + y2 * persp);
      ctx.transform(scaleX * persp, skewY, 0, scaleY * persp, 0, 0);
      ctx.drawImage(frontFaceCanvas, -drawW * 0.5, -drawH * 0.5, drawW, drawH);
      ctx.restore();
    }

    ctx.restore();
  }

  function loop(now) {
    const dt = Math.min(0.05, Math.max(0.002, (now - lastTime) / 1000));
    lastTime = now;
    const elapsed = (now - startTime) * 0.001;
    const step = dt * 60;

    pulsePower *= Math.pow(0.92, step);
    yaw += (targetYaw - yaw) * Math.min(1, dt * 4.5);
    pitch += (targetPitch - pitch) * Math.min(1, dt * 4.5);

    const w = computeWeights(elapsed);

    // Crisp clear during 3D text so letters never smear; soft trail during orb/waves
    ctx.globalCompositeOperation = 'source-over';
    ctx.globalAlpha = 1;
    const clearAlpha = w.text > 0.25 ? 0.92 : 0.34;
    ctx.fillStyle = `rgba(0, 0, 0, ${clearAlpha})`;
    ctx.fillRect(0, 0, W, H);

    const scaleBase = Math.min(W, H) * 0.32;
    const textScale = Math.min(W * 0.88 / 820, H * 0.52 / 260);

    const textOrbitY = Math.sin(elapsed * 0.65) * 0.26;
    const textOrbitX = -0.10 + Math.cos(elapsed * 0.50) * 0.12;
    const rotY = yaw * (w.text > 0.5 ? 0.65 : 1.0) + (elapsed * 0.38) * (1 - w.text) + textOrbitY * w.text;
    const rotX = pitch * (w.text > 0.5 ? 0.55 : 1.0) + Math.sin(elapsed * 0.45) * 0.22 * (1 - w.text) + textOrbitX * w.text;
    const cy = Math.cos(rotY), sy = Math.sin(rotY);
    const cx = Math.cos(rotX), sx = Math.sin(rotX);

    const fov = 720;
    const centerX = W * 0.5;
    const centerY = H * 0.5;
    const followRate = Math.min(1, dt * (w.text > 0.5 ? 8.5 : 5.4));
    const waveT = elapsed * 1.15;

    // Render crisp solid extruded 3D typography when coalesced
    const solidAlpha = Math.pow(Math.max(0, (w.text - 0.35) / 0.65), 1.6);
    renderExtruded3DText(rotY, rotX, textScale, solidAlpha, fov);

    ctx.globalCompositeOperation = 'lighter';

    for (let i = 0; i < PARTICLE_COUNT; i++) {
      const p = particles[i];

      const spR = scaleBase * (0.94 + 0.06 * Math.sin(waveT * 1.4 + p.phase));
      const spX = p.sx * spR;
      const spY = p.sy * spR;
      const spZ = p.sz * spR;

      const n1 = Math.sin(p.sx * 3.1 + waveT) * Math.cos(p.sy * 2.8 - waveT * 0.8);
      const n2 = Math.cos(p.sz * 3.4 - waveT * 0.9) * Math.sin(p.sx * 2.3 + p.sy * 2.5);
      const fold = Math.sin(p.sy * 4.2 + n1 * 2.4 + waveT * 0.7);
      const wvX = (p.sx * 1.25 + n1 * 0.65 + fold * 0.28) * scaleBase * 1.18;
      const wvY = (p.sy * 1.05 + n2 * 0.62) * scaleBase * 1.18;
      const wvZ = (p.sz * 0.95 + (n1 - n2) * 0.72 + Math.cos(fold * 2.2) * 0.35) * scaleBase * 1.18;

      const tx = p.tx * textScale;
      const ty = p.ty * textScale;
      const tz = p.tz * textScale;

      const destX = spX * w.sphere + wvX * w.waves + tx * w.text;
      const destY = spY * w.sphere + wvY * w.waves + ty * w.text;
      const destZ = spZ * w.sphere + wvZ * w.waves + tz * w.text;

      p.x += (destX - p.x) * followRate;
      p.y += (destY - p.y) * followRate;
      p.z += (destZ - p.z) * followRate;

      const x1 = p.x * cy - p.z * sy;
      const z1 = p.x * sy + p.z * cy;
      const y2 = p.y * cx - z1 * sx;
      const z2 = p.y * sx + z1 * cx;

      const depth = fov + z2 + 120;
      if (depth < 40) continue;
      const persp = fov / depth;

      let screenX = centerX + x1 * persp;
      let screenY = centerY + y2 * persp;

      const mdx = screenX - mx;
      const mdy = screenY - my;
      const md2 = mdx * mdx + mdy * mdy;
      if (md2 < 14400 && md2 > 1) {
        const md = Math.sqrt(md2);
        const push = (1 - md / 120) * (10 + pulsePower * 36) * (w.text > 0.5 ? 0.35 : 1.0);
        screenX += (mdx / md) * push;
        screenY += (mdy / md) * push;
      }

      if (pulsePower > 0.05) {
        const pdx = screenX - pulseX;
        const pdy = screenY - pulseY;
        const pd = Math.hypot(pdx, pdy) + 1;
        const ring = Math.exp(-Math.abs(pd - (1 - pulsePower) * 420) * 0.015) * pulsePower * 22;
        screenX += (pdx / pd) * ring;
        screenY += (pdy / pd) * ring;
      }

      const twinkle = 0.58 + 0.42 * Math.sin(elapsed * p.twinkleSpd + p.phase);
      const tier = w.text > 0.5 ? p.textTier : p.baseTier;
      const sprite = sprites[tier];
      const textFade = w.text > 0.5 ? (tier <= 1 ? 0.65 : 0.42) : 0.92;
      const alpha = Math.min(1, Math.max(0.08, (persp * 0.88) * twinkle * textFade));
      const drawSize = p.size * persp * (w.text > 0.5 ? 0.65 : 1.0);

      ctx.globalAlpha = alpha;
      ctx.drawImage(sprite, screenX - drawSize, screenY - drawSize, drawSize * 2, drawSize * 2);
    }

    ctx.globalAlpha = 1;
    ctx.globalCompositeOperation = 'source-over';
    requestAnimationFrame(loop);
  }
  requestAnimationFrame(loop);
})();

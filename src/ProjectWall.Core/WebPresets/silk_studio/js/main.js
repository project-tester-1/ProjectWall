(() => {
  'use strict';

  const c = document.getElementById('c');
  const ctx = c.getContext('2d');

  const MAX_UNDO_BYTES = 48 * 1024 * 1024;
  const undoStack = [], redoStack = [];

  function maxUndoSnapshots() {
    return Math.max(1, Math.floor(MAX_UNDO_BYTES / Math.max(1, W * H * 4)));
  }

  let W = 1, H = 1;
  function resize() {
    const nw = Math.max(1, window.innerWidth);
    const nh = Math.max(1, window.innerHeight);
    let prev = null;
    if (c.width > 1 && c.height > 1) {
      try { prev = ctx.getImageData(0, 0, c.width, c.height); } catch {}
    }
    const changed = (nw !== W || nh !== H);
    W = c.width = nw;
    H = c.height = nh;
    ctx.fillStyle = '#000000';
    ctx.fillRect(0, 0, W, H);
    if (prev) ctx.putImageData(prev, 0, 0);
    if (changed) { undoStack.length = 0; redoStack.length = 0; }
  }
  window.addEventListener('resize', resize);
  resize();

  function hash2(x, y) {
    const n = Math.sin(x * 127.1 + y * 311.7) * 43758.5453123;
    return n - Math.floor(n);
  }
  function vnoise(x, y) {
    const ix = Math.floor(x), iy = Math.floor(y);
    const fx = x - ix, fy = y - iy;
    const ux = fx * fx * (3 - 2 * fx), uy = fy * fy * (3 - 2 * fy);
    const a = hash2(ix, iy), b = hash2(ix + 1, iy);
    const d = hash2(ix, iy + 1), e = hash2(ix + 1, iy + 1);
    return a + (b - a) * ux + (d - a) * uy + (a - b - d + e) * ux * uy;
  }

  let sym = 6, glowBoost = 1.5, mirror = true, spiral = true, autoWeave = true;
  let col1 = '#38bdf8', col2 = '#c084fc';

  function pushSnapshot() {
    try {
      undoStack.push(ctx.getImageData(0, 0, W, H));
      const cap = maxUndoSnapshots();
      while (undoStack.length > cap) undoStack.shift();
      redoStack.length = 0;
    } catch {}
  }

  const symRng = document.getElementById('symRng');
  const symVal = document.getElementById('symVal');
  symRng.oninput = () => { sym = Number(symRng.value); symVal.textContent = sym + 'x'; };

  const glowRng = document.getElementById('glowRng');
  const glowVal = document.getElementById('glowVal');
  glowRng.oninput = () => { glowBoost = Number(glowRng.value); glowVal.textContent = glowBoost.toFixed(1) + 'x'; };

  const mirrorBtn = document.getElementById('mirrorBtn');
  mirrorBtn.onclick = () => { mirror = !mirror; mirrorBtn.classList.toggle('on', mirror); };

  const spiralBtn = document.getElementById('spiralBtn');
  spiralBtn.onclick = () => { spiral = !spiral; spiralBtn.classList.toggle('on', spiral); };

  const autoBtn = document.getElementById('autoBtn');
  autoBtn.onclick = () => { autoWeave = !autoWeave; autoBtn.classList.toggle('on', autoWeave); };

  const col1El = document.getElementById('col1');
  const col2El = document.getElementById('col2');
  col1El.oninput = () => col1 = col1El.value;
  col2El.oninput = () => col2 = col2El.value;
  document.querySelectorAll('.swatch').forEach(sw => {
    sw.onclick = () => {
      col1 = sw.dataset.c1; col2 = sw.dataset.c2;
      col1El.value = col1; col2El.value = col2;
    };
  });

  document.getElementById('newBtn').onclick = () => {
    pushSnapshot();
    ctx.globalCompositeOperation = 'source-over';
    ctx.fillStyle = '#000000';
    ctx.fillRect(0, 0, W, H);
  };
  document.getElementById('undoBtn').onclick = () => {
    if (!undoStack.length) return;
    redoStack.push(ctx.getImageData(0, 0, W, H));
    ctx.putImageData(undoStack.pop(), 0, 0);
  };
  document.getElementById('redoBtn').onclick = () => {
    if (!redoStack.length) return;
    undoStack.push(ctx.getImageData(0, 0, W, H));
    ctx.putImageData(redoStack.pop(), 0, 0);
  };

  const bar = document.getElementById('bar');
  document.getElementById('hideBtn').onclick = () => bar.classList.toggle('collapsed');

  function hexToRgb(hex) {
    const n = parseInt(hex.slice(1), 16);
    return [(n >> 16) & 255, (n >> 8) & 255, n & 255];
  }

  const STRANDS = 14;
  let drawing = false;
  let mx = W * 0.5, my = H * 0.5;
  let lastUserStroke = 0;

  const ribbon = Array.from({ length: STRANDS }, (_, i) => ({
    x: W * 0.5, y: H * 0.5, px: W * 0.5, py: H * 0.5,
    vx: 0, vy: 0, phase: i * 0.52,
    offsetA: (i / STRANDS) * Math.PI * 2
  }));

  function resetRibbon(x, y) {
    for (let i = 0; i < STRANDS; i++) {
      ribbon[i].x = ribbon[i].px = x + Math.cos(ribbon[i].offsetA) * 6;
      ribbon[i].y = ribbon[i].py = y + Math.sin(ribbon[i].offsetA) * 6;
      ribbon[i].vx = ribbon[i].vy = 0;
    }
  }

  window.addEventListener('mousedown', e => {
    if (e.target.closest('.dock')) return;
    pushSnapshot();
    drawing = true;
    mx = e.clientX; my = e.clientY;
    lastUserStroke = performance.now();
    resetRibbon(mx, my);
  });
  window.addEventListener('mousemove', e => {
    mx = e.clientX; my = e.clientY;
    if (drawing) lastUserStroke = performance.now();
  });
  window.addEventListener('mouseup', () => { drawing = false; });

  window.addEventListener('keydown', e => {
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'z') {
      e.preventDefault(); document.getElementById('undoBtn').click();
    } else if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'y') {
      e.preventDefault(); document.getElementById('redoBtn').click();
    }
  });

  function drawSymmetricSegment(x0, y0, x1, y1, colorStr, alpha, width) {
    const cx = W * 0.5, cy = H * 0.5;
    const dx0 = x0 - cx, dy0 = y0 - cy;
    const dx1 = x1 - cx, dy1 = y1 - cy;

    ctx.strokeStyle = colorStr;
    ctx.globalAlpha = Math.min(1, alpha);
    ctx.lineWidth = width;

    for (let s = 0; s < sym; s++) {
      const ang = (s / sym) * Math.PI * 2;
      const ca = Math.cos(ang), sa = Math.sin(ang);
      const rx0 = cx + dx0 * ca - dy0 * sa;
      const ry0 = cy + dx0 * sa + dy0 * ca;
      const rx1 = cx + dx1 * ca - dy1 * sa;
      const ry1 = cy + dx1 * sa + dy1 * ca;

      ctx.beginPath();
      ctx.moveTo(rx0, ry0);
      ctx.lineTo(rx1, ry1);
      ctx.stroke();

      if (mirror) {
        const mx0 = cx - (dx0 * ca + dy0 * sa);
        const my0 = cy - (dx0 * sa - dy0 * ca);
        const mx1 = cx - (dx1 * ca + dy1 * sa);
        const my1 = cy - (dx1 * sa - dy1 * ca);
        ctx.beginPath();
        ctx.moveTo(mx0, my0);
        ctx.lineTo(mx1, my1);
        ctx.stroke();
      }
    }
  }

  let autoPhase = 0;
  function stepStrands(targetX, targetY, t, alphaScale) {
    const c1 = hexToRgb(col1), c2 = hexToRgb(col2);
    ctx.globalCompositeOperation = 'lighter';
    ctx.lineCap = 'round';
    const boost = alphaScale * glowBoost;

    for (let i = 0; i < STRANDS; i++) {
      const st = ribbon[i];
      st.px = st.x;
      st.py = st.y;

      const nv = vnoise(st.x * 0.0065 + t * 0.35, st.y * 0.0065 + st.phase) * Math.PI * 4.5;
      const nForce = 1.95;
      let ax = (targetX - st.x) * 0.068 + Math.cos(nv) * nForce;
      let ay = (targetY - st.y) * 0.068 + Math.sin(nv) * nForce;

      if (spiral) {
        const cx = W * 0.5 - st.x, cy = H * 0.5 - st.y;
        const d = Math.hypot(cx, cy) + 1;
        ax += (cx / d) * 0.35 - (cy / d) * 0.52;
        ay += (cy / d) * 0.35 + (cx / d) * 0.52;
      }

      st.vx = (st.vx + ax) * 0.86;
      st.vy = (st.vy + ay) * 0.86;
      st.x += st.vx;
      st.y += st.vy;

      const mix = 0.5 + 0.5 * Math.sin(t * 0.9 + i * 0.42);
      const r = Math.min(255, Math.round((c1[0] + (c2[0] - c1[0]) * mix) * 1.12));
      const g = Math.min(255, Math.round((c1[1] + (c2[1] - c1[1]) * mix) * 1.12));
      const b = Math.min(255, Math.round((c1[2] + (c2[2] - c1[2]) * mix) * 1.12));
      const rgb = `rgb(${r},${g},${b})`;

      const coreR = Math.min(255, Math.round(r + (255 - r) * 0.58));
      const coreG = Math.min(255, Math.round(g + (255 - g) * 0.58));
      const coreB = Math.min(255, Math.round(b + (255 - b) * 0.58));
      const coreRgb = `rgb(${coreR},${coreG},${coreB})`;

      // Soft bloom sheath + vibrant silk filament + bright luminous core
      if ((i & 1) === 0) {
        drawSymmetricSegment(st.px, st.py, st.x, st.y, rgb, 0.065 * boost, 3.8);
      }
      drawSymmetricSegment(st.px, st.py, st.x, st.y, rgb, 0.16 * boost, 1.35);
      drawSymmetricSegment(st.px, st.py, st.x, st.y, coreRgb, 0.11 * boost, 0.65);
    }
    ctx.globalAlpha = 1;
    ctx.globalCompositeOperation = 'source-over';
  }

  // Seed luminous high-contrast opening silk mandala
  resetRibbon(W * 0.65, H * 0.38);
  for (let k = 0; k < 105; k++) {
    autoPhase += 0.065;
    const ax = W * 0.5 + Math.cos(autoPhase * 1.1) * Math.min(W, H) * 0.25 * Math.sin(autoPhase * 0.4);
    const ay = H * 0.5 + Math.sin(autoPhase * 1.4) * Math.min(W, H) * 0.23;
    stepStrands(ax, ay, k * 0.04, 1.05);
  }

  let frameCount = 0;
  function loop(now) {
    frameCount++;
    const t = now * 0.001;

    if (drawing) {
      stepStrands(mx, my, t, 1.18);
    } else if (autoWeave && now - lastUserStroke > 2200) {
      if ((frameCount % 8) === 0) {
        ctx.globalCompositeOperation = 'source-over';
        ctx.fillStyle = 'rgba(0, 0, 0, 0.016)';
        ctx.fillRect(0, 0, W, H);
      }
      autoPhase += 0.02;
      const rad = Math.min(W, H) * (0.14 + 0.16 * Math.sin(autoPhase * 0.37));
      const ax = W * 0.5 + Math.cos(autoPhase * 1.25) * rad;
      const ay = H * 0.5 + Math.sin(autoPhase * 1.65) * rad;
      stepStrands(ax, ay, t, 0.78);
    }

    requestAnimationFrame(loop);
  }
  requestAnimationFrame(loop);
})();

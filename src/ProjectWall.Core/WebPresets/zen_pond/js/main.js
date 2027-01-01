(() => {
  'use strict';
  const c = document.getElementById('c');
  const ctx = c.getContext('2d');
  let W = 1, H = 1;
  const bedCanvas = document.createElement('canvas');

  function bakePondEnvironment() {
    bedCanvas.width = W;
    bedCanvas.height = H;
    const bctx = bedCanvas.getContext('2d');

    // Deep Kyoto emerald-teal water gradient
    const g = bctx.createRadialGradient(W * 0.45, H * 0.45, 40, W * 0.5, H * 0.5, Math.max(W, H) * 0.78);
    g.addColorStop(0, '#0f473f');
    g.addColorStop(0.55, '#082c28');
    g.addColorStop(1, '#021414');
    bctx.fillStyle = g;
    bctx.fillRect(0, 0, W, H);

    // Subtle submerged riverbed stones
    let seed = 1337;
    const rnd = () => ((seed = (seed * 1664525 + 1013904223) >>> 0) / 4294967296);
    const stoneCount = Math.min(120, Math.floor((W * H) / 14000));
    for (let i = 0; i < stoneCount; i++) {
      const sx = rnd() * W, sy = rnd() * H;
      const rx = 12 + rnd() * 30, ry = rx * (0.55 + rnd() * 0.35), rot = rnd() * Math.PI;
      const shade = 12 + ((rnd() * 20) | 0);
      bctx.save();
      bctx.translate(sx, sy);
      bctx.rotate(rot);
      const sg = bctx.createRadialGradient(-rx * 0.25, -ry * 0.25, 1, 0, 0, rx);
      sg.addColorStop(0, `rgba(${shade + 14}, ${shade + 32}, ${shade + 28}, 0.42)`);
      sg.addColorStop(1, `rgba(${shade}, ${shade + 12}, ${shade + 10}, 0.52)`);
      bctx.fillStyle = sg;
      bctx.beginPath();
      bctx.ellipse(0, 0, rx, ry, 0, 0, Math.PI * 2);
      bctx.fill();
      bctx.restore();
    }

    // Shore stones along bottom and right bank
    const drawBankRock = (x, y, rx, ry) => {
      bctx.save();
      bctx.translate(x, y);
      const rg = bctx.createRadialGradient(-rx * 0.25, -ry * 0.3, 2, 0, 0, rx);
      rg.addColorStop(0, '#6b706c');
      rg.addColorStop(0.65, '#3f4441');
      rg.addColorStop(1, '#1d211f');
      bctx.fillStyle = rg;
      bctx.beginPath();
      bctx.ellipse(0, 0, rx, ry, 0, 0, Math.PI * 2);
      bctx.fill();
      bctx.restore();
    };
    for (let x = 18; x < W + 24; x += 48) {
      drawBankRock(x + (rnd() - 0.5) * 18, H - 6 + (rnd() - 0.5) * 8, 28 + rnd() * 22, 16 + rnd() * 10);
    }
    for (let y = 36; y < H + 20; y += 54) {
      drawBankRock(W - 6 + (rnd() - 0.5) * 8, y + (rnd() - 0.5) * 18, 18 + rnd() * 12, 28 + rnd() * 20);
    }
  }

  function resize() {
    W = c.width = Math.max(1, window.innerWidth);
    H = c.height = Math.max(1, window.innerHeight);
    bakePondEnvironment();
  }
  window.addEventListener('resize', resize);
  resize();

  const KOI_TYPES = [
    { body:'#f8fafc', pat:'#ef4e16', pat2:'#d9380b', fin:'rgba(255,255,255,0.88)', kind:'kohaku',   spots:[0.14, 0.42, 0.68] },
    { body:'#facc15', pat:'#f59e0b', pat2:'#fde047', fin:'rgba(254,240,138,0.84)', kind:'yamabuki', spots:[0.22, 0.58] },
    { body:'#f8fafc', pat:'#e11d1d', pat2:'#18181b', fin:'rgba(248,250,252,0.86)', kind:'showa',    spots:[0.16, 0.44, 0.72] },
    { body:'#ffffff', pat:'#f9591b', pat2:'#fb923c', fin:'rgba(255,255,255,0.90)', kind:'kohaku',   spots:[0.12, 0.48, 0.74] },
    { body:'#ffffff', pat:'#e2e8f0', pat2:'#cbd5e1', fin:'rgba(241,245,249,0.92)', kind:'platinum', spots:[0.35] },
    { body:'#f8fafc', pat:'#ea580c', pat2:'#c2410c', fin:'rgba(255,255,255,0.88)', kind:'kohaku',   spots:[0.18, 0.52] }
  ];

  const kois = [];
  for (let i = 0; i < 6; i++) {
    const t = KOI_TYPES[i % KOI_TYPES.length];
    const x = (0.15 + Math.random() * 0.7) * W;
    const y = (0.18 + Math.random() * 0.64) * H;
    const ang = Math.random() * Math.PI * 2;
    const segs = Array.from({ length: 16 }, (_, k) => ({
      x: x - Math.cos(ang) * k * 5.8,
      y: y - Math.sin(ang) * k * 5.8
    }));
    kois.push({
      x, y, ang,
      spd: 0.95 + Math.random() * 0.55,
      baseSpd: 0.95 + Math.random() * 0.55,
      scale: i === 1 ? 1.12 : (0.82 + Math.random() * 0.28),
      phase: Math.random() * Math.PI * 2,
      type: t, segs, turnBias: (Math.random() - 0.5) * 0.012, dartTimer: 0
    });
  }

  const pads = [
    { x: 0.14, y: 0.34, r: 34, a: 0.4,  ph: 0.5, hasLotus: true,  lotusCol: '#f472b6' },
    { x: 0.21, y: 0.39, r: 42, a: 2.1,  ph: 1.7, hasLotus: true,  lotusCol: '#f9a8d4' },
    { x: 0.23, y: 0.74, r: 48, a: 4.5,  ph: 2.8, hasLotus: false, lotusCol: '#f472b6' },
    { x: 0.38, y: 0.28, r: 44, a: 1.2,  ph: 3.4, hasLotus: true,  lotusCol: '#f472b6' },
    { x: 0.49, y: 0.76, r: 38, a: 3.8,  ph: 4.2, hasLotus: false, lotusCol: '#fdf2f8' },
    { x: 0.84, y: 0.52, r: 50, a: 5.1,  ph: 5.1, hasLotus: false, lotusCol: '#f472b6' },
    { x: 0.90, y: 0.26, r: 32, a: 2.9,  ph: 2.2, hasLotus: false, lotusCol: '#f472b6' }
  ].map(p => {
    const padSize = Math.ceil((p.r + 12) * 2);
    const sp = document.createElement('canvas');
    sp.width = padSize;
    sp.height = padSize;
    const pctx = sp.getContext('2d');
    const cxy = padSize * 0.5;
    pctx.translate(cxy, cxy);
    pctx.fillStyle = 'rgba(1, 10, 10, 0.38)';
    pctx.beginPath(); pctx.moveTo(5, 6); pctx.arc(5, 6, p.r, 0.16, Math.PI * 2 - 0.16); pctx.closePath(); pctx.fill();

    const lg = pctx.createRadialGradient(-p.r * 0.2, -p.r * 0.2, 2, 0, 0, p.r);
    lg.addColorStop(0, '#4ade80');
    lg.addColorStop(0.55, '#22a34a');
    lg.addColorStop(1, '#125c2b');
    pctx.fillStyle = lg;
    pctx.beginPath(); pctx.moveTo(0, 0); pctx.arc(0, 0, p.r, 0.16, Math.PI * 2 - 0.16); pctx.closePath(); pctx.fill();

    pctx.strokeStyle = 'rgba(187, 247, 208, 0.22)';
    pctx.lineWidth = 1;
    for (let v = 0; v < 9; v++) {
      const va = 0.36 + (v / 9) * (Math.PI * 2 - 0.72);
      pctx.beginPath(); pctx.moveTo(0, 0); pctx.lineTo(Math.cos(va) * p.r * 0.86, Math.sin(va) * p.r * 0.86); pctx.stroke();
    }

    if (p.hasLotus) {
      for (let layer = 0; layer < 2; layer++) {
        const count = layer === 0 ? 10 : 7;
        const pr = layer === 0 ? p.r * 0.42 : p.r * 0.26;
        for (let i = 0; i < count; i++) {
          const a = (i / count) * Math.PI * 2 + layer * 0.32;
          pctx.save(); pctx.rotate(a);
          pctx.fillStyle = layer === 0 ? p.lotusCol : '#fce7f3';
          pctx.beginPath();
          pctx.ellipse(pr * 0.65, 0, pr * 0.68, pr * 0.30, 0, 0, Math.PI * 2);
          pctx.fill();
          pctx.restore();
        }
      }
      pctx.fillStyle = '#fde047';
      pctx.beginPath(); pctx.arc(0, 0, p.r * 0.12, 0, Math.PI * 2); pctx.fill();
    }
    return { ...p, px: p.x, py: p.y, sprite: sp, half: cxy };
  });

  const lanternGlowSprite = (() => {
    const off = document.createElement('canvas');
    off.width = 184; off.height = 184;
    const gctx = off.getContext('2d');
    const g = gctx.createRadialGradient(92, 92, 4, 92, 92, 92);
    g.addColorStop(0, 'rgba(251, 191, 36, 0.34)');
    g.addColorStop(0.45, 'rgba(245, 158, 11, 0.13)');
    g.addColorStop(1, 'rgba(245, 158, 11, 0)');
    gctx.fillStyle = g;
    gctx.fillRect(0, 0, 184, 184);
    return off;
  })();

  // Drifting autumn maple leaves (Momiji)
  const leaves = Array.from({ length: 12 }, (_, i) => ({
    x: Math.random() * W, y: Math.random() * H,
    vx: 0.12 + Math.random() * 0.24, vy: 0.06 + Math.random() * 0.14,
    rot: Math.random() * 6.28, vr: (Math.random() - 0.5) * 0.012,
    sz: 7 + Math.random() * 7,
    col: i % 3 === 0 ? '#dc2626' : (i % 3 === 1 ? '#ea580c' : '#f97316')
  }));

  const ripples = [], splashes = [], pellets = [];
  let mx = W * 0.5, my = H * 0.5, muted = false, audioCtx = null, lastRipple = 0;

  function playChime(pitchMul) {
    if (muted) return;
    try {
      const AC = window.AudioContext || window.webkitAudioContext;
      if (!AC) return;
      audioCtx = audioCtx || new AC();
      if (audioCtx.state === 'suspended') audioCtx.resume().catch(() => {});
      const t = audioCtx.currentTime;
      const notes = [392.00, 440.00, 523.25, 587.33, 659.25, 783.99, 880.00];
      const f = notes[(Math.random() * notes.length) | 0] * (pitchMul || 1);
      const o = audioCtx.createOscillator(), o2 = audioCtx.createOscillator(), g = audioCtx.createGain();
      o.type = 'sine'; o.frequency.setValueAtTime(f, t);
      o2.type = 'triangle'; o2.frequency.setValueAtTime(f * 2, t);
      g.gain.setValueAtTime(0.055, t);
      g.gain.exponentialRampToValueAtTime(0.0008, t + 1.15);
      o.connect(g); o2.connect(g); g.connect(audioCtx.destination);
      o.start(t); o2.start(t); o.stop(t + 1.2); o2.stop(t + 0.45);
    } catch {}
  }

  function addRipple(x, y, maxR, alpha) {
    ripples.push({ x, y, r: 4, maxR: maxR || 120, a: alpha || 0.72, spd: 1.55 });
  }

  window.addEventListener('mousemove', e => {
    mx = e.clientX; my = e.clientY;
    const now = performance.now();
    if (now - lastRipple > 80) { addRipple(mx, my, 74, 0.38); lastRipple = now; }
  });

  window.addEventListener('mousedown', e => {
    if (e.target.tagName === 'BUTTON') return;
    addRipple(e.clientX, e.clientY, 170, 0.82);
    for (let i = 0; i < 8; i++) {
      const a = Math.random() * Math.PI * 2, s = 0.8 + Math.random() * 1.8;
      splashes.push({ x: e.clientX, y: e.clientY, vx: Math.cos(a) * s, vy: Math.sin(a) * s, life: 1 });
    }
    playChime(1);
    for (const k of kois) {
      const dx = k.x - e.clientX, dy = k.y - e.clientY, d2 = dx * dx + dy * dy;
      if (d2 < 65000) { k.ang = Math.atan2(dy, dx); k.dartTimer = 42; }
    }
  });

  document.getElementById('foodBtn').onclick = () => {
    for (let i = 0; i < 6; i++) {
      const px = W * 0.25 + Math.random() * W * 0.5, py = H * 0.25 + Math.random() * H * 0.5;
      pellets.push({ x: px, y: py, r: 3.5, life: 1 });
      addRipple(px, py, 65, 0.5);
    }
    playChime(1.25);
  };
  document.getElementById('muteBtn').onclick = () => {
    muted = !muted;
    document.getElementById('muteBtn').textContent = muted ? 'CHIMES: OFF' : 'CHIMES: ON';
  };

  function wrapAngle(a) {
    while (a > Math.PI) a -= Math.PI * 2;
    while (a < -Math.PI) a += Math.PI * 2;
    return a;
  }

  function drawKoi(k, shadowPass) {
    const s = k.scale;
    // Sleek, tapered 16-segment Kyoto Nishikigoi profile
    const widths = [4.8, 8.2, 10.6, 11.4, 10.8, 9.6, 8.2, 6.9, 5.7, 4.6, 3.6, 2.8, 2.1, 1.5, 1.1, 0.8];
    const segs = k.segs;
    const leftPts = [], rightPts = [];
    for (let i = 0; i < segs.length; i++) {
      const cur = segs[i], prev = segs[Math.max(0, i - 1)], next = segs[Math.min(segs.length - 1, i + 1)];
      const dx = prev.x - next.x, dy = prev.y - next.y;
      const len = Math.hypot(dx, dy) || 1;
      const nx = -dy / len, ny = dx / len;
      const w = widths[i] * s;
      const ox = shadowPass ? 12 : 0, oy = shadowPass ? 14 : 0;
      leftPts.push({ x: cur.x + nx * w + ox, y: cur.y + ny * w + oy });
      rightPts.push({ x: cur.x - nx * w + ox, y: cur.y - ny * w + oy });
    }

    if (shadowPass) {
      ctx.fillStyle = 'rgba(1, 10, 10, 0.36)';
      ctx.beginPath();
      ctx.moveTo(leftPts[0].x, leftPts[0].y);
      for (let i = 1; i < leftPts.length; i++) ctx.lineTo(leftPts[i].x, leftPts[i].y);
      for (let i = rightPts.length - 1; i >= 0; i--) ctx.lineTo(rightPts[i].x, rightPts[i].y);
      ctx.closePath();
      ctx.fill();
      return;
    }

    // Translucent fan-shaped pectoral and ventral fins
    const drawFinPair = (segIdx, finLen, finWid, phaseOff) => {
      const p = segs[segIdx], pPrev = segs[segIdx - 1];
      const ang = Math.atan2(pPrev.y - p.y, pPrev.x - p.x);
      const flap = Math.sin(k.phase + phaseOff) * 0.20;
      for (const side of [-1, 1]) {
        ctx.save();
        ctx.translate(p.x, p.y);
        ctx.rotate(ang + side * (1.18 + flap));
        ctx.fillStyle = k.type.fin;
        ctx.globalAlpha = 0.65;
        ctx.beginPath();
        ctx.moveTo(0, 0);
        ctx.quadraticCurveTo(finLen * 0.55, side * finWid * 1.15, finLen, side * finWid * 0.25);
        ctx.quadraticCurveTo(finLen * 0.45, -side * finWid * 0.2, 0, 0);
        ctx.fill();
        ctx.restore();
      }
    };
    drawFinPair(3, 21 * s, 9.5 * s, 0);
    drawFinPair(8, 12 * s, 5.5 * s, 1.5);

    // Graceful forked caudal tail fin
    const tail = segs[segs.length - 1], tailPrev = segs[segs.length - 2];
    const tAng = Math.atan2(tail.y - tailPrev.y, tail.x - tailPrev.x);
    const tailWag = Math.sin(k.phase - 4.2) * 0.34;
    ctx.save();
    ctx.translate(tail.x, tail.y);
    ctx.rotate(tAng + tailWag);
    ctx.fillStyle = k.type.fin;
    ctx.globalAlpha = 0.78;
    ctx.beginPath();
    ctx.moveTo(0, 0);
    ctx.quadraticCurveTo(14 * s, -13 * s, 26 * s, -9 * s);
    ctx.quadraticCurveTo(13 * s, 0, 26 * s, 9 * s);
    ctx.quadraticCurveTo(14 * s, 13 * s, 0, 0);
    ctx.fill();
    ctx.restore();
    ctx.globalAlpha = 1;

    // Luminous koi body silhouette
    ctx.save();
    ctx.beginPath();
    ctx.moveTo(segs[0].x + Math.cos(k.ang) * 7 * s, segs[0].y + Math.sin(k.ang) * 7 * s);
    for (let i = 0; i < leftPts.length; i++) ctx.lineTo(leftPts[i].x, leftPts[i].y);
    for (let i = rightPts.length - 1; i >= 0; i--) ctx.lineTo(rightPts[i].x, rightPts[i].y);
    ctx.closePath();
    ctx.fillStyle = k.type.body;
    ctx.fill();
    ctx.clip();

    // Organic Kohaku / Showa / Yamabuki patches clipped smoothly inside body
    k.type.spots.forEach((frac, idx) => {
      const si = Math.min(segs.length - 1, Math.floor(frac * (segs.length - 1)));
      const sp = segs[si];
      const next = segs[Math.max(0, si - 1)];
      const localAng = Math.atan2(next.y - sp.y, next.x - sp.x);
      ctx.fillStyle = (idx % 2 === 0 || k.type.kind === 'kohaku') ? k.type.pat : k.type.pat2;
      ctx.beginPath();
      ctx.ellipse(sp.x, sp.y, (idx === 0 ? 11 : 14) * s, 9.5 * s, localAng + (idx === 1 ? 0.35 : -0.2), 0, Math.PI * 2);
      ctx.fill();
      if (k.type.kind === 'showa' && idx === 1) {
        ctx.fillStyle = k.type.pat2;
        ctx.beginPath();
        ctx.ellipse(sp.x + Math.cos(localAng + 1.5) * 3 * s, sp.y + Math.sin(localAng + 1.5) * 3 * s, 7 * s, 6 * s, localAng, 0, Math.PI * 2);
        ctx.fill();
      }
    });

    // Subtle dorsal glow sheen
    const head = segs[0];
    const bodyGrad = ctx.createRadialGradient(head.x, head.y, 2, segs[4].x, segs[4].y, 34 * s);
    bodyGrad.addColorStop(0, 'rgba(255,255,255,0.28)');
    bodyGrad.addColorStop(1, 'rgba(255,255,255,0)');
    ctx.fillStyle = bodyGrad;
    ctx.fillRect(head.x - 90, head.y - 90, 180, 180);
    ctx.restore();

    // Flowing delicate dorsal fin ridge
    ctx.strokeStyle = 'rgba(255,255,255,0.45)';
    ctx.lineWidth = 1.8 * s;
    ctx.beginPath();
    ctx.moveTo(segs[3].x, segs[3].y);
    for (let i = 4; i < 11; i++) ctx.lineTo(segs[i].x, segs[i].y);
    ctx.stroke();

    // Refined small lateral eyes
    const ex = -Math.sin(k.ang) * 4.4 * s, ey = Math.cos(k.ang) * 4.4 * s;
    const fx = Math.cos(k.ang) * 2.2 * s, fy = Math.sin(k.ang) * 2.2 * s;
    ctx.fillStyle = '#0f172a';
    ctx.beginPath();
    ctx.arc(head.x + fx + ex, head.y + fy + ey, 1.35 * s, 0, Math.PI * 2);
    ctx.arc(head.x + fx - ex, head.y + fy - ey, 1.35 * s, 0, Math.PI * 2);
    ctx.fill();
  }

  function drawLilyPad(p, t) {
    const px = p.px * W, py = p.py * H;
    const bobX = Math.sin(t * 0.7 + p.ph) * 2.2, bobY = Math.cos(t * 0.6 + p.ph) * 1.8;
    ctx.save();
    ctx.translate(px + bobX, py + bobY);
    ctx.rotate(p.a + Math.sin(t * 0.35 + p.ph) * 0.04);
    ctx.drawImage(p.sprite, -p.half, -p.half);
    ctx.restore();
  }

  function drawMapleLeaf(lf) {
    ctx.save();
    ctx.translate(lf.x, lf.y);
    ctx.rotate(lf.rot);
    const sz = lf.sz;
    ctx.fillStyle = lf.col;
    ctx.globalAlpha = 0.88;
    ctx.beginPath();
    ctx.moveTo(0, -sz);
    ctx.lineTo(sz * 0.22, -sz * 0.38);
    ctx.lineTo(sz * 0.86, -sz * 0.46);
    ctx.lineTo(sz * 0.44, 0);
    ctx.lineTo(sz * 0.72, sz * 0.56);
    ctx.lineTo(sz * 0.12, sz * 0.34);
    ctx.lineTo(0, sz * 0.78);
    ctx.lineTo(-sz * 0.12, sz * 0.34);
    ctx.lineTo(-sz * 0.72, sz * 0.56);
    ctx.lineTo(-sz * 0.44, 0);
    ctx.lineTo(-sz * 0.86, -sz * 0.46);
    ctx.lineTo(-sz * 0.22, -sz * 0.38);
    ctx.closePath();
    ctx.fill();
    ctx.restore();
    ctx.globalAlpha = 1;
  }

  function drawStoneLantern(t) {
    const lx = W - 76, ly = H - 72;
    const flicker = 0.85 + Math.sin(t * 3.4) * 0.08 + Math.sin(t * 7.1) * 0.05;

    // Warm water glow reflection
    ctx.save();
    ctx.globalAlpha = flicker;
    ctx.drawImage(lanternGlowSprite, lx - 92, ly + 8 - 92);
    ctx.globalAlpha = 1;

    // Base & pedestal
    ctx.fillStyle = '#525754';
    ctx.fillRect(lx - 18, ly + 28, 36, 12);
    ctx.fillStyle = '#686d6a';
    ctx.fillRect(lx - 10, ly + 10, 20, 20);
    ctx.fillStyle = '#575c59';
    ctx.fillRect(lx - 16, ly + 4, 32, 7);

    // Firebox + warm shoji panes
    ctx.fillStyle = '#3b3f3c';
    ctx.fillRect(lx - 12, ly - 18, 24, 22);
    ctx.fillStyle = `rgba(253, 224, 71, ${0.9 * flicker})`;
    ctx.fillRect(lx - 8, ly - 14, 16, 14);
    ctx.fillStyle = '#3b3f3c';
    ctx.fillRect(lx - 1, ly - 14, 2, 14);
    ctx.fillRect(lx - 8, ly - 8, 16, 2);

    // Pagoda roof & finial
    ctx.fillStyle = '#737874';
    ctx.beginPath();
    ctx.moveTo(lx - 30, ly - 17);
    ctx.quadraticCurveTo(lx, ly - 32, lx + 30, ly - 17);
    ctx.lineTo(lx + 18, ly - 15);
    ctx.lineTo(lx - 18, ly - 15);
    ctx.closePath();
    ctx.fill();
    ctx.beginPath();
    ctx.arc(lx, ly - 29, 4.5, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();
  }

  let t = 0;
  function loop() {
    t += 0.016;
    ctx.drawImage(bedCanvas, 0, 0);

    // Subtle underwater caustic ripples
    ctx.save();
    ctx.globalCompositeOperation = 'lighter';
    ctx.strokeStyle = 'rgba(74, 222, 180, 0.04)';
    ctx.lineWidth = 2.0;
    for (let row = 0; row < 5; row++) {
      ctx.beginPath();
      const baseY = (row + 0.5) * (H / 5);
      for (let x = 0; x <= W; x += 48) {
        const y = baseY + Math.sin(x * 0.008 + t * 0.85 + row * 1.4) * 26 + Math.cos(x * 0.015 - t * 0.65) * 12;
        if (x === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y);
      }
      ctx.stroke();
    }
    ctx.restore();

    for (let i = 0; i < kois.length; i++) {
      const k = kois[i];
      if (k.dartTimer > 0) { k.dartTimer--; k.spd = k.baseSpd * 2.1; }
      else k.spd += (k.baseSpd - k.spd) * 0.05;
      k.phase += 0.13 * (k.spd / k.baseSpd);

      let targetAng = null, turnWeight = 0.025;
      if (pellets.length > 0) {
        let best = null, bestD = 1e9;
        for (const p of pellets) {
          const d = Math.hypot(p.x - k.x, p.y - k.y);
          if (d < bestD) { bestD = d; best = p; }
        }
        if (best) {
          targetAng = Math.atan2(best.y - k.y, best.x - k.x);
          turnWeight = 0.065;
          if (bestD < 16) {
            pellets.splice(pellets.indexOf(best), 1);
            addRipple(best.x, best.y, 48, 0.55);
          }
        }
      } else {
        const dx = mx - k.x, dy = my - k.y, d = Math.hypot(dx, dy);
        if (d > 75 && d < 280 && k.dartTimer === 0) {
          targetAng = Math.atan2(dy, dx);
        }
      }

      let sepX = 0, sepY = 0;
      for (let j = 0; j < kois.length; j++) {
        if (i === j) continue;
        const dx = k.x - kois[j].x, dy = k.y - kois[j].y, d = Math.hypot(dx, dy);
        if (d > 0 && d < 58) { sepX += dx / d; sepY += dy / d; }
      }
      if (sepX !== 0 || sepY !== 0) {
        k.ang += wrapAngle(Math.atan2(sepY, sepX) - k.ang) * 0.03;
      } else if (targetAng !== null) {
        k.ang += wrapAngle(targetAng - k.ang) * turnWeight;
      } else {
        k.ang += Math.sin(k.phase * 0.12 + i) * 0.014 + k.turnBias;
      }

      k.x += Math.cos(k.ang) * k.spd;
      k.y += Math.sin(k.ang) * k.spd;
      const margin = 80;
      if (k.x < -margin) { k.x = W + margin; k.segs.forEach(s => s.x += W + margin * 2); }
      if (k.x > W + margin) { k.x = -margin; k.segs.forEach(s => s.x -= W + margin * 2); }
      if (k.y < -margin) { k.y = H + margin; k.segs.forEach(s => s.y += H + margin * 2); }
      if (k.y > H + margin) { k.y = -margin; k.segs.forEach(s => s.y -= H + margin * 2); }

      k.segs[0].x = k.x; k.segs[0].y = k.y;
      const spacing = 5.6 * k.scale;
      for (let s = 1; s < k.segs.length; s++) {
        const prev = k.segs[s - 1], cur = k.segs[s];
        const a = Math.atan2(cur.y - prev.y, cur.x - prev.x) + Math.sin(k.phase - s * 0.45) * 0.04;
        cur.x = prev.x + Math.cos(a) * spacing;
        cur.y = prev.y + Math.sin(a) * spacing;
      }
    }

    for (const k of kois) drawKoi(k, true);
    for (const k of kois) drawKoi(k, false);

    for (const p of pellets) {
      ctx.fillStyle = '#fde047';
      ctx.beginPath(); ctx.arc(p.x, p.y, p.r, 0, Math.PI * 2); ctx.fill();
    }

    for (const p of pads) drawLilyPad(p, t);

    for (const lf of leaves) {
      lf.x = (lf.x + lf.vx + W) % W;
      lf.y = (lf.y + lf.vy + H) % H;
      lf.rot += lf.vr;
      drawMapleLeaf(lf);
    }

    for (let i = ripples.length - 1; i >= 0; i--) {
      const r = ripples[i];
      r.r += r.spd; r.a *= 0.972;
      if (r.a < 0.02 || r.r > r.maxR) { ripples.splice(i, 1); continue; }
      ctx.strokeStyle = `rgba(186, 240, 230, ${r.a})`;
      ctx.lineWidth = 1.3;
      ctx.beginPath(); ctx.arc(r.x, r.y, r.r, 0, Math.PI * 2); ctx.stroke();
      if (r.r > 14) {
        ctx.strokeStyle = `rgba(125, 220, 200, ${r.a * 0.42})`;
        ctx.beginPath(); ctx.arc(r.x, r.y, r.r * 0.65, 0, Math.PI * 2); ctx.stroke();
      }
    }
    for (let i = splashes.length - 1; i >= 0; i--) {
      const s = splashes[i];
      s.x += s.vx; s.y += s.vy; s.life -= 0.035;
      if (s.life <= 0) { splashes.splice(i, 1); continue; }
      ctx.fillStyle = `rgba(224, 252, 245, ${s.life})`;
      ctx.beginPath(); ctx.arc(s.x, s.y, 2 * s.life, 0, Math.PI * 2); ctx.fill();
    }

    drawStoneLantern(t);
    requestAnimationFrame(loop);
  }
  loop();
})();

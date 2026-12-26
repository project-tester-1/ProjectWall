(() => {
  'use strict';
  const c = document.getElementById('c');
  const ctx = c.getContext('2d');
  let W = 1, H = 1;
  const bedCanvas = document.createElement('canvas');

  function bakeRiverbed() {
    bedCanvas.width = W;
    bedCanvas.height = H;
    const bctx = bedCanvas.getContext('2d');
    const g = bctx.createRadialGradient(W * 0.5, H * 0.5, 40, W * 0.5, H * 0.5, Math.max(W, H) * 0.78);
    g.addColorStop(0, '#073142');
    g.addColorStop(0.55, '#041f2c');
    g.addColorStop(1, '#021018');
    bctx.fillStyle = g;
    bctx.fillRect(0, 0, W, H);

    let seed = 1337;
    const rnd = () => ((seed = (seed * 1664525 + 1013904223) >>> 0) / 4294967296);
    const stoneCount = Math.min(180, Math.floor((W * H) / 9500));
    for (let i = 0; i < stoneCount; i++) {
      const sx = rnd() * W, sy = rnd() * H;
      const rx = 10 + rnd() * 34, ry = rx * (0.55 + rnd() * 0.35), rot = rnd() * Math.PI;
      const shade = 14 + ((rnd() * 26) | 0);
      bctx.save();
      bctx.translate(sx, sy);
      bctx.rotate(rot);
      const sg = bctx.createRadialGradient(-rx * 0.25, -ry * 0.25, 1, 0, 0, rx);
      sg.addColorStop(0, `rgba(${shade + 22}, ${shade + 32}, ${shade + 36}, 0.55)`);
      sg.addColorStop(1, `rgba(${shade}, ${shade + 8}, ${shade + 14}, 0.65)`);
      bctx.fillStyle = sg;
      bctx.beginPath();
      bctx.ellipse(0, 0, rx, ry, 0, 0, Math.PI * 2);
      bctx.fill();
      if (rnd() > 0.72) {
        bctx.fillStyle = 'rgba(34, 96, 68, 0.22)';
        bctx.beginPath();
        bctx.ellipse(rx * 0.15, ry * 0.1, rx * 0.55, ry * 0.45, 0, 0, Math.PI * 2);
        bctx.fill();
      }
      bctx.restore();
    }
  }

  function resize() {
    W = c.width = Math.max(1, window.innerWidth);
    H = c.height = Math.max(1, window.innerHeight);
    bakeRiverbed();
  }
  window.addEventListener('resize', resize);
  resize();

  const KOI_TYPES = [
    { body:'#f8fafc', pat:'#ef4444', pat2:'#111827', fin:'#f1f5f9', spots:[0.22,0.52,0.75] },
    { body:'#ffffff', pat:'#f97316', pat2:'#ea580c', fin:'#fff7ed', spots:[0.18,0.48,0.72] },
    { body:'#facc15', pat:'#f59e0b', pat2:'#fef08a', fin:'#fef9c3', spots:[0.25,0.62] },
    { body:'#f8fafc', pat:'#dc2626', pat2:'#1e293b', fin:'#f8fafc', spots:[0.28,0.58] },
    { body:'#94a3b8', pat:'#fb923c', pat2:'#475569', fin:'#cbd5e1', spots:[0.20,0.45,0.78] },
    { body:'#f8fafc', pat:'#e2e8f0', pat2:'#cbd5e1', fin:'#ffffff', spots:[0.35] }
  ];

  const kois = [];
  for (let i = 0; i < 8; i++) {
    const t = KOI_TYPES[i % KOI_TYPES.length];
    const x = Math.random() * W, y = Math.random() * H, ang = Math.random() * Math.PI * 2;
    const segs = Array.from({ length: 12 }, (_, k) => ({ x: x - Math.cos(ang) * k * 7, y: y - Math.sin(ang) * k * 7 }));
    kois.push({
      x, y, ang, spd: 1.05 + Math.random() * 0.65, baseSpd: 1.05 + Math.random() * 0.65,
      scale: 0.78 + Math.random() * 0.36, phase: Math.random() * Math.PI * 2,
      type: t, segs, turnBias: (Math.random() - 0.5) * 0.015, dartTimer: 0
    });
  }

  const pads = [];
  for (let i = 0; i < 7; i++) {
    pads.push({
      x: (0.1 + Math.random() * 0.8) * W, y: (0.1 + Math.random() * 0.8) * H,
      r: 30 + Math.random() * 34, a: Math.random() * Math.PI * 2,
      ph: Math.random() * 6.28, hasLotus: i < 3, lotusCol: i % 2 === 0 ? '#f472b6' : '#fdf2f8'
    });
  }

  const reeds = Array.from({ length: 16 }, (_, i) => ({
    x: (i / 16) * W + (Math.random() - 0.5) * 60,
    y: i % 2 === 0 ? H + 12 : -12,
    dir: i % 2 === 0 ? -1 : 1,
    len: 55 + Math.random() * 75,
    ph: Math.random() * 6.28
  }));

  const petals = Array.from({ length: 14 }, () => ({
    x: Math.random() * W, y: Math.random() * H,
    vx: 0.15 + Math.random() * 0.25, vy: 0.08 + Math.random() * 0.18,
    rot: Math.random() * 6.28, vr: (Math.random() - 0.5) * 0.02, sz: 4 + Math.random() * 4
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
    ripples.push({ x, y, r: 4, maxR: maxR || 120, a: alpha || 0.72, spd: 1.65 });
  }

  window.addEventListener('mousemove', e => {
    mx = e.clientX; my = e.clientY;
    const now = performance.now();
    if (now - lastRipple > 75) { addRipple(mx, my, 78, 0.42); lastRipple = now; }
  });

  window.addEventListener('mousedown', e => {
    if (e.target.tagName === 'BUTTON') return;
    addRipple(e.clientX, e.clientY, 175, 0.85);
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
    const widths = [6.5, 11.5, 13.5, 13.0, 11.4, 9.5, 7.6, 5.8, 4.3, 3.1, 2.2, 1.5];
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
      ctx.fillStyle = 'rgba(1, 10, 15, 0.34)';
      ctx.beginPath();
      ctx.moveTo(leftPts[0].x, leftPts[0].y);
      for (let i = 1; i < leftPts.length; i++) ctx.lineTo(leftPts[i].x, leftPts[i].y);
      for (let i = rightPts.length - 1; i >= 0; i--) ctx.lineTo(rightPts[i].x, rightPts[i].y);
      ctx.closePath();
      ctx.fill();
      return;
    }

    const drawFinPair = (segIdx, finLen, finWid, phaseOff) => {
      const p = segs[segIdx], pPrev = segs[segIdx - 1];
      const ang = Math.atan2(pPrev.y - p.y, pPrev.x - p.x);
      const flap = Math.sin(k.phase + phaseOff) * 0.24;
      for (const side of [-1, 1]) {
        ctx.save();
        ctx.translate(p.x, p.y);
        ctx.rotate(ang + side * (1.08 + flap));
        ctx.fillStyle = k.type.fin;
        ctx.globalAlpha = 0.62;
        ctx.beginPath();
        ctx.moveTo(0, 0);
        ctx.quadraticCurveTo(finLen * 0.6, side * finWid, finLen, 0);
        ctx.quadraticCurveTo(finLen * 0.4, -side * finWid * 0.35, 0, 0);
        ctx.fill();
        ctx.restore();
      }
    };
    drawFinPair(2, 22 * s, 10 * s, 0);
    drawFinPair(6, 13 * s, 6 * s, 1.4);

    const tail = segs[segs.length - 1], tailPrev = segs[segs.length - 2];
    const tAng = Math.atan2(tail.y - tailPrev.y, tail.x - tailPrev.x);
    const tailWag = Math.sin(k.phase - 3.6) * 0.35;
    ctx.save();
    ctx.translate(tail.x, tail.y);
    ctx.rotate(tAng + tailWag);
    ctx.fillStyle = k.type.fin;
    ctx.globalAlpha = 0.72;
    ctx.beginPath();
    ctx.moveTo(0, 0);
    ctx.quadraticCurveTo(16 * s, -14 * s, 24 * s, -11 * s);
    ctx.quadraticCurveTo(12 * s, 0, 24 * s, 11 * s);
    ctx.quadraticCurveTo(16 * s, 14 * s, 0, 0);
    ctx.fill();
    ctx.restore();
    ctx.globalAlpha = 1;

    ctx.save();
    ctx.beginPath();
    ctx.moveTo(segs[0].x + Math.cos(k.ang) * 7 * s, segs[0].y + Math.sin(k.ang) * 7 * s);
    for (let i = 0; i < leftPts.length; i++) ctx.lineTo(leftPts[i].x, leftPts[i].y);
    for (let i = rightPts.length - 1; i >= 0; i--) ctx.lineTo(rightPts[i].x, rightPts[i].y);
    ctx.closePath();
    ctx.fillStyle = k.type.body;
    ctx.fill();
    ctx.clip();

    k.type.spots.forEach((frac, idx) => {
      const si = Math.min(segs.length - 1, Math.floor(frac * (segs.length - 1)));
      const sp = segs[si];
      ctx.fillStyle = idx % 2 === 0 ? k.type.pat : k.type.pat2;
      ctx.beginPath();
      ctx.ellipse(sp.x, sp.y, 12 * s, 9 * s, k.ang + idx, 0, Math.PI * 2);
      ctx.fill();
    });
    ctx.restore();

    ctx.strokeStyle = 'rgba(255,255,255,0.28)';
    ctx.lineWidth = 2 * s;
    ctx.beginPath();
    ctx.moveTo(segs[1].x, segs[1].y);
    for (let i = 2; i < 8; i++) ctx.lineTo(segs[i].x, segs[i].y);
    ctx.stroke();

    const head = segs[0];
    const ex = -Math.sin(k.ang) * 5.2 * s, ey = Math.cos(k.ang) * 5.2 * s;
    ctx.fillStyle = '#0f172a';
    ctx.beginPath();
    ctx.arc(head.x + ex, head.y + ey, 1.8 * s, 0, Math.PI * 2);
    ctx.arc(head.x - ex, head.y - ey, 1.8 * s, 0, Math.PI * 2);
    ctx.fill();
  }

  function drawLilyPad(p, t) {
    const bobX = Math.sin(t * 0.7 + p.ph) * 2.5, bobY = Math.cos(t * 0.6 + p.ph) * 2;
    ctx.save();
    ctx.translate(p.x + bobX, p.y + bobY);
    ctx.rotate(p.a + Math.sin(t * 0.35 + p.ph) * 0.04);

    ctx.fillStyle = 'rgba(1, 10, 14, 0.35)';
    ctx.beginPath(); ctx.moveTo(5, 6); ctx.arc(5, 6, p.r, 0.18, Math.PI * 2 - 0.18); ctx.closePath(); ctx.fill();

    const lg = ctx.createRadialGradient(-p.r * 0.2, -p.r * 0.2, 2, 0, 0, p.r);
    lg.addColorStop(0, '#228b4c'); lg.addColorStop(0.7, '#156035'); lg.addColorStop(1, '#0d4123');
    ctx.fillStyle = lg;
    ctx.beginPath(); ctx.moveTo(0, 0); ctx.arc(0, 0, p.r, 0.18, Math.PI * 2 - 0.18); ctx.closePath(); ctx.fill();

    ctx.strokeStyle = 'rgba(134, 239, 172, 0.22)'; ctx.lineWidth = 1;
    for (let v = 0; v < 9; v++) {
      const va = 0.4 + (v / 9) * (Math.PI * 2 - 0.8);
      ctx.beginPath(); ctx.moveTo(0, 0); ctx.lineTo(Math.cos(va) * p.r * 0.86, Math.sin(va) * p.r * 0.86); ctx.stroke();
    }

    if (p.hasLotus) {
      for (let layer = 0; layer < 2; layer++) {
        const count = layer === 0 ? 8 : 6, pr = layer === 0 ? p.r * 0.38 : p.r * 0.24;
        for (let i = 0; i < count; i++) {
          const a = (i / count) * Math.PI * 2 + layer * 0.35;
          ctx.save(); ctx.rotate(a);
          ctx.fillStyle = layer === 0 ? p.lotusCol : '#fbcfe8';
          ctx.beginPath(); ctx.ellipse(pr * 0.65, 0, pr * 0.65, pr * 0.32, 0, 0, Math.PI * 2); ctx.fill();
          ctx.restore();
        }
      }
      ctx.fillStyle = '#facc15';
      ctx.beginPath(); ctx.arc(0, 0, p.r * 0.11, 0, Math.PI * 2); ctx.fill();
    }
    ctx.restore();
  }

  let t = 0;
  function loop() {
    t += 0.016;
    ctx.drawImage(bedCanvas, 0, 0);

    ctx.save();
    ctx.globalCompositeOperation = 'lighter';
    ctx.strokeStyle = 'rgba(56, 189, 248, 0.045)';
    ctx.lineWidth = 2.2;
    for (let row = 0; row < 5; row++) {
      ctx.beginPath();
      const baseY = (row + 0.5) * (H / 5);
      for (let x = 0; x <= W; x += 48) {
        const y = baseY + Math.sin(x * 0.008 + t * 0.9 + row * 1.4) * 28 + Math.cos(x * 0.015 - t * 0.7) * 14;
        if (x === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y);
      }
      ctx.stroke();
    }
    ctx.restore();

    ctx.strokeStyle = 'rgba(20, 83, 45, 0.5)';
    ctx.lineWidth = 3;
    for (const r of reeds) {
      const sway = Math.sin(t * 1.1 + r.ph) * 18;
      ctx.beginPath();
      ctx.moveTo(r.x, r.y);
      ctx.quadraticCurveTo(r.x + sway * 0.5, r.y + r.dir * r.len * 0.55, r.x + sway, r.y + r.dir * r.len);
      ctx.stroke();
    }

    for (let i = 0; i < kois.length; i++) {
      const k = kois[i];
      if (k.dartTimer > 0) { k.dartTimer--; k.spd = k.baseSpd * 2.15; }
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
        if (d > 0 && d < 56) { sepX += dx / d; sepY += dy / d; }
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
      const margin = 75;
      if (k.x < -margin) { k.x = W + margin; k.segs.forEach(s => s.x += W + margin * 2); }
      if (k.x > W + margin) { k.x = -margin; k.segs.forEach(s => s.x -= W + margin * 2); }
      if (k.y < -margin) { k.y = H + margin; k.segs.forEach(s => s.y += H + margin * 2); }
      if (k.y > H + margin) { k.y = -margin; k.segs.forEach(s => s.y -= H + margin * 2); }

      k.segs[0].x = k.x; k.segs[0].y = k.y;
      const spacing = 6.8 * k.scale;
      for (let s = 1; s < k.segs.length; s++) {
        const prev = k.segs[s - 1], cur = k.segs[s];
        const a = Math.atan2(cur.y - prev.y, cur.x - prev.x) + Math.sin(k.phase - s * 0.55) * 0.04;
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

    for (const pt of petals) {
      pt.x = (pt.x + pt.vx + W) % W; pt.y = (pt.y + pt.vy + H) % H; pt.rot += pt.vr;
      ctx.save(); ctx.translate(pt.x, pt.y); ctx.rotate(pt.rot);
      ctx.fillStyle = 'rgba(251, 207, 232, 0.72)';
      ctx.beginPath(); ctx.ellipse(0, 0, pt.sz, pt.sz * 0.55, 0, 0, Math.PI * 2); ctx.fill();
      ctx.restore();
    }

    for (let i = ripples.length - 1; i >= 0; i--) {
      const r = ripples[i];
      r.r += r.spd; r.a *= 0.972;
      if (r.a < 0.02 || r.r > r.maxR) { ripples.splice(i, 1); continue; }
      ctx.strokeStyle = `rgba(186, 230, 253, ${r.a})`;
      ctx.lineWidth = 1.4;
      ctx.beginPath(); ctx.arc(r.x, r.y, r.r, 0, Math.PI * 2); ctx.stroke();
      if (r.r > 14) {
        ctx.strokeStyle = `rgba(125, 211, 252, ${r.a * 0.45})`;
        ctx.beginPath(); ctx.arc(r.x, r.y, r.r * 0.65, 0, Math.PI * 2); ctx.stroke();
      }
    }
    for (let i = splashes.length - 1; i >= 0; i--) {
      const s = splashes[i];
      s.x += s.vx; s.y += s.vy; s.life -= 0.035;
      if (s.life <= 0) { splashes.splice(i, 1); continue; }
      ctx.fillStyle = `rgba(224, 242, 254, ${s.life})`;
      ctx.beginPath(); ctx.arc(s.x, s.y, 2 * s.life, 0, Math.PI * 2); ctx.fill();
    }

    requestAnimationFrame(loop);
  }
  loop();
})();

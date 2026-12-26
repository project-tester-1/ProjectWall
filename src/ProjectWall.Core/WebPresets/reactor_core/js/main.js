(() => {
  'use strict';

  const c = document.getElementById('c');
  const ctx = c.getContext('2d');

  let W = 1, H = 1, dpr = 1;
  function resize() {
    dpr = Math.min(2, window.devicePixelRatio || 1);
    W = Math.max(1, window.innerWidth);
    H = Math.max(1, window.innerHeight);
    c.width = Math.max(1, Math.round(W * dpr));
    c.height = Math.max(1, Math.round(H * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }
  window.addEventListener('resize', resize);
  resize();

  let hudMode = 0; // 0: Full, 1: Minimal, 2: Off
  const hudToggle = document.getElementById('hudToggle');
  hudToggle.onclick = () => {
    hudMode = (hudMode + 1) % 3;
    hudToggle.textContent = hudMode === 0 ? 'HUD: FULL' : hudMode === 1 ? 'HUD: MINIMAL' : 'HUD: OFF';
  };

  let mx = W * 0.5, my = H * 0.5, tx = 0, ty = 0;
  let surge = 0;
  window.addEventListener('mousemove', e => { mx = e.clientX; my = e.clientY; });
  window.addEventListener('mousedown', e => {
    if (e.target === hudToggle) return;
    surge = 1.0;
  });

  // Concentric 3D holographic rings distributed symmetrically along the reactor Z axis
  const RINGS = [
    { z: -455, r: 64,  spd:  0.65, kind: 'barrel',  col: 'amber', count: 36 },
    { z: -395, r: 132, spd: -0.22, kind: 'dots',    col: 'cyan',  count: 84 },
    { z: -345, r: 196, spd:  0.16, kind: 'orbits',  col: 'teal',  count: 42 },
    { z: -295, r: 168, spd: -0.34, kind: 'ticks',   col: 'cyan',  count: 96 },
    { z: -245, r: 228, spd:  0.18, kind: 'dots',    col: 'amber', count: 108 },
    { z: -195, r: 146, spd: -0.48, kind: 'arcs',    col: 'amber', count: 22 },
    { z: -145, r: 194, spd:  0.29, kind: 'ticks',   col: 'teal',  count: 72 },
    { z: -100, r: 118, spd: -0.68, kind: 'arcs',    col: 'cyan',  count: 16 },
    { z:  -58, r: 96,  spd:  0.86, kind: 'dots',    col: 'amber', count: 64 },
    { z:   58, r: 96,  spd: -0.86, kind: 'dots',    col: 'amber', count: 64 },
    { z:  100, r: 118, spd:  0.68, kind: 'arcs',    col: 'cyan',  count: 16 },
    { z:  145, r: 194, spd: -0.29, kind: 'ticks',   col: 'teal',  count: 72 },
    { z:  195, r: 146, spd:  0.48, kind: 'arcs',    col: 'amber', count: 22 },
    { z:  245, r: 228, spd: -0.18, kind: 'dots',    col: 'amber', count: 108 },
    { z:  295, r: 168, spd:  0.34, kind: 'ticks',   col: 'cyan',  count: 96 },
    { z:  345, r: 196, spd: -0.16, kind: 'orbits',  col: 'teal',  count: 42 },
    { z:  395, r: 132, spd:  0.22, kind: 'dots',    col: 'cyan',  count: 84 },
    { z:  455, r: 64,  spd: -0.65, kind: 'barrel',  col: 'amber', count: 36 }
  ];

  // Multi-shell molten fusion core particles
  const CORE_PTS = [];
  for (let i = 0; i < 540; i++) {
    const phi = Math.acos(1 - 2 * ((i + 0.5) / 540));
    const theta = Math.PI * (1 + Math.sqrt(5)) * i;
    const shell = i % 3;
    CORE_PTS.push({
      phi, theta,
      rad: shell === 0 ? 28 + (i % 5) * 4 : (shell === 1 ? 48 + (i % 7) * 4.2 : 70 + (i % 6) * 3.5),
      spd: (shell === 0 ? 0.95 : 0.45) + (i % 5) * 0.16,
      col: shell === 0 ? 'hot' : (i % 4 === 0 ? 'cyan' : 'amber')
    });
  }

  const DUST = Array.from({ length: 110 }, () => ({
    x: Math.random(), y: Math.random(),
    vx: (Math.random() - 0.5) * 0.014,
    vy: (Math.random() - 0.5) * 0.014,
    s: 0.7 + Math.random() * 1.4,
    a: 0.12 + Math.random() * 0.34
  }));

  const waveHist = new Float32Array(96);
  let wavePtr = 0;

  function project(x, y, z, yaw, pitch, scale) {
    const cy = Math.cos(yaw), sy = Math.sin(yaw);
    const x1 = x * cy - z * sy;
    const z1 = x * sy + z * cy;
    const cp = Math.cos(pitch), sp = Math.sin(pitch);
    const y2 = y * cp - z1 * sp;
    const z2 = y * sp + z1 * cp;
    const fov = 920;
    const p = fov / Math.max(200, fov + z2);
    return { x: x1 * p * scale, y: y2 * p * scale, p, z: z2 };
  }

  function colorStr(col, alpha) {
    const a = Math.max(0, Math.min(1, alpha)).toFixed(3);
    if (col === 'hot')   return `rgba(254,240,138,${a})`;
    if (col === 'amber') return `rgba(251,146,60,${a})`;
    if (col === 'cyan')  return `rgba(94,234,212,${a})`;
    return `rgba(56,189,248,${a})`;
  }

  let lastT = performance.now();
  function loop(now) {
    const dt = Math.min(0.05, Math.max(0.004, (now - lastT) / 1000));
    lastT = now;
    const t = now * 0.001;
    surge *= Math.pow(0.08, dt);

    const nx = (mx / W - 0.5) * 2;
    const ny = (my / H - 0.5) * 2;
    tx += (nx - tx) * Math.min(1, dt * 4.5);
    ty += (ny - ty) * Math.min(1, dt * 4.5);

    ctx.globalCompositeOperation = 'source-over';
    ctx.fillStyle = '#04090b';
    ctx.fillRect(0, 0, W, H);

    // Subtle radial teal glow + faint telemetry grid
    const bgGrad = ctx.createRadialGradient(W * 0.5, H * 0.5, 40, W * 0.5, H * 0.5, Math.max(W, H) * 0.72);
    bgGrad.addColorStop(0, 'rgba(13, 48, 56, 0.36)');
    bgGrad.addColorStop(0.55, 'rgba(7, 22, 26, 0.24)');
    bgGrad.addColorStop(1, 'rgba(2, 6, 8, 0.95)');
    ctx.fillStyle = bgGrad;
    ctx.fillRect(0, 0, W, H);

    ctx.strokeStyle = 'rgba(38, 96, 108, 0.09)';
    ctx.lineWidth = 1;
    const gStep = 64;
    for (let gx = (W * 0.5) % gStep; gx < W; gx += gStep) {
      ctx.beginPath(); ctx.moveTo(gx, 0); ctx.lineTo(gx, H); ctx.stroke();
    }
    for (let gy = (H * 0.5) % gStep; gy < H; gy += gStep) {
      ctx.beginPath(); ctx.moveTo(0, gy); ctx.lineTo(W, gy); ctx.stroke();
    }

    for (const d of DUST) {
      d.x = (d.x + d.vx * dt + 1) % 1;
      d.y = (d.y + d.vy * dt + 1) % 1;
      ctx.fillStyle = `rgba(94, 234, 212, ${d.a})`;
      ctx.fillRect(d.x * W, d.y * H, d.s, d.s);
    }

    const scale = Math.min(W, H) / 740;
    const yaw = -0.82 + tx * 0.22;
    const pitch = 0.28 + ty * 0.18;
    const roll = -0.46;

    ctx.save();
    ctx.translate(W * 0.5, H * 0.5);
    ctx.rotate(roll);
    ctx.globalCompositeOperation = 'lighter';

    // Axial plasma spine
    const spineA = project(0, 0, -490, yaw, pitch, scale);
    const spineB = project(0, 0,  490, yaw, pitch, scale);
    const spineGrad = ctx.createLinearGradient(spineA.x, spineA.y, spineB.x, spineB.y);
    spineGrad.addColorStop(0, 'rgba(251,146,60,0.34)');
    spineGrad.addColorStop(0.5, 'rgba(94,234,212,0.18)');
    spineGrad.addColorStop(1, 'rgba(251,146,60,0.34)');
    ctx.strokeStyle = spineGrad;
    ctx.lineWidth = 2;
    ctx.beginPath(); ctx.moveTo(spineA.x, spineA.y); ctx.lineTo(spineB.x, spineB.y); ctx.stroke();

    const drawRing = (ring) => {
      const rot = t * ring.spd;
      const surgeScale = 1 + surge * 0.14 * Math.exp(-Math.abs(ring.z - (1 - surge) * 450) / 140);
      const r = ring.r * surgeScale;

      if (ring.kind === 'barrel') {
        // Multi-ring cylindrical plasma emitter cap
        for (let l = -2; l <= 2; l++) {
          const lz = ring.z + l * 14;
          const lr = r * (0.72 + (2 - Math.abs(l)) * 0.11);
          for (let i = 0; i < ring.count; i++) {
            const a = rot + (i / ring.count) * Math.PI * 2;
            const pt = project(Math.cos(a) * lr, Math.sin(a) * lr, lz, yaw, pitch, scale);
            ctx.fillStyle = colorStr(i % 4 === 0 ? 'hot' : 'amber', Math.min(0.95, 0.35 + (pt.p - 0.5) * 0.8));
            const sz = 1.9 * pt.p;
            ctx.fillRect(pt.x - sz * 0.5, pt.y - sz * 0.5, sz, sz);
          }
        }
        const capC = project(0, 0, ring.z, yaw, pitch, scale);
        const capGlow = ctx.createRadialGradient(capC.x, capC.y, 2, capC.x, capC.y, 58 * scale * capC.p);
        capGlow.addColorStop(0, 'rgba(254, 240, 138, 0.45)');
        capGlow.addColorStop(0.5, 'rgba(249, 115, 22, 0.22)');
        capGlow.addColorStop(1, 'rgba(249, 115, 22, 0)');
        ctx.fillStyle = capGlow;
        ctx.beginPath(); ctx.arc(capC.x, capC.y, 58 * scale * capC.p, 0, Math.PI * 2); ctx.fill();
      } else if (ring.kind === 'dots') {
        for (let i = 0; i < ring.count; i++) {
          const a = rot + (i / ring.count) * Math.PI * 2;
          const pt = project(Math.cos(a) * r, Math.sin(a) * r, ring.z, yaw, pitch, scale);
          const alpha = Math.min(0.92, Math.max(0.14, (pt.p - 0.45) * 1.15 + surge * 0.25));
          ctx.fillStyle = colorStr(ring.col, alpha);
          const sz = ((i % 8 === 0) ? 2.5 : 1.25) * pt.p;
          ctx.fillRect(pt.x - sz * 0.5, pt.y - sz * 0.5, sz, sz);
        }
      } else if (ring.kind === 'ticks') {
        ctx.lineWidth = 1.05;
        for (let i = 0; i < ring.count; i++) {
          const a = rot + (i / ring.count) * Math.PI * 2;
          const inner = (i % 6 === 0) ? r - 16 : (i % 2 === 0 ? r - 8 : r - 4);
          const p0 = project(Math.cos(a) * inner, Math.sin(a) * inner, ring.z, yaw, pitch, scale);
          const p1 = project(Math.cos(a) * r, Math.sin(a) * r, ring.z, yaw, pitch, scale);
          const alpha = Math.min(0.82, Math.max(0.1, (p1.p - 0.45) * 0.92));
          ctx.strokeStyle = colorStr(i % 12 === 0 ? 'amber' : ring.col, alpha);
          ctx.beginPath(); ctx.moveTo(p0.x, p0.y); ctx.lineTo(p1.x, p1.y); ctx.stroke();
        }
      } else if (ring.kind === 'orbits') {
        // Outer dotted ring + tiny orbiting satellite arcs
        ctx.lineWidth = 1.15;
        for (let i = 0; i < ring.count; i++) {
          const a = rot + (i / ring.count) * Math.PI * 2;
          const pt = project(Math.cos(a) * r, Math.sin(a) * r, ring.z, yaw, pitch, scale);
          ctx.fillStyle = colorStr(ring.col, 0.42);
          ctx.fillRect(pt.x - 1, pt.y - 1, 2, 2);
          if (i % 7 === 0) {
            const pOut = project(Math.cos(a) * (r + 16), Math.sin(a) * (r + 16), ring.z, yaw, pitch, scale);
            ctx.strokeStyle = colorStr('cyan', 0.52);
            ctx.beginPath();
            ctx.arc(pOut.x, pOut.y, 4.5 * pOut.p, a, a + Math.PI * 1.1);
            ctx.stroke();
          }
        }
      } else {
        ctx.lineWidth = 1.5;
        for (let s = 0; s < ring.count; s++) {
          const a0 = rot + (s / ring.count) * Math.PI * 2;
          const span = (Math.PI * 2 / ring.count) * 0.58;
          ctx.strokeStyle = colorStr(ring.col, 0.48 + surge * 0.35);
          ctx.beginPath();
          for (let k = 0; k <= 5; k++) {
            const a = a0 + (k / 5) * span;
            const pt = project(Math.cos(a) * r, Math.sin(a) * r, ring.z, yaw, pitch, scale);
            if (k === 0) ctx.moveTo(pt.x, pt.y);
            else ctx.lineTo(pt.x, pt.y);
          }
          ctx.stroke();
        }
      }
    };

    for (const rg of RINGS) if (rg.z < 0) drawRing(rg);

    // Molten multi-shell fusion core
    const coreGlow = ctx.createRadialGradient(0, 0, 4, 0, 0, 128 * scale);
    coreGlow.addColorStop(0, `rgba(254, 243, 199, ${(0.58 + surge * 0.35).toFixed(2)})`);
    coreGlow.addColorStop(0.28, 'rgba(251, 146, 60, 0.42)');
    coreGlow.addColorStop(0.62, 'rgba(234, 88, 12, 0.16)');
    coreGlow.addColorStop(1, 'rgba(249, 115, 22, 0)');
    ctx.fillStyle = coreGlow;
    ctx.beginPath(); ctx.arc(0, 0, 128 * scale, 0, Math.PI * 2); ctx.fill();

    for (const cp of CORE_PTS) {
      const th = cp.theta + t * cp.spd;
      const ph = cp.phi + Math.sin(t * 0.8 + cp.theta) * 0.14;
      const rr = cp.rad * (1 + surge * 0.25 + Math.sin(t * 3.2 + cp.phi * 4) * 0.06);
      const x = rr * Math.sin(ph) * Math.cos(th);
      const y = rr * Math.cos(ph);
      const z = rr * Math.sin(ph) * Math.sin(th);
      const pt = project(x, y, z, yaw, pitch, scale);
      ctx.fillStyle = colorStr(cp.col, cp.col === 'hot' ? 0.88 : 0.72);
      const sz = (cp.col === 'hot' ? 2.6 : 1.9) * pt.p;
      ctx.fillRect(pt.x - sz * 0.5, pt.y - sz * 0.5, sz, sz);
    }

    for (const rg of RINGS) if (rg.z > 0) drawRing(rg);
    ctx.restore();

    // Telemetry HUD overlays
    if (hudMode < 2) {
      const coreTemp = (234 + Math.sin(t * 1.4) * 9 + surge * 42) | 0;
      const heatEx   = (266 + Math.cos(t * 1.1) * 7 + surge * 28) | 0;
      const coolTwr  = (289 + Math.sin(t * 0.7) * 5 + surge * 18) | 0;
      const radA     = Math.min(99, Math.max(12, Math.round(56 + Math.sin(t * 1.8) * 8 + surge * 26)));
      const radB     = Math.min(99, Math.max(15, Math.round(68 + Math.cos(t * 1.3) * 9 + surge * 20)));

      if (hudMode === 0) {
        // Top-left PROCESSING DATA + subtle radar widget
        ctx.fillStyle = 'rgba(20, 72, 82, 0.34)';
        ctx.fillRect(28, 32, 184, 24);
        ctx.fillStyle = '#a5f3fc';
        ctx.font = 'bold 13px Consolas, monospace';
        ctx.fillText('PROCESSING DATA', 36, 49);
        ctx.fillStyle = 'rgba(94, 234, 212, 0.55)';
        ctx.font = '10px Consolas, monospace';
        ctx.fillText('FUSION TELEMETRY STREAM // LOCKED', 28, 69);

        ctx.strokeStyle = 'rgba(94, 234, 212, 0.24)';
        ctx.lineWidth = 1.2;
        ctx.beginPath(); ctx.arc(248, 44, 26, 0, Math.PI * 2); ctx.stroke();
        ctx.beginPath(); ctx.arc(248, 44, 17, t, t + Math.PI * 1.1); ctx.stroke();
      }

      // Bottom-right REACTOR CORE temperatures & RADIATION bars
      const bx = Math.max(20, W - 380);
      const by = Math.max(120, H - 210);

      ctx.fillStyle = 'rgba(20, 72, 82, 0.38)';
      ctx.fillRect(bx, by, 178, 22);
      ctx.fillStyle = '#a5f3fc';
      ctx.font = 'bold 12px Consolas, monospace';
      ctx.fillText('REACTOR CORE', bx + 8, by + 15);

      ctx.fillStyle = 'rgba(94, 234, 212, 0.72)';
      ctx.font = '10px Consolas, monospace';
      ctx.fillText('TEMPERATURES', bx, by + 38);
      ctx.fillStyle = 'rgba(203, 213, 225, 0.85)';
      ctx.fillText(`REACTOR        ${coreTemp}`, bx, by + 56);
      ctx.fillText(`HEAT EXCHANGE  ${heatEx}`, bx, by + 70);
      ctx.fillText(`COOLING TOWER  ${coolTwr}`, bx, by + 84);

      if (hudMode === 0) {
        ctx.fillStyle = 'rgba(94, 234, 212, 0.45)';
        ctx.font = '9px Consolas, monospace';
        ctx.fillText('M*NUC = MASS OF NUCLEUS, BOUND NUCLEONS', bx, by + 106);
        ctx.fillText('MP    = PROTON REST MASS', bx, by + 118);
        ctx.fillText('MN    = NEUTRON REST MASS', bx, by + 130);
      }

      const rx = bx + 200;
      ctx.fillStyle = 'rgba(20, 72, 82, 0.38)';
      ctx.fillRect(rx, by, 152, 20);
      ctx.fillStyle = '#a5f3fc';
      ctx.font = '10px Consolas, monospace';
      ctx.fillText('RADIATION_SHIELD', rx + 8, by + 14);
      ctx.font = 'bold 17px Consolas, monospace';
      ctx.fillText(`${radA}%   ${radB}%`, rx + 6, by + 40);

      // Animated multi-column spectrum bars
      for (let col = 0; col < 3; col++) {
        for (let row = 0; row < 5; row++) {
          const active = Math.sin(t * (2.6 + col) + row * 1.1 + surge * 4) > -0.25;
          ctx.fillStyle = active
            ? (row === 0 ? 'rgba(251, 146, 60, 0.85)' : 'rgba(94, 234, 212, 0.65)')
            : 'rgba(30, 64, 72, 0.35)';
          ctx.fillRect(rx + col * 48, by + 62 + row * 11, 42, 7);
        }
      }

      // Live scrolling waveform
      waveHist[wavePtr] = Math.sin(t * 7.2) * 0.45 + Math.cos(t * 13.5) * 0.25 + surge * 0.55;
      wavePtr = (wavePtr + 1) % waveHist.length;
      const wy = by + 148;
      ctx.strokeStyle = 'rgba(94, 234, 212, 0.72)';
      ctx.lineWidth = 1.2;
      ctx.beginPath();
      for (let i = 0; i < waveHist.length; i++) {
        const v = waveHist[(wavePtr + i) % waveHist.length];
        const px = bx + (i / (waveHist.length - 1)) * 345;
        const py = wy - v * 14;
        if (i === 0) ctx.moveTo(px, py);
        else ctx.lineTo(px, py);
      }
      ctx.stroke();
    }

    requestAnimationFrame(loop);
  }
  requestAnimationFrame(loop);
})();

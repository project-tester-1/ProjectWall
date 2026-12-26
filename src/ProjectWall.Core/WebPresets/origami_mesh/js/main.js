(() => {
  'use strict';
  const c = document.getElementById('c');
  const ctx = c.getContext('2d');

  const THEMES = [
    { name: 'Sapphire',   base: [10, 22, 48],  mid: [24, 78, 158],  spec: [130, 225, 255], edge: [72, 185, 255], bg: '#050914' },
    { name: 'Amethyst',   base: [22, 10, 44],  mid: [102, 34, 158], spec: [236, 168, 255], edge: [192, 108, 255], bg: '#090514' },
    { name: 'Emerald',    base: [6, 28, 26],   mid: [16, 118, 88],  spec: [138, 255, 210], edge: [52, 211, 153],  bg: '#04100d' },
    { name: 'Solar Gold', base: [34, 18, 8],   mid: [158, 86, 18],  spec: [255, 232, 150], edge: [250, 204, 21],  bg: '#100904' },
    { name: 'Prismatic',  base: [14, 18, 36],  mid: [64, 92, 170],  spec: [255, 255, 255], edge: [165, 243, 252], bg: '#060812', prism: true }
  ];

  let themeIdx = 0;
  try {
    const saved = Number(localStorage.getItem('pw_origami_theme'));
    if (!Number.isNaN(saved) && saved >= 0 && saved < THEMES.length) themeIdx = saved;
  } catch {}

  const STEP = 44;
  let W = 1, H = 1, dpr = 1;
  let cols = 0, rows = 0;
  let pts = [];
  let tris = [];
  let mx = 0, my = 0, pmx = 0, pmy = 0;
  let waves = [];

  function buildMesh() {
    dpr = Math.min(2, window.devicePixelRatio || 1);
    W = Math.max(1, window.innerWidth);
    H = Math.max(1, window.innerHeight);
    c.width = Math.max(1, Math.round(W * dpr));
    c.height = Math.max(1, Math.round(H * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

    cols = Math.ceil(W / STEP) + 3;
    rows = Math.ceil(H / STEP) + 3;
    pts = [];
    tris = [];

    for (let y = 0; y < rows; y++) {
      for (let x = 0; x < cols; x++) {
        const edge = (x === 0 || y === 0 || x === cols - 1 || y === rows - 1);
        const jx = edge ? 0 : (Math.random() - 0.5) * STEP * 0.58;
        const jy = edge ? 0 : (Math.random() - 0.5) * STEP * 0.58;
        const bx = (x - 1) * STEP + jx;
        const by = (y - 1) * STEP + jy;
        pts.push({
          bx, by,
          x: bx, y: by, z: 0,
          vx: 0, vy: 0, vz: 0,
          edge,
          ph: Math.random() * Math.PI * 2
        });
      }
    }

    for (let y = 0; y < rows - 1; y++) {
      for (let x = 0; x < cols - 1; x++) {
        const i0 = y * cols + x;
        const i1 = i0 + 1;
        const i2 = i0 + cols;
        const i3 = i2 + 1;
        if (((x + y) & 1) === 0) {
          tris.push([i0, i1, i3]);
          tris.push([i0, i3, i2]);
        } else {
          tris.push([i0, i1, i2]);
          tris.push([i1, i3, i2]);
        }
      }
    }
    mx = pmx = W * 0.5;
    my = pmy = H * 0.5;
  }

  window.addEventListener('resize', buildMesh);
  buildMesh();

  function triggerWave(x, y, strength = 1.0) {
    waves.push({ x, y, r: 10, speed: 520, amp: 28 * strength, life: 1.0 });
    if (waves.length > 8) waves.shift();
  }
  triggerWave(W * 0.45, H * 0.48, 0.75);

  window.addEventListener('mousemove', e => {
    pmx = mx; pmy = my;
    mx = e.clientX; my = e.clientY;
  });
  window.addEventListener('mousedown', e => {
    if (e.target.closest('.hud')) return;
    mx = e.clientX; my = e.clientY;
    triggerWave(mx, my, 1.0);
  });

  const themeBtn = document.getElementById('themeBtn');
  function applyTheme() {
    const th = THEMES[themeIdx];
    themeBtn.textContent = 'Theme: ' + th.name;
    document.body.style.background = th.bg;
  }
  applyTheme();
  themeBtn.onclick = () => {
    themeIdx = (themeIdx + 1) % THEMES.length;
    applyTheme();
    try { localStorage.setItem('pw_origami_theme', String(themeIdx)); } catch {}
  };
  document.getElementById('pulseBtn').onclick = () => triggerWave(W * 0.5, H * 0.5, 1.15);

  let lastT = performance.now();
  function loop(now) {
    const dt = Math.min(0.033, Math.max(0.004, (now - lastT) / 1000));
    lastT = now;
    const t = now * 0.001;

    for (let i = waves.length - 1; i >= 0; i--) {
      const w = waves[i];
      w.r += w.speed * dt;
      w.life *= Math.pow(0.28, dt);
      if (w.life < 0.02 || w.r > Math.hypot(W, H) + 120) waves.splice(i, 1);
    }

    const mvx = Math.max(-45, Math.min(45, mx - pmx));
    const mvy = Math.max(-45, Math.min(45, my - pmy));
    pmx = mx; pmy = my;

    const kXY = 32, dampXY = 5.4;
    const kZ = 42, dampZ = 4.6;

    for (let i = 0; i < pts.length; i++) {
      const p = pts[i];
      if (p.edge) continue;

      const shimmerZ = Math.sin(t * 1.15 + p.bx * 0.012 + p.ph) * 8.5 +
                       Math.cos(t * 0.85 + p.by * 0.014) * 6.5;

      const dx = p.bx - mx;
      const dy = p.by - my;
      const dist2 = dx * dx + dy * dy;
      const dist = Math.sqrt(dist2) + 0.001;

      const inf = Math.exp(-dist2 / 24000);
      const targetX = p.bx + (dx / dist) * inf * 16 + mvx * inf * 0.35;
      const targetY = p.by + (dy / dist) * inf * 16 + mvy * inf * 0.35;
      let targetZ = shimmerZ + inf * 32;

      for (let wIdx = 0; wIdx < waves.length; wIdx++) {
        const w = waves[wIdx];
        const wdx = p.bx - w.x, wdy = p.by - w.y;
        const wd = Math.sqrt(wdx * wdx + wdy * wdy);
        const delta = wd - w.r;
        if (Math.abs(delta) < 110) {
          const env = Math.exp(-(delta * delta) / 2200) * w.life;
          targetZ += Math.cos(delta * 0.055) * w.amp * env;
        }
      }

      p.vx += ((targetX - p.x) * kXY - p.vx * dampXY) * dt;
      p.vy += ((targetY - p.y) * kXY - p.vy * dampXY) * dt;
      p.vz += ((targetZ - p.z) * kZ - p.vz * dampZ) * dt;

      p.x += p.vx * dt;
      p.y += p.vy * dt;
      p.z += p.vz * dt;
    }

    const th = THEMES[themeIdx];
    ctx.fillStyle = th.bg;
    ctx.fillRect(0, 0, W, H);

    const keyX = -0.42, keyY = -0.58, keyZ = 0.69;
    const rimX = 0.68, rimY = 0.42, rimZ = 0.60;

    ctx.lineWidth = 0.85;
    for (let i = 0; i < tris.length; i++) {
      const tr = tris[i];
      const a = pts[tr[0]], b = pts[tr[1]], p3 = pts[tr[2]];

      const ux = b.x - a.x, uy = b.y - a.y, uz = b.z - a.z;
      const vx = p3.x - a.x, vy = p3.y - a.y, vz = p3.z - a.z;

      let nx = uy * vz - uz * vy;
      let ny = uz * vx - ux * vz;
      let nz = ux * vy - uy * vx;
      if (nz < 0) { nx = -nx; ny = -ny; nz = -nz; }
      const nLen = Math.hypot(nx, ny, nz) || 1;
      nx /= nLen; ny /= nLen; nz /= nLen;

      const cx = (a.x + b.x + p3.x) / 3;
      const cy = (a.y + b.y + p3.y) / 3;
      const cz = (a.z + b.z + p3.z) / 3;

      const keyDiff = Math.max(0, nx * keyX + ny * keyY + nz * keyZ);
      const rimDiff = Math.max(0, nx * rimX + ny * rimY + nz * rimZ) * 0.35;

      const ldx = mx - cx, ldy = my - cy, ldz = 175 - cz;
      const lDist = Math.hypot(ldx, ldy, ldz) || 1;
      const lx = ldx / lDist, ly = ldy / lDist, lz = ldz / lDist;
      const atten = Math.max(0, 1 - lDist / 440);
      const curDiff = Math.max(0, nx * lx + ny * ly + nz * lz) * atten * 0.85;

      let hx = lx, hy = ly, hz = lz + 1;
      const hLen = Math.hypot(hx, hy, hz) || 1;
      hx /= hLen; hy /= hLen; hz /= hLen;
      const spec = Math.pow(Math.max(0, nx * hx + ny * hy + nz * hz), 22) * atten * 1.15;

      const shade = Math.min(1, 0.14 + keyDiff * 0.62 + rimDiff + curDiff);
      let r, g, bCol;
      if (th.prism) {
        const hueShift = (cx / W) * 0.8 + (cy / H) * 0.5 + nx * 0.45;
        const pr = 0.5 + 0.5 * Math.sin(hueShift * 6.283 + 0.0);
        const pg = 0.5 + 0.5 * Math.sin(hueShift * 6.283 + 2.09);
        const pb = 0.5 + 0.5 * Math.sin(hueShift * 6.283 + 4.18);
        r = th.base[0] + shade * (40 + pr * 135) + spec * 240;
        g = th.base[1] + shade * (50 + pg * 145) + spec * 245;
        bCol = th.base[2] + shade * (70 + pb * 155) + spec * 255;
      } else {
        r = th.base[0] + (th.mid[0] - th.base[0]) * shade + th.spec[0] * spec * 0.72;
        g = th.base[1] + (th.mid[1] - th.base[1]) * shade + th.spec[1] * spec * 0.72;
        bCol = th.base[2] + (th.mid[2] - th.base[2]) * shade + th.spec[2] * spec * 0.72;
      }

      const ri = Math.min(255, Math.max(0, r | 0));
      const gi = Math.min(255, Math.max(0, g | 0));
      const bi = Math.min(255, Math.max(0, bCol | 0));

      const edgeAlpha = Math.min(0.68, 0.09 + atten * 0.34 + spec * 0.45);
      ctx.fillStyle = `rgb(${ri},${gi},${bi})`;
      ctx.strokeStyle = `rgba(${th.edge[0]},${th.edge[1]},${th.edge[2]},${edgeAlpha.toFixed(3)})`;
      ctx.beginPath();
      ctx.moveTo(a.x, a.y);
      ctx.lineTo(b.x, b.y);
      ctx.lineTo(p3.x, p3.y);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();
    }

    requestAnimationFrame(loop);
  }
  requestAnimationFrame(loop);
})();

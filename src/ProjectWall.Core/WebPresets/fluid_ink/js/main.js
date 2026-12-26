(() => {
  'use strict';
  const c = document.getElementById('c');
  const ctx = c.getContext('2d');
  let W = 1, H = 1;

  function resize() {
    W = c.width = Math.max(1, window.innerWidth);
    H = c.height = Math.max(1, window.innerHeight);
  }
  window.addEventListener('resize', resize);
  resize();

  const PALETTES = [
    { name: 'NEON',   cols: ['#38bdf8', '#a78bfa', '#22d3ee', '#f43f5e', '#facc15'] },
    { name: 'AURORA', cols: ['#22c55e', '#14b8a6', '#38bdf8', '#818cf8', '#a855f7'] },
    { name: 'SOLAR',  cols: ['#f97316', '#facc15', '#fb7185', '#ef4444', '#fde047'] },
    { name: 'CYBER',  cols: ['#00f5d4', '#00bbf9', '#9b5de5', '#f15bb5', '#fee440'] }
  ];
  let palIdx = 0;
  const particles = [];
  let mx = W * 0.5, my = H * 0.5, lastMoveAt = 0;

  function spawn(x, y, vx, vy, count) {
    const pal = PALETTES[palIdx].cols;
    for (let i = 0; i < count; i++) {
      const a = Math.random() * Math.PI * 2;
      const s = 0.55 + Math.random() * 2.5;
      particles.push({
        x, y, px: x, py: y,
        vx: vx * 0.35 + Math.cos(a) * s,
        vy: vy * 0.35 + Math.sin(a) * s,
        life: 1,
        decay: 0.006 + Math.random() * 0.004,
        width: 1.5 + Math.random() * 4.0,
        color: pal[(Math.random() * pal.length) | 0]
      });
    }
    if (particles.length > 780) particles.splice(0, particles.length - 780);
  }

  window.addEventListener('mousemove', e => {
    const vx = e.clientX - mx, vy = e.clientY - my;
    mx = e.clientX; my = e.clientY;
    lastMoveAt = performance.now();
    spawn(mx, my, vx * 0.25, vy * 0.25, 5);
  });
  window.addEventListener('mousedown', e => {
    spawn(e.clientX, e.clientY, 0, 0, 44);
  });

  document.getElementById('palBtn').onclick = () => {
    palIdx = (palIdx + 1) % PALETTES.length;
    document.getElementById('palBtn').textContent = 'PALETTE: ' + PALETTES[palIdx].name;
  };
  document.getElementById('clrBtn').onclick = () => {
    particles.length = 0;
    ctx.fillStyle = '#04060c';
    ctx.fillRect(0, 0, W, H);
  };

  let t = 0;
  for (let s = 0; s < 36; s++) {
    const a = s * 0.18;
    spawn(W * 0.5 + Math.cos(a) * 140, H * 0.5 + Math.sin(a * 1.4) * 95, -Math.sin(a) * 2.2, Math.cos(a * 1.4) * 2.0, 2);
  }

  function loop() {
    t += 0.016;
    ctx.fillStyle = 'rgba(4, 6, 12, 0.045)';
    ctx.fillRect(0, 0, W, H);

    if (particles.length < 110 || performance.now() - lastMoveAt > 2000) {
      const ax = W * 0.5 + Math.cos(t * 0.85) * W * 0.24;
      const ay = H * 0.5 + Math.sin(t * 1.18) * H * 0.20;
      const bx = W * 0.5 + Math.cos(t * 0.65 + 2.4) * W * 0.22;
      const by = H * 0.5 + Math.sin(t * 0.92 + 1.1) * H * 0.22;
      spawn(ax, ay, Math.cos(t + 1.2) * 2.2, Math.sin(t + 1.2) * 2.2, 2);
      if ((Math.floor(t * 60) % 2) === 0) spawn(bx, by, Math.cos(-t) * 2.0, Math.sin(-t) * 2.0, 2);
    }

    ctx.globalCompositeOperation = 'lighter';
    ctx.lineCap = 'round';
    for (let i = particles.length - 1; i >= 0; i--) {
      const p = particles[i];
      p.px = p.x; p.py = p.y;
      const c1 = Math.sin(p.x * 0.0065 + t * 0.9) * Math.cos(p.y * 0.0065 - t * 0.7);
      const c2 = Math.cos(p.x * 0.014 - t * 0.5) * Math.sin(p.y * 0.014 + t * 0.6);
      const ang = (c1 * 3.14159) + (c2 * 1.35);
      p.vx += Math.cos(ang) * 0.11;
      p.vy += Math.sin(ang) * 0.11;
      p.vx *= 0.986; p.vy *= 0.986;
      p.x += p.vx; p.y += p.vy;
      p.life -= p.decay;
      if (p.life <= 0) { particles.splice(i, 1); continue; }

      const w = Math.max(1.0, p.width * p.life);
      ctx.strokeStyle = p.color;
      ctx.globalAlpha = p.life * 0.22;
      ctx.lineWidth = w * 2.8;
      ctx.beginPath(); ctx.moveTo(p.px, p.py); ctx.lineTo(p.x, p.y); ctx.stroke();

      ctx.globalAlpha = p.life * 0.85;
      ctx.lineWidth = w;
      ctx.beginPath(); ctx.moveTo(p.px, p.py); ctx.lineTo(p.x, p.y); ctx.stroke();
    }
    ctx.globalCompositeOperation = 'source-over';
    ctx.globalAlpha = 1;
    requestAnimationFrame(loop);
  }
  loop();
})();

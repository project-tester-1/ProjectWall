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

  const state = {
    backdrop: 'night',
    movement: 'idle',
    speed: 1.0,
    size: 1.0,
    sat: 0.9,
    life: 1.0
  };

  const gearBtn = document.getElementById('gearBtn');
  const panel = document.getElementById('panel');
  gearBtn.onclick = () => panel.classList.toggle('open');
  document.getElementById('modeSel').onchange = e => state.backdrop = e.target.value;
  document.getElementById('moveSel').onchange = e => state.movement = e.target.value;
  document.getElementById('spdRng').oninput = e => state.speed = Number(e.target.value);
  document.getElementById('szRng').oninput = e => state.size = Number(e.target.value);
  document.getElementById('satRng').oninput = e => state.sat = Number(e.target.value);
  document.getElementById('lifeRng').oninput = e => state.life = Number(e.target.value);

  // Vivid powdery Holi hues: mint-cyan, neon magenta, chartreuse, saffron, violet, rose
  const HUES = [162, 312, 88, 36, 272, 344, 188];
  const GRAINS = [];
  const MISTS = [];
  const MAX_GRAINS = 2600;
  const MAX_MISTS = 220;

  // Pre-baked ultra-soft core mist sprite per hue
  const MIST_SPRITES = HUES.map(hue => {
    const sc = document.createElement('canvas');
    sc.width = sc.height = 64;
    const sctx = sc.getContext('2d');
    const g = sctx.createRadialGradient(32, 32, 1, 32, 32, 31);
    g.addColorStop(0, `hsla(${hue}, 98%, 64%, 0.42)`);
    g.addColorStop(0.45, `hsla(${hue}, 94%, 54%, 0.18)`);
    g.addColorStop(1, `hsla(${hue}, 90%, 48%, 0)`);
    sctx.fillStyle = g;
    sctx.fillRect(0, 0, 64, 64);
    return sc;
  });

  function emitPowderJet(x, y, dirX, dirY, grainCount, spreadSpd, hueIdx) {
    const hi = hueIdx >= 0 ? hueIdx : ((Math.random() * HUES.length) | 0);
    const altHi = (hi + 1 + ((Math.random() * 2) | 0)) % HUES.length;

    // Dense billowing core cloud puffs
    const mistN = Math.max(2, (grainCount / 16) | 0);
    for (let m = 0; m < mistN; m++) {
      const a = Math.random() * Math.PI * 2;
      const spd = (0.14 + Math.random() * 0.52) * spreadSpd * state.speed;
      MISTS.push({
        x: x + (Math.random() - 0.5) * 20,
        y: y + (Math.random() - 0.5) * 20,
        vx: dirX * 0.34 + Math.cos(a) * spd,
        vy: dirY * 0.34 + Math.sin(a) * spd,
        r: (20 + Math.random() * 28) * state.size,
        grow: 20 * state.size,
        life: 1.0,
        decay: (0.55 + Math.random() * 0.35) / state.life,
        sprite: MIST_SPRITES[Math.random() < 0.78 ? hi : altHi]
      });
    }
    if (MISTS.length > MAX_MISTS) MISTS.splice(0, MISTS.length - MAX_MISTS);

    // Dense crisp powdery pigment grains
    for (let i = 0; i < grainCount; i++) {
      const a = Math.random() * Math.PI * 2;
      const spd = (0.12 + Math.random() * 0.95) * spreadSpd * state.speed;
      const chosen = Math.random() < 0.78 ? hi : altHi;
      const hue = HUES[chosen] + (Math.random() - 0.5) * 16;
      const light = 50 + Math.random() * 26;
      GRAINS.push({
        x: x + (Math.random() - 0.5) * 14,
        y: y + (Math.random() - 0.5) * 14,
        vx: dirX * 0.38 + Math.cos(a) * spd,
        vy: dirY * 0.38 + Math.sin(a) * spd,
        sz: (1.0 + Math.random() * 2.2) * state.size,
        life: 1.0,
        decay: (0.38 + Math.random() * 0.52) / state.life,
        hue,
        light
      });
    }
    if (GRAINS.length > MAX_GRAINS) GRAINS.splice(0, GRAINS.length - MAX_GRAINS);
  }

  // Opening billowing powder burst
  emitPowderJet(W * 0.30, H * 0.48, 120, -40, 260, 240, 0);
  emitPowderJet(W * 0.36, H * 0.58, 90, 50, 240, 230, 1);
  emitPowderJet(W * 0.52, H * 0.42, -60, 80, 190, 210, 3);

  let mx = W * 0.5, my = H * 0.5, lastMoveAt = 0;
  let wander = { x: W * 0.36, y: H * 0.52, vx: 240, vy: -140, hueIdx: 0 };

  window.addEventListener('mousemove', e => {
    if (state.movement === 'random') return;
    const vx = (e.clientX - mx) * 15, vy = (e.clientY - my) * 15;
    mx = e.clientX; my = e.clientY;
    lastMoveAt = performance.now();
    emitPowderJet(mx, my, vx, vy, 22, 130, ((performance.now() / 750) | 0) % HUES.length);
  });

  window.addEventListener('mousedown', e => {
    if (e.target.closest('.hud')) return;
    mx = e.clientX; my = e.clientY;
    lastMoveAt = performance.now();
    emitPowderJet(mx, my, 0, 0, 320, 340, -1);
  });

  let lastT = performance.now();
  let autoTimer = 0;

  function loop(now) {
    const dt = Math.min(0.035, Math.max(0.004, (now - lastT) / 1000));
    lastT = now;
    const t = now * 0.001;

    let isDay = state.backdrop === 'day';
    if (state.backdrop === 'auto') isDay = Math.sin(t * 0.08) > 0.25;

    ctx.globalCompositeOperation = 'source-over';
    ctx.fillStyle = isDay ? 'rgba(244, 241, 234, 0.12)' : 'rgba(0, 0, 0, 0.11)';
    ctx.fillRect(0, 0, W, H);

    const idleElapsed = now - lastMoveAt;
    if (state.movement === 'random' || (state.movement === 'idle' && idleElapsed > 1600)) {
      wander.x += wander.vx * dt * state.speed;
      wander.y += wander.vy * dt * state.speed;
      if (wander.x < W * 0.12 || wander.x > W * 0.88) wander.vx *= -1;
      if (wander.y < H * 0.15 || wander.y > H * 0.85) wander.vy *= -1;
      wander.vx += Math.sin(t * 1.8) * 210 * dt;
      wander.vy += Math.cos(t * 1.4) * 210 * dt;
      emitPowderJet(wander.x, wander.y, wander.vx * 0.45, wander.vy * 0.45, 18, 120, wander.hueIdx);

      autoTimer += dt;
      if (autoTimer > 1.4 / state.speed) {
        autoTimer = 0;
        wander.hueIdx = (wander.hueIdx + 1 + ((Math.random() * 2) | 0)) % HUES.length;
        emitPowderJet(
          W * (0.16 + Math.random() * 0.68),
          H * (0.18 + Math.random() * 0.64),
          (Math.random() - 0.5) * 160,
          (Math.random() - 0.5) * 160,
          210, 290, wander.hueIdx
        );
      }
    }

    ctx.globalCompositeOperation = isDay ? 'multiply' : 'lighter';
    const satPct = Math.round(state.sat * 100);

    for (let i = MISTS.length - 1; i >= 0; i--) {
      const m = MISTS[i];
      const curl = Math.sin(m.x * 0.009 + t) * Math.cos(m.y * 0.009 - t);
      m.vx += Math.cos(curl * 3.14) * 55 * dt * state.speed;
      m.vy += Math.sin(curl * 3.14) * 55 * dt * state.speed;
      m.vx *= Math.pow(0.2, dt);
      m.vy *= Math.pow(0.2, dt);
      m.x += m.vx * dt;
      m.y += m.vy * dt;
      m.r += m.grow * dt;
      m.life -= m.decay * dt;
      if (m.life <= 0) { MISTS.splice(i, 1); continue; }
      ctx.globalAlpha = Math.max(0, Math.min(1, m.life * 0.42));
      ctx.drawImage(m.sprite, m.x - m.r, m.y - m.r, m.r * 2, m.r * 2);
    }

    for (let i = GRAINS.length - 1; i >= 0; i--) {
      const g = GRAINS[i];
      const n1 = Math.sin(g.x * 0.012 + t * 1.1) + Math.cos(g.y * 0.012 - t * 0.9);
      const n2 = Math.cos(g.x * 0.015 - t * 0.8) - Math.sin(g.y * 0.015 + t * 1.2);
      g.vx += n1 * 90 * dt * state.speed;
      g.vy += n2 * 90 * dt * state.speed;
      g.vx *= Math.pow(0.16, dt);
      g.vy *= Math.pow(0.16, dt);
      g.x += g.vx * dt;
      g.y += g.vy * dt;
      g.life -= g.decay * dt;
      if (g.life <= 0) { GRAINS.splice(i, 1); continue; }

      ctx.globalAlpha = Math.max(0, Math.min(1, g.life * 0.72));
      ctx.fillStyle = `hsl(${g.hue | 0}, ${satPct}%, ${isDay ? 42 : (g.light | 0)}%)`;
      ctx.fillRect(g.x, g.y, g.sz, g.sz);
    }

    ctx.globalAlpha = 1;
    ctx.globalCompositeOperation = 'source-over';
    requestAnimationFrame(loop);
  }
  requestAnimationFrame(loop);
})();

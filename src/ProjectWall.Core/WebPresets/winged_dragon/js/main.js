(() => {
  'use strict';

  const screen = document.getElementById('screen');
  const fxCanvas = document.getElementById('fxCanvas');
  const fxCtx = fxCanvas.getContext('2d');
  const xmlns = 'http://www.w3.org/2000/svg';

  const THEMES = {
    silver: {
      skull: ['#8c929c', '#5d636e', '#3f444d'],
      wing: ['#d4d8df', '#7c828d', '#4b515b'],
      spineTop: ['#cfd4dc', '#383c44'],
      spineBot: ['#d4d8e0', '#343840'],
      stroke: '#b4bac4',
      eye: '#e0f2fe',
      particle: '#e2e8f0',
      glow: '#94a3b8'
    },
    frost: {
      skull: ['#7dd3fc', '#0284c7', '#0f172a'],
      wing: ['#bae6fd', '#38bdf8', '#0369a1'],
      spineTop: ['#e0f2fe', '#075985'],
      spineBot: ['#bae6fd', '#0c4a6e'],
      stroke: '#7dd3fc',
      eye: '#ffffff',
      particle: '#7dd3fc',
      glow: '#38bdf8'
    },
    gold: {
      skull: ['#fde68a', '#d97706', '#451a03'],
      wing: ['#fef3c7', '#f59e0b', '#78350f'],
      spineTop: ['#fde68a', '#78350f'],
      spineBot: ['#fcd34d', '#451a03'],
      stroke: '#fcd34d',
      eye: '#fffbeb',
      particle: '#fde68a',
      glow: '#f59e0b'
    },
    crimson: {
      skull: ['#fda4af', '#e11d48', '#4c0519'],
      wing: ['#fecdd3', '#f43f5e', '#881337'],
      spineTop: ['#fecdd3', '#881337'],
      spineBot: ['#fda4af', '#4c0519'],
      stroke: '#fda4af',
      eye: '#fff1f2',
      particle: '#fda4af',
      glow: '#f43f5e'
    }
  };

  const config = {
    theme: THEMES.silver,
    speed: 1.0,
    size: 1.0,
    trailsEnabled: true
  };

  let width = Math.max(1, window.innerWidth);
  let height = Math.max(1, window.innerHeight);
  let dpr = Math.min(window.devicePixelRatio || 1, 1.25);

  function resize() {
    width = Math.max(1, window.innerWidth);
    height = Math.max(1, window.innerHeight);
    dpr = Math.min(window.devicePixelRatio || 1, 1.25);
    fxCanvas.width = Math.max(1, Math.round(width * dpr));
    fxCanvas.height = Math.max(1, Math.round(height * dpr));
    fxCanvas.style.width = width + 'px';
    fxCanvas.style.height = height + 'px';
    fxCtx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }
  window.addEventListener('resize', resize);
  resize();

  const N = 40;
  const elems = Array.from({ length: N }, () => ({ use: null, x: width * 0.5, y: height * 0.2 }));
  const pointer = { x: width * 0.5, y: height * 0.5 };
  let radm = Math.min(pointer.x, pointer.y) - 20;
  let frm = Math.random() * 10;
  let rad = 0;

  function prepend(symbolId, idx) {
    const elem = document.createElementNS(xmlns, 'use');
    elems[idx].use = elem;
    elem.setAttribute('href', '#' + symbolId);
    screen.prepend(elem);
  }

  for (let i = 1; i < N; i++) {
    if (i === 1) prepend('DragonHead', i);
    else if (i === 8 || i === 14) prepend('DragonWings', i);
    else prepend('DragonSpine', i);
  }

  const stars = [];
  for (let i = 0; i < 55; i++) {
    stars.push({
      x: Math.random() * width,
      y: Math.random() * height,
      r: Math.random() * 1.3 + 0.3,
      a: Math.random() * 0.35 + 0.08,
      spd: Math.random() * 0.14 + 0.04
    });
  }
  const particles = [];
  const ripples = [];
  const windStreaks = [];
  const wingWake = [];
  const windGusts = [];
  let dashBoost = 0;
  let particleSprite = null;

  for (let i = 0; i < 14; i++) {
    windStreaks.push({
      x: Math.random() * width,
      y: Math.random() * height,
      len: 70 + Math.random() * 130,
      spd: 0.9 + Math.random() * 1.4,
      amp: 6 + Math.random() * 12,
      phase: Math.random() * Math.PI * 2,
      alpha: 0.05 + Math.random() * 0.09,
      width: 0.8 + Math.random() * 0.9
    });
  }

  function buildParticleSprite() {
    const off = document.createElement('canvas');
    off.width = 24;
    off.height = 24;
    const octx = off.getContext('2d');
    const g = octx.createRadialGradient(12, 12, 0, 12, 12, 12);
    g.addColorStop(0, '#ffffff');
    g.addColorStop(0.35, config.theme.particle);
    g.addColorStop(0.7, config.theme.glow + '55');
    g.addColorStop(1, config.theme.glow + '00');
    octx.fillStyle = g;
    octx.fillRect(0, 0, 24, 24);
    particleSprite = off;
  }
  buildParticleSprite();

  function hideHint() {
    const hint = document.getElementById('hint');
    if (hint) hint.style.opacity = '0';
  }

  function triggerPulse(x, y) {
    dashBoost = 1.0;
    ripples.push({ x, y, r: 8, maxR: 130 * config.size, life: 1.0 });
    if (!config.trailsEnabled) return;

    // Directional wind rush ribbons peeling off the dragon toward its flight path
    const head = elems[0];
    const neck = elems[1];
    const rushAng = Math.atan2(y - head.y, x - head.x);
    const backAng = Math.atan2(neck.y - head.y, neck.x - head.x);
    for (const segIdx of [1, 8, 14]) {
      const seg = elems[segIdx];
      const count = segIdx === 1 ? 3 : 4;
      for (let j = 0; j < count; j++) {
        const side = (j % 2 === 0 ? 1 : -1) * (segIdx === 1 ? 0.35 : 0.9);
        const lat = (14 + Math.random() * 44) * config.size * side;
        const px = seg.x - Math.sin(rushAng) * lat;
        const py = seg.y + Math.cos(rushAng) * lat;
        wingWake.push({
          x: px,
          y: py,
          vx: Math.cos(backAng) * (3.2 + Math.random() * 2.6),
          vy: Math.sin(backAng) * (3.2 + Math.random() * 2.6),
          ang: backAng + (Math.random() - 0.5) * 0.18,
          len: (42 + Math.random() * 38) * config.size,
          curl: side * (0.015 + Math.random() * 0.02),
          life: 1.0,
          decay: 0.022 + Math.random() * 0.014
        });
      }
    }

    for (let i = 0; i < 6; i++) {
      windGusts.push({
        x,
        y,
        angle: (Math.PI * 2 * i) / 6 + (Math.random() - 0.5) * 0.35,
        radius: (18 + Math.random() * 18) * config.size,
        spin: (i % 2 === 0 ? 1 : -1) * (0.055 + Math.random() * 0.03),
        arcSpan: 1.3 + Math.random() * 0.9,
        life: 1.0,
        decay: 0.022 + Math.random() * 0.012
      });
    }
    for (let i = 0; i < 20; i++) {
      const ang = Math.random() * Math.PI * 2;
      const spd = 1.6 + Math.random() * 4.2;
      particles.push({
        x,
        y,
        vx: Math.cos(ang) * spd,
        vy: Math.sin(ang) * spd,
        r: (Math.random() * 2.2 + 0.8) * config.size,
        life: 1.0,
        decay: 0.02 + Math.random() * 0.02
      });
    }
  }

  window.addEventListener('mousemove', e => {
    pointer.x = e.clientX;
    pointer.y = e.clientY;
    rad = 0;
    hideHint();
  });
  window.addEventListener('mousedown', e => {
    if (e.target.closest('#settingsPanel') || e.target.closest('#toggleSettingsBtn'))
      return;
    pointer.x = e.clientX;
    pointer.y = e.clientY;
    rad = 0;
    hideHint();
    triggerPulse(e.clientX, e.clientY);
  });
  window.addEventListener('resize', () => {
    radm = Math.max(40, Math.min(width, height) * 0.45);
  });

  function applyTheme(t) {
    config.theme = t;
    document.getElementById('skullStop0').setAttribute('stop-color', t.skull[0]);
    document.getElementById('skullStop1').setAttribute('stop-color', t.skull[1]);
    document.getElementById('skullStop2').setAttribute('stop-color', t.skull[2]);
    document.getElementById('wingStop0').setAttribute('stop-color', t.wing[0]);
    document.getElementById('wingStop1').setAttribute('stop-color', t.wing[1]);
    document.getElementById('wingStop2').setAttribute('stop-color', t.wing[2]);
    document.getElementById('spineTopStop0').setAttribute('stop-color', t.spineTop[0]);
    document.getElementById('spineTopStop1').setAttribute('stop-color', t.spineTop[1]);
    document.getElementById('spineBotStop0').setAttribute('stop-color', t.spineBot[0]);
    document.getElementById('spineBotStop1').setAttribute('stop-color', t.spineBot[1]);
    document.getElementById('headStroke').setAttribute('stroke', t.stroke);
    document.getElementById('eyeLeft').setAttribute('fill', t.eye);
    document.getElementById('eyeRight').setAttribute('fill', t.eye);
    buildParticleSprite();
  }

  let lastTime = performance.now();

  function run(now) {
    requestAnimationFrame(run);
    const dtScale = Math.min((now - lastTime) / 16.6667, 2.5);
    lastTime = now;
    dashBoost = Math.max(0, dashBoost - 0.032 * dtScale);

    fxCtx.clearRect(0, 0, width, height);

    if (config.trailsEnabled) {
      fxCtx.fillStyle = '#94a3b8';
      for (const st of stars) {
        st.y -= st.spd * dtScale;
        if (st.y < -5) {
          st.y = height + 5;
          st.x = Math.random() * width;
        }
        fxCtx.globalAlpha = st.a;
        fxCtx.beginPath();
        fxCtx.arc(st.x, st.y, st.r, 0, Math.PI * 2);
        fxCtx.fill();
      }
      fxCtx.globalAlpha = 1;

      // Ambient drifting wind ribbons across the sky
      fxCtx.lineCap = 'round';
      for (const w of windStreaks) {
        w.x += w.spd * (0.65 + config.speed * 0.35) * dtScale;
        w.phase += 0.022 * dtScale;
        if (w.x - w.len > width + 40) {
          w.x = -40;
          w.y = Math.random() * height;
        }
        const x0 = w.x - w.len;
        const y0 = w.y + Math.sin(w.phase) * w.amp;
        const cx = w.x - w.len * 0.5;
        const cy = w.y - Math.sin(w.phase + 1.2) * w.amp * 1.1;
        const x1 = w.x;
        const y1 = w.y + Math.cos(w.phase * 0.8) * w.amp * 0.7;

        const wg = fxCtx.createLinearGradient(x0, y0, x1, y1);
        wg.addColorStop(0, 'rgba(255,255,255,0)');
        wg.addColorStop(0.5, config.theme.particle);
        wg.addColorStop(1, 'rgba(255,255,255,0)');
        fxCtx.strokeStyle = wg;
        fxCtx.globalAlpha = w.alpha;
        fxCtx.lineWidth = w.width;
        fxCtx.beginPath();
        fxCtx.moveTo(x0, y0);
        fxCtx.quadraticCurveTo(cx, cy, x1, y1);
        fxCtx.stroke();
      }
      fxCtx.globalAlpha = 1;
    }

    const moveSpeed = config.speed * 0.325;
    const head = elems[0];
    const ax = (Math.cos(3 * frm) * rad * width) / height;
    const ay = (Math.sin(4 * frm) * rad * height) / width;
    const followGain = Math.min(0.62, (0.1 + dashBoost * 0.24) * moveSpeed * dtScale);
    head.x += (ax + pointer.x - head.x) * followGain;
    head.y += (ay + pointer.y - head.y) * followGain;

    for (let i = 1; i < N; i++) {
      const cur = elems[i];
      const prev = elems[i - 1];
      const a = Math.atan2(cur.y - prev.y, cur.x - prev.x);
      const stepMix = Math.min(0.75, (0.25 + dashBoost * 0.28) * dtScale);
      cur.x += (prev.x - cur.x + (Math.cos(a) * (100 - i) * config.size) / 5) * stepMix;
      cur.y += (prev.y - cur.y + (Math.sin(a) * (100 - i) * config.size) / 5) * stepMix;
      const scaleFactor = 0.72 * config.size;
      const s = ((162 + 4 * (1 - i)) / 50) * scaleFactor;
      const deg = (180 / Math.PI) * a;
      cur.use.setAttribute(
        'transform',
        `translate(${((prev.x + cur.x) * 0.5).toFixed(2)},${((prev.y + cur.y) * 0.5).toFixed(2)}) rotate(${deg.toFixed(2)}) scale(${s.toFixed(3)},${s.toFixed(3)})`
      );
    }

    if (config.trailsEnabled && particles.length < 80 && Math.random() < 0.55) {
      const segIdx = Math.floor(Math.random() * 18) + 1;
      const seg = elems[segIdx];
      particles.push({
        x: seg.x + (Math.random() - 0.5) * 14 * config.size,
        y: seg.y + (Math.random() - 0.5) * 14 * config.size,
        vx: (Math.random() - 0.5) * 0.7,
        vy: (Math.random() - 0.5) * 0.7,
        r: (Math.random() * 1.9 + 0.5) * config.size,
        life: 1.0,
        decay: 0.018 + Math.random() * 0.015
      });
    }

    // Wingtip slipstream wind trails peeling off the front wing pair (segment 8)
    if (config.trailsEnabled && wingWake.length < 48 && Math.random() < (0.36 + dashBoost * 0.55)) {
      const wCur = elems[8];
      const wPrev = elems[7];
      const fwdAng = Math.atan2(wPrev.y - wCur.y, wPrev.x - wCur.x);
      const side = Math.random() < 0.5 ? -1 : 1;
      const tipDist = (68 + Math.random() * 26) * config.size;
      const tipAng = fwdAng + side * (Math.PI * 0.56) - 0.25;
      const wx = wCur.x + Math.cos(tipAng) * tipDist;
      const wy = wCur.y + Math.sin(tipAng) * tipDist;
      wingWake.push({
        x: wx,
        y: wy,
        vx: -Math.cos(fwdAng) * (1.1 + Math.random() * 0.9),
        vy: -Math.sin(fwdAng) * (1.1 + Math.random() * 0.9),
        ang: fwdAng + Math.PI,
        len: (24 + Math.random() * 22) * config.size,
        curl: side * (0.025 + Math.random() * 0.025),
        life: 1.0,
        decay: 0.024 + Math.random() * 0.014
      });
    }

    for (let i = wingWake.length - 1; i >= 0; i--) {
      const wk = wingWake[i];
      wk.x += wk.vx * dtScale;
      wk.y += wk.vy * dtScale;
      wk.ang += wk.curl * dtScale;
      wk.life -= wk.decay * dtScale;
      if (wk.life <= 0) {
        wingWake.splice(i, 1);
        continue;
      }
      const ex = wk.x + Math.cos(wk.ang) * wk.len * (0.6 + 0.4 * wk.life);
      const ey = wk.y + Math.sin(wk.ang) * wk.len * (0.6 + 0.4 * wk.life);
      const cx = (wk.x + ex) * 0.5 - Math.sin(wk.ang) * wk.len * 0.18 * Math.sign(wk.curl);
      const cy = (wk.y + ey) * 0.5 + Math.cos(wk.ang) * wk.len * 0.18 * Math.sign(wk.curl);
      fxCtx.strokeStyle = config.theme.particle;
      fxCtx.globalAlpha = wk.life * 0.28;
      fxCtx.lineWidth = 1.25 * wk.life * config.size;
      fxCtx.lineCap = 'round';
      fxCtx.beginPath();
      fxCtx.moveTo(wk.x, wk.y);
      fxCtx.quadraticCurveTo(cx, cy, ex, ey);
      fxCtx.stroke();
    }
    fxCtx.globalAlpha = 1;

    for (let i = windGusts.length - 1; i >= 0; i--) {
      const g = windGusts[i];
      g.radius += 3.2 * dtScale;
      g.angle += g.spin * dtScale;
      g.life -= g.decay * dtScale;
      if (g.life <= 0) {
        windGusts.splice(i, 1);
        continue;
      }
      fxCtx.strokeStyle = config.theme.particle;
      fxCtx.globalAlpha = g.life * 0.38;
      fxCtx.lineWidth = 1.4 * g.life * config.size;
      fxCtx.lineCap = 'round';
      fxCtx.beginPath();
      fxCtx.arc(g.x, g.y, g.radius, g.angle, g.angle + g.arcSpan);
      fxCtx.stroke();
    }
    fxCtx.globalAlpha = 1;

    for (let i = particles.length - 1; i >= 0; i--) {
      const p = particles[i];
      p.x += p.vx * dtScale;
      p.y += p.vy * dtScale;
      p.life -= p.decay * dtScale;
      if (p.life <= 0) {
        particles.splice(i, 1);
        continue;
      }
      const dSize = p.r * p.life * 4.2;
      fxCtx.globalAlpha = p.life * 0.78;
      fxCtx.drawImage(particleSprite, p.x - dSize * 0.5, p.y - dSize * 0.5, dSize, dSize);
    }
    fxCtx.globalAlpha = 1;

    for (let i = ripples.length - 1; i >= 0; i--) {
      const rp = ripples[i];
      rp.r += 4.5 * dtScale;
      rp.life -= 0.035 * dtScale;
      if (rp.life <= 0) {
        ripples.splice(i, 1);
        continue;
      }
      fxCtx.globalAlpha = rp.life * 0.24;
      fxCtx.strokeStyle = config.theme.glow;
      fxCtx.lineWidth = 4.6;
      fxCtx.beginPath();
      fxCtx.arc(rp.x, rp.y, rp.r, 0, Math.PI * 2);
      fxCtx.stroke();

      fxCtx.globalAlpha = rp.life * 0.6;
      fxCtx.strokeStyle = config.theme.particle;
      fxCtx.lineWidth = 1.6;
      fxCtx.stroke();
    }
    fxCtx.globalAlpha = 1;

    if (rad < radm) rad += dtScale;
    frm += 0.003 * moveSpeed * dtScale;
    if (rad > 60) {
      pointer.x += (width * 0.5 - pointer.x) * 0.05;
      pointer.y += (height * 0.5 - pointer.y) * 0.05;
    }
  }

  for (let w = 0; w < 25; w++) {
    const head = elems[0];
    const ax = (Math.cos(3 * frm) * rad * width) / height;
    const ay = (Math.sin(4 * frm) * rad * height) / width;
    head.x += (ax + pointer.x - head.x) / 10;
    head.y += (ay + pointer.y - head.y) / 10;
    for (let i = 1; i < N; i++) {
      const cur = elems[i];
      const prev = elems[i - 1];
      const a = Math.atan2(cur.y - prev.y, cur.x - prev.x);
      cur.x += (prev.x - cur.x + (Math.cos(a) * (100 - i)) / 5) / 4;
      cur.y += (prev.y - cur.y + (Math.sin(a) * (100 - i)) / 5) / 4;
    }
    if (rad < radm) rad++;
    frm += 0.003;
  }

  const toggleSettingsBtn = document.getElementById('toggleSettingsBtn');
  const settingsPanel = document.getElementById('settingsPanel');
  const speedSlider = document.getElementById('speedSlider');
  const speedValue = document.getElementById('speedValue');
  const sizeSlider = document.getElementById('sizeSlider');
  const sizeValue = document.getElementById('sizeValue');
  const toggleTrailsBtn = document.getElementById('toggleTrailsBtn');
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
      if (THEMES[selected]) applyTheme(THEMES[selected]);
      themeBtns.forEach((b) => b.classList.remove('active'));
      btn.classList.add('active');
    });
  });

  speedSlider.addEventListener('input', (e) => {
    config.speed = parseFloat(e.target.value);
    speedValue.textContent = config.speed.toFixed(1) + 'x';
  });

  sizeSlider.addEventListener('input', (e) => {
    config.size = parseFloat(e.target.value);
    sizeValue.textContent = config.size.toFixed(2) + 'x';
  });

  toggleTrailsBtn.addEventListener('click', () => {
    config.trailsEnabled = !config.trailsEnabled;
    toggleTrailsBtn.classList.toggle('on', config.trailsEnabled);
  });

  requestAnimationFrame(run);
})();

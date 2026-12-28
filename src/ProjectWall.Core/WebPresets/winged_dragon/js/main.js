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
  let dpr = Math.min(window.devicePixelRatio || 1, 2);

  function resize() {
    width = Math.max(1, window.innerWidth);
    height = Math.max(1, window.innerHeight);
    dpr = Math.min(window.devicePixelRatio || 1, 2);
    fxCanvas.width = width * dpr;
    fxCanvas.height = height * dpr;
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

  function hideHint() {
    const hint = document.getElementById('hint');
    if (hint) hint.style.opacity = '0';
  }

  function triggerPulse(x, y) {
    ripples.push({ x, y, r: 8, maxR: 130 * config.size, life: 1.0 });
    if (!config.trailsEnabled) return;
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
  }

  let lastTime = performance.now();

  function run(now) {
    requestAnimationFrame(run);
    const dtScale = Math.min((now - lastTime) / 16.6667, 2.5);
    lastTime = now;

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
    }

    const head = elems[0];
    const ax = (Math.cos(3 * frm) * rad * width) / height;
    const ay = (Math.sin(4 * frm) * rad * height) / width;
    const followGain = Math.min(0.45, 0.1 * config.speed * dtScale);
    head.x += (ax + pointer.x - head.x) * followGain;
    head.y += (ay + pointer.y - head.y) * followGain;

    for (let i = 1; i < N; i++) {
      const cur = elems[i];
      const prev = elems[i - 1];
      const a = Math.atan2(cur.y - prev.y, cur.x - prev.x);
      cur.x += (prev.x - cur.x + (Math.cos(a) * (100 - i) * config.size) / 5) / 4;
      cur.y += (prev.y - cur.y + (Math.sin(a) * (100 - i) * config.size) / 5) / 4;
      const scaleFactor = 0.72 * config.size;
      const s = ((162 + 4 * (1 - i)) / 50) * scaleFactor;
      const deg = (180 / Math.PI) * a;
      cur.use.setAttribute(
        'transform',
        `translate(${((prev.x + cur.x) * 0.5).toFixed(2)},${((prev.y + cur.y) * 0.5).toFixed(2)}) rotate(${deg.toFixed(2)}) scale(${s.toFixed(3)},${s.toFixed(3)})`
      );
    }

    if (config.trailsEnabled && Math.random() < 0.55) {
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

    for (let i = particles.length - 1; i >= 0; i--) {
      const p = particles[i];
      p.x += p.vx * dtScale;
      p.y += p.vy * dtScale;
      p.life -= p.decay * dtScale;
      if (p.life <= 0) {
        particles.splice(i, 1);
        continue;
      }
      fxCtx.save();
      fxCtx.globalAlpha = p.life * 0.75;
      fxCtx.fillStyle = config.theme.particle;
      fxCtx.shadowColor = config.theme.glow;
      fxCtx.shadowBlur = 8;
      fxCtx.beginPath();
      fxCtx.arc(p.x, p.y, p.r * p.life, 0, Math.PI * 2);
      fxCtx.fill();
      fxCtx.restore();
    }

    for (let i = ripples.length - 1; i >= 0; i--) {
      const rp = ripples[i];
      rp.r += 4.5 * dtScale;
      rp.life -= 0.035 * dtScale;
      if (rp.life <= 0) {
        ripples.splice(i, 1);
        continue;
      }
      fxCtx.save();
      fxCtx.globalAlpha = rp.life * 0.55;
      fxCtx.strokeStyle = config.theme.particle;
      fxCtx.lineWidth = 1.6;
      fxCtx.shadowColor = config.theme.glow;
      fxCtx.shadowBlur = 10;
      fxCtx.beginPath();
      fxCtx.arc(rp.x, rp.y, rp.r, 0, Math.PI * 2);
      fxCtx.stroke();
      fxCtx.restore();
    }

    if (rad < radm) rad += dtScale;
    frm += 0.003 * config.speed * dtScale;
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

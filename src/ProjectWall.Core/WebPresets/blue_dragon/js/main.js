(() => {
  'use strict';

  const canvas = document.getElementById('dragonCanvas');
  const ctx = canvas.getContext('2d');

  const THEMES = {
    blue: {
      core: '#e0f7ff',
      bone: '#38bdf8',
      glow: '#0284c7',
      wingMembrane: 'rgba(14, 165, 233, 0.14)',
      lightning: '#7dd3fc',
      spark: '#bae6fd'
    },
    purple: {
      core: '#f3e8ff',
      bone: '#c084fc',
      glow: '#7e22ce',
      wingMembrane: 'rgba(168, 85, 247, 0.14)',
      lightning: '#d8b4fe',
      spark: '#e9d5ff'
    },
    emerald: {
      core: '#ecfdf5',
      bone: '#34d399',
      glow: '#059669',
      wingMembrane: 'rgba(16, 185, 129, 0.14)',
      lightning: '#6ee7b7',
      spark: '#a7f3d0'
    },
    crimson: {
      core: '#fff1f2',
      bone: '#fb7185',
      glow: '#e11d48',
      wingMembrane: 'rgba(244, 63, 94, 0.14)',
      lightning: '#fda4af',
      spark: '#fecdd3'
    }
  };

  const config = {
    theme: THEMES.blue,
    speed: 1.0,
    scale: 1.0,
    intensity: 1.0,
    cursorReactive: true,
    lightningEnabled: true
  };

  let width = Math.max(1, window.innerWidth);
  let height = Math.max(1, window.innerHeight);
  let dpr = Math.min(window.devicePixelRatio || 1, 2);

  function resizeCanvas() {
    width = Math.max(1, window.innerWidth);
    height = Math.max(1, window.innerHeight);
    dpr = Math.min(window.devicePixelRatio || 1, 2);
    canvas.width = width * dpr;
    canvas.height = height * dpr;
    canvas.style.width = width + 'px';
    canvas.style.height = height + 'px';
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }
  window.addEventListener('resize', resizeCanvas);
  resizeCanvas();

  const pointer = {
    x: width * 0.5,
    y: height * 0.5,
    active: false,
    lastMove: Date.now()
  };

  function updatePointer(clientX, clientY) {
    pointer.x = clientX;
    pointer.y = clientY;
    pointer.active = true;
    pointer.lastMove = Date.now();
    const hint = document.getElementById('hint');
    if (hint) hint.style.opacity = '0';
  }

  window.addEventListener('mousemove', (e) => updatePointer(e.clientX, e.clientY));
  window.addEventListener('touchmove', (e) => {
    if (e.touches.length > 0)
      updatePointer(e.touches[0].clientX, e.touches[0].clientY);
  }, { passive: true });

  const NUM_SEGMENTS = 38;
  const BASE_SEGMENT_DIST = 12;
  const spine = [];

  function initSpine() {
    spine.length = 0;
    const startX = width * 0.5;
    const startY = height * 0.5;
    for (let i = 0; i < NUM_SEGMENTS; i++) {
      spine.push({
        x: startX - i * BASE_SEGMENT_DIST,
        y: startY,
        angle: 0
      });
    }
  }
  initSpine();

  const particles = [];
  const bursts = [];
  const stars = [];
  for (let i = 0; i < 65; i++) {
    stars.push({
      x: Math.random() * width,
      y: Math.random() * height,
      radius: Math.random() * 1.4 + 0.3,
      alpha: Math.random() * 0.4 + 0.1,
      speed: Math.random() * 0.15 + 0.05
    });
  }

  function drawLightningBolt(x1, y1, x2, y2, displacement, thickness, alpha) {
    if (!config.lightningEnabled) return;
    const points = [{ x: x1, y: y1 }];
    const segments = 6;
    const dx = x2 - x1;
    const dy = y2 - y1;
    const dist = Math.hypot(dx, dy);
    if (dist < 2) return;

    const nx = -dy / dist;
    const ny = dx / dist;

    for (let i = 1; i < segments; i++) {
      const t = i / segments;
      const jitter = (Math.random() - 0.5) * displacement * (1 - Math.abs(t - 0.5) * 1.2);
      points.push({
        x: x1 + dx * t + nx * jitter,
        y: y1 + dy * t + ny * jitter
      });
    }
    points.push({ x: x2, y: y2 });

    ctx.save();
    ctx.beginPath();
    ctx.moveTo(points[0].x, points[0].y);
    for (let i = 1; i < points.length; i++)
      ctx.lineTo(points[i].x, points[i].y);
    ctx.strokeStyle = config.theme.lightning;
    ctx.globalAlpha = Math.min(1, alpha * config.intensity);
    ctx.lineWidth = thickness;
    ctx.shadowColor = config.theme.bone;
    ctx.shadowBlur = 12;
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';
    ctx.stroke();

    ctx.strokeStyle = config.theme.core;
    ctx.lineWidth = thickness * 0.4;
    ctx.globalAlpha = Math.min(1, alpha * 0.9 * config.intensity);
    ctx.stroke();
    ctx.restore();
  }

  function triggerBurst(x, y) {
    const count = 10 + Math.floor(Math.random() * 5);
    for (let i = 0; i < count; i++) {
      const angle = (Math.PI * 2 * i) / count + (Math.random() - 0.5) * 0.4;
      const length = (60 + Math.random() * 90) * config.scale;
      bursts.push({
        x,
        y,
        angle,
        length,
        life: 1.0,
        decay: 0.04 + Math.random() * 0.03
      });
    }
    for (let i = 0; i < 24; i++) {
      const angle = Math.random() * Math.PI * 2;
      const speed = 2 + Math.random() * 5.5;
      particles.push({
        x,
        y,
        vx: Math.cos(angle) * speed,
        vy: Math.sin(angle) * speed,
        radius: Math.random() * 2.5 + 1,
        life: 1.0,
        decay: 0.02 + Math.random() * 0.025
      });
    }
  }

  canvas.addEventListener('pointerdown', (e) => triggerBurst(e.clientX, e.clientY));

  function drawWingPair(segIndex, wingSpan, numFingers, phaseOffset, time) {
    const seg = spine[segIndex];
    const flap = Math.sin(time * 4.2 * config.speed + phaseOffset) * 0.22;
    const s = config.scale;

    for (const side of [-1, 1]) {
      const baseAngle = seg.angle + side * (Math.PI * 0.56 + flap);
      const shoulderX = seg.x + Math.cos(seg.angle + side * Math.PI * 0.5) * (8 * s);
      const shoulderY = seg.y + Math.sin(seg.angle + side * Math.PI * 0.5) * (8 * s);

      const armLen = wingSpan * 0.46 * s;
      const elbowX = shoulderX + Math.cos(baseAngle - side * 0.15) * armLen;
      const elbowY = shoulderY + Math.sin(baseAngle - side * 0.15) * armLen;

      const tips = [];
      for (let f = 0; f < numFingers; f++) {
        const spread = f / (numFingers - 1);
        const fingerAngle = baseAngle + side * (spread * 1.15 - 0.15);
        const fingerLen = wingSpan * (0.95 - spread * 0.36) * s;
        tips.push({
          x: elbowX + Math.cos(fingerAngle) * fingerLen,
          y: elbowY + Math.sin(fingerAngle) * fingerLen
        });
      }

      ctx.save();
      ctx.beginPath();
      ctx.moveTo(shoulderX, shoulderY);
      ctx.lineTo(elbowX, elbowY);
      tips.forEach((tip) => ctx.lineTo(tip.x, tip.y));
      ctx.closePath();
      ctx.fillStyle = config.theme.wingMembrane;
      ctx.fill();
      ctx.restore();

      ctx.save();
      ctx.strokeStyle = config.theme.bone;
      ctx.lineWidth = 3.2 * s;
      ctx.lineCap = 'round';
      ctx.shadowColor = config.theme.glow;
      ctx.shadowBlur = 14;
      ctx.beginPath();
      ctx.moveTo(shoulderX, shoulderY);
      ctx.lineTo(elbowX, elbowY);
      ctx.stroke();

      ctx.strokeStyle = config.theme.core;
      ctx.lineWidth = 1.2 * s;
      ctx.stroke();

      tips.forEach((tip, idx) => {
        ctx.beginPath();
        ctx.moveTo(elbowX, elbowY);
        ctx.lineTo(tip.x, tip.y);
        ctx.strokeStyle = config.theme.bone;
        ctx.lineWidth = (2.2 - idx * 0.18) * s;
        ctx.stroke();

        ctx.strokeStyle = config.theme.core;
        ctx.lineWidth = 0.8 * s;
        ctx.stroke();

        if (config.lightningEnabled && idx < tips.length - 1 && Math.random() < 0.08)
          drawLightningBolt(tip.x, tip.y, tips[idx + 1].x, tips[idx + 1].y, 16 * s, 1.4, 0.75);
      });
      ctx.restore();

      if (config.lightningEnabled && Math.random() < 0.03) {
        const randTip = tips[Math.floor(Math.random() * tips.length)];
        drawLightningBolt(shoulderX, shoulderY, randTip.x, randTip.y, 22 * s, 1.6, 0.65);
      }
    }
  }

  function drawDragonHead(head, s) {
    ctx.save();
    ctx.translate(head.x, head.y);
    ctx.rotate(head.angle);

    ctx.shadowColor = config.theme.glow;
    ctx.shadowBlur = 18;
    ctx.strokeStyle = config.theme.bone;
    ctx.fillStyle = config.theme.wingMembrane;
    ctx.lineWidth = 2.4 * s;
    ctx.lineJoin = 'round';

    ctx.beginPath();
    ctx.moveTo(22 * s, 0);
    ctx.lineTo(4 * s, -10 * s);
    ctx.lineTo(-10 * s, -7 * s);
    ctx.lineTo(-6 * s, 0);
    ctx.lineTo(-10 * s, 7 * s);
    ctx.lineTo(4 * s, 10 * s);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();

    ctx.beginPath();
    ctx.moveTo(-2 * s, -7 * s);
    ctx.quadraticCurveTo(-18 * s, -18 * s, -32 * s, -14 * s);
    ctx.moveTo(-2 * s, 7 * s);
    ctx.quadraticCurveTo(-18 * s, 18 * s, -32 * s, 14 * s);
    ctx.strokeStyle = config.theme.bone;
    ctx.lineWidth = 2.2 * s;
    ctx.stroke();

    ctx.fillStyle = config.theme.core;
    ctx.shadowColor = config.theme.core;
    ctx.shadowBlur = 12;
    ctx.beginPath();
    ctx.arc(6 * s, -4.5 * s, 2.2 * s, 0, Math.PI * 2);
    ctx.arc(6 * s, 4.5 * s, 2.2 * s, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();
  }

  let lastTime = performance.now();
  let elapsed = 0;

  function animate(now) {
    const dt = Math.min((now - lastTime) / 1000, 0.05);
    lastTime = now;
    elapsed += dt;

    ctx.fillStyle = 'rgba(2, 5, 13, 0.38)';
    ctx.fillRect(0, 0, width, height);

    ctx.fillStyle = '#94a3b8';
    for (const star of stars) {
      star.y -= star.speed;
      if (star.y < -5) {
        star.y = height + 5;
        star.x = Math.random() * width;
      }
      ctx.globalAlpha = star.alpha;
      ctx.beginPath();
      ctx.arc(star.x, star.y, star.radius, 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.globalAlpha = 1;

    let targetX = pointer.x;
    let targetY = pointer.y;
    if (!config.cursorReactive || !pointer.active || Date.now() - pointer.lastMove > 4500) {
      targetX = width * 0.5 + Math.cos(elapsed * 0.65 * config.speed) * (width * 0.28);
      targetY = height * 0.5 + Math.sin(elapsed * 1.3 * config.speed) * (height * 0.22);
    }

    const head = spine[0];
    const dx = targetX - head.x;
    const dy = targetY - head.y;
    const targetAngle = Math.atan2(dy, dx);
    const dist = Math.hypot(dx, dy);

    const moveSpeed = Math.min(dist * 0.08, 9.5) * config.speed;
    head.x += Math.cos(targetAngle) * moveSpeed;
    head.y += Math.sin(targetAngle) * moveSpeed;
    head.angle = targetAngle;

    const segDist = BASE_SEGMENT_DIST * config.scale;
    for (let i = 1; i < NUM_SEGMENTS; i++) {
      const prev = spine[i - 1];
      const curr = spine[i];
      const sdx = prev.x - curr.x;
      const sdy = prev.y - curr.y;
      const angle = Math.atan2(sdy, sdx);

      const wave = Math.sin(elapsed * 6 * config.speed - i * 0.35) * 0.04;
      curr.angle = angle + wave;
      curr.x = prev.x - Math.cos(curr.angle) * segDist;
      curr.y = prev.y - Math.sin(curr.angle) * segDist;
    }

    const s = config.scale;

    if (Math.random() < 0.65) {
      const emitIdx = Math.floor(Math.random() * 14);
      const seg = spine[emitIdx];
      particles.push({
        x: seg.x + (Math.random() - 0.5) * 14 * s,
        y: seg.y + (Math.random() - 0.5) * 14 * s,
        vx: (Math.random() - 0.5) * 0.8,
        vy: (Math.random() - 0.5) * 0.8,
        radius: (Math.random() * 2 + 0.6) * s,
        life: 1.0,
        decay: 0.018 + Math.random() * 0.015
      });
    }

    drawWingPair(6, 118, 6, 0, elapsed);
    drawWingPair(16, 72, 5, 0.8, elapsed);

    ctx.save();
    ctx.shadowColor = config.theme.glow;
    ctx.shadowBlur = 14;

    for (let i = NUM_SEGMENTS - 1; i >= 1; i--) {
      const seg = spine[i];
      const prev = spine[i - 1];
      const t = i / NUM_SEGMENTS;
      const spineWidth = (1 - t * 0.78) * 5.2 * s;

      ctx.beginPath();
      ctx.moveTo(prev.x, prev.y);
      ctx.lineTo(seg.x, seg.y);
      ctx.strokeStyle = config.theme.bone;
      ctx.lineWidth = spineWidth;
      ctx.lineCap = 'round';
      ctx.stroke();

      ctx.strokeStyle = config.theme.core;
      ctx.lineWidth = spineWidth * 0.4;
      ctx.stroke();

      if (i >= 3 && i <= NUM_SEGMENTS - 2) {
        const ribLen = Math.sin(t * Math.PI) * 16 * s + (1 - t) * 4 * s;
        const perpAngle = seg.angle + Math.PI * 0.5;
        const sweep = -0.35;

        ctx.beginPath();
        ctx.moveTo(
          seg.x + Math.cos(perpAngle + sweep) * ribLen,
          seg.y + Math.sin(perpAngle + sweep) * ribLen
        );
        ctx.lineTo(seg.x, seg.y);
        ctx.lineTo(
          seg.x - Math.cos(perpAngle - sweep) * ribLen,
          seg.y - Math.sin(perpAngle - sweep) * ribLen
        );
        ctx.strokeStyle = config.theme.bone;
        ctx.lineWidth = (1 - t * 0.6) * 2.2 * s;
        ctx.stroke();
      }

      if (config.lightningEnabled && i % 4 === 0 && Math.random() < 0.06) {
        const nextIdx = Math.min(i + 5, NUM_SEGMENTS - 1);
        drawLightningBolt(seg.x, seg.y, spine[nextIdx].x, spine[nextIdx].y, 18 * s, 1.5, 0.75);
      }
    }
    ctx.restore();

    const tailTip = spine[NUM_SEGMENTS - 1];
    ctx.save();
    ctx.translate(tailTip.x, tailTip.y);
    ctx.rotate(tailTip.angle + Math.PI);
    ctx.fillStyle = config.theme.bone;
    ctx.shadowColor = config.theme.glow;
    ctx.shadowBlur = 16;
    ctx.beginPath();
    ctx.moveTo(0, 0);
    ctx.lineTo(14 * s, -9 * s);
    ctx.lineTo(24 * s, 0);
    ctx.lineTo(14 * s, 9 * s);
    ctx.closePath();
    ctx.fill();
    ctx.restore();

    drawDragonHead(head, s);

    for (let i = particles.length - 1; i >= 0; i--) {
      const p = particles[i];
      p.x += p.vx;
      p.y += p.vy;
      p.life -= p.decay;
      if (p.life <= 0) {
        particles.splice(i, 1);
        continue;
      }
      ctx.save();
      ctx.globalAlpha = p.life;
      ctx.fillStyle = config.theme.spark;
      ctx.shadowColor = config.theme.bone;
      ctx.shadowBlur = 8;
      ctx.beginPath();
      ctx.arc(p.x, p.y, p.radius * p.life, 0, Math.PI * 2);
      ctx.fill();
      ctx.restore();
    }

    for (let i = bursts.length - 1; i >= 0; i--) {
      const b = bursts[i];
      b.life -= b.decay;
      if (b.life <= 0) {
        bursts.splice(i, 1);
        continue;
      }
      const endX = b.x + Math.cos(b.angle) * b.length * (1.2 - b.life * 0.2);
      const endY = b.y + Math.sin(b.angle) * b.length * (1.2 - b.life * 0.2);
      drawLightningBolt(b.x, b.y, endX, endY, 28, 2.2, b.life);
    }

    requestAnimationFrame(animate);
  }

  requestAnimationFrame(animate);

  const toggleSettingsBtn = document.getElementById('toggleSettingsBtn');
  const settingsPanel = document.getElementById('settingsPanel');
  const speedSlider = document.getElementById('speedSlider');
  const speedValue = document.getElementById('speedValue');
  const sizeSlider = document.getElementById('sizeSlider');
  const sizeValue = document.getElementById('sizeValue');
  const toggleLightningBtn = document.getElementById('toggleLightningBtn');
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
      if (THEMES[selected]) config.theme = THEMES[selected];
      themeBtns.forEach((b) => b.classList.remove('active'));
      btn.classList.add('active');
    });
  });

  speedSlider.addEventListener('input', (e) => {
    config.speed = parseFloat(e.target.value);
    speedValue.textContent = config.speed.toFixed(1) + 'x';
  });

  sizeSlider.addEventListener('input', (e) => {
    config.scale = parseFloat(e.target.value);
    sizeValue.textContent = config.scale.toFixed(2) + 'x';
  });

  toggleLightningBtn.addEventListener('click', () => {
    config.lightningEnabled = !config.lightningEnabled;
    toggleLightningBtn.classList.toggle('on', config.lightningEnabled);
  });

  window.__pwInteractive = (speed, intensity, cursorReactive) => {
    if (typeof speed === 'number' && !Number.isNaN(speed)) {
      config.speed = Math.max(0.4, Math.min(2.2, speed));
      speedSlider.value = String(config.speed);
      speedValue.textContent = config.speed.toFixed(1) + 'x';
    }
    if (typeof intensity === 'number' && !Number.isNaN(intensity))
      config.intensity = Math.max(0.2, Math.min(2.0, intensity));
    if (typeof cursorReactive === 'boolean')
      config.cursorReactive = cursorReactive;
  };
})();

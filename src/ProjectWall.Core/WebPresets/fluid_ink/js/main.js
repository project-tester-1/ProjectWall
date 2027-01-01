(() => {
  'use strict';

  const c = document.getElementById('c');
  const ctx = c.getContext('2d', { alpha: false });
  const MAX_PARTICLES = 1050;

  let W = 1, H = 1, dpr = 1;
  function resize() {
    dpr = Math.min(1.25, window.devicePixelRatio || 1);
    W = Math.max(1, window.innerWidth);
    H = Math.max(1, window.innerHeight);
    c.width = Math.max(1, Math.floor(W * dpr));
    c.height = Math.max(1, Math.floor(H * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.fillStyle = '#020307';
    ctx.fillRect(0, 0, W, H);
  }
  window.addEventListener('resize', resize);
  resize();

  const PALETTES = [
    { name: 'NEON',   cols: ['#22f0ff', '#fde047', '#fb3b7b', '#ffffff', '#60a5fa'], sparks: ['#ffffff', '#fef08a', '#22f0ff', '#fb3b7b', '#facc15'] },
    { name: 'AURORA', cols: ['#22c55e', '#14b8a6', '#38bdf8', '#c084fc', '#facc15'], sparks: ['#ecfdf5', '#34d399', '#38bdf8', '#c084fc', '#fde047'] },
    { name: 'SOLAR',  cols: ['#f97316', '#facc15', '#fb7185', '#ef4444', '#ffffff'], sparks: ['#fffbeb', '#fde047', '#fb923c', '#f43f5e', '#ffffff'] },
    { name: 'CYBER',  cols: ['#00f5d4', '#00bbf9', '#9b5de5', '#f15bb5', '#fee440'], sparks: ['#f0fdfa', '#00f5d4', '#f15bb5', '#fee440', '#ffffff'] }
  ];
  let palIdx = 0;

  function makeGlowSprite(hex, hotCore) {
    const size = 64;
    const off = document.createElement('canvas');
    off.width = size;
    off.height = size;
    const octx = off.getContext('2d');
    const half = size * 0.5;
    const grad = octx.createRadialGradient(half, half, 0, half, half, half);
    grad.addColorStop(0, hotCore ? '#ffffff' : hex);
    grad.addColorStop(0.22, hex);
    grad.addColorStop(0.55, hex + '4d');
    grad.addColorStop(1, hex + '00');
    octx.fillStyle = grad;
    octx.fillRect(0, 0, size, size);
    return off;
  }

  let inkSprites = [];
  let sparkSprites = [];
  function rebuildSprites() {
    const pal = PALETTES[palIdx];
    inkSprites = pal.cols.map(col => makeGlowSprite(col, false));
    sparkSprites = pal.sparks.map(col => makeGlowSprite(col, true));
  }
  rebuildSprites();

  const particles = [];
  let hasCursor = false;
  let mx = 0, my = 0, pmx = 0, pmy = 0;
  let svx = 0, svy = 0;
  let rafId = null;
  let lastTime = 0;
  let simTime = 0;
  let idleFrames = 0;

  // --- Bundled Firework Audio (audio/firework.mp3) + Offline WebAudio Fallback ---
  let sfxEnabled = true;
  let audioCtx = null;
  let masterGain = null;
  let noiseBuf = null;
  let lastTrailSfxAt = 0;
  let lastMoveAt = 0;

  let trailAudio = null;
  let trailTargetVol = 0;
  const burstPool = [];
  let burstPoolIdx = 0;
  const ROCKET_CUES = [0.0, 2.4, 5.8, 10.2, 15.1, 19.0];

  function initMp3Audio() {
    if (trailAudio) return;
    try {
      trailAudio = new Audio('audio/firework.mp3');
      trailAudio.loop = true;
      trailAudio.preload = 'auto';
      trailAudio.volume = 0;
      for (let i = 0; i < 4; i++) {
        const el = new Audio('audio/firework.mp3');
        el.preload = 'auto';
        burstPool.push({ el, timer: null, fadeTimer: null });
      }
    } catch {
      trailAudio = null;
    }
  }

  function ensureAudio() {
    if (!sfxEnabled) return false;
    initMp3Audio();
    try {
      if (!audioCtx) {
        const AC = window.AudioContext || window.webkitAudioContext;
        if (!AC) return false;
        audioCtx = new AC();

        const comp = audioCtx.createDynamicsCompressor();
        comp.threshold.value = -12;
        comp.knee.value = 12;
        comp.ratio.value = 10;
        comp.attack.value = 0.002;
        comp.release.value = 0.14;

        masterGain = audioCtx.createGain();
        masterGain.gain.value = 0.42;
        masterGain.connect(comp);
        comp.connect(audioCtx.destination);

        const len = Math.max(1, audioCtx.sampleRate);
        noiseBuf = audioCtx.createBuffer(1, len, audioCtx.sampleRate);
        const ch = noiseBuf.getChannelData(0);
        for (let i = 0; i < len; i++) ch[i] = Math.random() * 2 - 1;
      }
      if (audioCtx.state === 'suspended') audioCtx.resume().catch(() => {});
      return audioCtx.state === 'running';
    } catch {
      return false;
    }
  }

  function stopAllAudio() {
    trailTargetVol = 0;
    if (trailAudio) {
      try {
        trailAudio.volume = 0;
        trailAudio.pause();
      } catch {}
    }
    for (const slot of burstPool) {
      if (slot.timer) clearTimeout(slot.timer);
      if (slot.fadeTimer) clearInterval(slot.fadeTimer);
      try {
        slot.el.pause();
      } catch {}
    }
  }

  function connectPanned(node, panVal) {
    if (typeof audioCtx.createStereoPanner === 'function') {
      const pan = audioCtx.createStereoPanner();
      pan.pan.value = Math.max(-0.85, Math.min(0.85, panVal));
      node.connect(pan);
      pan.connect(masterGain);
    } else {
      node.connect(masterGain);
    }
  }

  function triggerCrackPop(when, freq, q, gainAmt, dur, panVal) {
    if (!noiseBuf) return;
    const src = audioCtx.createBufferSource();
    src.buffer = noiseBuf;
    const maxOff = Math.max(0, noiseBuf.duration - dur - 0.01);
    const offset = Math.random() * maxOff;

    const bp = audioCtx.createBiquadFilter();
    bp.type = 'bandpass';
    bp.frequency.setValueAtTime(freq, when);
    bp.Q.setValueAtTime(q, when);

    const g = audioCtx.createGain();
    g.gain.setValueAtTime(0.0005, when);
    g.gain.linearRampToValueAtTime(gainAmt, when + 0.0025);
    g.gain.exponentialRampToValueAtTime(0.0008, when + dur);

    src.connect(bp);
    bp.connect(g);
    connectPanned(g, panVal);
    src.start(when, offset, dur + 0.01);
    src.stop(when + dur + 0.015);
  }

  function playRocketFirecracker(normX) {
    if (!sfxEnabled) return;
    initMp3Audio();

    if (burstPool.length > 0) {
      const slot = burstPool[burstPoolIdx++ % burstPool.length];
      if (slot.timer) clearTimeout(slot.timer);
      if (slot.fadeTimer) clearInterval(slot.fadeTimer);
      try {
        slot.el.pause();
        slot.el.currentTime = ROCKET_CUES[(Math.random() * ROCKET_CUES.length) | 0];
        slot.el.volume = 0.85;
        const p = slot.el.play();
        if (p && typeof p.catch === 'function') p.catch(() => {});
        slot.timer = setTimeout(() => {
          slot.fadeTimer = setInterval(() => {
            if (!sfxEnabled || slot.el.volume <= 0.06) {
              clearInterval(slot.fadeTimer);
              slot.fadeTimer = null;
              try {
                slot.el.volume = 0;
                slot.el.pause();
              } catch {}
            } else {
              slot.el.volume = Math.max(0, slot.el.volume - 0.08);
            }
          }, 45);
        }, 2100);
        return;
      } catch {}
    }

    ensureAudio();
    if (!audioCtx) return;

    const trigger = () => {
      if (audioCtx.state !== 'running') return;
      const now = audioCtx.currentTime;
      const pan = (normX - 0.5) * 1.4;
      const launchDur = 0.19;

      const thrustSrc = audioCtx.createBufferSource();
      thrustSrc.buffer = noiseBuf;
      const bp = audioCtx.createBiquadFilter();
      bp.type = 'bandpass';
      bp.Q.setValueAtTime(2.6, now);
      bp.frequency.setValueAtTime(680, now);
      bp.frequency.exponentialRampToValueAtTime(2750, now + launchDur);

      const tg = audioCtx.createGain();
      tg.gain.setValueAtTime(0.002, now);
      tg.gain.linearRampToValueAtTime(0.22, now + 0.03);
      tg.gain.exponentialRampToValueAtTime(0.04, now + launchDur);

      thrustSrc.connect(bp);
      bp.connect(tg);
      connectPanned(tg, pan);
      thrustSrc.start(now, Math.random() * 0.4, launchDur + 0.02);
      thrustSrc.stop(now + launchDur + 0.025);

      const apex = now + launchDur;
      triggerCrackPop(apex, 2200 + Math.random() * 1000, 0.9, 0.46, 0.065, pan);
    };

    if (audioCtx.state === 'running') trigger();
    else audioCtx.resume().catch(() => {}).then(trigger);
  }

  function playSparkleTick(normX, dist) {
    if (!sfxEnabled) return;
    initMp3Audio();
    lastMoveAt = performance.now();
    const speedNorm = Math.min(1, dist / 38);
    trailTargetVol = Math.max(trailTargetVol, 0.12 + speedNorm * 0.44);
    if (trailAudio && trailAudio.paused) {
      try {
        if (trailAudio.currentTime < 0.05) {
          trailAudio.currentTime = ROCKET_CUES[(Math.random() * ROCKET_CUES.length) | 0];
        }
        const p = trailAudio.play();
        if (p && typeof p.catch === 'function') p.catch(() => {});
      } catch {}
    }

    const nowMs = performance.now();
    const cooldown = 135 - speedNorm * 70;
    if (nowMs - lastTrailSfxAt < cooldown) return;
    if (!ensureAudio()) return;

    lastTrailSfxAt = nowMs;
    const now = audioCtx.currentTime;
    const pan = (normX - 0.5) * 1.3;
    triggerCrackPop(
      now,
      2800 + Math.random() * 4200,
      2.4 + Math.random() * 1.5,
      (0.025 + speedNorm * 0.05) * (0.8 + Math.random() * 0.4),
      0.013 + Math.random() * 0.016,
      pan
    );
  }

  function addParticle(x, y, vx, vy, size, decay, drag, isSpark, colIdx) {
    if (particles.length >= MAX_PARTICLES) {
      const dropIdx = (Math.random() * 64) | 0;
      if (dropIdx < particles.length) {
        particles[dropIdx] = particles[particles.length - 1];
        particles.pop();
      }
    }
    const pal = PALETTES[palIdx];
    const idx = colIdx !== undefined ? colIdx % pal.cols.length : ((Math.random() * pal.cols.length) | 0);
    const pool = isSpark ? sparkSprites : inkSprites;
    particles.push({
      x, y, px: x, py: y, vx, vy, size,
      life: 1, decay, drag, isSpark,
      hex: isSpark ? pal.sparks[idx] : pal.cols[idx],
      sprite: pool[idx]
    });
  }

  function spawnInkTrail(x, y, vx, vy, count) {
    const pal = PALETTES[palIdx];
    const baseAngle = Math.atan2(vy, vx);
    const speedMag = Math.hypot(vx, vy);

    // Sweeping feathered filaments fanning outward perpendicular + forward (matching glowing streak plumes)
    for (let i = 0; i < count; i++) {
      const spread = (Math.random() - 0.5) * 1.45;
      const ang = baseAngle + spread;
      const spd = 0.6 + Math.random() * (1.8 + Math.min(3.4, speedMag * 0.35));
      const spark = Math.random() < 0.30;
      const colIdx = (i + ((simTime * 3) | 0)) % pal.cols.length;
      addParticle(
        x + (Math.random() - 0.5) * 6,
        y + (Math.random() - 0.5) * 6,
        vx * 0.28 + Math.cos(ang) * spd,
        vy * 0.28 + Math.sin(ang) * spd,
        spark ? 3.5 + Math.random() * 4.5 : 7 + Math.random() * 11,
        spark ? 0.015 + Math.random() * 0.012 : 0.008 + Math.random() * 0.005,
        spark ? 0.955 : 0.982,
        spark,
        colIdx
      );
    }

    // Bright white-hot ribbon core dot along exact cursor track
    addParticle(
      x, y,
      vx * 0.16, vy * 0.16,
      10 + Math.min(10, speedMag * 0.4),
      0.013,
      0.965,
      true,
      3
    );
  }

  function spawnFirecrackerBurst(x, y) {
    const pal = PALETTES[palIdx];
    for (let i = 0; i < 64; i++) {
      const ang = (i / 64) * Math.PI * 2 + (Math.random() - 0.5) * 0.18;
      const spd = 2.0 + Math.pow(Math.random(), 0.72) * 6.8;
      addParticle(
        x, y,
        Math.cos(ang) * spd, Math.sin(ang) * spd,
        4.2 + Math.random() * 6.8,
        0.012 + Math.random() * 0.012,
        0.952,
        true,
        i % pal.sparks.length
      );
    }
    for (let i = 0; i < 32; i++) {
      const ang = Math.random() * Math.PI * 2;
      const spd = 0.8 + Math.random() * 3.4;
      addParticle(
        x, y,
        Math.cos(ang) * spd, Math.sin(ang) * spd,
        9 + Math.random() * 12,
        0.0072 + Math.random() * 0.0045,
        0.982,
        false,
        i % pal.cols.length
      );
    }
  }

  function disturbNearbyInk(x, y, vx, vy) {
    const rSq = 125 * 125;
    for (let i = 0; i < particles.length; i++) {
      const p = particles[i];
      const dx = p.x - x, dy = p.y - y;
      const d2 = dx * dx + dy * dy;
      if (d2 < rSq && d2 > 1) {
        const falloff = 1 - Math.sqrt(d2) / 125;
        p.vx += vx * 0.048 * falloff;
        p.vy += vy * 0.048 * falloff;
      }
    }
  }

  function ensureLoop() {
    idleFrames = 0;
    if (rafId !== null) return;
    lastTime = performance.now();
    rafId = requestAnimationFrame(loop);
  }

  window.addEventListener('mousemove', e => {
    const nx = e.clientX, ny = e.clientY;
    if (!hasCursor) {
      hasCursor = true;
      mx = pmx = nx; my = pmy = ny;
      spawnInkTrail(mx, my, 0, 0, 5);
      ensureAudio();
      ensureLoop();
      return;
    }

    const dx = nx - mx, dy = ny - my;
    const dist = Math.hypot(dx, dy);
    if (dist < 0.5) return;

    svx = svx * 0.55 + dx * 0.45;
    svy = svy * 0.55 + dy * 0.45;

    const steps = Math.min(22, Math.max(1, Math.ceil(dist / 7)));
    for (let s = 1; s <= steps; s++) {
      const t = s / steps;
      spawnInkTrail(mx + dx * t, my + dy * t, svx * 0.28, svy * 0.28, s === steps ? 3 : 1);
    }

    disturbNearbyInk(nx, ny, svx, svy);
    if (dist >= 4) playSparkleTick(nx / W, dist);

    pmx = mx; pmy = my; mx = nx; my = ny;
    ensureLoop();
  });

  window.addEventListener('mousedown', e => {
    if (e.target.closest('.hud-corner')) return;
    hasCursor = true;
    mx = pmx = e.clientX;
    my = pmy = e.clientY;
    svx = 0; svy = 0;
    spawnFirecrackerBurst(mx, my);
    playRocketFirecracker(mx / W);
    ensureLoop();
  });

  const hudDrawer = document.getElementById('hudDrawer');
  document.getElementById('hudToggle').onclick = () => hudDrawer.classList.toggle('open');
  document.getElementById('palBtn').onclick = () => {
    palIdx = (palIdx + 1) % PALETTES.length;
    document.getElementById('palBtn').textContent = 'PALETTE: ' + PALETTES[palIdx].name;
    rebuildSprites();
  };
  document.getElementById('sfxBtn').onclick = () => {
    sfxEnabled = !sfxEnabled;
    document.getElementById('sfxBtn').textContent = sfxEnabled ? 'SFX: ON' : 'SFX: OFF';
    if (!sfxEnabled) stopAllAudio();
    else playRocketFirecracker(0.5);
  };
  document.getElementById('clrBtn').onclick = () => {
    particles.length = 0;
    ctx.globalCompositeOperation = 'source-over';
    ctx.globalAlpha = 1;
    ctx.fillStyle = '#020307';
    ctx.fillRect(0, 0, W, H);
  };

  document.addEventListener('visibilitychange', () => {
    if (document.hidden) stopAllAudio();
  });

  function loop(now) {
    const dt = Math.min(0.05, Math.max(0.001, (now - lastTime) / 1000));
    lastTime = now;
    const step = dt * 60;
    simTime += dt;

    // Smoothly fade continuous cursor firework audio when cursor is still
    if (trailAudio && !trailAudio.paused) {
      if (!sfxEnabled || now - lastMoveAt > 360) {
        trailTargetVol = 0;
      }
      const nextVol = trailAudio.volume + (trailTargetVol - trailAudio.volume) * Math.min(1, dt * 8);
      trailAudio.volume = Math.max(0, Math.min(1, nextVol));
      if (trailTargetVol === 0 && trailAudio.volume < 0.015) {
        trailAudio.volume = 0;
        trailAudio.pause();
      }
    }

    ctx.globalCompositeOperation = 'source-over';
    ctx.globalAlpha = 1;
    const fadeAlpha = 1 - Math.pow(0.918, step);
    ctx.fillStyle = `rgba(2, 3, 7, ${fadeAlpha.toFixed(4)})`;
    ctx.fillRect(0, 0, W, H);

    ctx.globalCompositeOperation = 'lighter';

    // Feathered glowing ribbon streaks & hot white cores
    for (let i = particles.length - 1; i >= 0; i--) {
      const p = particles[i];
      p.px = p.x;
      p.py = p.y;

      const curlA = Math.sin(p.x * 0.0065 + simTime * 0.9) + Math.cos(p.y * 0.0065 - simTime * 0.8);
      const curlB = Math.sin((p.x + p.y) * 0.004 - simTime * 0.5);
      const ang = curlA * 1.9 + curlB * 1.1;
      const force = p.isSpark ? 0.045 : 0.085;

      p.vx += Math.cos(ang) * force * step;
      p.vy += (Math.sin(ang) * force + (p.isSpark ? 0.035 : 0)) * step;

      const damp = Math.pow(p.drag, step);
      p.vx *= damp;
      p.vy *= damp;
      p.x += p.vx * step;
      p.y += p.vy * step;
      p.life -= p.decay * step;

      if (p.life <= 0) {
        particles[i] = particles[particles.length - 1];
        particles.pop();
        continue;
      }

      const radius = p.size * (0.35 + p.life * 0.85);
      const diam = radius * 2;
      const speed = Math.hypot(p.vx, p.vy);

      // Luminous directional feathered streak tail
      if (speed > 0.75) {
        const stretch = Math.min(3.4, 1.2 + speed * 0.24);
        ctx.globalAlpha = p.isSpark ? Math.min(1, p.life * 0.95) : p.life * 0.68;
        ctx.save();
        ctx.translate(p.x, p.y);
        ctx.rotate(Math.atan2(p.vy, p.vx));
        ctx.drawImage(p.sprite, -radius * stretch, -radius * 0.75, diam * stretch, diam * 0.75);
        ctx.restore();

        // Crisp inner needle streak
        ctx.globalAlpha = p.life * (p.isSpark ? 0.82 : 0.42);
        ctx.strokeStyle = p.isSpark ? '#ffffff' : p.hex;
        ctx.lineWidth = Math.max(0.8, radius * 0.24);
        ctx.lineCap = 'round';
        ctx.beginPath();
        ctx.moveTo(p.px - p.vx * 1.4, p.py - p.vy * 1.4);
        ctx.lineTo(p.x, p.y);
        ctx.stroke();
      } else {
        ctx.globalAlpha = p.isSpark ? Math.min(1, p.life * 0.95) : p.life * 0.72;
        ctx.drawImage(p.sprite, p.x - radius, p.y - radius, diam, diam);
      }
    }

    ctx.globalCompositeOperation = 'source-over';
    ctx.globalAlpha = 1;

    if (particles.length === 0) {
      idleFrames++;
      if (idleFrames >= 55) {
        stopAllAudio();
        ctx.fillStyle = '#020307';
        ctx.fillRect(0, 0, W, H);
        rafId = null;
        return;
      }
    } else {
      idleFrames = 0;
    }

    rafId = requestAnimationFrame(loop);
  }
})();

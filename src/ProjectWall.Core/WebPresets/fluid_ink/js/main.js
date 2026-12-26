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

  // --- WebAudio Firecracker & Sparkle Crackle SFX ---
  let audioCtx = null, noiseBuf = null, sfxEnabled = true, lastTrailSfxAt = 0;

  function ensureAudio() {
    if (!sfxEnabled) return null;
    try {
      if (!audioCtx) {
        const AC = window.AudioContext || window.webkitAudioContext;
        if (!AC) return null;
        audioCtx = new AC();
        const len = Math.max(1, (audioCtx.sampleRate * 0.08) | 0);
        noiseBuf = audioCtx.createBuffer(1, len, audioCtx.sampleRate);
        const ch = noiseBuf.getChannelData(0);
        for (let i = 0; i < len; i++) {
          ch[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / len, 1.6);
        }
      }
      if (audioCtx.state === 'suspended') audioCtx.resume().catch(() => {});
      return audioCtx;
    } catch { return null; }
  }

  function triggerCrackPop(ac, when, freq, q, gainAmt, dur, panVal) {
    if (!noiseBuf) return;
    const src = ac.createBufferSource();
    src.buffer = noiseBuf;
    const bp = ac.createBiquadFilter();
    bp.type = 'bandpass';
    bp.frequency.setValueAtTime(freq, when);
    bp.Q.setValueAtTime(q, when);

    const g = ac.createGain();
    g.gain.setValueAtTime(0.0001, when);
    g.gain.linearRampToValueAtTime(gainAmt, when + 0.002);
    g.gain.exponentialRampToValueAtTime(0.0005, when + dur);

    src.connect(bp);
    if (typeof ac.createStereoPanner === 'function') {
      const pan = ac.createStereoPanner();
      pan.pan.setValueAtTime(Math.max(-0.85, Math.min(0.85, panVal)), when);
      bp.connect(pan);
      pan.connect(g);
    } else {
      bp.connect(g);
    }
    g.connect(ac.destination);
    src.start(when);
    src.stop(when + dur + 0.01);
  }

  function playCrackerBurst(normX) {
    const ac = ensureAudio();
    if (!ac) return;
    try {
      const now = ac.currentTime;
      const pan = (normX - 0.5) * 1.4;

      // Crisp launch pop thump
      const thump = ac.createOscillator(), tg = ac.createGain();
      thump.type = 'triangle';
      thump.frequency.setValueAtTime(195, now);
      thump.frequency.exponentialRampToValueAtTime(52, now + 0.075);
      tg.gain.setValueAtTime(0.11, now);
      tg.gain.exponentialRampToValueAtTime(0.0008, now + 0.085);
      thump.connect(tg); tg.connect(ac.destination);
      thump.start(now); thump.stop(now + 0.09);

      // Multi-pop firecracker crackle cascade
      const pops = 11;
      for (let i = 0; i < pops; i++) {
        const delay = i * 0.018 + Math.random() * 0.045;
        const freq = 1900 + Math.random() * 4400;
        const gainAmt = (0.095 - i * 0.005) * (0.65 + Math.random() * 0.55);
        triggerCrackPop(ac, now + delay, freq, 2.8 + Math.random() * 3.5, Math.max(0.025, gainAmt), 0.032 + Math.random() * 0.028, pan + (Math.random() - 0.5) * 0.5);
      }
    } catch {}
  }

  function playSparkleTick(normX, speed) {
    const nowMs = performance.now();
    if (nowMs - lastTrailSfxAt < 58 || speed < 10) return;
    lastTrailSfxAt = nowMs;
    const ac = ensureAudio();
    if (!ac || ac.state !== 'running') return;
    try {
      const now = ac.currentTime;
      const pan = (normX - 0.5) * 1.2;
      const freq = 2600 + Math.random() * 3800;
      const amp = Math.min(0.045, 0.014 + speed * 0.00055);
      triggerCrackPop(ac, now, freq, 4.2, amp, 0.024, pan);
    } catch {}
  }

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
    playSparkleTick(mx / Math.max(1, W), Math.hypot(vx, vy));
  });
  window.addEventListener('mousedown', e => {
    if (e.target.closest('.hud')) return;
    spawn(e.clientX, e.clientY, 0, 0, 48);
    playCrackerBurst(e.clientX / Math.max(1, W));
  });

  document.getElementById('palBtn').onclick = () => {
    palIdx = (palIdx + 1) % PALETTES.length;
    document.getElementById('palBtn').textContent = 'PALETTE: ' + PALETTES[palIdx].name;
  };
  document.getElementById('sfxBtn').onclick = () => {
    sfxEnabled = !sfxEnabled;
    document.getElementById('sfxBtn').textContent = sfxEnabled ? 'SFX: ON' : 'SFX: OFF';
    if (sfxEnabled) playCrackerBurst(0.5);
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

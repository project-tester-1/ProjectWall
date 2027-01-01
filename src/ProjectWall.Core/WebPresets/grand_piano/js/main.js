(() => {
  'use strict';
  const auraCanvas = document.getElementById('aura-canvas');
  const actx = auraCanvas.getContext('2d');
  let W = 1, H = 1;

  function resizeAura() {
    W = auraCanvas.width = Math.max(1, window.innerWidth);
    H = auraCanvas.height = Math.max(1, window.innerHeight);
  }
  window.addEventListener('resize', resizeAura);
  resizeAura();

  const NOTE_NAMES = ['C', 'C#', 'D', 'D#', 'E', 'F', 'F#', 'G', 'G#', 'A', 'A#', 'B'];
  const KEYBIND_MAP = {
    z:0, s:1, x:2, d:3, c:4, v:5, g:6, b:7, h:8, n:9, j:10, m:11,
    q:12, '2':13, w:14, '3':15, e:16, r:17, '5':18, t:19, '6':20, y:21, '7':22, u:23,
    i:24, '9':25, o:26, '0':27, p:28, '[':29
  };
  const REVERSE_BIND = {};
  for (const [k, v] of Object.entries(KEYBIND_MAP)) {
    if (!REVERSE_BIND[v]) REVERSE_BIND[v] = k.toUpperCase();
  }

  const TONES = [
    {
      id: 'GRAND',
      label: 'CONCERT GRAND',
      cutoffMul: 9,
      decayMul: 1.0,
      partials: [
        { mul: 1, type: 'triangle', gain: 0.68, detune: -1.8 },
        { mul: 1, type: 'sine',     gain: 0.52, detune: 1.8 },
        { mul: 2, type: 'sine',     gain: 0.24, detune: 0 },
        { mul: 3, type: 'sine',     gain: 0.11, detune: 2.5 }
      ]
    },
    {
      id: 'UPRIGHT',
      label: 'WARM UPRIGHT',
      cutoffMul: 5.5,
      decayMul: 0.85,
      partials: [
        { mul: 1, type: 'triangle', gain: 0.72, detune: -2.4 },
        { mul: 1, type: 'triangle', gain: 0.45, detune: 2.6 },
        { mul: 2, type: 'triangle', gain: 0.28, detune: 1.0 },
        { mul: 4, type: 'sine',     gain: 0.08, detune: 0 }
      ]
    },
    {
      id: 'RHODES',
      label: 'E-PIANO RHODES',
      cutoffMul: 7,
      decayMul: 1.15,
      partials: [
        { mul: 1, type: 'sine',     gain: 0.82, detune: -1.2 },
        { mul: 1, type: 'sine',     gain: 0.48, detune: 1.2 },
        { mul: 2, type: 'sine',     gain: 0.18, detune: 0 },
        { mul: 7, type: 'sine',     gain: 0.05, detune: 0 }
      ]
    }
  ];

  let baseMidi = 48;
  let sustainOn = true, muted = false, showLabels = true, mouseDown = false;
  let toneIdx = 0, masterVol = 0.75;
  let metroTimer = null, metroBpm = 110;
  let audioCtx = null, masterGain = null, delayNode = null;
  let activeVoices = new Map(), keyEls = new Map(), sparks = [];
  let auraRunning = false;

  function syncLcdFlags() {
    document.getElementById('lcdTone').textContent = TONES[toneIdx].label;
    document.getElementById('toneLabel').textContent = TONES[toneIdx].id;
    document.getElementById('lcdFlags').textContent = `${sustainOn ? 'SUS' : 'DRY'} • ${metroTimer ? metroBpm + ' BPM' : 'FREE'}`;
  }

  function ensureAudio() {
    if (muted) return null;
    if (!audioCtx) {
      try {
        const AC = window.AudioContext || window.webkitAudioContext;
        if (!AC) return null;
        audioCtx = new AC();
        masterGain = audioCtx.createGain();
        masterGain.gain.value = masterVol;
        const comp = audioCtx.createDynamicsCompressor();
        comp.threshold.value = -14;
        comp.ratio.value = 5;
        delayNode = audioCtx.createDelay(0.5);
        delayNode.delayTime.value = 0.14;
        const fb = audioCtx.createGain();
        fb.gain.value = 0.18;
        const wet = audioCtx.createGain();
        wet.gain.value = 0.22;
        masterGain.connect(comp);
        masterGain.connect(delayNode);
        delayNode.connect(fb);
        fb.connect(delayNode);
        delayNode.connect(wet);
        wet.connect(comp);
        comp.connect(audioCtx.destination);
      } catch { return null; }
    }
    if (audioCtx.state === 'suspended') audioCtx.resume().catch(() => {});
    return audioCtx;
  }

  function midiFreq(m) { return 440 * Math.pow(2, (m - 69) / 12); }
  function midiName(m) { return NOTE_NAMES[m % 12] + (Math.floor(m / 12) - 1); }

  function spawnKeyAura(el, isBlack) {
    const r = el.getBoundingClientRect();
    const x = r.left + r.width * 0.5, y = r.top;
    const col = isBlack ? '#38bdf8' : '#facc15';
    for (let i = 0; i < 10; i++) {
      sparks.push({
        x: x + (Math.random() - 0.5) * 18, y,
        vx: (Math.random() - 0.5) * 0.9, vy: -1.4 - Math.random() * 2.2,
        life: 1, col, sz: 2 + Math.random() * 3
      });
    }
    if (!auraRunning) {
      auraRunning = true;
      requestAnimationFrame(auraLoop);
    }
  }

  function stopVoice(offset, immediate) {
    const v = activeVoices.get(offset);
    if (!v || !audioCtx) return;
    try {
      const now = audioCtx.currentTime;
      v.env.gain.cancelScheduledValues(now);
      v.env.gain.setValueAtTime(Math.max(0.0005, v.env.gain.value), now);
      v.env.gain.exponentialRampToValueAtTime(0.0001, now + (immediate ? 0.04 : (sustainOn ? 1.2 : 0.14)));
      const stopT = now + (immediate ? 0.05 : (sustainOn ? 1.25 : 0.16));
      v.oscs.forEach(o => { try { o.stop(stopT); } catch {} });
    } catch {}
    activeVoices.delete(offset);
  }

  function noteOn(semitoneOffset) {
    const midi = baseMidi + semitoneOffset;
    const el = keyEls.get(semitoneOffset);
    if (el) {
      el.classList.add('down');
      spawnKeyAura(el, NOTE_NAMES[midi % 12].includes('#'));
    }
    document.getElementById('lastNoteText').textContent = midiName(midi);

    const ctx = ensureAudio();
    if (!ctx || !masterGain) return;
    stopVoice(semitoneOffset, true);
    try {
      const tone = TONES[toneIdx];
      const now = ctx.currentTime, f = midiFreq(midi);
      const env = ctx.createGain(), filt = ctx.createBiquadFilter();
      filt.type = 'lowpass';
      filt.frequency.setValueAtTime(Math.min(11500, f * tone.cutoffMul), now);
      filt.frequency.exponentialRampToValueAtTime(Math.max(380, f * 2.0), now + 1.8 * tone.decayMul);

      env.gain.setValueAtTime(0.001, now);
      env.gain.linearRampToValueAtTime(0.28, now + 0.008);
      env.gain.exponentialRampToValueAtTime(0.09, now + 0.35 * tone.decayMul);
      env.gain.exponentialRampToValueAtTime(0.001, now + (sustainOn ? 3.2 : 1.4) * tone.decayMul);

      const oscs = tone.partials.map(p => {
        const o = ctx.createOscillator(), g = ctx.createGain();
        o.type = p.type; o.frequency.setValueAtTime(f * p.mul, now); o.detune.value = p.detune;
        g.gain.value = p.gain;
        o.connect(g); g.connect(filt); o.start(now);
        return o;
      });

      const buf = ctx.createBuffer(1, (ctx.sampleRate * 0.024) | 0, ctx.sampleRate);
      const ch = buf.getChannelData(0);
      for (let i = 0; i < ch.length; i++) ch[i] = (Math.random() * 2 - 1) * (1 - i / ch.length);
      const nSrc = ctx.createBufferSource(), nGain = ctx.createGain();
      nSrc.buffer = buf; nGain.gain.setValueAtTime(tone.id === 'RHODES' ? 0.04 : 0.09, now);
      nSrc.connect(nGain); nGain.connect(filt); nSrc.start(now);

      filt.connect(env); env.connect(masterGain);
      const stopAt = now + (sustainOn ? 3.4 : 1.6) * tone.decayMul;
      oscs.forEach(o => o.stop(stopAt));
      activeVoices.set(semitoneOffset, { oscs, env, stopAt });
    } catch {}
  }

  function noteOff(semitoneOffset) {
    const el = keyEls.get(semitoneOffset);
    if (el) el.classList.remove('down');
    if (!sustainOn) stopVoice(semitoneOffset, false);
  }

  const keyboard = document.getElementById('keyboard');
  function attachKeyEvents(el, offset) {
    el.addEventListener('mousedown', e => { e.preventDefault(); mouseDown = true; noteOn(offset); });
    el.addEventListener('mouseenter', () => { if (mouseDown) noteOn(offset); });
    el.addEventListener('mouseleave', () => { if (mouseDown) noteOff(offset); });
    el.addEventListener('mouseup', () => noteOff(offset));
  }

  function buildKeyboard() {
    keyboard.innerHTML = ''; keyEls.clear();
    const total = 30;
    let whiteIdx = 0;
    const whiteW = Math.min(44, Math.max(25, Math.floor((window.innerWidth * 0.84) / 18)));
    keyboard.style.height = Math.round(whiteW * 4.75) + 'px';
    const blackPos = [];
    for (let i = 0; i < total; i++) {
      const midi = baseMidi + i, name = NOTE_NAMES[midi % 12], isBlack = name.includes('#');
      if (!isBlack) {
        const k = document.createElement('div');
        k.className = 'white-key'; k.style.width = whiteW + 'px'; k.style.height = Math.round(whiteW * 4.6) + 'px';
        k.innerHTML = `<span class="k-label">${midiName(midi)}<br>${REVERSE_BIND[i] || ''}</span>`;
        attachKeyEvents(k, i);
        keyboard.appendChild(k);
        keyEls.set(i, k);
        whiteIdx++;
      } else {
        blackPos.push({ idx: i, left: whiteIdx * (whiteW + 2) - Math.round(whiteW * 0.30), midi });
      }
    }
    for (const bp of blackPos) {
      const k = document.createElement('div');
      k.className = 'black-key';
      k.style.width = Math.round(whiteW * 0.62) + 'px';
      k.style.height = Math.round(whiteW * 2.95) + 'px';
      k.style.left = (bp.left + 2) + 'px';
      k.innerHTML = `<span class="k-label">${REVERSE_BIND[bp.idx] || ''}</span>`;
      attachKeyEvents(k, bp.idx);
      keyboard.appendChild(k);
      keyEls.set(bp.idx, k);
    }
    document.getElementById('rangeText').textContent = `${midiName(baseMidi)} – ${midiName(baseMidi + total - 1)}`;
  }

  window.addEventListener('mouseup', () => {
    mouseDown = false;
    keyEls.forEach((_, idx) => noteOff(idx));
  });
  window.addEventListener('resize', buildKeyboard);
  buildKeyboard();

  const heldKeys = new Set();
  window.addEventListener('keydown', e => {
    const k = e.key.toLowerCase();
    if (k === ' ') {
      e.preventDefault();
      document.getElementById('sustainBtn').click();
      return;
    }
    if (KEYBIND_MAP[k] !== undefined && !heldKeys.has(k)) {
      heldKeys.add(k); noteOn(KEYBIND_MAP[k]);
    }
  });
  window.addEventListener('keyup', e => {
    const k = e.key.toLowerCase();
    if (KEYBIND_MAP[k] !== undefined) { heldKeys.delete(k); noteOff(KEYBIND_MAP[k]); }
  });

  const DEMO_SEQ = [
    [0,4,7,12, 7,4,0,4, 2,5,9,14, 9,5,2,5, 4,7,11,16, 11,7,4,7, 0,4,7,12, 16,12,7,4],
    [12,16,19, 14,17,21, 16,19,23, 17,21,24, 19,23,26, 21,24,28, 19,16,12, 7,11,14]
  ];
  let demoIdx = 0, demoTimer = null, demoStep = 0;
  function stopDemo() {
    if (demoTimer) { clearInterval(demoTimer); demoTimer = null; }
    document.getElementById('demoBtn').classList.remove('active');
  }
  document.getElementById('demoBtn').onclick = () => {
    if (demoTimer) { stopDemo(); return; }
    demoIdx = (demoIdx + 1) % DEMO_SEQ.length;
    demoStep = 0;
    document.getElementById('demoBtn').classList.add('active');
    const seq = DEMO_SEQ[demoIdx];
    demoTimer = setInterval(() => {
      const note = seq[demoStep % seq.length];
      noteOn(note);
      setTimeout(() => noteOff(note), 210);
      demoStep++;
    }, 240);
  };

  function metroTick() {
    const ctx = ensureAudio();
    const led = document.getElementById('metroLed');
    led.classList.add('pulse');
    setTimeout(() => led.classList.remove('pulse'), 90);
    if (!ctx || !masterGain) return;
    try {
      const now = ctx.currentTime;
      const o = ctx.createOscillator(), g = ctx.createGain();
      o.type = 'triangle'; o.frequency.setValueAtTime(980, now);
      o.frequency.exponentialRampToValueAtTime(420, now + 0.03);
      g.gain.setValueAtTime(0.12, now);
      g.gain.exponentialRampToValueAtTime(0.001, now + 0.035);
      o.connect(g); g.connect(masterGain);
      o.start(now); o.stop(now + 0.04);
    } catch {}
  }

  document.getElementById('metroBtn').onclick = () => {
    if (metroTimer) {
      clearInterval(metroTimer);
      metroTimer = null;
      document.getElementById('metroBtn').classList.remove('active');
      document.getElementById('metroLabel').textContent = 'METRO';
    } else {
      document.getElementById('metroBtn').classList.add('active');
      document.getElementById('metroLabel').textContent = `${metroBpm}`;
      metroTick();
      metroTimer = setInterval(metroTick, Math.round(60000 / metroBpm));
    }
    syncLcdFlags();
  };

  document.getElementById('toneBtn').onclick = () => {
    toneIdx = (toneIdx + 1) % TONES.length;
    syncLcdFlags();
  };
  document.getElementById('octDownBtn').onclick = () => { baseMidi = Math.max(36, baseMidi - 12); buildKeyboard(); };
  document.getElementById('octUpBtn').onclick = () => { baseMidi = Math.min(60, baseMidi + 12); buildKeyboard(); };
  document.getElementById('sustainBtn').onclick = () => {
    sustainOn = !sustainOn;
    document.getElementById('sustainBtn').classList.toggle('active', sustainOn);
    syncLcdFlags();
  };
  document.getElementById('labelsBtn').onclick = () => {
    showLabels = !showLabels;
    document.getElementById('shell').classList.toggle('hide-labels', !showLabels);
    document.getElementById('labelsBtn').classList.toggle('active', showLabels);
  };
  document.getElementById('muteBtn').onclick = () => {
    muted = !muted;
    document.getElementById('muteBtn').classList.toggle('active', !muted);
    document.getElementById('muteLabel').textContent = muted ? 'MUTED' : 'AUDIO';
  };
  document.getElementById('volSlider').oninput = (e) => {
    masterVol = Math.max(0.05, Math.min(1, parseFloat(e.target.value) || 0.75));
    if (masterGain && audioCtx) masterGain.gain.setTargetAtTime(masterVol, audioCtx.currentTime, 0.03);
  };

  syncLcdFlags();

  function auraLoop() {
    actx.clearRect(0, 0, W, H);
    if (sparks.length === 0) {
      auraRunning = false;
      return;
    }
    actx.globalCompositeOperation = 'lighter';
    for (let i = sparks.length - 1; i >= 0; i--) {
      const s = sparks[i];
      s.x += s.vx; s.y += s.vy; s.life -= 0.022;
      if (s.life <= 0) { sparks.splice(i, 1); continue; }
      actx.globalAlpha = s.life * 0.75;
      actx.fillStyle = s.col;
      actx.beginPath(); actx.arc(s.x, s.y, s.sz * s.life, 0, Math.PI * 2); actx.fill();
    }
    actx.globalCompositeOperation = 'source-over';
    actx.globalAlpha = 1;
    requestAnimationFrame(auraLoop);
  }
})();

(() => {
  'use strict';

  const canvas = document.getElementById('boardCanvas');
  const ctx = canvas.getContext('2d', { alpha: false });

  const STORAGE_KEY = 'pw_pixel_mosaic_v1';
  const PALETTE = [
    '#f8fafc', '#cbd5e1', '#38bdf8', '#3b82f6',
    '#818cf8', '#a855f7', '#f43f5e', '#fb923c',
    '#fbbf24', '#34d399', '#14b8a6', '#1e293b'
  ];

  const BOARD_THEMES = {
    midnight: {
      bgInner: '#132038',
      bgOuter: '#070c16',
      boardBg: '#0c1526',
      boardFrame: '#223554',
      gridLine: 'rgba(148, 163, 184, 0.14)',
      pegDot: 'rgba(148, 163, 184, 0.10)',
      glow: 'rgba(56, 189, 248, 0.14)'
    },
    cream: {
      bgInner: '#e7dfd3',
      bgOuter: '#cfc4b4',
      boardBg: '#f6f1e9',
      boardFrame: '#c7baa8',
      gridLine: 'rgba(71, 85, 105, 0.14)',
      pegDot: 'rgba(71, 85, 105, 0.08)',
      glow: 'rgba(245, 158, 11, 0.12)'
    },
    neon: {
      bgInner: '#0a0d16',
      bgOuter: '#000000',
      boardBg: '#030508',
      boardFrame: '#1f2937',
      gridLine: 'rgba(56, 189, 248, 0.16)',
      pegDot: 'rgba(56, 189, 248, 0.12)',
      glow: 'rgba(168, 85, 247, 0.18)'
    }
  };

  const config = {
    themeKey: 'midnight',
    gridSize: 24,
    boardScale: 1.0,
    showGrid: true,
    displayMode: false,
    sfxEnabled: true,
    tool: 'draw',
    color: '#38bdf8',
    mirrorX: false,
    intensity: 1.0
  };

  let grid = [];
  const undoStack = [];
  const MAX_UNDO = 40;
  let hoverCell = null;

  function makeEmptyGrid(n) {
    return Array.from({ length: n }, () => Array(n).fill(null));
  }

  // Original procedural starter scenes (scalable to 16, 24, or 32)
  function applyStarterTemplate(kind) {
    const n = config.gridSize;
    const g = makeEmptyGrid(n);
    const set = (x, y, col) => {
      if (x >= 0 && x < n && y >= 0 && y < n) g[y][x] = col;
    };

    if (kind === 'sunset') {
      const horizon = Math.floor(n * 0.66);
      const sunCx = Math.floor(n * 0.5);
      const sunCy = Math.floor(n * 0.42);
      const sunR = Math.max(2.6, n * 0.18);

      for (let y = 0; y < n; y++) {
        for (let x = 0; x < n; x++) {
          if (y < horizon) {
            const d = Math.hypot(x - sunCx, y - sunCy);
            if (d <= sunR) {
              set(x, y, y < sunCy ? '#fef08a' : '#fbbf24');
            } else if (y < n * 0.22) {
              set(x, y, '#1e1b4b');
            } else if (y < n * 0.42) {
              set(x, y, '#4338ca');
            } else {
              set(x, y, '#f43f5e');
            }
          } else {
            // Lake & reflection
            const wave = ((x + y) % 3 === 0) && Math.abs(x - sunCx) < sunR;
            set(x, y, wave ? '#fb923c' : '#0f172a');
          }
        }
      }
      // Twin mountain silhouettes
      for (let x = 0; x < n; x++) {
        const h1 = Math.floor(n * 0.34 - Math.abs(x - n * 0.28) * 0.72);
        const h2 = Math.floor(n * 0.30 - Math.abs(x - n * 0.74) * 0.68);
        const peakH = Math.max(h1, h2);
        for (let y = horizon - peakH; y < horizon; y++) {
          set(x, y, y < horizon - peakH + 2 && peakH > n * 0.22 ? '#e2e8f0' : '#312e81');
        }
      }
      // Stars
      for (const [sx, sy] of [[0.18, 0.12], [0.82, 0.14], [0.65, 0.08], [0.34, 0.16]]) {
        set(Math.floor(n * sx), Math.floor(n * sy), '#f8fafc');
      }
    } else if (kind === 'rocket') {
      const cx = Math.floor(n * 0.5);
      const cy = Math.floor(n * 0.48);
      for (const [sx, sy] of [[0.16, 0.18], [0.82, 0.22], [0.22, 0.72], [0.78, 0.68], [0.32, 0.30], [0.70, 0.38]]) {
        set(Math.floor(n * sx), Math.floor(n * sy), '#fde047');
      }
      const halfBody = Math.max(2, Math.floor(n * 0.12));
      const topY = Math.floor(n * 0.18);
      const botY = Math.floor(n * 0.66);
      for (let y = topY; y <= botY; y++) {
        const t = (y - topY) / Math.max(1, botY - topY);
        const w = t < 0.28 ? Math.max(1, Math.round((t / 0.28) * halfBody)) : halfBody;
        for (let dx = -w; dx <= w; dx++) {
          let col = '#f8fafc';
          if (t < 0.25) col = '#f43f5e';
          else if (Math.abs(dx) === w) col = '#cbd5e1';
          set(cx + dx, y, col);
        }
      }
      // Porthole window
      set(cx, Math.floor(n * 0.40), '#38bdf8');
      set(cx - 1, Math.floor(n * 0.40), '#7dd3fc');
      // Fins
      for (let k = 0; k < Math.max(2, Math.floor(n * 0.12)); k++) {
        set(cx - halfBody - 1 - Math.floor(k * 0.6), botY - 2 + k, '#3b82f6');
        set(cx + halfBody + 1 + Math.floor(k * 0.6), botY - 2 + k, '#3b82f6');
      }
      // Exhaust flame
      for (let y = botY + 1; y < Math.min(n - 1, botY + Math.floor(n * 0.22)); y++) {
        const dy = y - botY;
        const fw = Math.max(0, halfBody - Math.floor(dy * 0.7));
        for (let dx = -fw; dx <= fw; dx++) {
          set(cx + dx, y, Math.abs(dx) === 0 && dy < 3 ? '#fef08a' : '#fb923c');
        }
      }
    } else if (kind === 'gem') {
      const cx = (n - 1) * 0.5;
      const cy = (n - 1) * 0.5;
      const r = n * 0.36;
      for (let y = 0; y < n; y++) {
        for (let x = 0; x < n; x++) {
          const dx = Math.abs(x - cx);
          const dy = Math.abs(y - cy);
          const manh = dx * 1.15 + dy * 0.92;
          if (manh <= r) {
            if (manh > r - 1.3) set(x, y, '#f8fafc');
            else if (y < cy && x < cx) set(x, y, '#7dd3fc');
            else if (y < cy) set(x, y, '#38bdf8');
            else if (x < cx) set(x, y, '#818cf8');
            else set(x, y, '#a855f7');
          }
        }
      }
    }

    grid = g;
  }

  function saveToLocal() {
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify({
        gridSize: config.gridSize,
        themeKey: config.themeKey,
        displayMode: config.displayMode,
        grid
      }));
    } catch {}
  }

  function loadFromLocal() {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (!raw) return false;
      const parsed = JSON.parse(raw);
      if (parsed && Array.isArray(parsed.grid) && parsed.grid.length >= 16) {
        config.gridSize = parsed.grid.length;
        if (BOARD_THEMES[parsed.themeKey]) config.themeKey = parsed.themeKey;
        config.displayMode = Boolean(parsed.displayMode);
        grid = parsed.grid;
        return true;
      }
    } catch {}
    return false;
  }

  function pushUndo() {
    undoStack.push(grid.map(row => row.slice()));
    if (undoStack.length > MAX_UNDO) undoStack.shift();
  }

  // Synthesized subtle pixel-pop SFX
  let audioCtx = null;
  function ensureAudio() {
    if (!config.sfxEnabled) return null;
    if (!audioCtx) {
      const Ctor = window.AudioContext || window.webkitAudioContext;
      if (Ctor) audioCtx = new Ctor();
    }
    if (audioCtx && audioCtx.state === 'suspended') {
      audioCtx.resume().catch(() => {});
    }
    return audioCtx;
  }

  function playPop(freq = 540) {
    if (!config.sfxEnabled) return;
    const ac = ensureAudio();
    if (!ac || ac.state !== 'running') return;
    const now = ac.currentTime;
    const osc = ac.createOscillator();
    const gain = ac.createGain();
    osc.type = 'sine';
    osc.frequency.setValueAtTime(freq, now);
    osc.frequency.exponentialRampToValueAtTime(freq * 1.35, now + 0.03);
    gain.gain.setValueAtTime(0.03, now);
    gain.gain.exponentialRampToValueAtTime(0.0005, now + 0.035);
    osc.connect(gain);
    gain.connect(ac.destination);
    osc.start(now);
    osc.stop(now + 0.04);
  }

  let width = 1;
  let height = 1;
  let dpr = 1;

  function resize() {
    width = Math.max(1, window.innerWidth);
    height = Math.max(1, window.innerHeight);
    dpr = Math.min(window.devicePixelRatio || 1, 1.5);
    canvas.width = Math.max(1, Math.round(width * dpr));
    canvas.height = Math.max(1, Math.round(height * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }
  window.addEventListener('resize', resize);
  resize();

  function getBoardMetrics() {
    const dockReserve = config.displayMode ? 44 : 110;
    const availH = Math.max(160, height - dockReserve);
    const availW = Math.max(160, width - 80);
    const side = Math.min(availW, availH) * 0.80 * config.boardScale;
    const cell = side / config.gridSize;
    const x0 = (width - side) * 0.5;
    const y0 = (height - (config.displayMode ? 0 : 48) - side) * 0.5;
    return { x0, y0, side, cell };
  }

  function cellFromPoint(px, py) {
    const { x0, y0, side, cell } = getBoardMetrics();
    if (px < x0 || px >= x0 + side || py < y0 || py >= y0 + side) return null;
    const cx = Math.floor((px - x0) / cell);
    const cy = Math.floor((py - y0) / cell);
    if (cx < 0 || cx >= config.gridSize || cy < 0 || cy >= config.gridSize) return null;
    return { x: cx, y: cy };
  }

  function paintCell(cx, cy, colorVal) {
    if (cx < 0 || cx >= config.gridSize || cy < 0 || cy >= config.gridSize) return false;
    let changed = false;
    if (grid[cy][cx] !== colorVal) {
      grid[cy][cx] = colorVal;
      changed = true;
    }
    if (config.mirrorX) {
      const mx = config.gridSize - 1 - cx;
      if (grid[cy][mx] !== colorVal) {
        grid[cy][mx] = colorVal;
        changed = true;
      }
    }
    return changed;
  }

  function paintLine(x0, y0, x1, y1, colorVal) {
    let changed = false;
    let dx = Math.abs(x1 - x0);
    let dy = Math.abs(y1 - y0);
    let sx = x0 < x1 ? 1 : -1;
    let sy = y0 < y1 ? 1 : -1;
    let err = dx - dy;
    let cx = x0;
    let cy = y0;
    while (true) {
      if (paintCell(cx, cy, colorVal)) changed = true;
      if (cx === x1 && cy === y1) break;
      const e2 = 2 * err;
      if (e2 > -dy) { err -= dy; cx += sx; }
      if (e2 < dx) { err += dx; cy += sy; }
    }
    return changed;
  }

  function floodFill(sx, sy, newCol) {
    const targetCol = grid[sy][sx];
    if (targetCol === newCol) return;
    const n = config.gridSize;
    const stack = [[sx, sy]];
    const seen = new Set();
    while (stack.length > 0) {
      const [x, y] = stack.pop();
      const key = y * n + x;
      if (seen.has(key)) continue;
      seen.add(key);
      if (x < 0 || x >= n || y < 0 || y >= n) continue;
      if (grid[y][x] !== targetCol) continue;
      grid[y][x] = newCol;
      stack.push([x + 1, y], [x - 1, y], [x, y + 1], [x, y - 1]);
    }
  }

  let painting = false;
  let strokeColor = null;
  let lastCell = null;

  canvas.addEventListener('contextmenu', (e) => e.preventDefault());

  canvas.addEventListener('pointerdown', (e) => {
    if (config.displayMode) return;
    ensureAudio();
    const cell = cellFromPoint(e.clientX, e.clientY);
    if (!cell) return;

    if (e.button === 2 || config.tool === 'erase') {
      pushUndo();
      painting = true;
      strokeColor = null;
      lastCell = cell;
      if (paintCell(cell.x, cell.y, null)) playPop(360);
      return;
    }

    if (config.tool === 'pick') {
      const picked = grid[cell.y][cell.x];
      if (picked) {
        selectColor(picked);
        setTool('draw');
        playPop(720);
      }
      return;
    }

    if (config.tool === 'fill') {
      pushUndo();
      floodFill(cell.x, cell.y, config.color);
      playPop(620);
      saveToLocal();
      return;
    }

    pushUndo();
    painting = true;
    strokeColor = config.color;
    lastCell = cell;
    if (paintCell(cell.x, cell.y, strokeColor)) playPop(540);
  });

  window.addEventListener('pointermove', (e) => {
    hoverCell = config.displayMode ? null : cellFromPoint(e.clientX, e.clientY);
    if (!painting || !hoverCell) return;
    if (lastCell) {
      if (paintLine(lastCell.x, lastCell.y, hoverCell.x, hoverCell.y, strokeColor)) {
        playPop(strokeColor ? 580 : 380);
      }
    }
    lastCell = hoverCell;
  });

  window.addEventListener('pointerup', () => {
    if (painting) {
      painting = false;
      lastCell = null;
      saveToLocal();
    }
  });

  // Render Loop
  let elapsed = 0;
  let lastTime = performance.now();

  function render(now) {
    requestAnimationFrame(render);
    const dt = Math.max(0.001, Math.min((now - lastTime) / 1000, 0.05));
    lastTime = now;
    elapsed += dt;

    const th = BOARD_THEMES[config.themeKey];
    const m = getBoardMetrics();

    // Backdrop radial studio lighting
    const bgG = ctx.createRadialGradient(width * 0.5, height * 0.45, m.side * 0.12, width * 0.5, height * 0.5, Math.max(width, height) * 0.72);
    bgG.addColorStop(0, th.bgInner);
    bgG.addColorStop(1, th.bgOuter);
    ctx.fillStyle = bgG;
    ctx.fillRect(0, 0, width, height);

    // Subtle ambient aura behind board
    const auraR = m.side * 0.78;
    const auraG = ctx.createRadialGradient(m.x0 + m.side * 0.5, m.y0 + m.side * 0.5, m.side * 0.25, m.x0 + m.side * 0.5, m.y0 + m.side * 0.5, auraR);
    auraG.addColorStop(0, th.glow);
    auraG.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = auraG;
    ctx.fillRect(0, 0, width, height);

    // Board frame
    const pad = 14;
    if (!config.displayMode || config.showGrid) {
      ctx.fillStyle = th.boardBg;
      ctx.beginPath();
      ctx.roundRect(m.x0 - pad, m.y0 - pad, m.side + pad * 2, m.side + pad * 2, 16);
      ctx.fill();
      ctx.strokeStyle = th.boardFrame;
      ctx.lineWidth = 2;
      ctx.stroke();
    }

    const n = config.gridSize;
    const showLines = config.showGrid && !config.displayMode;

    // Empty pegboard dots + grid lines when editing
    if (showLines) {
      ctx.strokeStyle = th.gridLine;
      ctx.lineWidth = 1;
      ctx.beginPath();
      for (let i = 0; i <= n; i++) {
        const px = m.x0 + i * m.cell;
        const py = m.y0 + i * m.cell;
        ctx.moveTo(px, m.y0);
        ctx.lineTo(px, m.y0 + m.side);
        ctx.moveTo(m.x0, py);
        ctx.lineTo(m.x0 + m.side, py);
      }
      ctx.stroke();

      if (config.mirrorX) {
        ctx.strokeStyle = 'rgba(56, 189, 248, 0.35)';
        ctx.setLineDash([4, 4]);
        ctx.beginPath();
        ctx.moveTo(m.x0 + m.side * 0.5, m.y0);
        ctx.lineTo(m.x0 + m.side * 0.5, m.y0 + m.side);
        ctx.stroke();
        ctx.setLineDash([]);
      }
    }

    // Beveled rounded pixel mosaic tiles
    const gap = showLines ? Math.max(1.2, m.cell * 0.08) : Math.max(0.8, m.cell * 0.05);
    const rad = Math.max(2, m.cell * 0.16);
    const shimmer = config.displayMode ? (0.94 + 0.06 * Math.sin(elapsed * 1.8)) : 1.0;

    ctx.globalAlpha = Math.min(1, shimmer * config.intensity);
    for (let y = 0; y < n; y++) {
      for (let x = 0; x < n; x++) {
        const col = grid[y][x];
        if (!col) {
          if (showLines && m.cell >= 12) {
            ctx.fillStyle = th.pegDot;
            ctx.beginPath();
            ctx.arc(m.x0 + (x + 0.5) * m.cell, m.y0 + (y + 0.5) * m.cell, 1.3, 0, Math.PI * 2);
            ctx.fill();
          }
          continue;
        }
        const tx = m.x0 + x * m.cell + gap;
        const ty = m.y0 + y * m.cell + gap;
        const tw = m.cell - gap * 2;
        ctx.fillStyle = col;
        ctx.beginPath();
        ctx.roundRect(tx, ty, tw, tw, rad);
        ctx.fill();

        // Subtle beveled top highlight & bottom shade
        ctx.fillStyle = 'rgba(255, 255, 255, 0.22)';
        ctx.fillRect(tx + rad * 0.35, ty + 1, Math.max(1, tw - rad * 0.7), Math.max(1, tw * 0.14));
        ctx.fillStyle = 'rgba(0, 0, 0, 0.18)';
        ctx.fillRect(tx + rad * 0.35, ty + tw - Math.max(1.5, tw * 0.15), Math.max(1, tw - rad * 0.7), Math.max(1, tw * 0.12));
      }
    }
    ctx.globalAlpha = 1;

    // Hover cursor cell preview
    if (hoverCell && !config.displayMode) {
      const drawPreview = (cx) => {
        const px = m.x0 + cx * m.cell + 1;
        const py = m.y0 + hoverCell.y * m.cell + 1;
        ctx.strokeStyle = config.tool === 'erase' ? '#fb7185' : '#ffffff';
        ctx.lineWidth = 1.6;
        ctx.strokeRect(px, py, m.cell - 2, m.cell - 2);
      };
      drawPreview(hoverCell.x);
      if (config.mirrorX) drawPreview(n - 1 - hoverCell.x);
    }
  }

  // UI Bindings
  const swatchRow = document.getElementById('swatchRow');
  const customColor = document.getElementById('customColor');
  const toolBtns = document.querySelectorAll('.tool-btn[data-tool]');
  const mirrorBtn = document.getElementById('mirrorBtn');
  const undoBtn = document.getElementById('undoBtn');
  const clearBtn = document.getElementById('clearBtn');
  const saveBtn = document.getElementById('saveBtn');
  const editPill = document.getElementById('editPill');
  const dockWrap = document.getElementById('dockWrap');
  const toggleSettingsBtn = document.getElementById('toggleSettingsBtn');
  const settingsPanel = document.getElementById('settingsPanel');
  const themeBtns = document.querySelectorAll('#themeGrid .seg-btn');
  const gridSizeBtns = document.querySelectorAll('#gridSizeGrid .seg-btn');
  const templateBtns = document.querySelectorAll('#templateGrid .seg-btn');
  const scaleSlider = document.getElementById('scaleSlider');
  const scaleValue = document.getElementById('scaleValue');
  const toggleGridBtn = document.getElementById('toggleGridBtn');
  const toggleSfxBtn = document.getElementById('toggleSfxBtn');

  function selectColor(hex) {
    config.color = hex;
    customColor.value = hex;
    document.querySelectorAll('.swatch').forEach((s) => {
      s.classList.toggle('active', s.getAttribute('data-color') === hex);
    });
  }

  function setTool(t) {
    config.tool = t;
    toolBtns.forEach((b) => b.classList.toggle('active', b.getAttribute('data-tool') === t));
  }

  function setDisplayMode(enabled) {
    config.displayMode = enabled;
    dockWrap.classList.toggle('hidden-dock', enabled);
    editPill.classList.toggle('visible', enabled);
    saveToLocal();
  }

  PALETTE.forEach((hex) => {
    const sw = document.createElement('button');
    sw.type = 'button';
    sw.className = 'swatch' + (hex === config.color ? ' active' : '');
    sw.style.background = hex;
    sw.setAttribute('data-color', hex);
    sw.addEventListener('click', () => {
      selectColor(hex);
      if (config.tool === 'erase' || config.tool === 'pick') setTool('draw');
    });
    swatchRow.appendChild(sw);
  });

  customColor.addEventListener('input', (e) => {
    selectColor(e.target.value);
    if (config.tool === 'erase' || config.tool === 'pick') setTool('draw');
  });

  toolBtns.forEach((btn) => {
    btn.addEventListener('click', () => setTool(btn.getAttribute('data-tool')));
  });

  mirrorBtn.addEventListener('click', () => {
    config.mirrorX = !config.mirrorX;
    mirrorBtn.classList.toggle('active', config.mirrorX);
  });

  undoBtn.addEventListener('click', () => {
    if (undoStack.length > 0) {
      grid = undoStack.pop();
      saveToLocal();
      playPop(420);
    }
  });

  clearBtn.addEventListener('click', () => {
    pushUndo();
    grid = makeEmptyGrid(config.gridSize);
    saveToLocal();
    playPop(320);
  });

  saveBtn.addEventListener('click', () => {
    playPop(760);
    setDisplayMode(true);
  });

  editPill.addEventListener('click', () => {
    playPop(580);
    setDisplayMode(false);
  });

  let panelOpen = false;
  toggleSettingsBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    panelOpen = !panelOpen;
    settingsPanel.classList.toggle('open', panelOpen);
  });
  settingsPanel.addEventListener('pointerdown', (e) => e.stopPropagation());
  dockWrap.addEventListener('pointerdown', (e) => e.stopPropagation());

  themeBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const k = btn.getAttribute('data-theme');
      if (BOARD_THEMES[k]) {
        config.themeKey = k;
        themeBtns.forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
        saveToLocal();
      }
    });
  });

  gridSizeBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const sz = parseInt(btn.getAttribute('data-size'), 10);
      if (sz === 16 || sz === 24 || sz === 32) {
        pushUndo();
        config.gridSize = sz;
        const activeTpl = document.querySelector('#templateGrid .seg-btn.active')?.getAttribute('data-tpl') || 'sunset';
        applyStarterTemplate(activeTpl);
        gridSizeBtns.forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
        saveToLocal();
      }
    });
  });

  templateBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const tpl = btn.getAttribute('data-tpl');
      pushUndo();
      applyStarterTemplate(tpl);
      templateBtns.forEach((b) => b.classList.remove('active'));
      btn.classList.add('active');
      saveToLocal();
    });
  });

  scaleSlider.addEventListener('input', (e) => {
    config.boardScale = parseFloat(e.target.value);
    scaleValue.textContent = config.boardScale.toFixed(2) + 'x';
  });

  toggleGridBtn.addEventListener('click', () => {
    config.showGrid = !config.showGrid;
    toggleGridBtn.classList.toggle('on', config.showGrid);
  });

  toggleSfxBtn.addEventListener('click', () => {
    config.sfxEnabled = !config.sfxEnabled;
    toggleSfxBtn.classList.toggle('on', config.sfxEnabled);
    if (config.sfxEnabled) ensureAudio();
  });

  if (!loadFromLocal()) {
    applyStarterTemplate('sunset');
  } else {
    themeBtns.forEach((b) => b.classList.toggle('active', b.getAttribute('data-theme') === config.themeKey));
    gridSizeBtns.forEach((b) => b.classList.toggle('active', parseInt(b.getAttribute('data-size'), 10) === config.gridSize));
    setDisplayMode(config.displayMode);
  }

  window.__pwInteractive = (_speed, intensity, _cursorReactive) => {
    if (typeof intensity === 'number' && !Number.isNaN(intensity))
      config.intensity = Math.max(0.2, Math.min(2.0, intensity));
  };

  requestAnimationFrame(render);
})();

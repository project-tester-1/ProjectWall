(() => {
  'use strict';
  const CELL = 4;
  const EMPTY = 0, SAND = 1, WATER = 2, FIRE = 3, LAVA = 4, ACID = 5,
        PLANT = 6, OIL = 7, GUNPOWDER = 8, ICE = 9, WOOD = 10, STONE = 11,
        STEAM = 12, SMOKE = 13, ERASER = 99;

  const MATERIALS = [
    { id: SAND,      name: 'Sand',      col: '#f5c642' },
    { id: WATER,     name: 'Water',     col: '#38bdf8' },
    { id: FIRE,      name: 'Fire',      col: '#f97316' },
    { id: LAVA,      name: 'Lava',      col: '#ef4444' },
    { id: ACID,      name: 'Acid',      col: '#84cc16' },
    { id: PLANT,     name: 'Plant',     col: '#22c55e' },
    { id: OIL,       name: 'Oil',       col: '#78350f' },
    { id: GUNPOWDER, name: 'Gunpowder', col: '#94a3b8' },
    { id: ICE,       name: 'Ice',       col: '#bae6fd' },
    { id: WOOD,      name: 'Wood',      col: '#a16207' },
    { id: STONE,     name: 'Stone',     col: '#64748b' },
    { id: STEAM,     name: 'Steam',     col: '#cbd5e1' },
    { id: ERASER,    name: 'Eraser',    col: '#0f172a' }
  ];

  const sim = document.getElementById('sim');
  const sctx = sim.getContext('2d', { alpha: false });
  const glow = document.getElementById('glow');
  const gctx = glow.getContext('2d');
  const glowBuf = document.createElement('canvas');
  const gbctx = glowBuf.getContext('2d');
  const glowSoft = document.createElement('canvas');
  const gsctx = glowSoft.getContext('2d');

  let W = 1, H = 1, N = 1;
  let grid = new Uint8Array(1);
  let seed = new Uint8Array(1);
  let life = new Uint8Array(1);
  let stamp = new Uint8Array(1);
  let img = null;
  let gimg = null;
  let tick = 1;

  let currentEl = SAND;
  let brushRadius = 4;
  let paused = false;
  let stepOnce = false;
  let gravDir = 1;
  let glowOn = true;
  let pointerDown = false;
  let eraseHeld = false;
  let mx = 0, my = 0, pmx = 0, pmy = 0;

  const matBox = document.getElementById('matButtons');
  const matButtons = [];
  for (const m of MATERIALS) {
    const b = document.createElement('button');
    b.className = 'el-btn' + (m.id === currentEl ? ' active' : '');
    b.dataset.el = String(m.id);
    b.innerHTML = `<span class="swatch" style="background:${m.col}"></span>${m.name}`;
    b.onclick = () => selectMaterial(m.id);
    matBox.appendChild(b);
    matButtons.push(b);
  }
  function selectMaterial(id) {
    currentEl = id;
    for (const b of matButtons) {
      b.classList.toggle('active', Number(b.dataset.el) === id);
    }
  }

  const brushSlider = document.getElementById('brushSlider');
  const brushVal = document.getElementById('brushVal');
  brushSlider.oninput = () => { brushRadius = Number(brushSlider.value); brushVal.textContent = brushSlider.value; };

  const pauseBtn = document.getElementById('pauseBtn');
  pauseBtn.onclick = () => {
    paused = !paused;
    pauseBtn.textContent = paused ? 'Resume' : 'Pause';
    pauseBtn.classList.toggle('on', paused);
  };
  document.getElementById('stepBtn').onclick = () => { paused = true; pauseBtn.textContent = 'Resume'; pauseBtn.classList.add('on'); stepOnce = true; };

  const gravBtn = document.getElementById('gravBtn');
  gravBtn.onclick = () => {
    gravDir *= -1;
    gravBtn.textContent = gravDir > 0 ? 'Gravity: Down' : 'Gravity: Up';
    gravBtn.classList.toggle('on', gravDir < 0);
  };

  const glowBtn = document.getElementById('glowBtn');
  glowBtn.onclick = () => {
    glowOn = !glowOn;
    glowBtn.textContent = glowOn ? 'Glow: On' : 'Glow: Off';
    glowBtn.classList.toggle('on', glowOn);
    glow.style.display = glowOn ? 'block' : 'none';
  };

  document.getElementById('sceneBtn').onclick = seedScene;
  document.getElementById('clrBtn').onclick = () => { grid.fill(0); life.fill(0); };

  const hudBar = document.getElementById('hudBar');
  const collapseBtn = document.getElementById('collapseBtn');
  collapseBtn.onclick = () => {
    const collapsed = hudBar.classList.toggle('collapsed');
    collapseBtn.textContent = collapsed ? 'SHOW HUD' : 'HIDE HUD';
  };

  function allocGrid(preserve) {
    const nw = Math.max(40, Math.floor(Math.max(1, window.innerWidth) / CELL));
    const nh = Math.max(30, Math.floor(Math.max(1, window.innerHeight) / CELL));
    if (nw === W && nh === H && img) return;

    const oldW = W, oldH = H, oldGrid = grid, oldSeed = seed, oldLife = life;
    W = nw; H = nh; N = W * H;
    sim.width = W; sim.height = H;
    glowBuf.width = W; glowBuf.height = H;
    const vw = Math.max(1, window.innerWidth);
    const vh = Math.max(1, window.innerHeight);
    glowSoft.width = Math.max(40, Math.floor(vw / 4));
    glowSoft.height = Math.max(30, Math.floor(vh / 4));
    glow.width = vw;
    glow.height = vh;

    grid = new Uint8Array(N);
    seed = new Uint8Array(N);
    life = new Uint8Array(N);
    stamp = new Uint8Array(N);
    for (let i = 0; i < N; i++) seed[i] = (Math.random() * 255) | 0;

    if (preserve && oldGrid.length > 1) {
      const cw = Math.min(oldW, W), ch = Math.min(oldH, H);
      for (let y = 0; y < ch; y++) {
        for (let x = 0; x < cw; x++) {
          const oi = y * oldW + x, ni = y * W + x;
          grid[ni] = oldGrid[oi];
          seed[ni] = oldSeed[oi];
          life[ni] = oldLife[oi];
        }
      }
    }
    img = sctx.createImageData(W, H);
    gimg = gbctx.createImageData(W, H);
  }

  function setCell(x, y, type, lf = 0) {
    if (x < 0 || x >= W || y < 0 || y >= H) return;
    const i = y * W + x;
    grid[i] = type;
    life[i] = lf;
    seed[i] = (Math.random() * 255) | 0;
  }

  function seedScene() {
    grid.fill(0); life.fill(0);
    const floorY = Math.floor(H * 0.84);
    for (let x = 0; x < W; x++) {
      const h = floorY + Math.round(Math.sin(x * 0.04) * 3);
      for (let y = h; y < H; y++) setCell(x, y, STONE);
    }
    for (let x = Math.floor(W * 0.14); x < Math.floor(W * 0.34); x++) {
      for (let y = Math.floor(H * 0.50); y < Math.floor(H * 0.53); y++) setCell(x, y, WOOD);
    }
    for (let x = Math.floor(W * 0.18); x < Math.floor(W * 0.30); x += 3) {
      const len = 5 + ((x * 7) % 9);
      for (let k = 0; k < len; k++) setCell(x, Math.floor(H * 0.53) + k, ICE);
    }
    for (let x = Math.floor(W * 0.36); x < Math.floor(W * 0.62); x++) {
      const peak = Math.floor(H * 0.68) + Math.round(Math.cos((x - W * 0.49) * 0.08) * 14);
      for (let y = peak; y < floorY - 2; y++) {
        setCell(x, y, (x > W * 0.44 && x < W * 0.54 && y < floorY - 8) ? WATER : SAND);
      }
    }
    for (const px of [Math.floor(W * 0.41), Math.floor(W * 0.57), Math.floor(W * 0.60)]) {
      for (let k = 0; k < 14; k++) {
        setCell(px + ((k & 1) ? 1 : 0), floorY - 8 - k, PLANT);
      }
    }
    const bowlL = Math.floor(W * 0.68), bowlR = Math.floor(W * 0.88), bowlY = Math.floor(H * 0.58);
    for (let x = bowlL; x <= bowlR; x++) {
      for (let t = 0; t < 3; t++) setCell(x, bowlY + 12 + t, STONE);
    }
    for (let y = bowlY; y <= bowlY + 13; y++) {
      for (let t = 0; t < 3; t++) { setCell(bowlL + t, y, STONE); setCell(bowlR - t, y, STONE); }
    }
    for (let x = bowlL + 4; x <= bowlR - 4; x++) {
      for (let y = bowlY + 4; y < bowlY + 12; y++) setCell(x, y, LAVA);
    }
    for (let x = Math.floor(W * 0.21); x < Math.floor(W * 0.27); x++) {
      for (let y = Math.floor(H * 0.44); y < Math.floor(H * 0.50); y++) setCell(x, y, GUNPOWDER);
    }
  }

  window.addEventListener('resize', () => allocGrid(true));
  allocGrid(false);
  seedScene();

  function toCell(e) {
    return {
      x: Math.max(0, Math.min(W - 1, Math.floor(e.clientX / CELL))),
      y: Math.max(0, Math.min(H - 1, Math.floor(e.clientY / CELL)))
    };
  }

  window.addEventListener('contextmenu', e => e.preventDefault());
  window.addEventListener('mousedown', e => {
    if (e.target.closest('.hud-wrap')) return;
    pointerDown = true;
    eraseHeld = (e.button === 2);
    const p = toCell(e);
    mx = pmx = p.x; my = pmy = p.y;
    paintLine(pmx, pmy, mx, my);
  });
  window.addEventListener('mousemove', e => {
    const p = toCell(e);
    mx = p.x; my = p.y;
    if (pointerDown) paintLine(pmx, pmy, mx, my);
    pmx = mx; pmy = my;
  });
  window.addEventListener('mouseup', () => { pointerDown = false; eraseHeld = false; });
  window.addEventListener('wheel', e => {
    if (e.target.closest('.hud-wrap')) return;
    brushRadius = Math.max(1, Math.min(12, brushRadius + (e.deltaY < 0 ? 1 : -1)));
    brushSlider.value = String(brushRadius);
    brushVal.textContent = String(brushRadius);
  }, { passive: true });
  window.addEventListener('keydown', e => {
    if (e.code === 'Space') { e.preventDefault(); pauseBtn.click(); }
    else if (e.key === 'g' || e.key === 'G') gravBtn.click();
    else if (e.key === 'c' || e.key === 'C') document.getElementById('clrBtn').click();
  });

  function paintBlob(cx, cy) {
    const target = eraseHeld ? EMPTY : (currentEl === ERASER ? EMPTY : currentEl);
    const r = brushRadius;
    const r2 = r * r;
    const solid = (target === STONE || target === WOOD || target === ICE || target === PLANT || target === EMPTY);
    for (let dy = -r; dy <= r; dy++) {
      for (let dx = -r; dx <= r; dx++) {
        if (dx * dx + dy * dy > r2) continue;
        if (!solid && r > 2 && Math.random() < 0.25) continue;
        const x = cx + dx, y = cy + dy;
        if (x < 0 || x >= W || y < 0 || y >= H) continue;
        const i = y * W + x;
        if (target !== EMPTY && grid[i] !== EMPTY && currentEl !== ERASER) continue;
        grid[i] = target;
        seed[i] = (Math.random() * 255) | 0;
        life[i] = target === FIRE ? (35 + ((Math.random() * 55) | 0))
                : target === STEAM ? (120 + ((Math.random() * 110) | 0))
                : target === SMOKE ? (90 + ((Math.random() * 90) | 0)) : 0;
      }
    }
  }

  function paintLine(x0, y0, x1, y1) {
    const steps = Math.max(1, Math.max(Math.abs(x1 - x0), Math.abs(y1 - y0)));
    for (let s = 0; s <= steps; s++) {
      const x = Math.round(x0 + ((x1 - x0) * s) / steps);
      const y = Math.round(y0 + ((y1 - y0) * s) / steps);
      paintBlob(x, y);
    }
  }

  function swapCells(a, b) {
    const tg = grid[a], ts = seed[a], tl = life[a];
    grid[a] = grid[b]; seed[a] = seed[b]; life[a] = life[b];
    grid[b] = tg; seed[b] = ts; life[b] = tl;
    stamp[a] = tick; stamp[b] = tick;
  }

  function igniteNeighbors(x, y, radius) {
    for (let dy = -radius; dy <= radius; dy++) {
      for (let dx = -radius; dx <= radius; dx++) {
        if (dx * dx + dy * dy > radius * radius) continue;
        const nx = x + dx, ny = y + dy;
        if (nx < 0 || nx >= W || ny < 0 || ny >= H) continue;
        const ni = ny * W + nx, nv = grid[ni];
        if (nv === EMPTY || nv === OIL || nv === GUNPOWDER || nv === WOOD || nv === PLANT) {
          grid[ni] = nv === GUNPOWDER ? FIRE : (Math.random() < 0.7 ? FIRE : SMOKE);
          life[ni] = 45 + ((Math.random() * 50) | 0);
          stamp[ni] = tick;
        }
      }
    }
  }

  function density(v) {
    if (v === EMPTY) return 0;
    if (v === STEAM || v === SMOKE || v === FIRE) return 1;
    if (v === OIL) return 2;
    if (v === WATER || v === ACID) return 3;
    if (v === LAVA) return 4;
    if (v === SAND || v === GUNPOWDER) return 5;
    return 10;
  }

  function stepSim() {
    tick = (tick % 250) + 1;
    const fallDir = gravDir;
    const riseDir = -gravDir;
    const yStart = fallDir > 0 ? H - 1 : 0;
    const yEnd = fallDir > 0 ? -1 : H;
    const yStep = -fallDir;

    for (let y = yStart; y !== yEnd; y += yStep) {
      const scanLeft = ((y + tick) & 1) === 0;
      for (let k = 0; k < W; k++) {
        const x = scanLeft ? k : (W - 1 - k);
        const i = y * W + x;
        const v = grid[i];
        if (v === EMPTY || v === STONE || stamp[i] === tick) continue;

        if (v === FIRE) {
          if (life[i] <= 1 || Math.random() < 0.04) {
            grid[i] = Math.random() < 0.22 ? SMOKE : EMPTY;
            life[i] = 75 + ((Math.random() * 60) | 0);
            stamp[i] = tick;
            continue;
          }
          life[i]--;
          for (let d = 0; d < 4; d++) {
            const nx = x + (d === 0 ? 1 : d === 1 ? -1 : 0);
            const ny = y + (d === 2 ? 1 : d === 3 ? -1 : 0);
            if (nx < 0 || nx >= W || ny < 0 || ny >= H) continue;
            const ni = ny * W + nx, nv = grid[ni];
            if (nv === WATER) {
              grid[i] = STEAM; life[i] = 140; grid[ni] = STEAM; life[ni] = 140; break;
            } else if (nv === ICE) {
              if (Math.random() < 0.16) { grid[ni] = WATER; life[ni] = 0; }
            } else if (nv === GUNPOWDER) {
              igniteNeighbors(nx, ny, 4);
            } else if (nv === OIL && Math.random() < 0.45) {
              grid[ni] = FIRE; life[ni] = 70;
            } else if ((nv === WOOD || nv === PLANT) && Math.random() < 0.07) {
              grid[ni] = FIRE; life[ni] = 85;
            }
          }
          if (grid[i] === FIRE) {
            const ny = y + riseDir, nx = x + ((Math.random() * 3) | 0) - 1;
            if (ny >= 0 && ny < H && nx >= 0 && nx < W) {
              const ni = ny * W + nx;
              if (grid[ni] === EMPTY) swapCells(i, ni);
            }
          }
          continue;
        }

        if (v === STEAM || v === SMOKE) {
          if (life[i] <= 1) {
            grid[i] = (v === STEAM && Math.random() < 0.08) ? WATER : EMPTY;
            life[i] = 0;
            continue;
          }
          life[i]--;
          const ny = y + riseDir, nx = x + ((Math.random() * 3) | 0) - 1;
          if (ny >= 0 && ny < H && nx >= 0 && nx < W) {
            const ni = ny * W + nx;
            if (grid[ni] === EMPTY || grid[ni] === WATER || grid[ni] === OIL) { swapCells(i, ni); continue; }
          }
          const sx = x + (Math.random() < 0.5 ? -1 : 1);
          if (sx >= 0 && sx < W && grid[y * W + sx] === EMPTY) swapCells(i, y * W + sx);
          continue;
        }

        if (v === PLANT) {
          if (Math.random() < 0.04) {
            for (let dy = -1; dy <= 1; dy++) {
              for (let dx = -1; dx <= 1; dx++) {
                const nx = x + dx, ny = y + dy;
                if (nx < 0 || nx >= W || ny < 0 || ny >= H) continue;
                const ni = ny * W + nx;
                if (grid[ni] === WATER) {
                  grid[ni] = PLANT;
                  seed[ni] = (Math.random() * 255) | 0;
                  stamp[ni] = tick;
                  const gy = ny + riseDir, gx = nx + (((Math.random() * 3) | 0) - 1);
                  if (gy >= 0 && gy < H && gx >= 0 && gx < W && grid[gy * W + gx] === EMPTY && Math.random() < 0.45) {
                    grid[gy * W + gx] = PLANT;
                    seed[gy * W + gx] = (Math.random() * 255) | 0;
                    stamp[gy * W + gx] = tick;
                  }
                  break;
                }
              }
            }
          }
          continue;
        }

        if (v === WOOD || v === ICE) {
          if (v === ICE && Math.random() < 0.008) {
            for (let d = 0; d < 4; d++) {
              const nx = x + (d === 0 ? 1 : d === 1 ? -1 : 0);
              const ny = y + (d === 2 ? 1 : d === 3 ? -1 : 0);
              if (nx >= 0 && nx < W && ny >= 0 && ny < H) {
                const nv = grid[ny * W + nx];
                if (nv === LAVA || nv === FIRE) { grid[i] = WATER; break; }
              }
            }
          }
          continue;
        }

        if (v === LAVA) {
          for (let d = 0; d < 4; d++) {
            const nx = x + (d === 0 ? 1 : d === 1 ? -1 : 0);
            const ny = y + (d === 2 ? 1 : d === 3 ? -1 : 0);
            if (nx < 0 || nx >= W || ny < 0 || ny >= H) continue;
            const ni = ny * W + nx, nv = grid[ni];
            if (nv === WATER) {
              grid[i] = STONE; grid[ni] = STEAM; life[ni] = 160; break;
            } else if (nv === ICE) {
              grid[ni] = WATER;
            } else if (nv === GUNPOWDER) {
              igniteNeighbors(nx, ny, 4);
            } else if ((nv === OIL || nv === WOOD || nv === PLANT) && Math.random() < 0.14) {
              grid[ni] = FIRE; life[ni] = 80;
            }
          }
          if (grid[i] !== LAVA) continue;
          const ey = y + riseDir;
          if (ey >= 0 && ey < H && grid[ey * W + x] === EMPTY && Math.random() < 0.008) {
            grid[ey * W + x] = FIRE; life[ey * W + x] = 28; stamp[ey * W + x] = tick;
          }
          if (Math.random() < 0.45) continue;
        }

        if (v === ACID) {
          let dissolved = false;
          for (let d = 0; d < 4; d++) {
            const nx = x + (d === 0 ? 1 : d === 1 ? -1 : 0);
            const ny = y + (d === 2 ? 1 : d === 3 ? -1 : 0);
            if (nx < 0 || nx >= W || ny < 0 || ny >= H) continue;
            const ni = ny * W + nx, nv = grid[ni];
            if (nv !== EMPTY && nv !== ACID && nv !== STEAM && nv !== SMOKE) {
              const rate = nv === STONE ? 0.035 : (nv === LAVA ? 0.25 : 0.14);
              if (Math.random() < rate) {
                grid[ni] = Math.random() < 0.3 ? SMOKE : EMPTY;
                life[ni] = 45;
                if (Math.random() < 0.45) { grid[i] = EMPTY; dissolved = true; }
                break;
              }
            }
          }
          if (dissolved) continue;
        }

        const myD = density(v);
        const ny = y + fallDir;
        if (ny >= 0 && ny < H) {
          const below = ny * W + x;
          if (density(grid[below]) < myD) {
            swapCells(i, below);
            continue;
          }
          const dir = Math.random() < 0.5 ? -1 : 1;
          const nx1 = x + dir, nx2 = x - dir;
          if (nx1 >= 0 && nx1 < W && density(grid[ny * W + nx1]) < myD) {
            swapCells(i, ny * W + nx1);
            continue;
          }
          if (nx2 >= 0 && nx2 < W && density(grid[ny * W + nx2]) < myD) {
            swapCells(i, ny * W + nx2);
            continue;
          }
        }

        if (v === WATER || v === OIL || v === ACID || v === LAVA) {
          const spread = v === LAVA ? 1 : (v === ACID ? 3 : 2);
          const dir = Math.random() < 0.5 ? -1 : 1;
          for (let s = 1; s <= spread; s++) {
            const nx = x + dir * s;
            if (nx < 0 || nx >= W) break;
            const ni = y * W + nx;
            if (density(grid[ni]) < myD) { swapCells(i, ni); break; }
            if (grid[ni] !== EMPTY) break;
          }
          if (stamp[i] !== tick) {
            for (let s = 1; s <= spread; s++) {
              const nx = x - dir * s;
              if (nx < 0 || nx >= W) break;
              const ni = y * W + nx;
              if (density(grid[ni]) < myD) { swapCells(i, ni); break; }
              if (grid[ni] !== EMPTY) break;
            }
          }
        }
      }
    }
  }

  function render() {
    const d = img.data;
    const gd = gimg.data;
    const timeFlicker = (performance.now() * 0.015) | 0;

    for (let i = 0; i < N; i++) {
      const v = grid[i];
      const o = i * 4;
      const s = seed[i];
      const j = (s & 31) - 16;
      let r = 6, g = 8, b = 15;
      let gr = 0, gg = 0, gb = 0;

      switch (v) {
        case SAND:
          r = 236 + (j >> 1); g = 188 + j; b = 62 + (j >> 1);
          break;
        case WATER: {
          const wave = ((s + timeFlicker) & 15) - 8;
          r = 36 + (wave >> 1); g = 162 + wave; b = 238 + (wave >> 1);
          break;
        }
        case FIRE: {
          const f = (life[i] + ((s ^ timeFlicker) & 15));
          r = 255; g = Math.min(245, 85 + f * 2); b = f > 65 ? 90 : 18;
          gr = 255; gg = g; gb = 24;
          break;
        }
        case LAVA: {
          const pulse = Math.abs(((s + (timeFlicker >> 1)) & 31) - 16);
          r = 235 + (pulse >> 1); g = 45 + pulse * 5; b = 12 + (pulse >> 1);
          gr = 240; gg = 75 + pulse * 3; gb = 10;
          break;
        }
        case ACID: {
          const fizz = ((s + timeFlicker) & 15);
          r = 120 + fizz * 2; g = 230 + fizz; b = 28;
          gr = 90; gg = 220; gb = 20;
          break;
        }
        case PLANT:
          r = 28 + (j >> 2); g = 158 + j * 2; b = 62 + (j >> 1);
          break;
        case OIL:
          r = 72 + (j >> 1); g = 44 + (j >> 1); b = 24 + (j >> 2);
          break;
        case GUNPOWDER:
          r = 84 + j; g = 90 + j; b = 102 + j;
          break;
        case ICE:
          r = 175 + (j >> 1); g = 225 + (j >> 1); b = 252;
          break;
        case WOOD:
          r = 132 + (j >> 1); g = 82 + (j >> 1); b = 36 + (j >> 2);
          break;
        case STONE:
          r = 92 + j; g = 104 + j; b = 120 + j;
          break;
        case STEAM: {
          const a = Math.min(220, 80 + life[i]);
          r = a; g = a + 10; b = Math.min(255, a + 24);
          break;
        }
        case SMOKE: {
          const a = Math.min(120, 35 + (life[i] >> 1));
          r = a; g = a + 4; b = a + 10;
          break;
        }
      }

      d[o] = r < 0 ? 0 : r > 255 ? 255 : r;
      d[o + 1] = g < 0 ? 0 : g > 255 ? 255 : g;
      d[o + 2] = b < 0 ? 0 : b > 255 ? 255 : b;
      d[o + 3] = 255;

      if (glowOn) {
        gd[o] = gr; gd[o + 1] = gg; gd[o + 2] = gb;
        gd[o + 3] = (gr | gg | gb) ? 255 : 0;
      }
    }

    sctx.putImageData(img, 0, 0);

    if (glowOn) {
      gbctx.putImageData(gimg, 0, 0);
      gsctx.clearRect(0, 0, glowSoft.width, glowSoft.height);
      gsctx.imageSmoothingEnabled = true;
      gsctx.drawImage(glowBuf, 0, 0, glowSoft.width, glowSoft.height);
      gctx.clearRect(0, 0, glow.width, glow.height);
      gctx.imageSmoothingEnabled = true;
      gctx.drawImage(glowSoft, 0, 0, glow.width, glow.height);
    }
  }

  function loop() {
    if (!paused || stepOnce) {
      stepSim();
      stepOnce = false;
    }
    render();
    requestAnimationFrame(loop);
  }
  loop();
})();

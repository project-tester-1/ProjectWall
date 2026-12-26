(() => {
  'use strict';

  const a = document.getElementById('c');
  const c = a.getContext('2d');

  let w = 1, h = 1, cx = 0.5, cy = 0.5;
  function resize() {
    w = a.width = Math.max(1, window.innerWidth);
    h = a.height = Math.max(1, window.innerHeight);
    cx = w * 0.5;
    cy = h * 0.5;
  }
  window.addEventListener('resize', resize);
  resize();

  let chainCount = 50;
  let radiusTimes = 2;
  const entityCount = 10;
  const maxa = 2;
  const maxv = 1;
  const avoidTick = 20;
  const avoidThresh = 50;

  let mx = cx, my = cy, md = 0;

  const cfgBtn = document.getElementById('cfgBtn');
  const panel = document.getElementById('panel');
  cfgBtn.onclick = () => panel.classList.toggle('open');

  const cntRng = document.getElementById('cntRng');
  const cntVal = document.getElementById('cntVal');
  const szRng = document.getElementById('szRng');
  const szVal = document.getElementById('szVal');

  function rand(min, max) {
    return Math.random() * (max - min) + min;
  }

  class Impulse {
    constructor(x, y) {
      this.x = x;
      this.y = y;
      this.ax = 0;
      this.ay = 0;
      this.vx = rand(-0.6, 0.6);
      this.vy = rand(-0.6, 0.6);
      this.r = 1;
    }

    step() {
      this.x += this.vx;
      this.y += this.vy;
      if (this.x + this.r >= w || this.x <= this.r) { this.vx = 0; this.ax = 0; }
      if (this.y + this.r >= h || this.y <= this.r) { this.vy = 0; this.ay = 0; }
      if (this.x + this.r >= w) this.x = w - this.r;
      if (this.x <= this.r) this.x = this.r;
      if (this.y + this.r >= h) this.y = h - this.r;
      if (this.y <= this.r) this.y = this.r;

      if (md) {
        this.vx += (mx - this.x) * 0.03;
        this.vy += (my - this.y) * 0.03;
      }

      this.ax += rand(-0.4, 0.4);
      this.ay += rand(-0.4, 0.4);
      this.vx += this.ax;
      this.vy += this.ay;
      this.ax *= Math.abs(this.ax) > maxa ? 0.75 : 1;
      this.ay *= Math.abs(this.ay) > maxa ? 0.75 : 1;
      this.vx *= Math.abs(this.vx) > maxv ? 0.75 : 1;
      this.vy *= Math.abs(this.vy) > maxv ? 0.75 : 1;
    }
  }

  class Entity {
    constructor(opt) {
      this.i = opt.i;
      this.x = opt.x;
      this.y = opt.y;
      this.vx = 0;
      this.vy = 0;
      this.av = 0;
      this.rot = 0;
      this.radius = opt.radius;
      this.attractor = opt.attractor;
      this.damp = opt.damp;
    }

    step() {
      this.vx = (this.attractor.x - this.x) * this.damp;
      this.vy = (this.attractor.y - this.y) * this.damp;
      this.x += this.vx;
      this.y += this.vy;
      this.av = (Math.abs(this.vx) + Math.abs(this.vy)) * 0.5;
      this.rot = Math.atan2(this.attractor.y - this.y, this.attractor.x - this.x);
    }
  }

  class Branch {
    constructor(chain, attractor) {
      this.chain = chain;
      this.avoiding = 0;
      this.entities = [];
      for (let i = 0; i < entityCount; i++) {
        this.entities.push(new Entity({
          i,
          x: attractor.x,
          y: attractor.y,
          radius: 1 + ((entityCount - i) / entityCount) * 5,
          damp: 0.2,
          attractor: i === 0 ? attractor : this.entities[i - 1]
        }));
      }
    }

    step(chains) {
      let i = chains.length;
      while (i--) {
        const impulse = this.chain.impulse;
        const oImpulse = chains[i].impulse;
        const dx = oImpulse.x - impulse.x;
        const dy = oImpulse.y - impulse.y;
        const dist = Math.hypot(dx, dy);
        if (!md && impulse !== oImpulse && dist < avoidThresh) {
          impulse.ax = 0;
          impulse.ay = 0;
          impulse.vx -= dx * 0.1;
          impulse.vy -= dy * 0.1;
          this.avoiding = avoidTick;
        }
      }

      for (let e = 0; e < this.entities.length; e++) {
        this.entities[e].step();
      }
      if (this.avoiding > 0) this.avoiding--;
    }

    draw() {
      c.beginPath();
      c.moveTo(this.entities[0].x, this.entities[0].y);
      for (let i = 1; i < this.entities.length; i++) {
        c.lineTo(this.entities[i].x, this.entities[i].y);
      }
      c.strokeStyle = `hsla(${md ? 120 : (this.avoiding ? 0 : 200)}, 70%, 60%, 0.3)`;
      c.lineWidth = 1;
      c.stroke();

      for (let i = 0; i < this.entities.length; i++) {
        const entity = this.entities[i];
        c.save();
        c.translate(entity.x, entity.y);
        c.rotate(entity.rot);
        if (entity.i === 0) {
          c.fillStyle = md ? '#6c6' : (this.avoiding ? '#c66' : '#6bf');
        } else {
          const light = Math.min(50, 5 + (entity.av / maxv) * 20);
          const alpha = (entityCount - i) / entityCount;
          c.fillStyle = `hsla(${md ? 120 : (this.avoiding ? 0 : 200)}, 70%, ${light.toFixed(1)}%, ${alpha.toFixed(3)})`;
        }
        const side = entity.radius * radiusTimes;
        c.fillRect(-entity.radius, -entity.radius, side, side);
        c.restore();
      }
    }
  }

  class Chain {
    constructor(sx, sy) {
      this.impulse = new Impulse(sx, sy);
      this.branch = new Branch(this, this.impulse);
    }

    step(chains) {
      this.impulse.step();
      this.branch.step(chains);
    }

    draw() {
      this.branch.draw();
    }
  }

  const chains = [];
  function syncChainCount(n) {
    chainCount = n;
    while (chains.length < n) {
      chains.push(new Chain(rand(w * 0.1, w * 0.9), rand(h * 0.1, h * 0.9)));
    }
    if (chains.length > n) chains.length = n;
  }
  syncChainCount(chainCount);

  // Warm up so trails are immediately elongated on frame 1
  for (let t = 0; t < 40; t++) {
    for (let i = 0; i < chains.length; i++) chains[i].step(chains);
  }

  cntRng.oninput = () => {
    const n = Number(cntRng.value);
    cntVal.textContent = String(n);
    syncChainCount(n);
  };
  szRng.oninput = () => {
    radiusTimes = Number(szRng.value);
    szVal.textContent = String(radiusTimes);
  };

  window.addEventListener('mousedown', e => {
    if (e.target.closest('.hud')) return;
    mx = e.clientX;
    my = e.clientY;
    md = 1;
  });
  window.addEventListener('mouseup', () => { md = 0; });
  window.addEventListener('mousemove', e => {
    mx = e.clientX;
    my = e.clientY;
  });

  function loop() {
    requestAnimationFrame(loop);

    c.globalCompositeOperation = 'destination-out';
    c.fillStyle = 'rgba(0, 0, 0, 1)';
    c.fillRect(0, 0, w, h);
    c.globalCompositeOperation = 'lighter';

    for (let i = 0; i < chains.length; i++) chains[i].step(chains);
    for (let i = 0; i < chains.length; i++) chains[i].draw();

    c.globalCompositeOperation = 'source-over';
  }
  requestAnimationFrame(loop);
})();

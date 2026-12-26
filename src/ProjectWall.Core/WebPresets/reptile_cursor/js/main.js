(() => {
  'use strict';

  const canvas = document.getElementById('c');
  const ctx = canvas.getContext('2d');

  let W = 1, H = 1, dpr = 1;
  function resize() {
    dpr = Math.min(2, window.devicePixelRatio || 1);
    W = Math.max(1, window.innerWidth);
    H = Math.max(1, window.innerHeight);
    canvas.width = Math.max(1, Math.round(W * dpr));
    canvas.height = Math.max(1, Math.round(H * dpr));
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.strokeStyle = '#ffffff';
    ctx.fillStyle = '#ffffff';
    ctx.lineWidth = 1.5;
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';
  }
  window.addEventListener('resize', resize);
  resize();

  const pointer = { x: W * 0.76, y: H * 0.36 };
  let lastMouseX = null;
  let lastMouseY = null;
  let mouseStillTime = 0;
  const MOUSE_STILL_THRESHOLD = 5000;

  window.addEventListener('mousemove', e => {
    if (lastMouseX !== null && lastMouseY !== null) {
      if (Math.abs(e.clientX - lastMouseX) > 1 || Math.abs(e.clientY - lastMouseY) > 1) {
        mouseStillTime = 0;
      }
    }
    lastMouseX = e.clientX;
    lastMouseY = e.clientY;
    pointer.x = e.clientX;
    pointer.y = e.clientY;
  });

  window.addEventListener('mousedown', e => {
    pointer.x = e.clientX;
    pointer.y = e.clientY;
    mouseStillTime = 0;
  });

  class Segment {
    constructor(parent, size, angle, range, stiffness) {
      this.isSegment = true;
      this.parent = parent;
      if (Array.isArray(parent.children)) parent.children.push(this);
      this.children = [];
      this.size = size;
      this.relAngle = angle;
      this.defAngle = angle;
      this.absAngle = parent.absAngle + angle;
      this.range = range;
      this.stiffness = stiffness;
      this.x = parent.x;
      this.y = parent.y;
      this.updateRelative(false, true);
    }

    updateRelative(iter, flex) {
      this.relAngle = this.relAngle - 2 * Math.PI * Math.floor((this.relAngle - this.defAngle) / (2 * Math.PI) + 0.5);
      if (flex) {
        this.relAngle = Math.min(
          this.defAngle + this.range / 2,
          Math.max(this.defAngle - this.range / 2, (this.relAngle - this.defAngle) / this.stiffness + this.defAngle)
        );
      }
      this.absAngle = this.parent.absAngle + this.relAngle;
      this.x = this.parent.x + Math.cos(this.absAngle) * this.size;
      this.y = this.parent.y + Math.sin(this.absAngle) * this.size;
      if (iter) {
        for (let i = 0; i < this.children.length; i++) {
          this.children[i].updateRelative(iter, flex);
        }
      }
    }

    draw(iter) {
      ctx.beginPath();
      ctx.moveTo(this.parent.x, this.parent.y);
      ctx.lineTo(this.x, this.y);
      ctx.stroke();
      if (iter) {
        for (let i = 0; i < this.children.length; i++) {
          this.children[i].draw(true);
        }
      }
    }

    follow(iter) {
      const px = this.parent.x;
      const py = this.parent.y;
      const dist = Math.hypot(this.x - px, this.y - py);
      if (dist > 0.0001) {
        this.x = px + (this.size * (this.x - px)) / dist;
        this.y = py + (this.size * (this.y - py)) / dist;
      }
      this.absAngle = Math.atan2(this.y - py, this.x - px);
      this.relAngle = this.absAngle - this.parent.absAngle;
      this.updateRelative(false, true);
      if (iter) {
        for (let i = 0; i < this.children.length; i++) {
          this.children[i].follow(true);
        }
      }
    }
  }

  class LimbSystem {
    constructor(end, length, speed, creature) {
      this.end = end;
      this.length = Math.max(1, length);
      this.creature = creature;
      this.speed = speed;
      creature.systems.push(this);
      this.nodes = [];
      let node = end;
      for (let i = 0; i < length; i++) {
        this.nodes.unshift(node);
        node = node.parent;
        if (!node || !node.isSegment) {
          this.length = i + 1;
          break;
        }
      }
      this.hip = this.nodes[0].parent;
    }

    moveTo(x, y) {
      this.nodes[0].updateRelative(true, true);
      const dist = Math.hypot(x - this.end.x, y - this.end.y);
      let len = Math.max(0, dist - this.speed);
      for (let i = this.nodes.length - 1; i >= 0; i--) {
        const node = this.nodes[i];
        const ang = Math.atan2(node.y - y, node.x - x);
        node.x = x + len * Math.cos(ang);
        node.y = y + len * Math.sin(ang);
        x = node.x;
        y = node.y;
        len = node.size;
      }
      for (let i = 0; i < this.nodes.length; i++) {
        const node = this.nodes[i];
        node.absAngle = Math.atan2(node.y - node.parent.y, node.x - node.parent.x);
        node.relAngle = node.absAngle - node.parent.absAngle;
        for (let ii = 0; ii < node.children.length; ii++) {
          const childNode = node.children[ii];
          if (!this.nodes.includes(childNode)) {
            childNode.updateRelative(true, false);
          }
        }
      }
    }

    update(x, y) {
      this.moveTo(x, y);
    }
  }

  class LegSystem extends LimbSystem {
    constructor(end, length, speed, creature) {
      super(end, length, speed, creature);
      this.goalX = end.x;
      this.goalY = end.y;
      this.step = 0;
      this.forwardness = 0;
      this.reach = 0.9 * Math.hypot(this.end.x - this.hip.x, this.end.y - this.hip.y);
      let relAngle = this.creature.absAngle - Math.atan2(this.end.y - this.hip.y, this.end.x - this.hip.x);
      relAngle -= 2 * Math.PI * Math.floor(relAngle / (2 * Math.PI) + 0.5);
      this.swing = -relAngle + (2 * (relAngle < 0 ? 1 : 0) - 1) * (Math.PI / 2);
      this.swingOffset = this.creature.absAngle - this.hip.absAngle;
    }

    update() {
      this.moveTo(this.goalX, this.goalY);
      if (this.step === 0) {
        const dist = Math.hypot(this.end.x - this.goalX, this.end.y - this.goalY);
        if (dist > 1) {
          this.step = 1;
          this.goalX = this.hip.x + this.reach * Math.cos(this.swing + this.hip.absAngle + this.swingOffset) + (2 * Math.random() - 1) * (this.reach / 2);
          this.goalY = this.hip.y + this.reach * Math.sin(this.swing + this.hip.absAngle + this.swingOffset) + (2 * Math.random() - 1) * (this.reach / 2);
        }
      } else if (this.step === 1) {
        const theta = Math.atan2(this.end.y - this.hip.y, this.end.x - this.hip.x) - this.hip.absAngle;
        const dist = Math.hypot(this.end.x - this.hip.x, this.end.y - this.hip.y);
        const forwardness2 = dist * Math.cos(theta);
        const dF = this.forwardness - forwardness2;
        this.forwardness = forwardness2;
        if (dF * dF < 1) {
          this.step = 0;
          this.goalX = this.hip.x + (this.end.x - this.hip.x);
          this.goalY = this.hip.y + (this.end.y - this.hip.y);
        }
      }
    }
  }

  class Creature {
    constructor(x, y, angle, fAccel, fFric, fRes, fThresh, rAccel, rFric, rRes, rThresh) {
      this.x = x;
      this.y = y;
      this.absAngle = angle;
      this.fSpeed = 0;
      this.fAccel = fAccel;
      this.fFric = fFric;
      this.fRes = fRes;
      this.fThresh = fThresh;
      this.rSpeed = 0;
      this.rAccel = rAccel;
      this.rFric = rFric;
      this.rRes = rRes;
      this.rThresh = rThresh;
      this.speed = 0;
      this.children = [];
      this.systems = [];
      this.randomTarget = null;
      this.randomTargetReachedThreshold = 18;
    }

    follow(x, y, render = true) {
      if (mouseStillTime > MOUSE_STILL_THRESHOLD) {
        if (!this.randomTarget || Math.hypot(this.x - this.randomTarget.x, this.y - this.randomTarget.y) < this.randomTargetReachedThreshold) {
          this.randomTarget = {
            x: W * (0.12 + Math.random() * 0.76),
            y: H * (0.14 + Math.random() * 0.72)
          };
        }
        x = this.randomTarget.x;
        y = this.randomTarget.y;
      } else {
        this.randomTarget = null;
      }

      const dist = Math.hypot(this.x - x, this.y - y);
      const angle = Math.atan2(y - this.y, x - this.x);
      let accel = this.fAccel;
      if (this.systems.length > 0) {
        let grounded = 0;
        for (let i = 0; i < this.systems.length; i++) {
          if (this.systems[i].step === 0) grounded++;
        }
        accel *= grounded / this.systems.length;
      }

      this.fSpeed += accel * (dist > this.fThresh ? 1 : 0);
      this.fSpeed *= 1 - this.fRes;
      this.speed = Math.max(0, this.fSpeed - this.fFric);

      let dif = this.absAngle - angle;
      dif -= 2 * Math.PI * Math.floor(dif / (2 * Math.PI) + 0.5);
      if (Math.abs(dif) > this.rThresh && dist > this.fThresh) {
        this.rSpeed -= this.rAccel * (2 * (dif > 0 ? 1 : 0) - 1);
      }
      this.rSpeed *= 1 - this.rRes;
      if (Math.abs(this.rSpeed) > this.rFric) {
        this.rSpeed -= this.rFric * (2 * (this.rSpeed > 0 ? 1 : 0) - 1);
      } else {
        this.rSpeed = 0;
      }

      this.absAngle += this.rSpeed;
      this.absAngle -= 2 * Math.PI * Math.floor(this.absAngle / (2 * Math.PI) + 0.5);
      this.x += this.speed * Math.cos(this.absAngle);
      this.y += this.speed * Math.sin(this.absAngle);

      this.absAngle += Math.PI;
      for (let i = 0; i < this.children.length; i++) {
        this.children[i].follow(true);
      }
      for (let i = 0; i < this.systems.length; i++) {
        this.systems[i].update(x, y);
      }
      this.absAngle -= Math.PI;
      if (render) this.draw(true);
    }

    draw(iter) {
      const r = 4;
      ctx.beginPath();
      ctx.arc(this.x, this.y, r, Math.PI / 4 + this.absAngle, 7 * Math.PI / 4 + this.absAngle);
      ctx.moveTo(this.x + r * Math.cos(7 * Math.PI / 4 + this.absAngle), this.y + r * Math.sin(7 * Math.PI / 4 + this.absAngle));
      ctx.lineTo(this.x + r * Math.cos(this.absAngle) * Math.SQRT2, this.y + r * Math.sin(this.absAngle) * Math.SQRT2);
      ctx.lineTo(this.x + r * Math.cos(Math.PI / 4 + this.absAngle), this.y + r * Math.sin(Math.PI / 4 + this.absAngle));
      ctx.stroke();
      if (iter) {
        for (let i = 0; i < this.children.length; i++) {
          this.children[i].draw(true);
        }
      }
    }
  }

  function buildReptile(size, legPairs, tailCount, startX, startY, startAngle) {
    const s = size;
    const critter = new Creature(
      startX, startY, startAngle + Math.PI,
      s * 10, s * 2, 0.5, 16,
      0.5, 0.085, 0.5, 0.3
    );

    let spinal = critter;
    for (let i = 0; i < 6; i++) {
      spinal = new Segment(spinal, s * 4, 0, (Math.PI * 2) / 3, 1.1);
      for (let ii = -1; ii <= 1; ii += 2) {
        let node = new Segment(spinal, s * 3, ii, 0.1, 2);
        for (let iii = 0; iii < 3; iii++) {
          node = new Segment(node, s * 0.1, -ii * 0.1, 0.1, 2);
        }
      }
    }

    for (let i = 0; i < legPairs; i++) {
      if (i > 0) {
        for (let ii = 0; ii < 6; ii++) {
          spinal = new Segment(spinal, s * 4, 0, 1.571, 1.5);
          for (let iii = -1; iii <= 1; iii += 2) {
            let node = new Segment(spinal, s * 3, iii * 1.571, 0.1, 1.5);
            for (let iv = 0; iv < 3; iv++) {
              node = new Segment(node, s * 3, -iii * 0.3, 0.1, 2);
            }
          }
        }
      }
      for (let ii = -1; ii <= 1; ii += 2) {
        let node = new Segment(spinal, s * 12, ii * 0.785, 0, 8);
        node = new Segment(node, s * 16, -ii * 0.785, 6.28, 1);
        node = new Segment(node, s * 16, ii * 1.571, Math.PI, 2);
        for (let iii = 0; iii < 4; iii++) {
          new Segment(node, s * 4, (iii / 3 - 0.5) * 1.571, 0.1, 4);
        }
        new LegSystem(node, 3, s * 12, critter);
      }
    }

    for (let i = 0; i < tailCount; i++) {
      spinal = new Segment(spinal, s * 4, 0, (Math.PI * 2) / 3, 1.1);
      for (let ii = -1; ii <= 1; ii += 2) {
        let node = new Segment(spinal, s * 3, ii, 0.1, 2);
        for (let iii = 0; iii < 3; iii++) {
          node = new Segment(node, s * 3 * ((tailCount - i) / tailCount), -ii * 0.1, 0.1, 2);
        }
      }
    }

    critter.absAngle = startAngle;
    return critter;
  }

  const startX = W * 0.48, startY = H * 0.62;
  const startAngle = Math.atan2(pointer.y - startY, pointer.x - startX);
  const reptile = buildReptile(2.6, 5, 45, startX, startY, startAngle);
  for (let w = 0; w < 14; w++) {
    reptile.follow(pointer.x, pointer.y, false);
  }

  let acc = 0;
  let lastT = performance.now();
  const STEP_MS = 33;

  function loop(now) {
    const dt = Math.min(66, Math.max(0, now - lastT));
    lastT = now;
    acc += dt;

    if (acc >= STEP_MS) {
      acc %= STEP_MS;
      if (lastMouseX !== null && lastMouseY !== null) {
        if (Math.abs(pointer.x - lastMouseX) < 1 && Math.abs(pointer.y - lastMouseY) < 1) {
          mouseStillTime += STEP_MS;
        } else {
          mouseStillTime = 0;
        }
        lastMouseX = pointer.x;
        lastMouseY = pointer.y;
      }

      ctx.clearRect(0, 0, W, H);
      ctx.strokeStyle = '#ffffff';
      ctx.lineWidth = 1.5;
      reptile.follow(pointer.x, pointer.y, true);
    }

    requestAnimationFrame(loop);
  }
  requestAnimationFrame(loop);
})();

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
  const JUMP_GAP_THRESHOLD = 375; // 1.5x increase from 250px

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

  const landingRings = [];
  const glassCracks = [];
  let faceJumpTimer = 10 + Math.random() * 2;
  let screenShake = 0;

  function spawnGlassCrack(ix, iy) {
    const rays = [];
    const rayCount = 13 + ((Math.random() * 4) | 0);
    for (let i = 0; i < rayCount; i++) {
      const baseAng = (i / rayCount) * Math.PI * 2 + (Math.random() - 0.5) * 0.24;
      const maxLen = 170 + Math.random() * Math.min(W, H) * 0.36;
      const pts = [{ x: ix, y: iy }];
      const segs = 5;
      let cx = ix, cy = iy, ang = baseAng;
      for (let s = 1; s <= segs; s++) {
        const stepLen = (maxLen / segs) * (0.75 + Math.random() * 0.5);
        ang += (Math.random() - 0.5) * 0.36;
        cx += Math.cos(ang) * stepLen;
        cy += Math.sin(ang) * stepLen;
        pts.push({ x: cx, y: cy });
        if (s >= 2 && s <= 4 && Math.random() < 0.72) {
          const bAng = ang + (Math.random() < 0.5 ? 1 : -1) * (0.35 + Math.random() * 0.45);
          const bLen = stepLen * (0.9 + Math.random() * 0.9);
          rays.push([
            { x: cx, y: cy },
            { x: cx + Math.cos(bAng) * bLen * 0.55, y: cy + Math.sin(bAng) * bLen * 0.55 },
            { x: cx + Math.cos(bAng + (Math.random() - 0.5) * 0.25) * bLen, y: cy + Math.sin(bAng + (Math.random() - 0.5) * 0.25) * bLen }
          ]);
        }
      }
      rays.push(pts);
    }

    const rings = [];
    for (let r = 0; r < 4; r++) {
      const rad = 26 + r * 38 + Math.random() * 14;
      const ringPts = [];
      const steps = 16;
      for (let k = 0; k <= steps; k++) {
        const a = (k / steps) * Math.PI * 2;
        const rr = rad * (0.86 + Math.random() * 0.28);
        ringPts.push({ x: ix + Math.cos(a) * rr, y: iy + Math.sin(a) * rr });
      }
      rings.push(ringPts);
    }

    glassCracks.push({ x: ix, y: iy, rays, rings, life: 4.2, maxLife: 4.2 });
    screenShake = 1.0;
  }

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

    update(airborne) {
      if (airborne) {
        // Tuck legs smoothly underneath torso during leap
        const tuckX = this.hip.x + this.reach * 0.55 * Math.cos(this.swing + this.hip.absAngle + this.swingOffset - Math.PI * 0.25);
        const tuckY = this.hip.y + this.reach * 0.55 * Math.sin(this.swing + this.hip.absAngle + this.swingOffset - Math.PI * 0.25);
        this.goalX = tuckX;
        this.goalY = tuckY;
        this.step = 1;
        this.moveTo(this.goalX, this.goalY);
        return;
      }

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
      this.spine = [];
      this.randomTarget = null;
      this.randomTargetReachedThreshold = 18;

      // Jump / lunge state
      this.jumping = false;
      this.jumpT = 0;
      this.jumpDur = 0.44;
      this.jumpCooldown = 0;
      this.jumpZ = 0;
      this.jumpStartX = x;
      this.jumpStartY = y;
      this.jumpEndX = x;
      this.jumpEndY = y;

      // Random 10-12s jump-on-face state
      this.faceJumping = false;
      this.faceElapsed = 0;
      this.faceDur = 1.25;
      this.faceImpactFired = false;
      this.faceStartX = x;
      this.faceStartY = y;
      this.faceTargetX = W * 0.5;
      this.faceTargetY = H * 0.5;
      this.faceScale = 1;
    }

    startFaceJump() {
      this.jumping = false;
      this.faceJumping = true;
      this.faceElapsed = 0;
      this.faceImpactFired = false;
      this.faceStartX = this.x;
      this.faceStartY = this.y;
      this.faceTargetX = W * (0.38 + Math.random() * 0.24);
      this.faceTargetY = H * (0.36 + Math.random() * 0.24);
      this.absAngle = Math.atan2(this.faceTargetY - this.y, this.faceTargetX - this.x);
    }

    follow(x, y, dtSec, render = true) {
      const patrol = mouseStillTime > MOUSE_STILL_THRESHOLD;
      if (patrol) {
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

      if (render && !this.faceJumping) {
        faceJumpTimer -= dtSec;
        if (faceJumpTimer <= 0) {
          faceJumpTimer = 10 + Math.random() * 2;
          this.startFaceJump();
        }
      }

      this.jumpCooldown = Math.max(0, this.jumpCooldown - dtSec);
      const dist = Math.hypot(this.x - x, this.y - y);

      if (!this.faceJumping && !this.jumping && !patrol && dist > JUMP_GAP_THRESHOLD && this.jumpCooldown <= 0 && render) {
        this.jumping = true;
        this.jumpT = 0;
        this.jumpStartX = this.x;
        this.jumpStartY = this.y;
        const ang = Math.atan2(y - this.y, x - this.x);
        // Jump directly to cursor coordinates
        this.jumpEndX = x;
        this.jumpEndY = y;
        this.jumpDur = Math.min(0.62, Math.max(0.36, dist / 950));
        this.absAngle = ang;
      }

      if (this.faceJumping) {
        this.faceElapsed += dtSec;
        const p = this.faceElapsed / this.faceDur;
        if (p < 0.34) {
          const u = p / 0.34;
          const ease = u * u;
          this.x = this.faceStartX + (this.faceTargetX - this.faceStartX) * ease;
          this.y = this.faceStartY + (this.faceTargetY - this.faceStartY) * ease;
          this.faceScale = 1 + ease * 3.9;
          this.jumpZ = ease * 95;
        } else if (p < 0.66) {
          this.x = this.faceTargetX;
          this.y = this.faceTargetY;
          this.faceScale = 4.9 - ((p - 0.34) / 0.32) * 0.4;
          this.jumpZ = 95;
          if (!this.faceImpactFired) {
            this.faceImpactFired = true;
            spawnGlassCrack(this.faceTargetX, this.faceTargetY);
          }
        } else if (p < 1.0) {
          const u = (p - 0.66) / 0.34;
          const ease = 1 - Math.pow(1 - u, 2.2);
          this.faceScale = 4.5 - ease * 3.5;
          this.jumpZ = (1 - ease) * 95;
        } else {
          this.faceJumping = false;
          this.faceScale = 1;
          this.jumpZ = 0;
          this.jumpCooldown = 0.9;
          for (let i = 0; i < this.systems.length; i++) {
            this.systems[i].step = 0;
            this.systems[i].goalX = this.systems[i].end.x;
            this.systems[i].goalY = this.systems[i].end.y;
          }
        }
      } else if (this.jumping) {
        this.faceScale = 1;
        this.jumpT += dtSec / this.jumpDur;
        if (this.jumpT >= 1) {
          this.jumping = false;
          this.jumpZ = 0;
          this.jumpCooldown = 0.75;
          this.x = this.jumpEndX;
          this.y = this.jumpEndY;
          landingRings.push({ x: this.x, y: this.y, r: 8, alpha: 0.75 });
          for (let i = 0; i < this.systems.length; i++) {
            this.systems[i].step = 0;
            this.systems[i].goalX = this.systems[i].end.x;
            this.systems[i].goalY = this.systems[i].end.y;
          }
        } else {
          const ease = 1 - Math.pow(1 - this.jumpT, 2.2);
          this.x = this.jumpStartX + (this.jumpEndX - this.jumpStartX) * ease;
          this.y = this.jumpStartY + (this.jumpEndY - this.jumpStartY) * ease;
          this.jumpZ = Math.sin(this.jumpT * Math.PI) * 52;
        }
      } else {
        this.faceScale = 1;
        this.jumpZ = 0;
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
      }

      this.absAngle += Math.PI;
      for (let i = 0; i < this.children.length; i++) {
        this.children[i].follow(true);
      }
      for (let i = 0; i < this.systems.length; i++) {
        this.systems[i].update(this.jumping || this.faceJumping);
      }
      this.absAngle -= Math.PI;
      if (render) this.drawRealistic();
    }

    drawRealistic() {
      const zLift = this.jumpZ;
      const scale = this.faceJumping ? this.faceScale : (1 + zLift * 0.005);

      // Ground shadow underneath reptile (separates cleanly during jump)
      ctx.save();
      ctx.globalAlpha = Math.max(0.10, 0.48 - zLift * 0.004);
      ctx.strokeStyle = '#0f172a';
      ctx.lineWidth = 10;
      ctx.beginPath();
      for (let i = 0; i < this.spine.length; i++) {
        const pt = this.spine[i];
        const sx = pt.x + zLift * 0.35;
        const sy = pt.y + 8 + zLift * 0.65;
        if (i === 0) ctx.moveTo(sx, sy);
        else ctx.lineTo(sx, sy);
      }
      ctx.stroke();
      ctx.restore();

      ctx.save();
      if (zLift > 0.2 || scale > 1.01) {
        const liftY = this.faceJumping ? 0 : zLift * 0.72;
        ctx.translate(this.x, this.y - liftY);
        ctx.scale(scale, scale);
        ctx.translate(-this.x, -this.y);
      }

      // Draw articulated muscular legs + claws first (under torso contour)
      for (let i = 0; i < this.systems.length; i++) {
        const sys = this.systems[i];
        const nodes = sys.nodes;
        if (nodes.length < 2) continue;

        ctx.strokeStyle = '#475569';
        ctx.lineWidth = 5.2;
        ctx.beginPath();
        ctx.moveTo(sys.hip.x, sys.hip.y);
        for (let n = 0; n < nodes.length; n++) ctx.lineTo(nodes[n].x, nodes[n].y);
        ctx.stroke();

        ctx.strokeStyle = '#cbd5e1';
        ctx.lineWidth = 2.0;
        ctx.beginPath();
        ctx.moveTo(sys.hip.x, sys.hip.y);
        for (let n = 0; n < nodes.length; n++) ctx.lineTo(nodes[n].x, nodes[n].y);
        ctx.stroke();

        // Joint caps & clawed toes
        const foot = sys.end;
        for (let c = 0; c < foot.children.length; c++) {
          const claw = foot.children[c];
          ctx.strokeStyle = '#94a3b8';
          ctx.lineWidth = 1.4;
          ctx.beginPath();
          ctx.moveTo(foot.x, foot.y);
          ctx.lineTo(claw.x, claw.y);
          ctx.stroke();
        }
      }

      // Tapered organic scaled body polygon along spine
      const leftPts = [];
      const rightPts = [];
      const total = this.spine.length;
      for (let i = 0; i < total; i++) {
        const cur = this.spine[i];
        const prev = i === 0 ? this : this.spine[i - 1];
        const ang = cur.absAngle ?? Math.atan2(cur.y - prev.y, cur.x - prev.x);
        const u = i / Math.max(1, total - 1);
        let halfW;
        if (u < 0.14) halfW = 5 + u * 45;
        else if (u < 0.48) halfW = 11.5 - (u - 0.14) * 5;
        else halfW = Math.max(1.2, 9.8 * Math.pow(1 - (u - 0.48) / 0.52, 1.35));

        const nx = -Math.sin(ang) * halfW;
        const ny = Math.cos(ang) * halfW;
        leftPts.push({ x: cur.x + nx, y: cur.y + ny });
        rightPts.push({ x: cur.x - nx, y: cur.y - ny });
      }

      if (leftPts.length > 2) {
        ctx.beginPath();
        ctx.moveTo(leftPts[0].x, leftPts[0].y);
        for (let i = 1; i < leftPts.length; i++) ctx.lineTo(leftPts[i].x, leftPts[i].y);
        for (let i = rightPts.length - 1; i >= 0; i--) ctx.lineTo(rightPts[i].x, rightPts[i].y);
        ctx.closePath();
        const grad = ctx.createLinearGradient(this.x, this.y, rightPts[rightPts.length - 1].x, rightPts[rightPts.length - 1].y);
        grad.addColorStop(0, '#334155');
        grad.addColorStop(0.45, '#1e293b');
        grad.addColorStop(1, '#0f172a');
        ctx.fillStyle = grad;
        ctx.fill();
        ctx.strokeStyle = 'rgba(226, 232, 240, 0.72)';
        ctx.lineWidth = 1.4;
        ctx.stroke();
      }

      // Dorsal ridge & subtle scale ribs
      ctx.strokeStyle = 'rgba(148, 163, 184, 0.42)';
      ctx.lineWidth = 1.1;
      for (let i = 2; i < total - 2; i += 2) {
        ctx.beginPath();
        ctx.moveTo(leftPts[i].x * 0.65 + this.spine[i].x * 0.35, leftPts[i].y * 0.65 + this.spine[i].y * 0.35);
        ctx.lineTo(rightPts[i].x * 0.65 + this.spine[i].x * 0.35, rightPts[i].y * 0.65 + this.spine[i].y * 0.35);
        ctx.stroke();
      }

      ctx.strokeStyle = '#e2e8f0';
      ctx.lineWidth = 2.1;
      ctx.beginPath();
      ctx.moveTo(this.x, this.y);
      for (let i = 0; i < total; i++) {
        ctx.lineTo(this.spine[i].x, this.spine[i].y);
      }
      ctx.stroke();

      // Sculpted reptilian head with glowing cyan/amber slit eyes
      const ha = this.absAngle;
      ctx.save();
      ctx.translate(this.x, this.y);
      ctx.rotate(ha);

      ctx.beginPath();
      ctx.moveTo(18, 0);
      ctx.quadraticCurveTo(10, -8, -4, -9.5);
      ctx.lineTo(-10, -5);
      ctx.lineTo(-10, 5);
      ctx.lineTo(-4, 9.5);
      ctx.quadraticCurveTo(10, 8, 18, 0);
      ctx.closePath();
      ctx.fillStyle = '#1e293b';
      ctx.fill();
      ctx.strokeStyle = '#f8fafc';
      ctx.lineWidth = 1.6;
      ctx.stroke();

      // Glowing reptile eyes
      ctx.fillStyle = (this.jumping || this.faceJumping) ? '#facc15' : '#38bdf8';
      ctx.beginPath();
      ctx.ellipse(3, -5.2, 2.4, 1.3, 0.25, 0, Math.PI * 2);
      ctx.ellipse(3, 5.2, 2.4, 1.3, -0.25, 0, Math.PI * 2);
      ctx.fill();

      ctx.restore();
      ctx.restore();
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
    critter.spine.push(critter);
    for (let i = 0; i < 6; i++) {
      spinal = new Segment(spinal, s * 4, 0, (Math.PI * 2) / 3, 1.1);
      critter.spine.push(spinal);
    }

    for (let i = 0; i < legPairs; i++) {
      if (i > 0) {
        for (let ii = 0; ii < 6; ii++) {
          spinal = new Segment(spinal, s * 4, 0, 1.571, 1.5);
          critter.spine.push(spinal);
        }
      }
      for (let ii = -1; ii <= 1; ii += 2) {
        let node = new Segment(spinal, s * 11, ii * 0.785, 0, 8);
        node = new Segment(node, s * 15, -ii * 0.785, 6.28, 1);
        node = new Segment(node, s * 15, ii * 1.571, Math.PI, 2);
        for (let iii = 0; iii < 3; iii++) {
          new Segment(node, s * 4.5, (iii / 2 - 0.5) * 1.25, 0.1, 4);
        }
        new LegSystem(node, 3, s * 12, critter);
      }
    }

    for (let i = 0; i < tailCount; i++) {
      spinal = new Segment(spinal, s * 4, 0, (Math.PI * 2) / 3, 1.1);
      critter.spine.push(spinal);
    }

    critter.absAngle = startAngle;
    return critter;
  }

  const startX = W * 0.48, startY = H * 0.62;
  const startAngle = Math.atan2(pointer.y - startY, pointer.x - startX);
  const reptile = buildReptile(2.6, 5, 40, startX, startY, startAngle);
  for (let w = 0; w < 14; w++) {
    reptile.follow(pointer.x, pointer.y, 0.033, false);
  }

  let acc = 0;
  let lastT = performance.now();
  const STEP_MS = 28;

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

      screenShake = Math.max(0, screenShake - (STEP_MS / 1000) * 3.8);
      ctx.save();
      if (screenShake > 0.01) {
        const mag = screenShake * 11;
        ctx.translate((Math.random() - 0.5) * mag, (Math.random() - 0.5) * mag);
      }

      for (let i = landingRings.length - 1; i >= 0; i--) {
        const rg = landingRings[i];
        rg.r += 2.6;
        rg.alpha -= 0.035;
        if (rg.alpha <= 0) { landingRings.splice(i, 1); continue; }
        ctx.strokeStyle = `rgba(56, 189, 248, ${rg.alpha.toFixed(2)})`;
        ctx.lineWidth = 1.6;
        ctx.beginPath();
        ctx.arc(rg.x, rg.y, rg.r, 0, Math.PI * 2);
        ctx.stroke();
      }

      reptile.follow(pointer.x, pointer.y, STEP_MS / 1000, true);

      // Cracked glass impact overlay on screen
      for (let cIdx = glassCracks.length - 1; cIdx >= 0; cIdx--) {
        const gc = glassCracks[cIdx];
        gc.life -= STEP_MS / 1000;
        if (gc.life <= 0) {
          glassCracks.splice(cIdx, 1);
          continue;
        }
        const alpha = Math.min(1, gc.life / 1.4);

        const impactGlow = ctx.createRadialGradient(gc.x, gc.y, 1, gc.x, gc.y, 85);
        impactGlow.addColorStop(0, `rgba(224, 242, 254, ${(alpha * 0.36).toFixed(3)})`);
        impactGlow.addColorStop(0.35, `rgba(148, 163, 184, ${(alpha * 0.14).toFixed(3)})`);
        impactGlow.addColorStop(1, 'rgba(0, 0, 0, 0)');
        ctx.fillStyle = impactGlow;
        ctx.beginPath();
        ctx.arc(gc.x, gc.y, 85, 0, Math.PI * 2);
        ctx.fill();

        // Dark refraction edge shadow
        ctx.strokeStyle = `rgba(2, 6, 23, ${(alpha * 0.72).toFixed(3)})`;
        ctx.lineWidth = 3.0;
        for (const pts of gc.rays) {
          ctx.beginPath();
          pts.forEach((pt, idx) => idx === 0 ? ctx.moveTo(pt.x + 1.5, pt.y + 1.5) : ctx.lineTo(pt.x + 1.5, pt.y + 1.5));
          ctx.stroke();
        }

        // Sharp white-cyan shattered glass fractures
        ctx.strokeStyle = `rgba(224, 242, 254, ${(alpha * 0.88).toFixed(3)})`;
        ctx.lineWidth = 1.45;
        for (const pts of gc.rays) {
          ctx.beginPath();
          pts.forEach((pt, idx) => idx === 0 ? ctx.moveTo(pt.x, pt.y) : ctx.lineTo(pt.x, pt.y));
          ctx.stroke();
        }

        ctx.strokeStyle = `rgba(186, 230, 253, ${(alpha * 0.56).toFixed(3)})`;
        ctx.lineWidth = 1.05;
        for (const rPts of gc.rings) {
          ctx.beginPath();
          rPts.forEach((pt, idx) => idx === 0 ? ctx.moveTo(pt.x, pt.y) : ctx.lineTo(pt.x, pt.y));
          ctx.closePath();
          ctx.stroke();
        }
      }

      ctx.restore();
    }

    requestAnimationFrame(loop);
  }
  requestAnimationFrame(loop);
})();

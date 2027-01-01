(() => {
  'use strict';

  const canvas = document.getElementById('glCanvas');
  const gl = canvas.getContext('webgl2', { antialias: true, alpha: false, powerPreference: 'high-performance' });
  if (!gl) return;

  const THEMES = {
    prism: {
      chassis: [0.075, 0.088, 0.128],
      bgInner: [0.065, 0.105, 0.215],
      bgOuter: [0.015, 0.020, 0.045],
      specular: 0.72,
      emissiveBoost: 0.14,
      fresnel: 0.34,
      faces: [
        [0.92, 0.95, 0.99], // +Y Pearl Silver
        [0.98, 0.73, 0.16], // -Y Solar Amber
        [0.05, 0.78, 0.62], // +Z Emerald Mint
        [0.24, 0.56, 0.98], // -Z Sapphire Sky
        [0.96, 0.25, 0.44], // +X Coral Rose
        [0.64, 0.34, 0.96]  // -X Electric Violet
      ]
    },
    neon: {
      chassis: [0.035, 0.042, 0.065],
      bgInner: [0.045, 0.065, 0.165],
      bgOuter: [0.008, 0.010, 0.028],
      specular: 0.85,
      emissiveBoost: 0.32,
      fresnel: 0.48,
      faces: [
        [0.82, 0.96, 1.00], // +Y Ice Cyan
        [1.00, 0.52, 0.12], // -Y Hyper Orange
        [0.08, 0.92, 0.95], // +Z Neon Cyan
        [0.52, 0.36, 1.00], // -Z Ultraviolet
        [0.98, 0.20, 0.84], // +X Plasma Magenta
        [0.42, 0.98, 0.32]  // -X Acid Lime
      ]
    },
    metallic: {
      chassis: [0.095, 0.105, 0.125],
      bgInner: [0.095, 0.085, 0.135],
      bgOuter: [0.018, 0.020, 0.032],
      specular: 0.98,
      emissiveBoost: 0.08,
      fresnel: 0.28,
      faces: [
        [0.88, 0.90, 0.94], // +Y Platinum
        [0.92, 0.72, 0.28], // -Y Champagne Gold
        [0.14, 0.68, 0.56], // +Z Anodized Teal
        [0.20, 0.44, 0.84], // -Z Cobalt Alloy
        [0.84, 0.32, 0.24], // +X Copper Ruby
        [0.78, 0.50, 0.36]  // -X Rose Bronze
      ]
    },
    arctic: {
      chassis: [0.085, 0.135, 0.205],
      bgInner: [0.065, 0.145, 0.245],
      bgOuter: [0.012, 0.026, 0.055],
      specular: 0.80,
      emissiveBoost: 0.20,
      fresnel: 0.54,
      faces: [
        [0.95, 0.98, 1.00], // +Y Glacier Frost
        [0.56, 0.88, 0.98], // -Y Cryo Sky
        [0.22, 0.82, 0.86], // +Z Aurora Aqua
        [0.26, 0.48, 0.92], // -Z Deep Fjord
        [0.68, 0.54, 0.96], // +X Amethyst Ice
        [0.78, 0.86, 0.96]  // -X Silver Mist
      ]
    }
  };

  const config = {
    order: 3,
    theme: THEMES.prism,
    scale: 1.0,
    speed: 1.0,
    intensity: 1.0,
    cursorReactive: true,
    autoShowcase: false,
    sfxEnabled: true
  };

  // Web Audio tactile speedcube click synthesizer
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

  function playSnapClick(pitchScale = 1.0) {
    if (!config.sfxEnabled) return;
    const ac = ensureAudio();
    if (!ac || ac.state !== 'running') return;
    const now = ac.currentTime;
    const osc = ac.createOscillator();
    const gain = ac.createGain();
    osc.type = 'triangle';
    osc.frequency.setValueAtTime(240 * pitchScale, now);
    osc.frequency.exponentialRampToValueAtTime(75 * pitchScale, now + 0.045);
    gain.gain.setValueAtTime(0.08, now);
    gain.gain.exponentialRampToValueAtTime(0.0008, now + 0.05);
    osc.connect(gain);
    gain.connect(ac.destination);
    osc.start(now);
    osc.stop(now + 0.055);
  }

  // Column-major 4x4 matrix math
  function mat4Identity(out = new Float32Array(16)) {
    out.fill(0);
    out[0] = out[5] = out[10] = out[15] = 1;
    return out;
  }

  function mat4Mul(a, b, out = new Float32Array(16)) {
    for (let c = 0; c < 4; c++) {
      const b0 = b[c * 4], b1 = b[c * 4 + 1], b2 = b[c * 4 + 2], b3 = b[c * 4 + 3];
      out[c * 4]     = a[0] * b0 + a[4] * b1 + a[8]  * b2 + a[12] * b3;
      out[c * 4 + 1] = a[1] * b0 + a[5] * b1 + a[9]  * b2 + a[13] * b3;
      out[c * 4 + 2] = a[2] * b0 + a[6] * b1 + a[10] * b2 + a[14] * b3;
      out[c * 4 + 3] = a[3] * b0 + a[7] * b1 + a[11] * b2 + a[15] * b3;
    }
    return out;
  }

  function mat4Perspective(fovRad, aspect, near, far) {
    const f = 1.0 / Math.tan(fovRad * 0.5);
    const nf = 1.0 / (near - far);
    const out = new Float32Array(16);
    out[0] = f / aspect;
    out[5] = f;
    out[10] = (far + near) * nf;
    out[11] = -1;
    out[14] = 2 * far * near * nf;
    return out;
  }

  function mat4LookAt(eye, target, up) {
    let zx = eye[0] - target[0], zy = eye[1] - target[1], zz = eye[2] - target[2];
    let zLen = Math.hypot(zx, zy, zz) || 1;
    zx /= zLen; zy /= zLen; zz /= zLen;

    let xx = up[1] * zz - up[2] * zy;
    let xy = up[2] * zx - up[0] * zz;
    let xz = up[0] * zy - up[1] * zx;
    let xLen = Math.hypot(xx, xy, xz) || 1;
    xx /= xLen; xy /= xLen; xz /= xLen;

    const yx = zy * xz - zz * xy;
    const yy = zz * xx - zx * xz;
    const yz = zx * xy - zy * xx;

    const out = new Float32Array(16);
    out[0] = xx; out[4] = xy; out[8]  = xz; out[12] = -(xx * eye[0] + xy * eye[1] + xz * eye[2]);
    out[1] = yx; out[5] = yy; out[9]  = yz; out[13] = -(yx * eye[0] + yy * eye[1] + yz * eye[2]);
    out[2] = zx; out[6] = zy; out[10] = zz; out[14] = -(zx * eye[0] + zy * eye[1] + zz * eye[2]);
    out[15] = 1;
    return out;
  }

  function mat4Invert(m) {
    const out = new Float32Array(16);
    const m00 = m[0], m01 = m[1], m02 = m[2], m03 = m[3];
    const m10 = m[4], m11 = m[5], m12 = m[6], m13 = m[7];
    const m20 = m[8], m21 = m[9], m22 = m[10], m23 = m[11];
    const m30 = m[12], m31 = m[13], m32 = m[14], m33 = m[15];

    const b00 = m00 * m11 - m01 * m10, b01 = m00 * m12 - m02 * m10;
    const b02 = m00 * m13 - m03 * m10, b03 = m01 * m12 - m02 * m11;
    const b04 = m01 * m13 - m03 * m11, b05 = m02 * m13 - m03 * m12;
    const b06 = m20 * m31 - m21 * m30, b07 = m20 * m32 - m22 * m30;
    const b08 = m20 * m33 - m23 * m30, b09 = m21 * m32 - m22 * m31;
    const b10 = m21 * m33 - m23 * m31, b11 = m22 * m33 - m23 * m32;

    let det = b00 * b11 - b01 * b10 + b02 * b09 + b03 * b08 - b04 * b07 + b05 * b06;
    if (Math.abs(det) < 1e-8) return null;
    det = 1.0 / det;

    out[0] = (m11 * b11 - m12 * b10 + m13 * b09) * det;
    out[1] = (m02 * b10 - m01 * b11 - m03 * b09) * det;
    out[2] = (m31 * b05 - m32 * b04 + m33 * b03) * det;
    out[3] = (m22 * b04 - m21 * b05 - m23 * b03) * det;
    out[4] = (m12 * b08 - m10 * b11 - m13 * b07) * det;
    out[5] = (m00 * b11 - m02 * b08 + m03 * b07) * det;
    out[6] = (m32 * b02 - m30 * b05 - m33 * b01) * det;
    out[7] = (m20 * b05 - m22 * b02 + m23 * b01) * det;
    out[8] = (m10 * b10 - m11 * b08 + m13 * b06) * det;
    out[9] = (m01 * b08 - m00 * b10 - m03 * b06) * det;
    out[10] = (m30 * b04 - m31 * b02 + m33 * b00) * det;
    out[11] = (m21 * b02 - m20 * b04 - m23 * b00) * det;
    out[12] = (m11 * b07 - m10 * b09 - m12 * b06) * det;
    out[13] = (m00 * b09 - m01 * b07 + m02 * b06) * det;
    out[14] = (m31 * b01 - m30 * b03 - m32 * b00) * det;
    out[15] = (m20 * b03 - m21 * b01 + m22 * b00) * det;
    return out;
  }

  function mat4FromAxisAngle(axisIdx, angleRad) {
    const c = Math.cos(angleRad);
    const s = Math.sin(angleRad);
    const m = mat4Identity();
    if (axisIdx === 0) {
      m[5] = c; m[6] = s; m[9] = -s; m[10] = c;
    } else if (axisIdx === 1) {
      m[0] = c; m[2] = -s; m[8] = s; m[10] = c;
    } else {
      m[0] = c; m[1] = s; m[4] = -s; m[5] = c;
    }
    return m;
  }

  function mat4TranslateScale(tx, ty, tz, sx, sy, sz) {
    const m = mat4Identity();
    m[0] = sx; m[5] = sy; m[10] = sz;
    m[12] = tx; m[13] = ty; m[14] = tz;
    return m;
  }

  function transformVec4(m, v) {
    return [
      m[0] * v[0] + m[4] * v[1] + m[8]  * v[2] + m[12] * v[3],
      m[1] * v[0] + m[5] * v[1] + m[9]  * v[2] + m[13] * v[3],
      m[2] * v[0] + m[6] * v[1] + m[10] * v[2] + m[14] * v[3],
      m[3] * v[0] + m[7] * v[1] + m[11] * v[2] + m[15] * v[3]
    ];
  }

  // Shaders
  const BG_VS = `#version 300 es
  precision highp float;
  out vec2 vUv;
  void main() {
    float x = float((gl_VertexID & 1) << 2) - 1.0;
    float y = float((gl_VertexID & 2) << 1) - 1.0;
    vUv = vec2(x, y) * 0.5 + 0.5;
    gl_Position = vec4(x, y, 0.999, 1.0);
  }`;

  const BG_FS = `#version 300 es
  precision highp float;
  in vec2 vUv;
  uniform vec2 uRes;
  uniform float uTime;
  uniform vec3 uBgInner;
  uniform vec3 uBgOuter;
  uniform float uIntensity;
  out vec4 fragColor;

  float hash(vec2 p) {
    p = fract(p * vec2(127.1, 311.7));
    p += dot(p, p + 34.23);
    return fract(p.x * p.y);
  }

  void main() {
    vec2 p = (vUv - 0.5) * vec2(uRes.x / max(uRes.y, 1.0), 1.0);
    float d = length(p);
    vec3 col = mix(uBgInner, uBgOuter, smoothstep(0.05, 0.85, d));

    // Subtle geometric halo ring behind the cube
    float ring = exp(-pow((d - 0.36) * 28.0, 2.0)) * 0.085;
    float pulse = 0.85 + 0.15 * sin(uTime * 1.4);
    col += vec3(0.22, 0.62, 0.95) * ring * pulse * uIntensity;

    // Soft studio pedestal glow beneath the cube
    vec2 ped = (vUv - vec2(0.5, 0.23)) * vec2(uRes.x / max(uRes.y, 1.0) * 0.85, 2.6);
    col += vec3(0.16, 0.44, 0.85) * exp(-dot(ped, ped) * 7.5) * 0.16 * uIntensity;

    // Subtle drifting light motes
    vec2 grid = p * 12.0 + vec2(0.0, -uTime * 0.12);
    vec2 cell = floor(grid);
    vec2 f = fract(grid) - 0.5;
    float h = hash(cell);
    if (h > 0.86) {
      vec2 off = vec2(hash(cell + 1.3) - 0.5, hash(cell + 5.7) - 0.5) * 0.55;
      float md = length(f - off);
      float glow = exp(-md * md * 42.0) * (0.25 + 0.35 * sin(uTime * 2.2 + h * 40.0));
      col += vec3(0.55, 0.82, 1.0) * glow * 0.28 * uIntensity;
    }

    fragColor = vec4(col, 1.0);
  }`;

  const CUBE_VS = `#version 300 es
  precision highp float;
  layout(location = 0) in vec3 aPos;
  layout(location = 1) in vec3 aNorm;
  uniform mat4 uModel;
  uniform mat4 uViewProj;
  out vec3 vWorldPos;
  out vec3 vNormal;
  void main() {
    vec4 wp = uModel * vec4(aPos, 1.0);
    vWorldPos = wp.xyz;
    vNormal = mat3(uModel) * aNorm;
    gl_Position = uViewProj * wp;
  }`;

  const CUBE_FS = `#version 300 es
  precision highp float;
  in vec3 vWorldPos;
  in vec3 vNormal;
  uniform vec3 uCamPos;
  uniform vec3 uColor;
  uniform float uSpecular;
  uniform float uEmissive;
  uniform float uFresnel;
  uniform float uIsTile;
  uniform float uIntensity;
  uniform float uPulse;
  out vec4 fragColor;

  void main() {
    vec3 N = normalize(vNormal);
    vec3 V = normalize(uCamPos - vWorldPos);

    vec3 L1 = normalize(vec3(3.2, 5.4, 4.2));
    vec3 L2 = normalize(vec3(-4.5, -1.8, 2.5));
    vec3 L3 = normalize(vec3(0.6, -4.0, -3.5));

    float diff1 = max(dot(N, L1), 0.0);
    float diff2 = max(dot(N, L2), 0.0);
    float diff3 = max(dot(N, L3), 0.0);

    vec3 H1 = normalize(L1 + V);
    vec3 H2 = normalize(L2 + V);
    float specPow = mix(42.0, 88.0, uIsTile);
    float spec1 = pow(max(dot(N, H1), 0.0), specPow);
    float spec2 = pow(max(dot(N, H2), 0.0), specPow * 0.7);

    float ndv = max(dot(N, V), 0.0);
    float fres = pow(1.0 - ndv, 3.0);

    vec3 ambient = uColor * (0.28 + 0.10 * uIsTile);
    vec3 lit = uColor * (diff1 * 0.88 + diff2 * 0.34 * vec3(0.75, 0.90, 1.0) + diff3 * 0.22 * vec3(1.0, 0.84, 0.70));
    vec3 specCol = mix(vec3(0.75, 0.88, 1.0), mix(vec3(1.0), uColor, 0.28), uIsTile);
    vec3 spec = specCol * (spec1 * 0.95 + spec2 * 0.42) * uSpecular;
    vec3 rim = mix(vec3(0.32, 0.68, 1.0), uColor * 1.25, uIsTile) * fres * uFresnel;
    vec3 glow = uColor * uEmissive * uIsTile * (1.0 + uPulse * 0.8);

    vec3 col = (ambient + lit + spec + rim + glow) * uIntensity;
    col = col / (1.0 + col * 0.18);
    col = pow(max(col, vec3(0.0)), vec3(1.0 / 2.05));
    fragColor = vec4(col, 1.0);
  }`;

  function compileShader(type, src) {
    const sh = gl.createShader(type);
    gl.shaderSource(sh, src);
    gl.compileShader(sh);
    if (!gl.getShaderParameter(sh, gl.COMPILE_STATUS)) {
      throw new Error(gl.getShaderInfoLog(sh) || 'Shader error');
    }
    return sh;
  }

  function linkProgram(vsSrc, fsSrc) {
    const prog = gl.createProgram();
    gl.attachShader(prog, compileShader(gl.VERTEX_SHADER, vsSrc));
    gl.attachShader(prog, compileShader(gl.FRAGMENT_SHADER, fsSrc));
    gl.linkProgram(prog);
    if (!gl.getProgramParameter(prog, gl.LINK_STATUS)) {
      throw new Error(gl.getProgramInfoLog(prog) || 'Program link error');
    }
    return prog;
  }

  const bgProg = linkProgram(BG_VS, BG_FS);
  const cubeProg = linkProgram(CUBE_VS, CUBE_FS);

  const bgLoc = {
    res: gl.getUniformLocation(bgProg, 'uRes'),
    time: gl.getUniformLocation(bgProg, 'uTime'),
    bgInner: gl.getUniformLocation(bgProg, 'uBgInner'),
    bgOuter: gl.getUniformLocation(bgProg, 'uBgOuter'),
    intensity: gl.getUniformLocation(bgProg, 'uIntensity')
  };

  const cubeLoc = {
    model: gl.getUniformLocation(cubeProg, 'uModel'),
    viewProj: gl.getUniformLocation(cubeProg, 'uViewProj'),
    camPos: gl.getUniformLocation(cubeProg, 'uCamPos'),
    color: gl.getUniformLocation(cubeProg, 'uColor'),
    specular: gl.getUniformLocation(cubeProg, 'uSpecular'),
    emissive: gl.getUniformLocation(cubeProg, 'uEmissive'),
    fresnel: gl.getUniformLocation(cubeProg, 'uFresnel'),
    isTile: gl.getUniformLocation(cubeProg, 'uIsTile'),
    intensity: gl.getUniformLocation(cubeProg, 'uIntensity'),
    pulse: gl.getUniformLocation(cubeProg, 'uPulse')
  };

  // Helper to emit a triangle with guaranteed outward winding against hint normal
  function pushTri(positions, normals, a, b, c, hintNormal) {
    const ux = b[0] - a[0], uy = b[1] - a[1], uz = b[2] - a[2];
    const vx = c[0] - a[0], vy = c[1] - a[1], vz = c[2] - a[2];
    let nx = uy * vz - uz * vy;
    let ny = uz * vx - ux * vz;
    let nz = ux * vy - uy * vx;
    const len = Math.hypot(nx, ny, nz) || 1;
    nx /= len; ny /= len; nz /= len;
    if (nx * hintNormal[0] + ny * hintNormal[1] + nz * hintNormal[2] < 0) {
      [b, c] = [c, b];
      nx = -nx; ny = -ny; nz = -nz;
    }
    positions.push(a[0], a[1], a[2], b[0], b[1], b[2], c[0], c[1], c[2]);
    normals.push(nx, ny, nz, nx, ny, nz, nx, ny, nz);
  }

  function pushQuad(positions, normals, a, b, c, d, hintNormal) {
    pushTri(positions, normals, a, b, c, hintNormal);
    pushTri(positions, normals, a, c, d, hintNormal);
  }

  // Chamfered cubie body in [-h, +h]^3
  function buildChamferedCubie(h, bev) {
    const pos = [];
    const norm = [];
    const r = h - bev;

    const faces = [
      { n: [0, 1, 0],  u: [1, 0, 0], v: [0, 0, -1] }, // +Y
      { n: [0, -1, 0], u: [1, 0, 0], v: [0, 0, 1] },  // -Y
      { n: [0, 0, 1],  u: [1, 0, 0], v: [0, 1, 0] },  // +Z
      { n: [0, 0, -1], u: [-1, 0, 0], v: [0, 1, 0] }, // -Z
      { n: [1, 0, 0],  u: [0, 0, -1], v: [0, 1, 0] }, // +X
      { n: [-1, 0, 0], u: [0, 0, 1], v: [0, 1, 0] }   // -X
    ];

    const pt = (f, su, sv, sn) => [
      f.n[0] * sn + f.u[0] * su + f.v[0] * sv,
      f.n[1] * sn + f.u[1] * su + f.v[1] * sv,
      f.n[2] * sn + f.u[2] * su + f.v[2] * sv
    ];

    // 6 flat inset faces
    for (const f of faces) {
      pushQuad(
        pos, norm,
        pt(f, -r, -r, h),
        pt(f,  r, -r, h),
        pt(f,  r,  r, h),
        pt(f, -r,  r, h),
        f.n
      );
    }

    // 12 edge chamfers
    const axes = [0, 1, 2];
    for (const ax of axes) {
      const a1 = (ax + 1) % 3;
      const a2 = (ax + 2) % 3;
      for (const s1 of [-1, 1]) {
        for (const s2 of [-1, 1]) {
          const mk = (t, c1, c2) => {
            const p = [0, 0, 0];
            p[ax] = t; p[a1] = c1; p[a2] = c2;
            return p;
          };
          const hint = [0, 0, 0];
          hint[a1] = s1; hint[a2] = s2;
          pushQuad(
            pos, norm,
            mk(-r, s1 * h, s2 * r),
            mk( r, s1 * h, s2 * r),
            mk( r, s1 * r, s2 * h),
            mk(-r, s1 * r, s2 * h),
            hint
          );
        }
      }
    }

    // 8 corner chamfers
    for (const sx of [-1, 1]) {
      for (const sy of [-1, 1]) {
        for (const sz of [-1, 1]) {
          pushTri(
            pos, norm,
            [sx * h, sy * r, sz * r],
            [sx * r, sy * h, sz * r],
            [sx * r, sy * r, sz * h],
            [sx, sy, sz]
          );
        }
      }
    }

    return createMesh(pos, norm);
  }

  // Raised beveled octagonal-chamfered tile centered at origin, lying on +Z face (z from 0 to lift)
  function buildBeveledTile(outerHalf, cornerCut, innerHalf, lift) {
    const pos = [];
    const norm = [];
    const makeRing = (s, cut, z) => {
      const a = s - cut;
      return [
        [ a,  s, z],
        [-a,  s, z],
        [-s,  a, z],
        [-s, -a, z],
        [-a, -s, z],
        [ a, -s, z],
        [ s, -a, z],
        [ s,  a, z]
      ];
    };
    const base = makeRing(outerHalf, cornerCut, 0.0);
    const top = makeRing(innerHalf, cornerCut * (innerHalf / outerHalf), lift);

    // Top plateau fan
    for (let i = 1; i < 7; i++) {
      pushTri(pos, norm, top[0], top[i], top[i + 1], [0, 0, 1]);
    }
    // 8 beveled side facets
    for (let i = 0; i < 8; i++) {
      const j = (i + 1) % 8;
      const mx = (base[i][0] + base[j][0]) * 0.5;
      const my = (base[i][1] + base[j][1]) * 0.5;
      pushQuad(pos, norm, base[i], base[j], top[j], top[i], [mx, my, 0.65]);
    }
    return createMesh(pos, norm);
  }

  function createMesh(posArr, normArr) {
    const vao = gl.createVertexArray();
    gl.bindVertexArray(vao);

    const pBuf = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, pBuf);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(posArr), gl.STATIC_DRAW);
    gl.enableVertexAttribArray(0);
    gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 0, 0);

    const nBuf = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, nBuf);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(normArr), gl.STATIC_DRAW);
    gl.enableVertexAttribArray(1);
    gl.vertexAttribPointer(1, 3, gl.FLOAT, false, 0, 0);

    gl.bindVertexArray(null);
    return { vao, count: posArr.length / 3 };
  }

  const cubieMesh = buildChamferedCubie(0.478, 0.068);
  const tileMesh = buildBeveledTile(0.395, 0.072, 0.342, 0.036);
  const bgVao = gl.createVertexArray();

  // Local orientation matrices aligning +Z tileMesh onto each of the 6 cubie faces
  // Face indices: 0:+Y, 1:-Y, 2:+Z, 3:-Z, 4:+X, 5:-X
  const FACE_NORMALS = [
    [0, 1, 0],
    [0, -1, 0],
    [0, 0, 1],
    [0, 0, -1],
    [1, 0, 0],
    [-1, 0, 0]
  ];
  const FACE_TILE_MATS = [
    mat4Mul(mat4TranslateScale(0, 0.478, 0, 1, 1, 1), mat4FromAxisAngle(0, -Math.PI * 0.5)),
    mat4Mul(mat4TranslateScale(0, -0.478, 0, 1, 1, 1), mat4FromAxisAngle(0, Math.PI * 0.5)),
    mat4TranslateScale(0, 0, 0.478, 1, 1, 1),
    mat4Mul(mat4TranslateScale(0, 0, -0.478, 1, 1, 1), mat4FromAxisAngle(1, Math.PI)),
    mat4Mul(mat4TranslateScale(0.478, 0, 0, 1, 1, 1), mat4FromAxisAngle(1, Math.PI * 0.5)),
    mat4Mul(mat4TranslateScale(-0.478, 0, 0, 1, 1, 1), mat4FromAxisAngle(1, -Math.PI * 0.5))
  ];

  // Cube State
  let cubies = [];
  let moveHistory = [];
  let moveQueue = [];
  let activeTurn = null;
  let isSolved = true;
  let solvePulse = 0;
  let idleShowcaseTimer = 1.6;
  let lastMoveAxis = -1;

  const statusVal = document.getElementById('statusVal');
  const statePill = document.getElementById('statePill');
  const movesVal = document.getElementById('movesVal');

  function updateHud() {
    statePill.classList.toggle('solved', isSolved);
    statePill.firstChild.textContent = `${config.order}×${config.order} `;
    statusVal.textContent = isSolved ? 'SOLVED' : 'SCRAMBLED';
    movesVal.textContent = String(moveHistory.length);
  }

  function buildCube(order) {
    config.order = order;
    cubies = [];
    moveHistory = [];
    moveQueue = [];
    activeTurn = null;
    isSolved = true;
    solvePulse = 0.6;
    idleShowcaseTimer = 1.4;
    const half = (order - 1) * 0.5;

    for (let ix = 0; ix < order; ix++) {
      for (let iy = 0; iy < order; iy++) {
        for (let iz = 0; iz < order; iz++) {
          const exposed = [];
          if (iy === order - 1) exposed.push(0);
          if (iy === 0)         exposed.push(1);
          if (iz === order - 1) exposed.push(2);
          if (iz === 0)         exposed.push(3);
          if (ix === order - 1) exposed.push(4);
          if (ix === 0)         exposed.push(5);
          if (exposed.length === 0) continue; // Interior hollow core omitted for performance

          cubies.push({
            pos: [ix - half, iy - half, iz - half],
            rot: mat4Identity(),
            faces: exposed
          });
        }
      }
    }
    updateHud();
  }

  function snapGrid(val, order) {
    const half = (order - 1) * 0.5;
    return Math.round(val + half) - half;
  }

  function snapRotMat(m) {
    for (let i = 0; i < 16; i++) {
      if (i % 4 === 3 || i >= 12) {
        m[i] = i === 15 ? 1 : 0;
      } else {
        const v = m[i];
        m[i] = Math.abs(v) < 0.5 ? 0 : (v > 0 ? 1 : -1);
      }
    }
  }

  function checkSolved() {
    const order = config.order;
    const maxC = (order - 1) * 0.5;
    const checks = [
      [1,  1, [0, 1, 0]],
      [1, -1, [0, -1, 0]],
      [2,  1, [0, 0, 1]],
      [2, -1, [0, 0, -1]],
      [0,  1, [1, 0, 0]],
      [0, -1, [-1, 0, 0]]
    ];

    for (const [ax, sign, targetNorm] of checks) {
      let expectedFace = -1;
      for (const c of cubies) {
        if (Math.abs(c.pos[ax] - sign * maxC) > 0.15) continue;
        let matchedFace = -1;
        for (const fIdx of c.faces) {
          const fn = FACE_NORMALS[fIdx];
          const wx = c.rot[0] * fn[0] + c.rot[4] * fn[1] + c.rot[8]  * fn[2];
          const wy = c.rot[1] * fn[0] + c.rot[5] * fn[1] + c.rot[9]  * fn[2];
          const wz = c.rot[2] * fn[0] + c.rot[6] * fn[1] + c.rot[10] * fn[2];
          if (wx * targetNorm[0] + wy * targetNorm[1] + wz * targetNorm[2] > 0.85) {
            matchedFace = fIdx;
            break;
          }
        }
        if (matchedFace < 0) return false;
        if (expectedFace < 0) expectedFace = matchedFace;
        else if (matchedFace !== expectedFace) return false;
      }
    }
    return true;
  }

  function enqueueMove(axis, layerCoord, dir, duration, record = true, fromSolve = false) {
    moveQueue.push({ axis, layerCoord, dir, duration, record, fromSolve });
  }

  function triggerScramble(steps) {
    const count = steps || (config.order === 2 ? 10 : config.order === 3 ? 18 : config.order === 4 ? 26 : 34);
    const half = (config.order - 1) * 0.5;
    let prevAxis = lastMoveAxis;
    for (let i = 0; i < count; i++) {
      let axis = Math.floor(Math.random() * 3);
      if (axis === prevAxis) axis = (axis + 1 + Math.floor(Math.random() * 2)) % 3;
      prevAxis = axis;
      const layerIdx = Math.floor(Math.random() * config.order);
      const layerCoord = layerIdx - half;
      const dir = Math.random() < 0.5 ? 1 : -1;
      enqueueMove(axis, layerCoord, dir, 0.13, true, false);
    }
    lastMoveAxis = prevAxis;
  }

  function triggerSolve() {
    if (activeTurn && !activeTurn.fromSolve) {
      // Wait for active turn then reverse full history
    }
    const pendingUser = moveQueue.filter(m => m.record).map(m => ({ ...m }));
    moveQueue = moveQueue.filter(m => false);
    const full = [...moveHistory, ...pendingUser];
    for (let i = full.length - 1; i >= 0; i--) {
      const m = full[i];
      enqueueMove(m.axis, m.layerCoord, -m.dir, 0.14, false, true);
    }
    moveHistory = [];
    updateHud();
  }

  // Camera & Interaction State
  let yaw = 0.68;
  let pitch = 0.46;
  let camZoom = 1.0;
  let hoverNx = 0;
  let hoverNy = 0;
  let camRollHover = 0;
  let camPitchHover = 0;

  let width = 1;
  let height = 1;
  let dpr = 1;

  function resize() {
    width = Math.max(1, window.innerWidth);
    height = Math.max(1, window.innerHeight);
    dpr = Math.min(window.devicePixelRatio || 1, 1.75);
    canvas.width = Math.max(1, Math.round(width * dpr));
    canvas.height = Math.max(1, Math.round(height * dpr));
    gl.viewport(0, 0, canvas.width, canvas.height);
  }
  window.addEventListener('resize', resize);
  resize();

  function getCubeUnitScale() {
    return (3.0 / config.order) * config.scale;
  }

  function buildCameraMatrices(time) {
    const unitScale = getCubeUnitScale();
    const dist = (6.4 / Math.max(0.65, Math.min(1.45, camZoom))) * (1.0 / Math.max(0.7, config.scale * 0.25 + 0.75));
    const curYaw = yaw + camRollHover;
    const curPitch = Math.max(-1.38, Math.min(1.38, pitch + camPitchHover));
    const eye = [
      dist * Math.cos(curPitch) * Math.sin(curYaw),
      dist * Math.sin(curPitch),
      dist * Math.cos(curPitch) * Math.cos(curYaw)
    ];
    const floatY = Math.sin(time * 1.45) * 0.08;
    const proj = mat4Perspective(0.68, width / height, 0.1, 40.0);
    const view = mat4LookAt(eye, [0, floatY * 0.35, 0], [0, 1, 0]);
    const viewProj = mat4Mul(proj, view);
    const rootMat = mat4TranslateScale(0, floatY, 0, unitScale, unitScale, unitScale);
    return { eye, viewProj, rootMat, unitScale };
  }

  // Analytical ray-AABB picking in cube-local space
  function pickCubeFace(clientX, clientY, viewProj, rootMat) {
    const invVP = mat4Invert(viewProj);
    const invRoot = mat4Invert(rootMat);
    if (!invVP || !invRoot) return null;

    const ndcX = (clientX / width) * 2 - 1;
    const ndcY = 1 - (clientY / height) * 2;
    const nearW = transformVec4(invVP, [ndcX, ndcY, -1, 1]);
    const farW  = transformVec4(invVP, [ndcX, ndcY,  1, 1]);
    const nw = [nearW[0] / nearW[3], nearW[1] / nearW[3], nearW[2] / nearW[3]];
    const fw = [farW[0]  / farW[3],  farW[1]  / farW[3],  farW[2]  / farW[3]];

    const o = transformVec4(invRoot, [nw[0], nw[1], nw[2], 1]);
    const f = transformVec4(invRoot, [fw[0], fw[1], fw[2], 1]);
    const d = [f[0] - o[0], f[1] - o[1], f[2] - o[2]];

    const bound = config.order * 0.5;
    let tMin = -1e9;
    let tMax = 1e9;
    let hitNormal = [0, 0, 0];

    for (let i = 0; i < 3; i++) {
      if (Math.abs(d[i]) < 1e-6) {
        if (o[i] < -bound || o[i] > bound) return null;
      } else {
        let t1 = (-bound - o[i]) / d[i];
        let t2 = ( bound - o[i]) / d[i];
        let nSign = -1;
        if (t1 > t2) { [t1, t2] = [t2, t1]; nSign = 1; }
        if (t1 > tMin) {
          tMin = t1;
          hitNormal = [0, 0, 0];
          hitNormal[i] = nSign;
        }
        if (t2 < tMax) tMax = t2;
        if (tMin > tMax) return null;
      }
    }
    if (tMin < 0) return null;

    const hitLocal = [o[0] + d[0] * tMin, o[1] + d[1] * tMin, o[2] + d[2] * tMin];
    const half = (config.order - 1) * 0.5;
    const coord = [
      Math.max(0, Math.min(config.order - 1, Math.floor(hitLocal[0] + config.order * 0.5))) - half,
      Math.max(0, Math.min(config.order - 1, Math.floor(hitLocal[1] + config.order * 0.5))) - half,
      Math.max(0, Math.min(config.order - 1, Math.floor(hitLocal[2] + config.order * 0.5))) - half
    ];

    return { hitLocal, hitNormal, cubieCoord: coord };
  }

  function projectToScreen(localPt, viewProj, rootMat) {
    const w = transformVec4(rootMat, [localPt[0], localPt[1], localPt[2], 1]);
    const clip = transformVec4(viewProj, w);
    const invW = 1.0 / (clip[3] || 1);
    return [(clip[0] * invW * 0.5 + 0.5) * width, (0.5 - clip[1] * invW * 0.5) * height];
  }

  let dragMode = null; // 'orbit' | 'slice'
  let dragStartX = 0;
  let dragStartY = 0;
  let lastPointerX = 0;
  let lastPointerY = 0;
  let slicePick = null;
  let lastCamState = null;

  function hideHint() {
    const hint = document.getElementById('hint');
    if (hint) hint.style.opacity = '0';
  }

  canvas.addEventListener('pointerdown', (e) => {
    hideHint();
    ensureAudio();
    canvas.setPointerCapture(e.pointerId);
    dragStartX = lastPointerX = e.clientX;
    dragStartY = lastPointerY = e.clientY;

    if (e.button === 2 || e.shiftKey) {
      dragMode = 'orbit';
      canvas.classList.add('dragging');
      return;
    }

    if (!activeTurn && lastCamState) {
      const pick = pickCubeFace(e.clientX, e.clientY, lastCamState.viewProj, lastCamState.rootMat);
      if (pick) {
        dragMode = 'slice';
        slicePick = pick;
        canvas.classList.add('dragging');
        return;
      }
    }

    dragMode = 'orbit';
    canvas.classList.add('dragging');
  });

  window.addEventListener('pointermove', (e) => {
    if (config.cursorReactive) {
      hoverNx = (e.clientX / width - 0.5) * 2;
      hoverNy = (e.clientY / height - 0.5) * 2;
    }

    if (!dragMode) return;
    idleShowcaseTimer = 4.2;

    if (dragMode === 'orbit') {
      const dx = e.clientX - lastPointerX;
      const dy = e.clientY - lastPointerY;
      lastPointerX = e.clientX;
      lastPointerY = e.clientY;
      yaw -= dx * 0.0075;
      pitch = Math.max(-1.25, Math.min(1.25, pitch + dy * 0.0075));
      return;
    }

    if (dragMode === 'slice' && slicePick && lastCamState) {
      const totalDx = e.clientX - dragStartX;
      const totalDy = e.clientY - dragStartY;
      if (Math.hypot(totalDx, totalDy) < 12) return;

      const n = slicePick.hitNormal;
      const normAxis = Math.abs(n[0]) > 0.5 ? 0 : Math.abs(n[1]) > 0.5 ? 1 : 2;
      const tAxes = [0, 1, 2].filter(a => a !== normAxis);
      const originScr = projectToScreen(slicePick.hitLocal, lastCamState.viewProj, lastCamState.rootMat);

      let bestAxis = tAxes[0];
      let bestDot = 0;
      for (const ta of tAxes) {
        const probe = [...slicePick.hitLocal];
        probe[ta] += 0.5;
        const pScr = projectToScreen(probe, lastCamState.viewProj, lastCamState.rootMat);
        const sx = pScr[0] - originScr[0];
        const sy = pScr[1] - originScr[1];
        const sLen = Math.hypot(sx, sy) || 1;
        const d = (totalDx * sx + totalDy * sy) / sLen;
        if (Math.abs(d) > Math.abs(bestDot)) {
          bestDot = d;
          bestAxis = ta;
        }
      }

      const tangentVec = [0, 0, 0];
      tangentVec[bestAxis] = bestDot >= 0 ? 1 : -1;
      // Right-hand rule: rotAxisVec = cross(hitNormal, tangentVec)
      const cross = [
        n[1] * tangentVec[2] - n[2] * tangentVec[1],
        n[2] * tangentVec[0] - n[0] * tangentVec[2],
        n[0] * tangentVec[1] - n[1] * tangentVec[0]
      ];
      const rotAxis = Math.abs(cross[0]) > 0.5 ? 0 : Math.abs(cross[1]) > 0.5 ? 1 : 2;
      const rotDir = cross[rotAxis] >= 0 ? 1 : -1;
      const layerCoord = slicePick.cubieCoord[rotAxis];

      enqueueMove(rotAxis, layerCoord, rotDir, 0.19, true, false);
      dragMode = null;
      slicePick = null;
      canvas.classList.remove('dragging');
    }
  });

  window.addEventListener('pointerup', () => {
    dragMode = null;
    slicePick = null;
    canvas.classList.remove('dragging');
  });

  canvas.addEventListener('contextmenu', (e) => e.preventDefault());

  canvas.addEventListener('wheel', (e) => {
    e.preventDefault();
    camZoom = Math.max(0.7, Math.min(1.4, camZoom - e.deltaY * 0.0008));
  }, { passive: false });

  // Main Animation Loop
  let lastTime = performance.now();
  let elapsed = 0;

  function startNextTurn() {
    if (activeTurn || moveQueue.length === 0) return;
    const next = moveQueue.shift();
    const members = cubies.filter(c => Math.abs(c.pos[next.axis] - next.layerCoord) < 0.15);
    activeTurn = {
      ...next,
      progress: 0,
      members
    };
    if (next.record) {
      moveHistory.push({ axis: next.axis, layerCoord: next.layerCoord, dir: next.dir });
      isSolved = false;
      updateHud();
    }
  }

  function finishActiveTurn() {
    const turn = activeTurn;
    const rotMat = mat4FromAxisAngle(turn.axis, turn.dir * Math.PI * 0.5);
    for (const c of turn.members) {
      const np = transformVec4(rotMat, [c.pos[0], c.pos[1], c.pos[2], 1]);
      c.pos[0] = snapGrid(np[0], config.order);
      c.pos[1] = snapGrid(np[1], config.order);
      c.pos[2] = snapGrid(np[2], config.order);
      c.rot = mat4Mul(rotMat, c.rot);
      snapRotMat(c.rot);
    }
    activeTurn = null;
    playSnapClick(0.92 + Math.random() * 0.18);

    const nowSolved = checkSolved();
    if (nowSolved && !isSolved) {
      solvePulse = 1.0;
    }
    isSolved = nowSolved;
    if (isSolved && moveQueue.length === 0) {
      moveHistory = [];
    }
    updateHud();
  }

  function animate(now) {
    requestAnimationFrame(animate);
    const dt = Math.max(0.001, Math.min((now - lastTime) / 1000, 0.05));
    lastTime = now;
    elapsed += dt;
    solvePulse = Math.max(0, solvePulse - dt * 1.4);

    if (config.cursorReactive && !dragMode) {
      camRollHover += (hoverNx * 0.16 - camRollHover) * Math.min(1, dt * 4.5);
      camPitchHover += (-hoverNy * 0.12 - camPitchHover) * Math.min(1, dt * 4.5);
    } else if (!config.cursorReactive) {
      camRollHover += (0 - camRollHover) * Math.min(1, dt * 4);
      camPitchHover += (0 - camPitchHover) * Math.min(1, dt * 4);
    }

    if (config.autoShowcase && !dragMode) {
      yaw += dt * 0.22 * config.speed;
      if (!activeTurn && moveQueue.length === 0) {
        idleShowcaseTimer -= dt;
        if (idleShowcaseTimer <= 0) {
          if (isSolved) {
            triggerScramble(config.order === 2 ? 8 : config.order === 3 ? 12 : 16);
            idleShowcaseTimer = 1.4;
          } else {
            triggerSolve();
            idleShowcaseTimer = 2.6;
          }
        }
      }
    }

    if (!activeTurn) startNextTurn();
    if (activeTurn) {
      activeTurn.progress += (dt * config.speed) / activeTurn.duration;
      if (activeTurn.progress >= 1.0) {
        finishActiveTurn();
        startNextTurn();
      }
    }

    const cam = buildCameraMatrices(elapsed);
    lastCamState = cam;
    const t = config.theme;

    // 1. Studio & Cosmic Depth Backdrop
    gl.disable(gl.DEPTH_TEST);
    gl.useProgram(bgProg);
    gl.bindVertexArray(bgVao);
    gl.uniform2f(bgLoc.res, canvas.width, canvas.height);
    gl.uniform1f(bgLoc.time, elapsed);
    gl.uniform3fv(bgLoc.bgInner, t.bgInner);
    gl.uniform3fv(bgLoc.bgOuter, t.bgOuter);
    gl.uniform1f(bgLoc.intensity, config.intensity);
    gl.drawArrays(gl.TRIANGLES, 0, 3);

    // 2. 3D Z-Buffered Chamfered Cube & Beveled Tiles
    gl.enable(gl.DEPTH_TEST);
    gl.enable(gl.CULL_FACE);
    gl.cullFace(gl.BACK);
    gl.clear(gl.DEPTH_BUFFER_BIT);

    gl.useProgram(cubeProg);
    gl.uniformMatrix4fv(cubeLoc.viewProj, false, cam.viewProj);
    gl.uniform3fv(cubeLoc.camPos, cam.eye);
    gl.uniform1f(cubeLoc.specular, t.specular);
    gl.uniform1f(cubeLoc.emissive, t.emissiveBoost);
    gl.uniform1f(cubeLoc.fresnel, t.fresnel);
    gl.uniform1f(cubeLoc.intensity, config.intensity);
    gl.uniform1f(cubeLoc.pulse, solvePulse);

    let turnMat = null;
    if (activeTurn) {
      const p = activeTurn.progress;
      const eased = p < 0.5 ? 2 * p * p : 1 - Math.pow(-2 * p + 2, 2) * 0.5;
      turnMat = mat4FromAxisAngle(activeTurn.axis, activeTurn.dir * eased * Math.PI * 0.5);
    }
    const turnSet = activeTurn ? new Set(activeTurn.members) : null;

    const cubieWorld = new Float32Array(16);
    const localMat = new Float32Array(16);
    const tileMat = new Float32Array(16);

    // Pass A: Chamfered dark anodized cubie bodies
    gl.bindVertexArray(cubieMesh.vao);
    gl.uniform1f(cubeLoc.isTile, 0.0);
    gl.uniform3fv(cubeLoc.color, t.chassis);
    for (let i = 0; i < cubies.length; i++) {
      const c = cubies[i];
      localMat.set(c.rot);
      localMat[12] = c.pos[0];
      localMat[13] = c.pos[1];
      localMat[14] = c.pos[2];
      let world = mat4Mul(cam.rootMat, localMat, cubieWorld);
      if (turnSet && turnSet.has(c)) {
        const turned = mat4Mul(turnMat, localMat);
        world = mat4Mul(cam.rootMat, turned, cubieWorld);
      }
      c._world = new Float32Array(world);
      gl.uniformMatrix4fv(cubeLoc.model, false, world);
      gl.drawArrays(gl.TRIANGLES, 0, cubieMesh.count);
    }

    // Pass B: Beveled prism face tiles
    gl.bindVertexArray(tileMesh.vao);
    gl.uniform1f(cubeLoc.isTile, 1.0);
    for (let i = 0; i < cubies.length; i++) {
      const c = cubies[i];
      for (let f = 0; f < c.faces.length; f++) {
        const fIdx = c.faces[f];
        mat4Mul(c._world, FACE_TILE_MATS[fIdx], tileMat);
        gl.uniform3fv(cubeLoc.color, t.faces[fIdx]);
        gl.uniformMatrix4fv(cubeLoc.model, false, tileMat);
        gl.drawArrays(gl.TRIANGLES, 0, tileMesh.count);
      }
    }

    gl.bindVertexArray(null);
  }

  buildCube(3);
  requestAnimationFrame(animate);

  // UI Bindings
  const toggleSettingsBtn = document.getElementById('toggleSettingsBtn');
  const settingsPanel = document.getElementById('settingsPanel');
  const sizeBtns = document.querySelectorAll('.size-btn');
  const themeBtns = document.querySelectorAll('.theme-btn');
  const scaleSlider = document.getElementById('scaleSlider');
  const scaleValue = document.getElementById('scaleValue');
  const speedSlider = document.getElementById('speedSlider');
  const speedValue = document.getElementById('speedValue');
  const toggleAutoBtn = document.getElementById('toggleAutoBtn');
  const toggleSfxBtn = document.getElementById('toggleSfxBtn');
  const scrambleBtn = document.getElementById('scrambleBtn');
  const solveBtn = document.getElementById('solveBtn');
  let panelOpen = false;

  toggleSettingsBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    panelOpen = !panelOpen;
    settingsPanel.classList.toggle('open', panelOpen);
  });

  settingsPanel.addEventListener('pointerdown', (e) => e.stopPropagation());

  sizeBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const order = parseInt(btn.getAttribute('data-order'), 10);
      if (!Number.isNaN(order) && order >= 2 && order <= 5) {
        buildCube(order);
        sizeBtns.forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
        playSnapClick(1.25);
      }
    });
  });

  themeBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const key = btn.getAttribute('data-theme');
      if (THEMES[key]) {
        config.theme = THEMES[key];
        themeBtns.forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
      }
    });
  });

  scaleSlider.addEventListener('input', (e) => {
    config.scale = parseFloat(e.target.value);
    scaleValue.textContent = config.scale.toFixed(2) + 'x';
  });

  speedSlider.addEventListener('input', (e) => {
    config.speed = parseFloat(e.target.value);
    speedValue.textContent = config.speed.toFixed(1) + 'x';
  });

  toggleAutoBtn.addEventListener('click', () => {
    config.autoShowcase = !config.autoShowcase;
    toggleAutoBtn.classList.toggle('on', config.autoShowcase);
  });

  toggleSfxBtn.addEventListener('click', () => {
    config.sfxEnabled = !config.sfxEnabled;
    toggleSfxBtn.classList.toggle('on', config.sfxEnabled);
    if (config.sfxEnabled) ensureAudio();
  });

  scrambleBtn.addEventListener('click', () => {
    hideHint();
    ensureAudio();
    idleShowcaseTimer = 4.0;
    triggerScramble();
  });

  solveBtn.addEventListener('click', () => {
    hideHint();
    ensureAudio();
    idleShowcaseTimer = 4.0;
    triggerSolve();
  });

  window.__pwInteractive = (speed, intensity, cursorReactive) => {
    if (typeof speed === 'number' && !Number.isNaN(speed)) {
      config.speed = Math.max(0.5, Math.min(2.0, speed));
      speedSlider.value = String(config.speed);
      speedValue.textContent = config.speed.toFixed(1) + 'x';
    }
    if (typeof intensity === 'number' && !Number.isNaN(intensity))
      config.intensity = Math.max(0.2, Math.min(2.0, intensity));
    if (typeof cursorReactive === 'boolean')
      config.cursorReactive = cursorReactive;
  };
})();

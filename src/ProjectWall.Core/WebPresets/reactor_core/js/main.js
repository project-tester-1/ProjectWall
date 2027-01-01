(() => {
  'use strict';

  const COMPONENTS = {
    intake_fan: {
      code: 'ASM-01 // INTAKE & BYPASS',
      title: 'Flared Intake & Swept Fan',
      material: 'Brushed Ti-6Al-4V / Carbon Composite',
      role: 'Double-stage aerodynamic bell-mouth inlet housing 14 inner compressor blades and 26 wide-chord swept bypass blades on a balanced titanium drum.',
      view: 'intake',
      anchor: [-2.05, 0.65, 0.88]
    },
    compressor: {
      code: 'ASM-02 // AXIAL COMPRESSOR',
      title: 'Dual-Stage Axial Compressor',
      material: 'Satin Aerospace Aluminum / Inconel Stators',
      role: 'Counter-balanced high-pressure rotor stages compressing intake flow into the magnetic reactor chamber.',
      view: 'cutaway',
      anchor: [-0.98, 0.36, 0.42]
    },
    reactor_core: {
      code: 'ASM-03 // PLASMA CONTAINMENT',
      title: 'Magnetic Plasma Reactor Core',
      material: 'Cu-W Field Coils / Alumina Ceramic',
      role: 'Annular copper-tungsten induction lamellae and helical confinement coils stabilizing a high-energy amber axial plasma beam.',
      view: 'core',
      anchor: [-0.28, 0.24, 0.08]
    },
    containment_glass: {
      code: 'ASM-04 // OPTICAL SHIELD',
      title: 'Borosilicate Containment Sleeve',
      material: 'Reinforced Quartz-Borosilicate Composite',
      role: 'High-thermal-shock transparent dielectric sleeve isolating the ionized plasma pinch while allowing real-time optical telemetry.',
      view: 'core',
      anchor: [-0.22, 0.34, 0.30]
    },
    cooling_system: {
      code: 'ASM-05 // THERMAL MANAGEMENT',
      title: 'Cryogenic Cooling Modules',
      material: 'Anodized Aluminum Fin Stacks / Titanium',
      role: 'Dorsal and ventral ducted turbo-impellers drawing active airflow across slotted heat-exchanger fins and cryo manifold loops.',
      view: 'cutaway',
      anchor: [-0.50, 0.14, 1.04]
    },
    hydraulics: {
      code: 'ASM-06 // VECTOR ACTUATION',
      title: 'Hydraulic Vectoring Actuators',
      material: 'Hard-Chromed Steel / Ti-Alloy Manifolds',
      role: 'Six circumferential dual-circuit hydraulic cylinders driving variable-geometry exhaust linkage rods at 31.4 MPa.',
      view: 'rear',
      anchor: [0.98, 0.72, 0.56]
    },
    power_conduits: {
      code: 'ASM-07 // ENERGY & CRYO BUS',
      title: 'Power & Coolant Conduits',
      material: 'Shielded Superconducting Harness',
      role: 'Segmented dual-loop power feed and liquid coolant channels synchronizing field coil excitation and cryogenic return flow.',
      view: 'cutaway',
      anchor: [0.12, 0.76, 0.22]
    },
    turbine_stages: {
      code: 'ASM-08 // RECOVERY TURBINES',
      title: 'HP / LP Dual-Spool Turbines',
      material: 'Single-Crystal Ni-Superalloy / Chrome Shaft',
      role: 'Counter-rotating high-pressure and low-pressure turbine rotors extracting shaft work along the continuous central drive spindle.',
      view: 'cutaway',
      anchor: [0.78, 0.42, 0.34]
    },
    exhaust_nozzle: {
      code: 'ASM-09 // THRUST EXHAUST',
      title: 'Stepped Vectoring Exhaust Nozzle',
      material: 'Satin Titanium / Carbon-Ceramic Petals',
      role: 'Ribbed thermal expansion barrel with 16 axial stabilizing strakes, bearing-supported tailcone plug, and 20 actuator petals.',
      view: 'rear',
      anchor: [2.04, 0.38, 0.52]
    },
    chassis_frame: {
      code: 'ASM-10 // STRUCTURAL FRAME',
      title: 'Titanium Cradle & Longerons',
      material: 'CNC Graphite-Titanium Spaceframe',
      role: 'Four longitudinal bridge longerons and damped test-bed mounting saddles transmitting thrust loads to the deck.',
      view: 'overview',
      anchor: [-1.40, 0.46, -1.06]
    }
  };

  const CALLOUT_KEYS = ['intake_fan', 'reactor_core', 'cooling_system', 'hydraulics', 'exhaust_nozzle'];

  const CAMERA_VIEWS = {
    overview: { yaw: -0.66, pitch: 0.20, distMul: 1.05, target: [0.00, 0.00, 0.00], cutaway: false },
    intake:   { yaw: -1.30, pitch: 0.09, distMul: 0.86, target: [-1.42, 0.00, 0.04], cutaway: false },
    cutaway:  { yaw: -0.10, pitch: 0.17, distMul: 1.03, target: [0.02, 0.00, 0.00], cutaway: true },
    core:     { yaw: -0.26, pitch: 0.18, distMul: 0.48, target: [-0.26, 0.00, 0.02], cutaway: true },
    rear:     { yaw: 2.24,  pitch: 0.20, distMul: 0.88, target: [0.72, 0.00, 0.02], cutaway: false }
  };

  const MAT_PARAMS = {
    titanium_dark:    { albedo: [0.048, 0.058, 0.072], metallic: 0.90, roughness: 0.34, grain: 0.70, emi: [0, 0, 0] },
    aluminum_brushed: { albedo: [0.38,  0.42,  0.47],  metallic: 0.96, roughness: 0.22, grain: 0.85, emi: [0, 0, 0] },
    satin_silver:     { albedo: [0.58,  0.62,  0.67],  metallic: 0.98, roughness: 0.16, grain: 0.50, emi: [0, 0, 0] },
    chrome_shaft:     { albedo: [0.74,  0.78,  0.83],  metallic: 0.99, roughness: 0.09, grain: 0.20, emi: [0, 0, 0] },
    graphite:         { albedo: [0.024, 0.028, 0.035], metallic: 0.34, roughness: 0.48, grain: 0.35, emi: [0, 0, 0] },
    copper_alloy:     { albedo: [0.50,  0.22,  0.08],  metallic: 0.93, roughness: 0.24, grain: 0.60, emi: [0, 0, 0] },
    ceramic:          { albedo: [0.36,  0.35,  0.33],  metallic: 0.04, roughness: 0.44, grain: 0.10, emi: [0, 0, 0] },
    conduit_amber:    { albedo: [0.045, 0.048, 0.058], metallic: 0.86, roughness: 0.28, grain: 0.20, emi: [0.48, 0.20, 0.04], flow: 1 },
    conduit_ice:      { albedo: [0.045, 0.052, 0.065], metallic: 0.86, roughness: 0.28, grain: 0.20, emi: [0.18, 0.44, 0.76], flow: 2 },
    led_amber:        { albedo: [0.95,  0.48,  0.10],  metallic: 0.10, roughness: 0.18, grain: 0.0,  emi: [2.10, 0.92, 0.18] },
    led_ice:          { albedo: [0.36,  0.72,  0.98],  metallic: 0.10, roughness: 0.18, grain: 0.0,  emi: [0.35, 0.92, 1.55] },
    led_warm:         { albedo: [0.98,  0.88,  0.72],  metallic: 0.10, roughness: 0.18, grain: 0.0,  emi: [1.65, 1.38, 1.05] }
  };

  const state = {
    tab: 'overview',
    activeView: 'overview',
    cutaway: false,
    cutawaySpring: 0,
    coreLight: true,
    coreLightMix: 1,
    studioLight: true,
    studioLightMix: 1,
    paused: false,
    showLabels: true,
    autoOrbit: true,
    fpsCap: 30,
    railVisible: true,
    hostSync: false,
    throttle: 72,
    hostLoad: { cpu: 26, gpu: 22, ram: 48, valid: false },

    camYaw: -0.66,
    camPitch: 0.20,
    camDist: 6.8,
    camTarget: [0, 0, 0],
    targetYaw: -0.66,
    targetPitch: 0.20,
    targetDistMul: 1.05,
    baseTarget: [0, 0, 0],
    userZoomScale: 1.0,

    dragging: false,
    dragMoved: false,
    lastPx: 0,
    lastPy: 0,
    mx: 0,
    my: 0,

    hoverComp: null,
    selectedComp: null,
    railHoverComp: null,

    // Live reactor simulation quantities
    simTemp: 1482,
    simRpm: 14820,
    simOutput: 428.6,
    simCoolFlow: 42.4,
    simCoolDt: 18.2,
    simHyd: 31.4,
    simPower: 18.2,
    simStab: 99.4,
    simEff: 94.8,
    simThrust: 184.2
  };

  const stageWrap = document.getElementById('stageWrap');
  let glCanvas = document.getElementById('glCanvas');
  const overlayCanvas = document.getElementById('overlayCanvas');
  const octx = overlayCanvas.getContext('2d');
  const GL_CONTEXT_CANDIDATES = [
    { antialias: true, alpha: false, powerPreference: 'high-performance' },
    { antialias: true, alpha: false },
    { antialias: false, alpha: false },
    { antialias: false, alpha: false, failIfMajorPerformanceCaveat: false }
  ];
  let gl = null;
  let glLost = false;
  let glLostAt = 0;
  let lastRecoverAttempt = 0;

  function tryCreateWebGL2(canvas) {
    if (!canvas) return null;
    for (const opts of GL_CONTEXT_CANDIDATES) {
      try {
        const ctx = canvas.getContext('webgl2', opts);
        if (ctx && !ctx.isContextLost()) return ctx;
      } catch {}
    }
    return null;
  }

  gl = tryCreateWebGL2(glCanvas);

  const railEl = document.getElementById('rail');
  const cfgPanel = document.getElementById('cfgPanel');
  const internalsPanel = document.getElementById('internalsPanel');
  const systemsPanel = document.getElementById('systemsPanel');
  const systemsList = document.getElementById('systemsList');
  const inspectCard = document.getElementById('inspectCard');
  const outputSpark = document.getElementById('outputSpark');
  const sparkCtx = outputSpark.getContext('2d');
  const outHist = new Array(38).fill(428);

  const clamp = (v, lo, hi) => (v < lo ? lo : (v > hi ? hi : v));
  const lerp = (a, b, t) => a + (b - a) * t;

  // Populate Systems list cleanly
  Object.keys(COMPONENTS).forEach((key) => {
    const c = COMPONENTS[key];
    const btn = document.createElement('button');
    btn.className = 'sub-item';
    btn.type = 'button';
    btn.setAttribute('data-comp', key);
    btn.innerHTML = `<span>${c.title}</span><small>${c.code.split(' ')[0]}</small>`;
    btn.addEventListener('pointerenter', () => { state.railHoverComp = key; });
    btn.addEventListener('pointerleave', () => { state.railHoverComp = null; });
    btn.addEventListener('click', () => selectComponent(key, true));
    systemsList.appendChild(btn);
  });

  // =========================================================================
  // 1. COMPACT 3D MATRIX & RAY MATH
  // =========================================================================
  function mat4Identity() {
    return new Float32Array([1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1]);
  }

  function mat4Mul(a, b) {
    const out = new Float32Array(16);
    for (let c = 0; c < 4; c++) {
      for (let r = 0; r < 4; r++) {
        out[c * 4 + r] =
          a[r] * b[c * 4] +
          a[4 + r] * b[c * 4 + 1] +
          a[8 + r] * b[c * 4 + 2] +
          a[12 + r] * b[c * 4 + 3];
      }
    }
    return out;
  }

  function mat4Perspective(fovRad, aspect, near, far) {
    const f = 1.0 / Math.tan(fovRad * 0.5);
    const nf = 1.0 / (near - far);
    return new Float32Array([
      f / aspect, 0, 0, 0,
      0, f, 0, 0,
      0, 0, (far + near) * nf, -1,
      0, 0, (2 * far * near) * nf, 0
    ]);
  }

  function mat4Ortho(l, r, b, t, n, f) {
    return new Float32Array([
      2 / (r - l), 0, 0, 0,
      0, 2 / (t - b), 0, 0,
      0, 0, -2 / (f - n), 0,
      -(r + l) / (r - l), -(t + b) / (t - b), -(f + n) / (f - n), 1
    ]);
  }

  function mat4LookAt(eye, target, up) {
    let zx = eye[0] - target[0], zy = eye[1] - target[1], zz = eye[2] - target[2];
    let len = Math.hypot(zx, zy, zz) || 1;
    zx /= len; zy /= len; zz /= len;

    let xx = up[1] * zz - up[2] * zy;
    let xy = up[2] * zx - up[0] * zz;
    let xz = up[0] * zy - up[1] * zx;
    len = Math.hypot(xx, xy, xz) || 1;
    xx /= len; xy /= len; xz /= len;

    const yx = zy * xz - zz * xy;
    const yy = zz * xx - zx * xz;
    const yz = zx * xy - zy * xx;

    return new Float32Array([
      xx, yx, zx, 0,
      xy, yy, zy, 0,
      xz, yz, zz, 0,
      -(xx * eye[0] + xy * eye[1] + xz * eye[2]),
      -(yx * eye[0] + yy * eye[1] + yz * eye[2]),
      -(zx * eye[0] + zy * eye[1] + zz * eye[2]),
      1
    ]);
  }

  function mat4Translate(x, y, z) {
    return new Float32Array([1,0,0,0, 0,1,0,0, 0,0,1,0, x,y,z,1]);
  }

  function mat4RotateX(rad) {
    const c = Math.cos(rad), s = Math.sin(rad);
    return new Float32Array([1,0,0,0, 0,c,s,0, 0,-s,c,0, 0,0,0,1]);
  }

  function mat4RotateAxisAroundPivot(pivot, axis, rad) {
    const c = Math.cos(rad), s = Math.sin(rad), ic = 1 - c;
    const [x, y, z] = axis;
    const rot = new Float32Array([
      x*x*ic + c,     x*y*ic + z*s, x*z*ic - y*s, 0,
      x*y*ic - z*s,   y*y*ic + c,   y*z*ic + x*s, 0,
      x*z*ic + y*s,   y*z*ic - x*s, z*z*ic + c,   0,
      0, 0, 0, 1
    ]);
    const tNeg = mat4Translate(-pivot[0], -pivot[1], -pivot[2]);
    const tPos = mat4Translate(pivot[0], pivot[1], pivot[2]);
    return mat4Mul(tPos, mat4Mul(rot, tNeg));
  }

  function mat4Invert(m) {
    const inv = new Float32Array(16);
    inv[0] = m[5]*m[10]*m[15] - m[5]*m[11]*m[14] - m[9]*m[6]*m[15] + m[9]*m[7]*m[14] + m[13]*m[6]*m[11] - m[13]*m[7]*m[10];
    inv[4] = -m[4]*m[10]*m[15] + m[4]*m[11]*m[14] + m[8]*m[6]*m[15] - m[8]*m[7]*m[14] - m[12]*m[6]*m[11] + m[12]*m[7]*m[10];
    inv[8] = m[4]*m[9]*m[15] - m[4]*m[11]*m[13] - m[8]*m[5]*m[15] + m[8]*m[7]*m[13] + m[12]*m[5]*m[11] - m[12]*m[7]*m[9];
    inv[12] = -m[4]*m[9]*m[14] + m[4]*m[10]*m[13] + m[8]*m[5]*m[14] - m[8]*m[6]*m[13] - m[12]*m[5]*m[10] + m[12]*m[6]*m[9];
    inv[1] = -m[1]*m[10]*m[15] + m[1]*m[11]*m[14] + m[9]*m[2]*m[15] - m[9]*m[3]*m[14] - m[13]*m[2]*m[11] + m[13]*m[3]*m[10];
    inv[5] = m[0]*m[10]*m[15] - m[0]*m[11]*m[14] - m[8]*m[2]*m[15] + m[8]*m[3]*m[14] + m[12]*m[2]*m[11] - m[12]*m[3]*m[10];
    inv[9] = -m[0]*m[9]*m[15] + m[0]*m[11]*m[13] + m[8]*m[1]*m[15] - m[8]*m[3]*m[13] - m[12]*m[1]*m[11] + m[12]*m[3]*m[9];
    inv[13] = m[0]*m[9]*m[14] - m[0]*m[10]*m[13] - m[8]*m[1]*m[14] + m[8]*m[2]*m[13] + m[12]*m[1]*m[10] - m[12]*m[2]*m[9];
    inv[2] = m[1]*m[6]*m[15] - m[1]*m[7]*m[14] - m[5]*m[2]*m[15] + m[5]*m[3]*m[14] + m[13]*m[2]*m[7] - m[13]*m[3]*m[6];
    inv[6] = -m[0]*m[6]*m[15] + m[0]*m[7]*m[14] + m[4]*m[2]*m[15] - m[4]*m[3]*m[14] - m[12]*m[2]*m[7] + m[12]*m[3]*m[6];
    inv[10] = m[0]*m[5]*m[15] - m[0]*m[7]*m[13] - m[4]*m[1]*m[15] + m[4]*m[3]*m[13] + m[12]*m[1]*m[7] - m[12]*m[3]*m[5];
    inv[14] = -m[0]*m[5]*m[14] + m[0]*m[6]*m[13] + m[4]*m[1]*m[14] - m[4]*m[2]*m[13] - m[12]*m[1]*m[6] + m[12]*m[2]*m[5];
    inv[3] = -m[1]*m[6]*m[11] + m[1]*m[7]*m[10] + m[5]*m[2]*m[11] - m[5]*m[3]*m[10] - m[9]*m[2]*m[7] + m[9]*m[3]*m[6];
    inv[7] = m[0]*m[6]*m[11] - m[0]*m[7]*m[10] - m[4]*m[2]*m[11] + m[4]*m[3]*m[10] + m[8]*m[2]*m[7] - m[8]*m[3]*m[6];
    inv[11] = -m[0]*m[5]*m[11] + m[0]*m[7]*m[9] + m[4]*m[1]*m[11] - m[4]*m[3]*m[9] - m[8]*m[1]*m[7] + m[8]*m[3]*m[5];
    inv[15] = m[0]*m[5]*m[10] - m[0]*m[6]*m[9] - m[4]*m[1]*m[10] + m[4]*m[2]*m[9] + m[8]*m[1]*m[6] - m[8]*m[2]*m[5];
    let det = m[0]*inv[0] + m[1]*inv[4] + m[2]*inv[8] + m[3]*inv[12];
    if (Math.abs(det) < 1e-8) return mat4Identity();
    det = 1.0 / det;
    for (let i = 0; i < 16; i++) inv[i] *= det;
    return inv;
  }

  function transformPoint(m, p) {
    const w = m[3]*p[0] + m[7]*p[1] + m[11]*p[2] + m[15] || 1;
    return [
      (m[0]*p[0] + m[4]*p[1] + m[8]*p[2] + m[12]) / w,
      (m[1]*p[0] + m[5]*p[1] + m[9]*p[2] + m[13]) / w,
      (m[2]*p[0] + m[6]*p[1] + m[10]*p[2] + m[14]) / w
    ];
  }

  function projectToScreen(vpMat, p, w, h) {
    const x = vpMat[0]*p[0] + vpMat[4]*p[1] + vpMat[8]*p[2] + vpMat[12];
    const y = vpMat[1]*p[0] + vpMat[5]*p[1] + vpMat[9]*p[2] + vpMat[13];
    const z = vpMat[2]*p[0] + vpMat[6]*p[1] + vpMat[10]*p[2] + vpMat[14];
    const wc = vpMat[3]*p[0] + vpMat[7]*p[1] + vpMat[11]*p[2] + vpMat[15];
    if (wc <= 0.01) return null;
    return { x: (x / wc * 0.5 + 0.5) * w, y: (0.5 - y / wc * 0.5) * h, depth: z / wc };
  }

  // =========================================================================
  // 2. WEBGL2 SHADERS (SHADOW + PBR IBL + PLASMA + GLASS + STUDIO FLOOR + BLOOM)
  // =========================================================================
  const SHADOW_VS = `#version 300 es
  precision highp float;
  layout(location = 0) in vec3 aPos;
  uniform mat4 uModel;
  uniform mat4 uLightVP;
  void main() {
    gl_Position = uLightVP * uModel * vec4(aPos, 1.0);
  }`;

  const SHADOW_FS = `#version 300 es
  precision highp float;
  void main() {}`;

  const PBR_VS = `#version 300 es
  precision highp float;
  layout(location = 0) in vec3 aPos;
  layout(location = 1) in vec3 aNormal;
  layout(location = 2) in float aAO;
  layout(location = 3) in vec2 aUv;
  uniform mat4 uModel;
  uniform mat4 uViewProj;
  uniform mat4 uLightVP;
  out vec3 vWorldPos;
  out vec3 vLocalPos;
  out vec3 vWorldNrm;
  out float vAO;
  out vec2 vUv;
  out vec4 vShadowCoord;
  void main() {
    vec4 wp = uModel * vec4(aPos, 1.0);
    vWorldPos = wp.xyz;
    vLocalPos = aPos;
    vWorldNrm = normalize(mat3(uModel) * aNormal);
    vAO = aAO;
    vUv = aUv;
    vShadowCoord = uLightVP * wp;
    gl_Position = uViewProj * wp;
  }`;

  const PBR_FS = `#version 300 es
  precision highp float;
  precision highp sampler2DShadow;

  in vec3 vWorldPos;
  in vec3 vLocalPos;
  in vec3 vWorldNrm;
  in float vAO;
  in vec2 vUv;
  in vec4 vShadowCoord;

  uniform sampler2D uEnvTex;
  uniform sampler2DShadow uShadowMap;
  uniform float uUseShadow;
  uniform vec3 uCamPos;
  uniform vec3 uAlbedo;
  uniform float uMetallic;
  uniform float uRoughness;
  uniform float uGrain;
  uniform vec3 uEmissive;
  uniform float uFlowMode;
  uniform float uCorePulse;
  uniform float uCoreLightMix;
  uniform float uStudioMix;
  uniform float uHighlight;
  uniform float uAlpha;
  uniform float uTime;
  uniform float uDirectTone;

  out vec4 fragColor;
  const float PI = 3.14159265;

  vec3 sampleIBL(vec3 dir, float rough) {
    float u = atan(dir.y, dir.x) / (2.0 * PI) + 0.5;
    float v = acos(clamp(dir.z, -1.0, 1.0)) / PI;
    vec3 env = textureLod(uEnvTex, vec2(u, v), rough * 5.0).rgb;
    return pow(env, vec3(2.2)) * 4.2;
  }

  float sampleShadow() {
    if (uUseShadow < 0.5) return 1.0;
    vec3 proj = vShadowCoord.xyz / max(vShadowCoord.w, 0.0001);
    proj = proj * 0.5 + 0.5;
    if (proj.x < 0.01 || proj.x > 0.99 || proj.y < 0.01 || proj.y > 0.99 || proj.z > 1.0)
      return 1.0;
    float bias = 0.0022;
    vec2 ts = vec2(1.0 / 1024.0);
    float s = 0.0;
    s += texture(uShadowMap, vec3(proj.xy, proj.z - bias));
    s += texture(uShadowMap, vec3(proj.xy + vec2( 1.4,  0.6) * ts, proj.z - bias));
    s += texture(uShadowMap, vec3(proj.xy + vec2(-1.4, -0.6) * ts, proj.z - bias));
    s += texture(uShadowMap, vec3(proj.xy + vec2(-0.6,  1.4) * ts, proj.z - bias));
    s += texture(uShadowMap, vec3(proj.xy + vec2( 0.6, -1.4) * ts, proj.z - bias));
    return s * 0.2;
  }

  float D_GGX(float NdotH, float rough) {
    float a = rough * rough;
    float a2 = a * a;
    float d = (NdotH * NdotH) * (a2 - 1.0) + 1.0;
    return a2 / max(PI * d * d, 0.0001);
  }

  float G_Schlick(float NdotV, float rough) {
    float r = rough + 1.0;
    float k = (r * r) / 8.0;
    return NdotV / (NdotV * (1.0 - k) + k);
  }

  vec3 F_Schlick(float cosT, vec3 F0) {
    return F0 + (1.0 - F0) * pow(clamp(1.0 - cosT, 0.0, 1.0), 5.0);
  }

  vec3 F_SchlickRough(float cosT, vec3 F0, float rough) {
    return F0 + (max(vec3(1.0 - rough), F0) - F0) * pow(clamp(1.0 - cosT, 0.0, 1.0), 5.0);
  }

  vec3 evalDirLight(vec3 L, vec3 Lcol, vec3 N, vec3 V, vec3 F0, float rough, vec3 albedo, float metal, float shadow) {
    vec3 H = normalize(V + L);
    float NdotL = max(dot(N, L), 0.0);
    float NdotV = max(dot(N, V), 0.001);
    float NdotH = max(dot(N, H), 0.0);
    float D = D_GGX(NdotH, rough);
    float G = G_Schlick(NdotV, rough) * G_Schlick(NdotL, rough);
    vec3 F = F_Schlick(max(dot(H, V), 0.0), F0);
    vec3 spec = (D * G * F) / max(4.0 * NdotV * NdotL, 0.001);
    vec3 kD = (1.0 - F) * (1.0 - metal);
    return (kD * albedo / PI + spec) * Lcol * NdotL * shadow;
  }

  vec3 evalPointLight(vec3 Lpos, vec3 Lcol, float Lrad, vec3 N, vec3 V, vec3 F0, float rough, vec3 albedo, float metal) {
    vec3 Lvec = Lpos - vWorldPos;
    float dist = length(Lvec);
    vec3 L = Lvec / max(dist, 0.001);
    float atten = 1.0 / (1.0 + dist * dist * (1.6 / max(Lrad, 0.08)));
    return evalDirLight(L, Lcol * atten, N, V, F0, rough, albedo, metal, 1.0);
  }

  vec3 aces(vec3 x) {
    return (x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14);
  }

  void main() {
    vec3 N = normalize(vWorldNrm);
    vec3 V = normalize(uCamPos - vWorldPos);
    float NdotV = max(dot(N, V), 0.001);

    // Fine machined radial brushed-metal micro-grain (smooth, no angular moire)
    float axialGrain = sin(vLocalPos.x * 380.0) * 0.5 + sin(vLocalPos.x * 910.0) * 0.25;
    float rough = clamp(uRoughness + axialGrain * 0.018 * uGrain, 0.06, 0.94);
    vec3 albedo = max(vec3(0.008), uAlbedo * (1.0 + axialGrain * 0.022 * uGrain));
    vec3 F0 = mix(vec3(0.04), albedo, uMetallic);

    float shadow = sampleShadow();
    float studio = mix(0.20, 1.0, uStudioMix);

    vec3 Lo = vec3(0.0);
    // Key studio softbox (front-top-right/side) + Fill + Cool Rim
    Lo += evalDirLight(normalize(vec3(-0.42, 0.55, 0.85)), vec3(1.85, 1.95, 2.08) * studio, N, V, F0, rough, albedo, uMetallic, mix(0.32, 1.0, shadow));
    Lo += evalDirLight(normalize(vec3(0.50, -0.70, 0.35)), vec3(0.42, 0.54, 0.72) * studio, N, V, F0, rough, albedo, uMetallic, 1.0);
    Lo += evalDirLight(normalize(vec3(0.35, 0.60, -0.55)), vec3(0.48, 0.60, 0.76) * studio, N, V, F0, rough, albedo, uMetallic, 1.0);

    // Localized experimental reactor illumination (Amber core + Ice-blue aft field)
    float cMul = uCorePulse * uCoreLightMix;
    Lo += evalPointLight(vec3(-0.26, 0.08, 0.0), vec3(5.8, 2.45, 0.55) * cMul, 1.15, N, V, F0, rough, albedo, uMetallic);
    Lo += evalPointLight(vec3(-0.48, 0.0, 0.0),  vec3(3.4, 1.45, 0.30) * cMul, 0.85, N, V, F0, rough, albedo, uMetallic);
    Lo += evalPointLight(vec3(2.15, 0.0, 0.0),   vec3(0.65, 1.45, 2.40) * cMul, 0.75, N, V, F0, rough, albedo, uMetallic);

    // Studio IBL reflections + baked Blender raycast AO
    vec3 R = reflect(-V, N);
    vec3 envCol = sampleIBL(R, rough) * studio;
    vec3 Fenv = F_SchlickRough(NdotV, F0, rough);
    float specAO = clamp(mix(0.35, 1.0, vAO), 0.0, 1.0);
    vec3 ambient = (1.0 - uMetallic) * albedo * vec3(0.032, 0.042, 0.058) * studio * vAO
                 + Fenv * envCol * specAO * mix(0.35, 1.05, uMetallic);

    vec3 emi = uEmissive;
    if (uFlowMode > 0.5) {
      float dir = uFlowMode < 1.5 ? 1.0 : -1.0;
      float wave = 0.5 + 0.5 * sin(vUv.x * 28.0 - dir * uTime * 4.5);
      float pulse = pow(wave, 20.0);
      emi = uEmissive * (0.04 + pulse * 1.35) * uCoreLightMix;
    } else {
      emi *= mix(0.12, 1.0, uCoreLightMix);
    }

    vec3 color = ambient + Lo + emi;

    // Restrained hover / selection highlight (clean ice-blue Fresnel lift, never cartoonish)
    if (uHighlight > 0.01) {
      float rim = pow(1.0 - NdotV, 2.4);
      color += vec3(0.42, 0.78, 1.0) * (0.14 + rim * 0.65) * uHighlight;
    }

    if (uDirectTone > 0.5) {
      color = pow(clamp(aces(color), 0.0, 1.0), vec3(1.0 / 2.2));
    }
    fragColor = vec4(color, uAlpha);
  }`;

  // Dark Studio Ground Floor Shader (receives soft PCF shadow + contact AO + core amber floor bounce)
  const FLOOR_VS = `#version 300 es
  precision highp float;
  layout(location = 0) in vec3 aPos;
  uniform mat4 uViewProj;
  uniform mat4 uLightVP;
  out vec3 vWorldPos;
  out vec4 vShadowCoord;
  void main() {
    vWorldPos = aPos;
    vShadowCoord = uLightVP * vec4(aPos, 1.0);
    gl_Position = uViewProj * vec4(aPos, 1.0);
  }`;

  const FLOOR_FS = `#version 300 es
  precision highp float;
  precision highp sampler2DShadow;
  in vec3 vWorldPos;
  in vec4 vShadowCoord;
  uniform sampler2DShadow uShadowMap;
  uniform float uUseShadow;
  uniform vec3 uCamPos;
  uniform float uCorePulse;
  uniform float uCoreLightMix;
  uniform float uStudioMix;
  uniform float uDirectTone;
  out vec4 fragColor;

  float sampleShadow() {
    if (uUseShadow < 0.5) return 1.0;
    vec3 proj = vShadowCoord.xyz / max(vShadowCoord.w, 0.0001);
    proj = proj * 0.5 + 0.5;
    if (proj.x < 0.01 || proj.x > 0.99 || proj.y < 0.01 || proj.y > 0.99 || proj.z > 1.0)
      return 1.0;
    float bias = 0.0025;
    vec2 ts = vec2(1.0 / 1024.0);
    float s = 0.0;
    for (int dx = -1; dx <= 1; dx++) {
      for (int dy = -1; dy <= 1; dy++) {
        s += texture(uShadowMap, vec3(proj.xy + vec2(float(dx), float(dy)) * ts * 1.4, proj.z - bias));
      }
    }
    return s / 9.0;
  }

  void main() {
    float rDist = length(vWorldPos.xy * vec2(0.72, 1.05));
    float fade = 1.0 - smoothstep(1.8, 6.2, rDist);
    if (fade <= 0.001) discard;

    vec3 V = normalize(uCamPos - vWorldPos);
    float fres = pow(1.0 - max(V.z, 0.001), 3.0);
    float shadow = sampleShadow();

    // Soft analytical contact AO under the engine & twin cradle feet
    float dx = max(abs(vWorldPos.x) - 2.35, 0.0);
    float dy = vWorldPos.y;
    float cylContact = smoothstep(0.0, 1.35, length(vec2(dx * 0.85, dy * 0.95)));
    float cradleF = smoothstep(0.0, 0.42, length(vec2((vWorldPos.x + 1.42) * 1.2, vWorldPos.y * 0.95)));
    float cradleA = smoothstep(0.0, 0.38, length(vec2((vWorldPos.x - 1.30) * 1.3, vWorldPos.y * 1.05)));
    float ao = mix(0.18, 1.0, cylContact * mix(0.45, 1.0, cradleF * cradleA));

    float studio = mix(0.15, 1.0, uStudioMix);
    vec3 baseCol = vec3(0.013, 0.017, 0.024) * studio;
    // Key floor light + subtle glossy sheen
    float keySpot = exp(-dot(vWorldPos.xy, vWorldPos.xy) * 0.085);
    vec3 col = baseCol * (0.45 + 0.85 * keySpot) * mix(0.28, 1.0, shadow) * ao;
    col += vec3(0.018, 0.025, 0.038) * fres * studio * ao;

    // Warm amber reactor bounce reflection on floor beneath central chamber
    vec2 coreOff = vWorldPos.xy - vec2(-0.28, 0.0);
    float coreSpot = exp(-dot(coreOff, coreOff) * 0.72);
    col += vec3(0.42, 0.16, 0.035) * coreSpot * uCorePulse * uCoreLightMix * mix(0.35, 1.0, shadow);

    // Subtle ice-blue reflection beneath rear nozzle
    vec2 aftOff = vWorldPos.xy - vec2(2.15, 0.0);
    float aftSpot = exp(-dot(aftOff, aftOff) * 1.35);
    col += vec3(0.04, 0.10, 0.19) * aftSpot * uCorePulse * uCoreLightMix * 0.65;

    vec3 bg = vec3(0.008, 0.011, 0.017);
    col = mix(bg, col, fade);

    if (uDirectTone > 0.5) {
      col = (col * (2.51 * col + 0.03)) / (col * (2.43 * col + 0.59) + 0.14);
      col = pow(clamp(col, 0.0, 1.0), vec3(1.0 / 2.2));
    }
    fragColor = vec4(col, 1.0);
  }`;

  // Volumetric Contained Plasma Core Shader (directional amber jet + subtle ice/violet magnetic pinch)
  const PLASMA_VS = `#version 300 es
  precision highp float;
  layout(location = 0) in vec3 aPos;
  layout(location = 1) in vec3 aNormal;
  uniform mat4 uModel;
  uniform mat4 uViewProj;
  out vec3 vWorldPos;
  out vec3 vLocalPos;
  out vec3 vWorldNrm;
  void main() {
    vec4 wp = uModel * vec4(aPos, 1.0);
    vWorldPos = wp.xyz;
    vLocalPos = aPos;
    vWorldNrm = normalize(mat3(uModel) * aNormal);
    gl_Position = uViewProj * wp;
  }`;

  const PLASMA_FS = `#version 300 es
  precision highp float;
  in vec3 vWorldPos;
  in vec3 vLocalPos;
  in vec3 vWorldNrm;
  uniform vec3 uCamPos;
  uniform float uTime;
  uniform float uCorePulse;
  uniform float uCoreLightMix;
  uniform float uDirectTone;
  out vec4 fragColor;

  void main() {
    vec3 N = normalize(vWorldNrm);
    vec3 V = normalize(uCamPos - vWorldPos);
    float ndv = abs(dot(N, V));
    float coreFalloff = pow(clamp(ndv, 0.0, 1.0), 1.35);
    float edgeSheath = pow(1.0 - clamp(ndv, 0.0, 1.0), 2.2);

    float flow = 0.78 + 0.22 * sin(vLocalPos.x * 28.0 - uTime * 11.0 + sin(vLocalPos.y * 14.0));
    float hotMask = smoothstep(-0.55, -0.22, vLocalPos.x) * (1.0 - smoothstep(-0.02, 0.16, vLocalPos.x));

    vec3 whiteHot = vec3(2.9, 2.05, 1.15);
    vec3 amberBody = vec3(2.6, 0.88, 0.12);
    vec3 icePinch = vec3(0.35, 0.82, 1.55);
    vec3 violetEdge = vec3(0.45, 0.28, 0.95);

    vec3 col = mix(amberBody, whiteHot, clamp(coreFalloff * 0.72 + hotMask * 0.25, 0.0, 1.0));
    col += mix(icePinch, violetEdge, 0.30) * edgeSheath * 0.65;
    col *= flow * uCorePulse * uCoreLightMix;

    float alpha = clamp((coreFalloff * 0.82 + edgeSheath * 0.24) * uCoreLightMix, 0.0, 0.92);
    if (uDirectTone > 0.5) {
      col = (col * (2.51 * col + 0.03)) / (col * (2.43 * col + 0.59) + 0.14);
      col = pow(clamp(col, 0.0, 1.0), vec3(1.0 / 2.2));
    }
    fragColor = vec4(col * alpha, alpha);
  }`;

  // Borosilicate Containment Glass Shader (Fresnel reflection + cool optical tint)
  const GLASS_FS = `#version 300 es
  precision highp float;
  in vec3 vWorldPos;
  in vec3 vLocalPos;
  in vec3 vWorldNrm;
  uniform sampler2D uEnvTex;
  uniform vec3 uCamPos;
  uniform float uCorePulse;
  uniform float uCoreLightMix;
  uniform float uStudioMix;
  uniform float uHighlight;
  uniform float uDirectTone;
  out vec4 fragColor;
  const float PI = 3.14159265;

  vec3 sampleIBL(vec3 dir, float rough) {
    float u = atan(dir.y, dir.x) / (2.0 * PI) + 0.5;
    float v = acos(clamp(dir.z, -1.0, 1.0)) / PI;
    vec3 env = textureLod(uEnvTex, vec2(u, v), rough * 5.0).rgb;
    return pow(env, vec3(2.2)) * 4.2;
  }

  void main() {
    vec3 N = normalize(vWorldNrm);
    vec3 V = normalize(uCamPos - vWorldPos);
    float ndv = max(abs(dot(N, V)), 0.001);
    float fres = 0.06 + 0.88 * pow(1.0 - ndv, 3.6);

    vec3 R = reflect(-V, N);
    vec3 env = sampleIBL(R, 0.05) * mix(0.25, 1.0, uStudioMix);
    vec3 bodyTint = vec3(0.08, 0.13, 0.18) * mix(0.3, 1.0, uStudioMix);
    vec3 innerBounce = vec3(1.1, 0.48, 0.12) * pow(1.0 - ndv, 1.8) * 0.32 * uCorePulse * uCoreLightMix;
    vec3 col = bodyTint + env * fres + innerBounce;
    if (uHighlight > 0.01) {
      col += vec3(0.45, 0.82, 1.0) * (0.2 + fres * 0.8) * uHighlight;
    }
    float alpha = clamp(0.16 + fres * 0.72, 0.14, 0.88);
    if (uDirectTone > 0.5) {
      col = (col * (2.51 * col + 0.03)) / (col * (2.43 * col + 0.59) + 0.14);
      col = pow(clamp(col, 0.0, 1.0), vec3(1.0 / 2.2));
    }
    fragColor = vec4(col, alpha);
  }`;

  // Fullscreen Post-Process Shaders (Bright extract, separable Gaussian blur, ACES composite)
  const QUAD_VS = `#version 300 es
  precision highp float;
  layout(location = 0) in vec2 aPos;
  out vec2 vUv;
  void main() {
    vUv = aPos * 0.5 + 0.5;
    gl_Position = vec4(aPos, 0.0, 1.0);
  }`;

  const BRIGHT_FS = `#version 300 es
  precision highp float;
  in vec2 vUv;
  uniform sampler2D uSceneTex;
  out vec4 fragColor;
  void main() {
    vec3 c = texture(uSceneTex, vUv).rgb;
    float lum = dot(c, vec3(0.2126, 0.7152, 0.0722));
    float knee = smoothstep(1.85, 2.85, lum);
    fragColor = vec4(c * knee * 0.42, 1.0);
  }`;

  const BLUR_FS = `#version 300 es
  precision highp float;
  in vec2 vUv;
  uniform sampler2D uTex;
  uniform vec2 uDir;
  out vec4 fragColor;
  void main() {
    vec3 sum = texture(uTex, vUv).rgb * 0.227027;
    sum += texture(uTex, vUv + uDir * 1.384615).rgb * 0.316216;
    sum += texture(uTex, vUv - uDir * 1.384615).rgb * 0.316216;
    sum += texture(uTex, vUv + uDir * 3.230769).rgb * 0.070270;
    sum += texture(uTex, vUv - uDir * 3.230769).rgb * 0.070270;
    fragColor = vec4(sum, 1.0);
  }`;

  const COMPOSITE_FS = `#version 300 es
  precision highp float;
  in vec2 vUv;
  uniform sampler2D uSceneTex;
  uniform sampler2D uBloomTex;
  out vec4 fragColor;
  void main() {
    vec3 hdr = texture(uSceneTex, vUv).rgb + texture(uBloomTex, vUv).rgb * 0.68;
    // ACES Filmic Tone Mapping
    vec3 mapped = (hdr * (2.51 * hdr + 0.03)) / (hdr * (2.43 * hdr + 0.59) + 0.14);
    mapped = pow(clamp(mapped, 0.0, 1.0), vec3(1.0 / 2.2));
    // Subtle dark vignette framing
    vec2 d = vUv - 0.5;
    mapped *= 1.0 - dot(d, d) * 0.22;
    fragColor = vec4(mapped, 1.0);
  }`;

  // =========================================================================
  // 3. WEBGL2 INITIALIZATION, TEXTURES, BUFFERS & FBO PIPELINE
  // =========================================================================
  let progShadow = null, progPbr = null, progFloor = null, progPlasma = null;
  let progGlass = null, progBright = null, progBlur = null, progComp = null;
  let uShadow = {}, uPbr = {}, uFloor = {}, uPlasma = {}, uGlass = {}, uBright = {}, uBlur = {}, uComp = {};
  let envTex = null, floorVao = null, floorBuf = null, quadVao = null, quadBuf = null;
  let shadowFbo = null, shadowTex = null, hasShadowMap = false;
  let hdrFbo = null, hdrTex = null, hdrDepth = null, bloomFboA = null, bloomTexA = null, bloomFboB = null, bloomTexB = null;
  let useHdrPipeline = false;
  let fbW = 1, fbH = 1;

  const meshes = [];
  const pistonMeshes = [];

  function b64ToBytes(b64) {
    const bin = atob(b64);
    const arr = new Uint8Array(bin.length);
    for (let i = 0; i < bin.length; i++) arr[i] = bin.charCodeAt(i);
    return arr;
  }

  function resetGlHandles() {
    progShadow = progPbr = progFloor = progPlasma = null;
    progGlass = progBright = progBlur = progComp = null;
    uShadow = {}; uPbr = {}; uFloor = {}; uPlasma = {}; uGlass = {}; uBright = {}; uBlur = {}; uComp = {};
    envTex = floorVao = floorBuf = quadVao = quadBuf = null;
    shadowFbo = shadowTex = null;
    hasShadowMap = false;
    hdrFbo = hdrTex = hdrDepth = bloomFboA = bloomTexA = bloomFboB = bloomTexB = null;
    useHdrPipeline = false;
    meshes.length = 0;
    pistonMeshes.length = 0;
  }

  function linkProgram(vsSrc, fsSrc, uniformNames) {
    const compile = (type, src) => {
      const s = gl.createShader(type);
      if (!s) return null;
      gl.shaderSource(s, src);
      gl.compileShader(s);
      if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) {
        gl.deleteShader(s);
        return null;
      }
      return s;
    };
    const vs = compile(gl.VERTEX_SHADER, vsSrc);
    const fs = compile(gl.FRAGMENT_SHADER, fsSrc);
    if (!vs || !fs) {
      if (vs) gl.deleteShader(vs);
      if (fs) gl.deleteShader(fs);
      return null;
    }
    const p = gl.createProgram();
    if (!p) {
      gl.deleteShader(vs);
      gl.deleteShader(fs);
      return null;
    }
    gl.attachShader(p, vs);
    gl.attachShader(p, fs);
    gl.linkProgram(p);
    gl.detachShader(p, vs);
    gl.detachShader(p, fs);
    gl.deleteShader(vs);
    gl.deleteShader(fs);
    if (!gl.getProgramParameter(p, gl.LINK_STATUS)) {
      gl.deleteProgram(p);
      return null;
    }
    const locs = {};
    uniformNames.forEach((n) => { locs[n] = gl.getUniformLocation(p, n); });
    return { p, locs };
  }

  function createStudioEnvTexture() {
    const w = 512, h = 256;
    const data = new Uint8Array(w * h * 4);
    const smoothstep = (e0, e1, x) => {
      const t = clamp((x - e0) / (e1 - e0), 0, 1);
      return t * t * (3 - 2 * t);
    };
    for (let y = 0; y < h; y++) {
      const v = (y + 0.5) / h;
      const theta = v * Math.PI;
      const sinT = Math.sin(theta), cosT = Math.cos(theta);
      for (let x = 0; x < w; x++) {
        const u = (x + 0.5) / w;
        const phi = (u - 0.5) * Math.PI * 2.0;
        const dx = Math.cos(phi) * sinT;
        const dy = Math.sin(phi) * sinT;
        const dz = cosT;

        // Smooth midnight navy studio gradient
        const upMix = clamp(dz * 0.5 + 0.5, 0, 1);
        let r = lerp(0.015, 0.068, Math.pow(upMix, 1.4));
        let g = lerp(0.022, 0.092, Math.pow(upMix, 1.4));
        let b = lerp(0.038, 0.148, Math.pow(upMix, 1.4));

        // Broad overhead softbox strip (velvety smooth specular falloff)
        const keyDot = dx * -0.32 + dy * 0.48 + dz * 0.82;
        const keySoftbox = smoothstep(0.32, 0.96, keyDot) * 2.8;
        r += keySoftbox * 0.94; g += keySoftbox * 0.97; b += keySoftbox * 1.00;

        // Secondary lateral cool rim diffuser
        const rimDot = dx * 0.52 + dy * -0.74 + dz * 0.42;
        const rimBand = smoothstep(0.45, 0.98, rimDot) * 1.9;
        r += rimBand * 0.78; g += rimBand * 0.89; b += rimBand * 1.00;

        // Subtle warm lower studio floor bounce
        const warmDot = dx * -0.15 + dy * 0.25 + dz * -0.95;
        const warmBand = smoothstep(0.30, 0.95, warmDot) * 0.45;
        r += warmBand * 1.00; g += warmBand * 0.48; b += warmBand * 0.15;

        const enc = (c) => clamp(Math.round(Math.pow(clamp(c / 4.2, 0, 1), 1 / 2.2) * 255), 0, 255);
        const idx = (y * w + x) * 4;
        data[idx] = enc(r); data[idx + 1] = enc(g); data[idx + 2] = enc(b); data[idx + 3] = 255;
      }
    }
    const tex = gl.createTexture();
    gl.bindTexture(gl.TEXTURE_2D, tex);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, w, h, 0, gl.RGBA, gl.UNSIGNED_BYTE, data);
    gl.generateMipmap(gl.TEXTURE_2D);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.REPEAT);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
    return tex;
  }

  function setupRenderTargets(w, h) {
    if (!gl || gl.isContextLost()) {
      useHdrPipeline = false;
      return;
    }

    const maxTex = gl.getParameter(gl.MAX_TEXTURE_SIZE) || 4096;
    const maxRb = gl.getParameter(gl.MAX_RENDERBUFFER_SIZE) || 4096;
    const maxDim = Math.max(64, Math.min(maxTex, maxRb));
    fbW = clamp(Math.floor(w) || 64, 64, maxDim);
    fbH = clamp(Math.floor(h) || 64, 64, maxDim);

    [hdrFbo, bloomFboA, bloomFboB].forEach(f => { if (f) gl.deleteFramebuffer(f); });
    [hdrTex, bloomTexA, bloomTexB].forEach(t => { if (t) gl.deleteTexture(t); });
    if (hdrDepth) gl.deleteRenderbuffer(hdrDepth);
    hdrFbo = bloomFboA = bloomFboB = null;
    hdrTex = bloomTexA = bloomTexB = null;
    hdrDepth = null;

    const extFloat = gl.getExtension('EXT_color_buffer_float') || gl.getExtension('EXT_color_buffer_half_float');
    if (!extFloat || !progBright || !progBlur || !progComp) {
      useHdrPipeline = false;
      return;
    }

    const mkColorTex = (tw, th) => {
      const t = gl.createTexture();
      gl.bindTexture(gl.TEXTURE_2D, t);
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA16F, tw, th, 0, gl.RGBA, gl.HALF_FLOAT, null);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
      return t;
    };

    hdrTex = mkColorTex(fbW, fbH);
    hdrDepth = gl.createRenderbuffer();
    gl.bindRenderbuffer(gl.RENDERBUFFER, hdrDepth);
    gl.renderbufferStorage(gl.RENDERBUFFER, gl.DEPTH_COMPONENT24, fbW, fbH);

    hdrFbo = gl.createFramebuffer();
    gl.bindFramebuffer(gl.FRAMEBUFFER, hdrFbo);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, hdrTex, 0);
    gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.RENDERBUFFER, hdrDepth);
    const hdrOk = gl.checkFramebufferStatus(gl.FRAMEBUFFER) === gl.FRAMEBUFFER_COMPLETE;

    const bw = Math.max(32, Math.floor(fbW / 4));
    const bh = Math.max(32, Math.floor(fbH / 4));
    bloomTexA = mkColorTex(bw, bh);
    bloomFboA = gl.createFramebuffer();
    gl.bindFramebuffer(gl.FRAMEBUFFER, bloomFboA);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, bloomTexA, 0);
    const bloomAOk = gl.checkFramebufferStatus(gl.FRAMEBUFFER) === gl.FRAMEBUFFER_COMPLETE;

    bloomTexB = mkColorTex(bw, bh);
    bloomFboB = gl.createFramebuffer();
    gl.bindFramebuffer(gl.FRAMEBUFFER, bloomFboB);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, bloomTexB, 0);
    const bloomBOk = gl.checkFramebufferStatus(gl.FRAMEBUFFER) === gl.FRAMEBUFFER_COMPLETE;

    gl.bindTexture(gl.TEXTURE_2D, null);
    gl.bindRenderbuffer(gl.RENDERBUFFER, null);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);

    useHdrPipeline = hdrOk && bloomAOk && bloomBOk;
    if (!useHdrPipeline) {
      [hdrFbo, bloomFboA, bloomFboB].forEach(f => { if (f) gl.deleteFramebuffer(f); });
      [hdrTex, bloomTexA, bloomTexB].forEach(t => { if (t) gl.deleteTexture(t); });
      if (hdrDepth) gl.deleteRenderbuffer(hdrDepth);
      hdrFbo = bloomFboA = bloomFboB = null;
      hdrTex = bloomTexA = bloomTexB = null;
      hdrDepth = null;
    }
  }

  function initWebGL() {
    if (!gl || gl.isContextLost() || !Array.isArray(window.__TURBINE_MODEL) || window.__TURBINE_MODEL.length === 0) {
      return false;
    }

    resetGlHandles();

    const rShadow = linkProgram(SHADOW_VS, SHADOW_FS, ['uModel', 'uLightVP']);
    const rPbr = linkProgram(PBR_VS, PBR_FS, [
      'uModel', 'uViewProj', 'uLightVP', 'uEnvTex', 'uShadowMap', 'uUseShadow', 'uCamPos',
      'uAlbedo', 'uMetallic', 'uRoughness', 'uGrain', 'uEmissive', 'uFlowMode',
      'uCorePulse', 'uCoreLightMix', 'uStudioMix', 'uHighlight', 'uAlpha', 'uTime', 'uDirectTone'
    ]);
    const rFloor = linkProgram(FLOOR_VS, FLOOR_FS, [
      'uViewProj', 'uLightVP', 'uShadowMap', 'uUseShadow', 'uCamPos', 'uCorePulse', 'uCoreLightMix', 'uStudioMix', 'uDirectTone'
    ]);
    if (!rPbr || !rFloor) {
      resetGlHandles();
      return false;
    }

    if (rShadow) ({ p: progShadow, locs: uShadow } = rShadow);
    ({ p: progPbr, locs: uPbr } = rPbr);
    ({ p: progFloor, locs: uFloor } = rFloor);

    const rPlasma = linkProgram(PLASMA_VS, PLASMA_FS, [
      'uModel', 'uViewProj', 'uCamPos', 'uTime', 'uCorePulse', 'uCoreLightMix', 'uDirectTone'
    ]);
    if (rPlasma) ({ p: progPlasma, locs: uPlasma } = rPlasma);

    const rGlass = linkProgram(PLASMA_VS, GLASS_FS, [
      'uModel', 'uViewProj', 'uEnvTex', 'uCamPos', 'uCorePulse', 'uCoreLightMix', 'uStudioMix', 'uHighlight', 'uDirectTone'
    ]);
    if (rGlass) ({ p: progGlass, locs: uGlass } = rGlass);

    const rBright = linkProgram(QUAD_VS, BRIGHT_FS, ['uSceneTex']);
    const rBlur = linkProgram(QUAD_VS, BLUR_FS, ['uTex', 'uDir']);
    const rComp = linkProgram(QUAD_VS, COMPOSITE_FS, ['uSceneTex', 'uBloomTex']);
    if (rBright && rBlur && rComp) {
      ({ p: progBright, locs: uBright } = rBright);
      ({ p: progBlur, locs: uBlur } = rBlur);
      ({ p: progComp, locs: uComp } = rComp);
    }

    envTex = createStudioEnvTexture();

    // Shadow Map FBO (1024x1024)
    shadowTex = gl.createTexture();
    gl.bindTexture(gl.TEXTURE_2D, shadowTex);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.DEPTH_COMPONENT24, 1024, 1024, 0, gl.DEPTH_COMPONENT, gl.UNSIGNED_INT, null);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_MODE, gl.COMPARE_REF_TO_TEXTURE);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_FUNC, gl.LEQUAL);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);

    shadowFbo = gl.createFramebuffer();
    gl.bindFramebuffer(gl.FRAMEBUFFER, shadowFbo);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, shadowTex, 0);
    gl.drawBuffers([gl.NONE]);
    gl.readBuffer(gl.NONE);
    hasShadowMap = Boolean(progShadow) && gl.checkFramebufferStatus(gl.FRAMEBUFFER) === gl.FRAMEBUFFER_COMPLETE;
    gl.bindTexture(gl.TEXTURE_2D, null);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);

    // Floor plane VAO (Z = -1.262)
    floorVao = gl.createVertexArray();
    gl.bindVertexArray(floorVao);
    const fPos = new Float32Array([
      -9, -9, -1.262,  9, -9, -1.262,  9, 9, -1.262,
      -9, -9, -1.262,  9,  9, -1.262, -9, 9, -1.262
    ]);
    floorBuf = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, floorBuf);
    gl.bufferData(gl.ARRAY_BUFFER, fPos, gl.STATIC_DRAW);
    gl.enableVertexAttribArray(0);
    gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 0, 0);

    // Fullscreen triangle VAO for post-process passes
    quadVao = gl.createVertexArray();
    gl.bindVertexArray(quadVao);
    quadBuf = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, quadBuf);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW);
    gl.enableVertexAttribArray(0);
    gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);

    for (const part of window.__TURBINE_MODEL) {
      try {
        const posBytes = b64ToBytes(part.posB64);
        const nrmBytes = b64ToBytes(part.nrmB64);
        const aoBytes = b64ToBytes(part.aoB64);
        const uvBytes = b64ToBytes(part.uvB64);
        const idxBytes = b64ToBytes(part.idxB64);

        const vao = gl.createVertexArray();
        gl.bindVertexArray(vao);

        const posBuf = gl.createBuffer();
        gl.bindBuffer(gl.ARRAY_BUFFER, posBuf);
        gl.bufferData(gl.ARRAY_BUFFER, posBytes, gl.STATIC_DRAW);
        gl.enableVertexAttribArray(0);
        gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 0, 0);

        const nrmBuf = gl.createBuffer();
        gl.bindBuffer(gl.ARRAY_BUFFER, nrmBuf);
        gl.bufferData(gl.ARRAY_BUFFER, nrmBytes, gl.STATIC_DRAW);
        gl.enableVertexAttribArray(1);
        gl.vertexAttribPointer(1, 3, gl.SHORT, true, 0, 0);

        const aoBuf = gl.createBuffer();
        gl.bindBuffer(gl.ARRAY_BUFFER, aoBuf);
        gl.bufferData(gl.ARRAY_BUFFER, aoBytes, gl.STATIC_DRAW);
        gl.enableVertexAttribArray(2);
        gl.vertexAttribPointer(2, 1, gl.UNSIGNED_BYTE, true, 0, 0);

        const uvBuf = gl.createBuffer();
        gl.bindBuffer(gl.ARRAY_BUFFER, uvBuf);
        gl.bufferData(gl.ARRAY_BUFFER, uvBytes, gl.STATIC_DRAW);
        gl.enableVertexAttribArray(3);
        gl.vertexAttribPointer(3, 2, gl.UNSIGNED_SHORT, true, 0, 0);

        const idxBuf = gl.createBuffer();
        gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, idxBuf);
        gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, idxBytes, gl.STATIC_DRAW);

        // Retain typed views for exact ray-triangle component picking
        const posArr = new Float32Array(posBytes.buffer, posBytes.byteOffset, posBytes.byteLength / 4);
        const idxArr = part.u32
          ? new Uint32Array(idxBytes.buffer, idxBytes.byteOffset, idxBytes.byteLength / 4)
          : new Uint16Array(idxBytes.buffer, idxBytes.byteOffset, idxBytes.byteLength / 2);

        const entry = {
          vao,
          comp: part.comp,
          role: part.role,
          matKey: part.mat,
          mat: MAT_PARAMS[part.mat] || MAT_PARAMS.titanium_dark,
          pivot: part.pivot || [0, 0, 0],
          axis: part.axis || [1, 0, 0],
          min: part.min,
          max: part.max,
          iCount: part.iCount,
          idxType: part.u32 ? gl.UNSIGNED_INT : gl.UNSIGNED_SHORT,
          posArr,
          idxArr,
          modelMat: mat4Identity()
        };
        meshes.push(entry);
        if (part.role === 'piston_rods') pistonMeshes.push(entry);
      } catch {}
    }

    gl.bindVertexArray(null);
    gl.bindBuffer(gl.ARRAY_BUFFER, null);
    gl.enable(gl.DEPTH_TEST);
    gl.enable(gl.CULL_FACE);
    gl.cullFace(gl.BACK);

    setupRenderTargets(glCanvas.width, glCanvas.height);
    return meshes.length > 0 && !gl.isContextLost();
  }

  function attachGlListeners(canvas) {
    if (!canvas || canvas.__glListenersAttached) return;
    canvas.__glListenersAttached = true;
    canvas.addEventListener('webglcontextlost', (e) => {
      e.preventDefault();
      glLost = true;
      glLostAt = performance.now();
      syncStatusBadge();
    }, false);
    canvas.addEventListener('webglcontextrestored', () => {
      glLost = false;
      glLostAt = 0;
      initWebGL();
      resize();
      syncStatusBadge();
    }, false);
  }

  function recreateGlCanvas() {
    if (!stageWrap) return false;
    const replacement = document.createElement('canvas');
    replacement.id = 'glCanvas';
    if (glCanvas && glCanvas.parentNode === stageWrap) {
      stageWrap.replaceChild(replacement, glCanvas);
    } else {
      stageWrap.insertBefore(replacement, overlayCanvas);
    }
    glCanvas = replacement;
    glLost = false;
    glLostAt = 0;
    resetGlHandles();
    gl = tryCreateWebGL2(glCanvas);
    attachGlListeners(glCanvas);
    if (gl) {
      glCanvas.width = Math.max(1, Math.floor(viewW * dpr));
      glCanvas.height = Math.max(1, Math.floor(viewH * dpr));
      const ok = initWebGL();
      resize();
      syncStatusBadge();
      return ok;
    }
    syncStatusBadge();
    return false;
  }

  function checkAndRecoverWebGL(forceRecreate = false) {
    if (gl && !gl.isContextLost() && !glLost && progPbr && meshes.length > 0) {
      return true;
    }
    if (gl && !gl.isContextLost() && !glLost) {
      if (initWebGL()) {
        syncStatusBadge();
        return true;
      }
    }
    if (forceRecreate) {
      return recreateGlCanvas();
    }
    return false;
  }

  attachGlListeners(glCanvas);

  // =========================================================================
  // 4. RAY-AABB + MÖLLER-TRUMBORE EXACT COMPONENT PICKING
  // =========================================================================
  function intersectAABB(ro, rdInv, bmin, bmax) {
    let tmin = -1e9, tmax = 1e9;
    for (let i = 0; i < 3; i++) {
      const t1 = (bmin[i] - ro[i]) * rdInv[i];
      const t2 = (bmax[i] - ro[i]) * rdInv[i];
      tmin = Math.max(tmin, Math.min(t1, t2));
      tmax = Math.min(tmax, Math.max(t1, t2));
    }
    return tmax >= Math.max(0.0, tmin) ? tmin : -1;
  }

  function intersectTri(ro, rd, v0x, v0y, v0z, v1x, v1y, v1z, v2x, v2y, v2z) {
    const e1x = v1x - v0x, e1y = v1y - v0y, e1z = v1z - v0z;
    const e2x = v2x - v0x, e2y = v2y - v0y, e2z = v2z - v0z;
    const hx = rd[1]*e2z - rd[2]*e2y;
    const hy = rd[2]*e2x - rd[0]*e2z;
    const hz = rd[0]*e2y - rd[1]*e2x;
    const a = e1x*hx + e1y*hy + e1z*hz;
    if (a > -1e-6 && a < 1e-6) return -1;
    const f = 1.0 / a;
    const sx = ro[0] - v0x, sy = ro[1] - v0y, sz = ro[2] - v0z;
    const u = f * (sx*hx + sy*hy + sz*hz);
    if (u < 0.0 || u > 1.0) return -1;
    const qx = sy*e1z - sz*e1y, qy = sz*e1x - sx*e1z, qz = sx*e1y - sy*e1x;
    const v = f * (rd[0]*qx + rd[1]*qy + rd[2]*qz);
    if (v < 0.0 || u + v > 1.0) return -1;
    const t = f * (e2x*qx + e2y*qy + e2z*qz);
    return t > 0.01 ? t : -1;
  }

  let latestInvVP = mat4Identity();
  function pickComponent(px, py) {
    const ndcX = (px / viewW) * 2 - 1;
    const ndcY = 1 - (py / viewH) * 2;
    const pNear = transformPoint(latestInvVP, [ndcX, ndcY, -1]);
    const pFar = transformPoint(latestInvVP, [ndcX, ndcY, 1]);
    const wDir = [pFar[0] - pNear[0], pFar[1] - pNear[1], pFar[2] - pNear[2]];
    const dLen = Math.hypot(wDir[0], wDir[1], wDir[2]) || 1;
    wDir[0] /= dLen; wDir[1] /= dLen; wDir[2] /= dLen;

    let bestT = 1e9;
    let bestComp = null;

    for (const m of meshes) {
      if (m.role === 'cutaway_shell' && state.cutawaySpring > 0.88) continue;
      if (m.role === 'core_plasma') continue;

      const invM = mat4Invert(m.modelMat);
      const ro = transformPoint(invM, pNear);
      const p1 = transformPoint(invM, [pNear[0] + wDir[0], pNear[1] + wDir[1], pNear[2] + wDir[2]]);
      const rd = [p1[0] - ro[0], p1[1] - ro[1], p1[2] - ro[2]];
      const rdInv = [1 / (rd[0] || 1e-8), 1 / (rd[1] || 1e-8), 1 / (rd[2] || 1e-8)];

      const tBox = intersectAABB(ro, rdInv, m.min, m.max);
      if (tBox < 0 || tBox > bestT) continue;

      const pos = m.posArr;
      const idx = m.idxArr;
      for (let i = 0; i < idx.length; i += 3) {
        const i0 = idx[i] * 3, i1 = idx[i + 1] * 3, i2 = idx[i + 2] * 3;
        const t = intersectTri(
          ro, rd,
          pos[i0], pos[i0 + 1], pos[i0 + 2],
          pos[i1], pos[i1 + 1], pos[i1 + 2],
          pos[i2], pos[i2 + 1], pos[i2 + 2]
        );
        if (t > 0 && t < bestT) {
          bestT = t;
          bestComp = m.comp;
        }
      }
    }
    return bestComp;
  }

  // =========================================================================
  // 5. RESPONSIVE VIEWPORT & PHYSICS-COUPLED TELEMETRY SIMULATION
  // =========================================================================
  let viewW = window.innerWidth;
  let viewH = window.innerHeight;
  let dpr = Math.min(window.devicePixelRatio || 1, 1.25);

  function resize() {
    viewW = Math.max(1, window.innerWidth);
    viewH = Math.max(1, window.innerHeight);
    dpr = Math.min(window.devicePixelRatio || 1, 1.25);
    glCanvas.width = Math.max(1, Math.floor(viewW * dpr));
    glCanvas.height = Math.max(1, Math.floor(viewH * dpr));
    overlayCanvas.width = Math.max(1, Math.floor(viewW * dpr));
    overlayCanvas.height = Math.max(1, Math.floor(viewH * dpr));
    octx.setTransform(dpr, 0, 0, dpr, 0, 0);

    const sr = outputSpark.getBoundingClientRect();
    outputSpark.width = Math.max(16, Math.floor(sr.width * dpr));
    outputSpark.height = Math.max(12, Math.floor(sr.height * dpr));
    if (gl && !gl.isContextLost()) setupRenderTargets(glCanvas.width, glCanvas.height);
  }
  window.addEventListener('resize', resize);

  window.__pwResumeCheck = function () {
    const staleLost = glLost && (performance.now() - glLostAt > 600);
    if (!gl || gl.isContextLost() || !progPbr || meshes.length === 0) {
      checkAndRecoverWebGL(staleLost || !gl || gl.isContextLost());
    }
  };

  document.addEventListener('visibilitychange', () => {
    if (!document.hidden && window.__pwResumeCheck) {
      window.__pwResumeCheck();
    }
  });

  // ProjectWall live sensor callback (stored cleanly; applied ONLY when user opts into Host Load Link)
  window.__pwTelemetry = function (cpu, gpu, ramPct) {
    state.hostLoad.cpu = clamp(Number(cpu) || 0, 0, 100);
    state.hostLoad.gpu = clamp(Number(gpu) || 0, 0, 100);
    state.hostLoad.ram = clamp(Number(ramPct) || 0, 0, 100);
    state.hostLoad.valid = true;
  };

  let simPhase = 0;
  function stepTelemetry(dt) {
    simPhase += dt;
    let effectiveThrottle = state.throttle;
    if (state.hostSync && state.hostLoad.valid) {
      effectiveThrottle = clamp(32 + state.hostLoad.cpu * 0.55 + state.hostLoad.gpu * 0.30, 25, 118);
    }

    const th = effectiveThrottle / 100;
    const micro = Math.sin(simPhase * 1.4) * 0.012 + Math.cos(simPhase * 2.9) * 0.006;
    const targetTemp = 920 + th * 780 + micro * 180;
    const targetRpm = 5400 + th * 13100 + micro * 420;
    const targetOutput = 110 + Math.pow(th, 1.35) * 445 + micro * 28;
    const targetCoolFlow = 22.0 + th * 28.5 + micro * 2.0;
    const targetCoolDt = 11.4 + th * 9.8 + micro * 0.9;
    const targetHyd = 24.8 + th * 9.2 + Math.sin(simPhase * 3.1) * 0.25;
    const targetPower = 7.4 + th * 15.1 + micro * 0.8;
    const targetStab = clamp(99.8 - Math.max(0, th - 0.95) * 3.2 + Math.sin(simPhase * 2.1) * 0.14, 91.0, 99.9);
    const targetEff = clamp(96.2 - Math.abs(th - 0.78) * 6.8 + Math.cos(simPhase * 1.7) * 0.18, 86.0, 97.4);
    const targetThrust = 52.0 + Math.pow(th, 1.3) * 186.0;

    const k = clamp(dt * 3.2, 0, 1);
    state.simTemp = lerp(state.simTemp, targetTemp, k);
    state.simRpm = lerp(state.simRpm, targetRpm, k);
    state.simOutput = lerp(state.simOutput, targetOutput, k);
    state.simCoolFlow = lerp(state.simCoolFlow, targetCoolFlow, k);
    state.simCoolDt = lerp(state.simCoolDt, targetCoolDt, k);
    state.simHyd = lerp(state.simHyd, targetHyd, k);
    state.simPower = lerp(state.simPower, targetPower, k);
    state.simStab = lerp(state.simStab, targetStab, k);
    state.simEff = lerp(state.simEff, targetEff, k);
    state.simThrust = lerp(state.simThrust, targetThrust, k);
  }

  function updateHudDom() {
    const tempK = Math.round(state.simTemp);
    const tempC = tempK - 273;
    const rpm = Math.round(state.simRpm);
    const n1 = clamp((rpm / 18500) * 100, 15, 108);
    const n2 = clamp(n1 * 1.08, 18, 114);

    document.getElementById('mTemp').textContent = `${tempK.toLocaleString()} K`;
    document.getElementById('bTemp').style.width = `${clamp((tempK - 700) / 1300 * 100, 10, 100)}%`;
    document.getElementById('mTempMargin').textContent = `MARGIN +${Math.max(0, 1800 - tempK)} K`;

    document.getElementById('mRpm').textContent = `${rpm.toLocaleString()} RPM`;
    document.getElementById('bRpm').style.width = `${clamp(rpm / 20000 * 100, 10, 100)}%`;
    document.getElementById('mSpoolN1').textContent = `N1 ${n1.toFixed(1)}%`;
    document.getElementById('mSpoolN2').textContent = `N2 ${n2.toFixed(1)}%`;

    document.getElementById('mOutput').textContent = `${state.simOutput.toFixed(1)} MW`;
    outHist.shift();
    outHist.push(state.simOutput);
    drawOutputSpark();

    const coolStatus = tempK > 1640 ? 'ELEVATED' : 'NOMINAL';
    document.getElementById('mCoolState').textContent = coolStatus;
    document.getElementById('bCool').style.width = `${clamp(state.simCoolFlow / 60 * 100, 12, 100)}%`;
    document.getElementById('mCoolFlow').textContent = `${state.simCoolFlow.toFixed(1)} L/s CRYO`;
    document.getElementById('mCoolTemp').textContent = `ΔT ${state.simCoolDt.toFixed(1)} K`;

    document.getElementById('mHyd').textContent = `${state.simHyd.toFixed(1)} MPa`;
    document.getElementById('bHyd').style.width = `${clamp(state.simHyd / 42 * 100, 15, 100)}%`;
    document.getElementById('mHydCircuit').textContent = state.paused ? 'LOCKED HOLD' : 'CIRCUIT A+B';

    document.getElementById('mPower').textContent = `${state.simPower.toFixed(1)} MW`;
    document.getElementById('bPower').style.width = `${clamp(state.simPower / 28 * 100, 10, 100)}%`;
    document.getElementById('mPowerPct').textContent = `${((state.simPower / Math.max(1, state.simOutput)) * 100).toFixed(1)}% PARASITIC`;

    document.getElementById('mStab').textContent = `${state.simStab.toFixed(1)}%`;
    document.getElementById('bStab').style.width = `${clamp(state.simStab, 50, 100)}%`;
    document.getElementById('mHarmonic').textContent = `PHASE ${(100 - state.simStab).toFixed(2)}°`;

    document.getElementById('mEff').textContent = `${state.simEff.toFixed(1)}%`;
    document.getElementById('bEff').style.width = `${clamp(state.simEff, 50, 100)}%`;
    document.getElementById('mThrust').textContent = `${state.simThrust.toFixed(1)} kN`;

    const now = new Date();
    const p = (n) => String(n).padStart(2, '0');
    document.getElementById('clockVal').textContent = `${p(now.getHours())}:${p(now.getMinutes())}:${p(now.getSeconds())}`;

    // Refresh live inspect card metric if open
    if (state.selectedComp) refreshInspectMetric(state.selectedComp);
  }

  function drawOutputSpark() {
    const w = outputSpark.width, h = outputSpark.height;
    if (!w || !h) return;
    sparkCtx.clearRect(0, 0, w, h);
    sparkCtx.strokeStyle = '#ff9a3c';
    sparkCtx.lineWidth = 1.4 * dpr;
    sparkCtx.beginPath();
    outHist.forEach((v, i) => {
      const x = (i / (outHist.length - 1)) * w;
      const y = h - clamp((v - 80) / 520, 0.05, 0.95) * (h - 4 * dpr) - 2 * dpr;
      if (i === 0) sparkCtx.moveTo(x, y); else sparkCtx.lineTo(x, y);
    });
    sparkCtx.stroke();
    sparkCtx.lineTo(w, h);
    sparkCtx.lineTo(0, h);
    sparkCtx.closePath();
    sparkCtx.fillStyle = 'rgba(255, 154, 60, 0.14)';
    sparkCtx.fill();
  }

  function getComponentLiveMetric(key) {
    switch (key) {
      case 'intake_fan': return `${Math.round(state.simRpm).toLocaleString()} RPM`;
      case 'compressor': return `N2 ${(state.simRpm * 1.18).toFixed(0)} RPM`;
      case 'reactor_core': return `${Math.round(state.simTemp)} K // ${state.simOutput.toFixed(0)} MW`;
      case 'containment_glass': return `LOCK ${state.simStab.toFixed(1)}%`;
      case 'cooling_system': return `${state.simCoolFlow.toFixed(1)} L/s`;
      case 'hydraulics': return `${state.simHyd.toFixed(1)} MPa`;
      case 'power_conduits': return `${state.simPower.toFixed(1)} MW`;
      case 'turbine_stages': return `EFF ${state.simEff.toFixed(1)}%`;
      case 'exhaust_nozzle': return `${state.simThrust.toFixed(1)} kN`;
      default: return 'LOAD NOMINAL';
    }
  }

  function refreshInspectMetric(key) {
    document.getElementById('inspMetric').textContent = getComponentLiveMetric(key);
  }

  function selectComponent(key, focusView = false) {
    state.selectedComp = key;
    if (!key || !COMPONENTS[key]) {
      inspectCard.classList.add('hidden');
      return;
    }
    const c = COMPONENTS[key];
    document.getElementById('inspCode').textContent = c.code;
    document.getElementById('inspTitle').textContent = c.title;
    document.getElementById('inspMat').textContent = c.material;
    document.getElementById('inspDesc').textContent = c.role;
    refreshInspectMetric(key);
    inspectCard.classList.remove('hidden');
    if (focusView && c.view) applyCameraView(c.view);
  }

  // =========================================================================
  // 6. THIN-LINE 3D COMPONENT CALLOUT LABELS (OUTWARD PERIMETER PLACEMENT)
  // =========================================================================
  const calloutBoxes = [];

  const VIEW_CALLOUTS = {
    overview: ['intake_fan', 'cooling_system', 'reactor_core', 'hydraulics', 'exhaust_nozzle'],
    intake:   ['intake_fan', 'chassis_frame'],
    cutaway:  ['compressor', 'cooling_system', 'reactor_core', 'turbine_stages', 'hydraulics'],
    core:     ['reactor_core', 'containment_glass', 'cooling_system'],
    rear:     ['exhaust_nozzle', 'hydraulics', 'turbine_stages']
  };

  function drawFallbackSilhouette(vpMat) {
    const parts = Array.isArray(window.__TURBINE_MODEL) ? window.__TURBINE_MODEL : null;
    if (!parts || parts.length === 0) return;

    octx.save();
    for (const part of parts) {
      if (part.role === 'cutaway_shell' && state.cutawaySpring > 0.75) continue;
      const mn = part.min, mx = part.max;
      if (!mn || !mx) continue;
      const isCore = part.comp === 'reactor_core' || part.role === 'core_plasma';
      octx.strokeStyle = isCore ? 'rgba(255, 154, 60, 0.55)' : 'rgba(120, 200, 255, 0.22)';
      octx.lineWidth = isCore ? 1.25 : 0.75;

      const sy = Math.abs(mn[1] + mx[1]) < 0.08 && Math.abs(mn[2] + mx[2]) < 0.08;
      if (sy) {
        const ry = (mx[1] - mn[1]) * 0.5;
        const rz = (mx[2] - mn[2]) * 0.5;
        if (ry > 0.04 && rz > 0.04) {
          const rings = [mn[0], (mn[0] + mx[0]) * 0.5, mx[0]];
          for (const x of rings) {
            octx.beginPath();
            let started = false;
            for (let s = 0; s <= 16; s++) {
              const a = (s / 16) * Math.PI * 2;
              const pt = projectToScreen(vpMat, [x, Math.cos(a) * ry, Math.sin(a) * rz], viewW, viewH);
              if (!pt) { started = false; continue; }
              if (!started) { octx.moveTo(pt.x, pt.y); started = true; }
              else octx.lineTo(pt.x, pt.y);
            }
            octx.stroke();
          }
          for (let q = 0; q < 4; q++) {
            const a = q * (Math.PI * 0.5);
            const p0 = projectToScreen(vpMat, [mn[0], Math.cos(a) * ry, Math.sin(a) * rz], viewW, viewH);
            const p1 = projectToScreen(vpMat, [mx[0], Math.cos(a) * ry, Math.sin(a) * rz], viewW, viewH);
            if (p0 && p1) {
              octx.beginPath(); octx.moveTo(p0.x, p0.y); octx.lineTo(p1.x, p1.y); octx.stroke();
            }
          }
          continue;
        }
      }

      const corners = [
        [mn[0], mn[1], mn[2]], [mx[0], mn[1], mn[2]],
        [mx[0], mx[1], mn[2]], [mn[0], mx[1], mn[2]],
        [mn[0], mn[1], mx[2]], [mx[0], mn[1], mx[2]],
        [mx[0], mx[1], mx[2]], [mn[0], mx[1], mx[2]]
      ].map(p => projectToScreen(vpMat, p, viewW, viewH));
      if (corners.some(c => !c)) continue;

      const edges = [
        [0,1],[1,2],[2,3],[3,0],
        [4,5],[5,6],[6,7],[7,4],
        [0,4],[1,5],[2,6],[3,7]
      ];
      octx.beginPath();
      for (const [a, b] of edges) {
        octx.moveTo(corners[a].x, corners[a].y);
        octx.lineTo(corners[b].x, corners[b].y);
      }
      octx.stroke();
    }
    octx.restore();
  }

  function drawCallouts(vpMat) {
    calloutBoxes.length = 0;
    if (!state.showLabels) return;

    const leftMargin = (state.tab === 'systems' || state.tab === 'internals') ? 256 : 24;
    const rightMargin = state.railVisible ? (viewW <= 960 ? 236 : 276) : 24;
    const activeHighlight = state.hoverComp || state.railHoverComp || state.selectedComp;
    const centerPt = projectToScreen(vpMat, [0, 0, 0], viewW, viewH) || { x: (viewW - rightMargin) * 0.5, y: viewH * 0.5 };
    const keys = VIEW_CALLOUTS[state.activeView] || VIEW_CALLOUTS.overview;

    // Fixed non-overlapping exterior callout anchors (pushed outside the 3D machine silhouette)
    const placed = [];
    keys.forEach((key, idx) => {
      const c = COMPONENTS[key];
      const pt = projectToScreen(vpMat, c.anchor, viewW, viewH);
      if (!pt || pt.x < leftMargin || pt.x > viewW - rightMargin - 16 || pt.y < 54 || pt.y > viewH - 68) return;

      const isActive = activeHighlight === key;
      const textMain = c.title.toUpperCase();
      const textSub = getComponentLiveMetric(key);
      octx.font = '600 9.5px "Cascadia Mono", Consolas, monospace';
      const wMain = octx.measureText(textMain).width;
      const wSub = octx.measureText(textSub).width;
      const boxW = Math.max(wMain, wSub) + 12;
      const boxH = 26;

      // Push radially outward from engine silhouette center so labels sit in negative space
      let vx = pt.x - centerPt.x;
      let vy = pt.y - centerPt.y;
      if (Math.hypot(vx, vy) < 35) { vx = idx % 2 === 0 ? -1 : 1; vy = -1; }
      if (key === 'reactor_core' && state.activeView === 'overview') { vx = -0.18; vy = 1.0; }
      const vLen = Math.hypot(vx, vy) || 1;
      const nx = vx / vLen, ny = vy / vLen;
      const pushDist = state.activeView === 'core' ? 125 : (key === 'reactor_core' && state.activeView === 'overview' ? 280 : 195);
      const rightDir = nx >= 0 ? 1 : -1;
      let elbowX = clamp(pt.x + nx * pushDist, leftMargin + (rightDir < 0 ? boxW + 18 : 0), viewW - rightMargin - 18 - (rightDir > 0 ? boxW + 18 : 0));
      let elbowY = clamp(pt.y + ny * (pushDist * 0.78), 68, viewH - 86);

      // Avoid Configuration drawer when open (top-right next to telemetry rail)
      const cfgLeft = viewW - rightMargin - 315;
      const boxRightEst = rightDir > 0 ? (elbowX + 18 + boxW) : (elbowX - 18);
      if (state.tab === 'configuration' && boxRightEst > cfgLeft && elbowY - boxH * 0.5 < 435) {
        elbowY = 455;
      }

      // Avoid vertical overlaps with already placed label boxes
      for (const prev of placed) {
        if (Math.abs(elbowY - prev.y) < 32 && Math.abs(elbowX - prev.x) < 220) {
          elbowY = clamp(elbowY + (elbowY < centerPt.y ? -34 : 34), 68, viewH - 86);
        }
      }
      placed.push({ x: elbowX, y: elbowY });

      const lineEnd = elbowX + rightDir * 18;
      const bx = rightDir > 0 ? lineEnd : lineEnd - boxW;
      const by = elbowY - boxH * 0.5;

      octx.save();
      octx.strokeStyle = isActive ? 'rgba(120, 200, 255, 0.90)' : 'rgba(148, 175, 204, 0.36)';
      octx.lineWidth = isActive ? 1.25 : 0.85;

      octx.fillStyle = isActive ? '#ff9a3c' : 'rgba(120, 200, 255, 0.78)';
      octx.beginPath();
      octx.arc(pt.x, pt.y, isActive ? 3.2 : 2.2, 0, Math.PI * 2);
      octx.fill();

      octx.beginPath();
      octx.moveTo(pt.x, pt.y);
      octx.lineTo(elbowX, elbowY);
      octx.lineTo(lineEnd, elbowY);
      octx.stroke();

      octx.fillStyle = isActive ? 'rgba(10, 16, 24, 0.92)' : 'rgba(8, 12, 18, 0.78)';
      octx.fillRect(bx, by, boxW, boxH);
      octx.strokeStyle = isActive ? 'rgba(120, 200, 255, 0.72)' : 'rgba(148, 175, 204, 0.24)';
      octx.strokeRect(bx, by, boxW, boxH);

      octx.fillStyle = isActive ? '#e6ecf2' : 'rgba(222, 232, 242, 0.84)';
      octx.fillText(textMain, bx + 6, by + 11);
      octx.fillStyle = isActive ? '#ff9a3c' : 'rgba(125, 139, 153, 0.92)';
      octx.fillText(textSub, bx + 6, by + 22);
      octx.restore();

      calloutBoxes.push({ key, x: bx, y: by, w: boxW, h: boxH });
    });
  }

  // =========================================================================
  // 7. MAIN DELTA-TIME RENDER LOOP
  // =========================================================================
  let lastFrame = performance.now();
  let fpsCount = 0;
  let fpsStamp = performance.now();
  let elapsed = 0;
  let mechTime = 0;
  let fanAngle = 0;
  let compAngle = 0;
  let hpAngle = 0;
  let lpAngle = 0;
  let coolAngle = 0;

  function computeFitDistance(yaw, pitch) {
    const fovY = 36 * Math.PI / 180;
    const aspect = viewW / Math.max(1, viewH);
    const railPx = (state.railVisible && viewW > 640) ? (viewW <= 960 ? 222 : 264) : 0;
    const usableAspect = Math.max(0.45, aspect * ((viewW - railPx) / viewW));

    const cy = Math.cos(yaw), sy = Math.sin(yaw);
    const cp = Math.cos(pitch), sp = Math.sin(pitch);
    const fwd = [-sy * cp, -cy * cp, -sp];
    const rx = fwd[1], ry = -fwd[0];
    const rLen = Math.hypot(rx, ry) || 1;
    const right = [rx / rLen, ry / rLen, 0];
    const up = [
      right[1] * fwd[2] - right[2] * fwd[1],
      right[2] * fwd[0] - right[0] * fwd[2],
      right[0] * fwd[1] - right[1] * fwd[0]
    ];

    // Full machine envelope: half-extents [2.72, 1.25, 1.32]
    const hx = 2.72, hy = 1.25, hz = 1.32;
    const projHalfW = hx * Math.abs(right[0]) + hy * Math.abs(right[1]) + hz * Math.abs(right[2]);
    const projHalfH = hx * Math.abs(up[0]) + hy * Math.abs(up[1]) + hz * Math.abs(up[2]);
    const halfTan = Math.tan(fovY * 0.44);
    const distV = projHalfH / halfTan;
    const distH = projHalfW / (halfTan * usableAspect);
    return Math.max(4.6, Math.max(distV, distH) * 1.18);
  }

  function render(now) {
    requestAnimationFrame(render);
    if (document.hidden) return;

    const minMs = 1000 / state.fpsCap;
    const rawDt = now - lastFrame;
    if (rawDt >= 0 && rawDt < minMs - 2.5) return;

    const dt = Math.min(Math.max(0, rawDt) / 1000, 0.05);
    lastFrame = now;
    elapsed += dt;

    stepTelemetry(dt);
    const loadNorm = clamp((state.simRpm - 4000) / 15000, 0.1, 1.25);

    if (!state.paused) {
      mechTime += dt;
      fanAngle += dt * (2.6 + loadNorm * 9.5);
      compAngle -= dt * (4.4 + loadNorm * 14.0);
      hpAngle += dt * (5.2 + loadNorm * 16.5);
      lpAngle -= dt * (3.6 + loadNorm * 11.5);
      coolAngle += dt * (7.5 + loadNorm * 18.0);
    }

    // Smooth springs for Cutaway, Lighting, Camera
    const cutTarget = state.cutaway ? 1 : 0;
    state.cutawaySpring = lerp(state.cutawaySpring, cutTarget, clamp(dt * 8.5, 0, 1));
    state.coreLightMix = lerp(state.coreLightMix, state.coreLight ? 1 : 0, clamp(dt * 8.5, 0, 1));
    state.studioLightMix = lerp(state.studioLightMix, state.studioLight ? 1 : 0, clamp(dt * 7.5, 0, 1));

    if (state.autoOrbit && !state.dragging && state.activeView === 'overview') {
      state.targetYaw = CAMERA_VIEWS.overview.yaw + Math.sin(elapsed * 0.20) * 0.11;
    }

    const fitDist = computeFitDistance(state.targetYaw, state.targetPitch);
    const desiredDist = clamp(fitDist * state.targetDistMul * state.userZoomScale, 2.2, 13.5);
    const cEase = clamp(dt * 7.0, 0, 1);
    state.camYaw = lerp(state.camYaw, state.targetYaw, cEase);
    state.camPitch = lerp(state.camPitch, state.targetPitch, cEase);
    state.camDist = lerp(state.camDist, desiredDist, cEase);
    for (let k = 0; k < 3; k++) state.camTarget[k] = lerp(state.camTarget[k], state.baseTarget[k], cEase);

    const yaw = state.camYaw + state.mx * 0.04;
    const pitch = clamp(state.camPitch + state.my * 0.03, -0.06, 0.92);

    const fovY = 36 * Math.PI / 180;
    const aspect = viewW / Math.max(1, viewH);
    const railPx = (state.railVisible && viewW > 640) ? (viewW <= 960 ? 222 : 264) : 0;
    const shiftWeight = (state.activeView === 'overview' || state.activeView === 'cutaway') ? 1.0 : 0.45;
    const cy = Math.cos(yaw), sy = Math.sin(yaw);
    const cp = Math.cos(pitch), sp = Math.sin(pitch);
    const fwd = [-sy * cp, -cy * cp, -sp];
    const rx = fwd[1], ry = -fwd[0];
    const rLen = Math.hypot(rx, ry) || 1;
    const right = [rx / rLen, ry / rLen, 0];

    const worldHalfW = state.camDist * Math.tan(fovY * 0.5) * aspect;
    const railShiftWorld = (railPx / Math.max(1, viewW)) * worldHalfW * 0.92 * shiftWeight;
    const target = [
      state.camTarget[0] + right[0] * railShiftWorld,
      state.camTarget[1] + right[1] * railShiftWorld,
      state.camTarget[2]
    ];

    const eye = [
      target[0] + sy * cp * state.camDist,
      target[1] + cy * cp * state.camDist,
      target[2] + sp * state.camDist
    ];

    const view = mat4LookAt(eye, target, [0, 0, 1]);
    const proj = mat4Perspective(fovY, aspect, 0.25, 45.0);
    const viewProj = mat4Mul(proj, view);
    latestInvVP = mat4Invert(viewProj);

    // Subtle physically grounded micro-vibration on high-RPM engine frame
    const vibAmp = state.paused ? 0 : 0.0011 * loadNorm;
    const vibY = Math.sin(mechTime * 48.0) * vibAmp;
    const vibZ = Math.cos(mechTime * 61.0) * vibAmp;
    const baseMat = mat4Translate(0, vibY, vibZ);
    const fanMat = mat4Mul(baseMat, mat4RotateX(fanAngle));
    const compMat = mat4Mul(baseMat, mat4RotateX(compAngle));
    const hpMat = mat4Mul(baseMat, mat4RotateX(hpAngle));
    const lpMat = mat4Mul(baseMat, mat4RotateX(lpAngle));
    const cutLift = state.cutawaySpring;
    const cutMat = mat4Translate(0, 0.36 * cutLift, 0.30 * cutLift);

    for (let i = 0; i < meshes.length; i++) {
      const m = meshes[i];
      if (m.role === 'fan_rotor') m.modelMat = fanMat;
      else if (m.role === 'compressor_rotor') m.modelMat = compMat;
      else if (m.role === 'turbine_hp') m.modelMat = hpMat;
      else if (m.role === 'turbine_lp') m.modelMat = lpMat;
      else if (m.role === 'cooling_fans') m.modelMat = mat4Mul(baseMat, mat4RotateAxisAroundPivot(m.pivot, m.axis, coolAngle));
      else if (m.role === 'piston_rods') {
        const pIdx = pistonMeshes.indexOf(m);
        const stroke = state.paused ? 0 : Math.sin(mechTime * (2.6 + loadNorm * 2.2) + pIdx * 1.05) * 0.028;
        m.modelMat = mat4Translate(m.axis[0] * stroke, m.axis[1] * stroke + vibY, m.axis[2] * stroke + vibZ);
      } else if (m.role === 'cutaway_shell') {
        m.modelMat = cutMat;
      } else {
        m.modelMat = baseMat;
      }
    }

    const corePulse = (0.72 + loadNorm * 0.55) * (1.0 + (state.paused ? 0 : Math.sin(mechTime * 6.5) * 0.05));
    const highlightComp = state.hoverComp || state.railHoverComp || state.selectedComp;

    // Directional Shadow Map Matrix
    const lightEye = [-1.68, 2.20, 3.40];
    const lightView = mat4LookAt(lightEye, [0, 0, -0.2], [0, 0, 1]);
    const lightProj = mat4Ortho(-3.3, 3.3, -2.8, 2.8, 0.5, 9.5);
    const lightVP = mat4Mul(lightProj, lightView);

    const webglReady = Boolean(gl && !gl.isContextLost() && !glLost && progPbr && progFloor && meshes.length > 0);
    if (!webglReady) {
      const perfNow = performance.now();
      const lostExpired = !gl || (gl.isContextLost() && (!glLostAt || perfNow - glLostAt > 2000));
      const needsInitOnly = Boolean(gl && !gl.isContextLost() && !glLost && (!progPbr || meshes.length === 0));
      if ((lostExpired || needsInitOnly) && perfNow - lastRecoverAttempt > 2500) {
        lastRecoverAttempt = perfNow;
        checkAndRecoverWebGL(lostExpired);
      }
    }

    if (gl && !gl.isContextLost() && !glLost && progPbr && progFloor && meshes.length > 0) {
      // PASS 0: Shadow Map
      if (hasShadowMap && progShadow) {
        gl.bindFramebuffer(gl.FRAMEBUFFER, shadowFbo);
        gl.viewport(0, 0, 1024, 1024);
        gl.colorMask(false, false, false, false);
        gl.depthMask(true);
        gl.clear(gl.DEPTH_BUFFER_BIT);
        gl.useProgram(progShadow);
        gl.uniformMatrix4fv(uShadow.uLightVP, false, lightVP);
        for (const m of meshes) {
          if (m.role === 'core_glass' || m.role === 'core_plasma') continue;
          if (m.role === 'cutaway_shell' && cutLift > 0.55) continue;
          gl.uniformMatrix4fv(uShadow.uModel, false, m.modelMat);
          gl.bindVertexArray(m.vao);
          gl.drawElements(gl.TRIANGLES, m.iCount, m.idxType, 0);
        }
        gl.colorMask(true, true, true, true);
      }

      // PASS 1: HDR Scene (or direct screen fallback)
      const directTone = useHdrPipeline ? 0.0 : 1.0;
      gl.bindFramebuffer(gl.FRAMEBUFFER, useHdrPipeline ? hdrFbo : null);
      gl.viewport(0, 0, glCanvas.width, glCanvas.height);
      gl.clearColor(0.008, 0.011, 0.017, 1.0);
      gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);

      // 1A: Studio Ground Floor
      gl.useProgram(progFloor);
      gl.uniformMatrix4fv(uFloor.uViewProj, false, viewProj);
      gl.uniformMatrix4fv(uFloor.uLightVP, false, lightVP);
      gl.activeTexture(gl.TEXTURE1);
      gl.bindTexture(gl.TEXTURE_2D, shadowTex);
      gl.uniform1i(uFloor.uShadowMap, 1);
      gl.uniform1f(uFloor.uUseShadow, hasShadowMap ? 1.0 : 0.0);
      gl.uniform3fv(uFloor.uCamPos, eye);
      gl.uniform1f(uFloor.uCorePulse, corePulse);
      gl.uniform1f(uFloor.uCoreLightMix, state.coreLightMix);
      gl.uniform1f(uFloor.uStudioMix, state.studioLightMix);
      gl.uniform1f(uFloor.uDirectTone, directTone);
      gl.bindVertexArray(floorVao);
      gl.drawArrays(gl.TRIANGLES, 0, 6);

      // 1B: Opaque PBR Machinery
      gl.useProgram(progPbr);
      gl.uniformMatrix4fv(uPbr.uViewProj, false, viewProj);
      gl.uniformMatrix4fv(uPbr.uLightVP, false, lightVP);
      gl.activeTexture(gl.TEXTURE0);
      gl.bindTexture(gl.TEXTURE_2D, envTex);
      gl.uniform1i(uPbr.uEnvTex, 0);
      gl.activeTexture(gl.TEXTURE1);
      gl.bindTexture(gl.TEXTURE_2D, shadowTex);
      gl.uniform1i(uPbr.uShadowMap, 1);
      gl.uniform1f(uPbr.uUseShadow, hasShadowMap ? 1.0 : 0.0);
      gl.uniform3fv(uPbr.uCamPos, eye);
      gl.uniform1f(uPbr.uCorePulse, corePulse);
      gl.uniform1f(uPbr.uCoreLightMix, state.coreLightMix);
      gl.uniform1f(uPbr.uStudioMix, state.studioLightMix);
      gl.uniform1f(uPbr.uTime, mechTime);
      gl.uniform1f(uPbr.uDirectTone, directTone);

      for (const m of meshes) {
        if (m.role === 'core_glass' || m.role === 'core_plasma' || m.role === 'cutaway_shell') continue;
        gl.uniformMatrix4fv(uPbr.uModel, false, m.modelMat);
        gl.uniform3fv(uPbr.uAlbedo, m.mat.albedo);
        gl.uniform1f(uPbr.uMetallic, m.mat.metallic);
        gl.uniform1f(uPbr.uRoughness, m.mat.roughness);
        gl.uniform1f(uPbr.uGrain, m.mat.grain);
        gl.uniform3fv(uPbr.uEmissive, m.mat.emi);
        gl.uniform1f(uPbr.uFlowMode, m.mat.flow || 0.0);
        gl.uniform1f(uPbr.uHighlight, m.comp === highlightComp ? 1.0 : 0.0);
        gl.uniform1f(uPbr.uAlpha, 1.0);
        gl.bindVertexArray(m.vao);
        gl.drawElements(gl.TRIANGLES, m.iCount, m.idxType, 0);
      }

      // 1C: Cutaway Armored Cowling Shell (opaque when closed, smooth alpha fade while opening)
      if (cutLift < 0.98) {
        const fading = cutLift > 0.02;
        if (fading) {
          gl.enable(gl.BLEND);
          gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
          gl.depthMask(false);
        }
        for (const m of meshes) {
          if (m.role !== 'cutaway_shell') continue;
          gl.uniformMatrix4fv(uPbr.uModel, false, m.modelMat);
          gl.uniform3fv(uPbr.uAlbedo, m.mat.albedo);
          gl.uniform1f(uPbr.uMetallic, m.mat.metallic);
          gl.uniform1f(uPbr.uRoughness, m.mat.roughness);
          gl.uniform1f(uPbr.uGrain, m.mat.grain);
          gl.uniform3fv(uPbr.uEmissive, m.mat.emi);
          gl.uniform1f(uPbr.uFlowMode, 0.0);
          gl.uniform1f(uPbr.uHighlight, m.comp === highlightComp ? 1.0 : 0.0);
          gl.uniform1f(uPbr.uAlpha, 1.0 - cutLift);
          gl.bindVertexArray(m.vao);
          gl.drawElements(gl.TRIANGLES, m.iCount, m.idxType, 0);
        }
        if (fading) {
          gl.depthMask(true);
          gl.disable(gl.BLEND);
        }
      }

      // 1D: Contained Plasma Core (Volumetric Soft Additive Pass)
      if (state.coreLightMix > 0.01 && progPlasma) {
        gl.enable(gl.BLEND);
        gl.blendFunc(gl.ONE, gl.ONE);
        gl.depthMask(false);
        gl.useProgram(progPlasma);
        gl.uniformMatrix4fv(uPlasma.uViewProj, false, viewProj);
        gl.uniform3fv(uPlasma.uCamPos, eye);
        gl.uniform1f(uPlasma.uTime, mechTime);
        gl.uniform1f(uPlasma.uCorePulse, corePulse);
        gl.uniform1f(uPlasma.uCoreLightMix, state.coreLightMix);
        gl.uniform1f(uPlasma.uDirectTone, directTone);
        for (const m of meshes) {
          if (m.role !== 'core_plasma') continue;
          gl.uniformMatrix4fv(uPlasma.uModel, false, m.modelMat);
          gl.bindVertexArray(m.vao);
          gl.drawElements(gl.TRIANGLES, m.iCount, m.idxType, 0);
        }
        gl.depthMask(true);
        gl.disable(gl.BLEND);
      }

      // 1E: Borosilicate Containment Glass Sleeve (Sorted Alpha Pass)
      if (progGlass) {
        gl.enable(gl.BLEND);
        gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
        gl.depthMask(false);
        gl.useProgram(progGlass);
        gl.uniformMatrix4fv(uGlass.uViewProj, false, viewProj);
        gl.activeTexture(gl.TEXTURE0);
        gl.bindTexture(gl.TEXTURE_2D, envTex);
        gl.uniform1i(uGlass.uEnvTex, 0);
        gl.uniform3fv(uGlass.uCamPos, eye);
        gl.uniform1f(uGlass.uCorePulse, corePulse);
        gl.uniform1f(uGlass.uCoreLightMix, state.coreLightMix);
        gl.uniform1f(uGlass.uStudioMix, state.studioLightMix);
        gl.uniform1f(uGlass.uDirectTone, directTone);
        for (const m of meshes) {
          if (m.role !== 'core_glass') continue;
          gl.uniformMatrix4fv(uGlass.uModel, false, m.modelMat);
          gl.uniform1f(uGlass.uHighlight, m.comp === highlightComp ? 1.0 : 0.0);
          gl.bindVertexArray(m.vao);
          gl.drawElements(gl.TRIANGLES, m.iCount, m.idxType, 0);
        }
        gl.depthMask(true);
        gl.disable(gl.BLEND);
      }

      // PASS 2: Selective Quarter-Res Bloom + ACES Composite
      if (useHdrPipeline && progBright && progBlur && progComp) {
        const bw = Math.max(32, Math.floor(fbW / 4));
        const bh = Math.max(32, Math.floor(fbH / 4));
        gl.disable(gl.DEPTH_TEST);
        gl.disable(gl.CULL_FACE);
        gl.bindVertexArray(quadVao);

        // Extract bright emissives (> threshold)
        gl.bindFramebuffer(gl.FRAMEBUFFER, bloomFboA);
        gl.viewport(0, 0, bw, bh);
        gl.useProgram(progBright);
        gl.activeTexture(gl.TEXTURE0);
        gl.bindTexture(gl.TEXTURE_2D, hdrTex);
        gl.uniform1i(uBright.uSceneTex, 0);
        gl.drawArrays(gl.TRIANGLES, 0, 3);

        // Separable Blur H & V (2 passes)
        gl.useProgram(progBlur);
        for (let pass = 0; pass < 2; pass++) {
          gl.bindFramebuffer(gl.FRAMEBUFFER, bloomFboB);
          gl.bindTexture(gl.TEXTURE_2D, bloomTexA);
          gl.uniform1i(uBlur.uTex, 0);
          gl.uniform2f(uBlur.uDir, 1.0 / bw, 0.0);
          gl.drawArrays(gl.TRIANGLES, 0, 3);

          gl.bindFramebuffer(gl.FRAMEBUFFER, bloomFboA);
          gl.bindTexture(gl.TEXTURE_2D, bloomTexB);
          gl.uniform2f(uBlur.uDir, 0.0, 1.0 / bh);
          gl.drawArrays(gl.TRIANGLES, 0, 3);
        }

        // ACES Composite to Default Screen
        gl.bindFramebuffer(gl.FRAMEBUFFER, null);
        gl.viewport(0, 0, glCanvas.width, glCanvas.height);
        gl.useProgram(progComp);
        gl.activeTexture(gl.TEXTURE0);
        gl.bindTexture(gl.TEXTURE_2D, hdrTex);
        gl.uniform1i(uComp.uSceneTex, 0);
        gl.activeTexture(gl.TEXTURE1);
        gl.bindTexture(gl.TEXTURE_2D, bloomTexA);
        gl.uniform1i(uComp.uBloomTex, 1);
        gl.drawArrays(gl.TRIANGLES, 0, 3);

        gl.enable(gl.DEPTH_TEST);
        gl.enable(gl.CULL_FACE);
      }

      gl.bindVertexArray(null);
    }

    octx.clearRect(0, 0, viewW, viewH);
    if (!webglReady) {
      drawFallbackSilhouette(viewProj);
    }
    drawCallouts(viewProj);

    fpsCount++;
    if (now - fpsStamp >= 500) {
      document.getElementById('fpsVal').textContent = Math.round((fpsCount * 1000) / (now - fpsStamp));
      fpsCount = 0;
      fpsStamp = now;
    }
  }

  // =========================================================================
  // 8. UI STATE SYNC, CAMERA PRESETS & INTERACTION BINDINGS
  // =========================================================================
  function syncStatusBadge() {
    const dot = document.getElementById('statusDot');
    const txt = document.getElementById('statusText');
    dot.className = 'status-dot';
    if (glLost) {
      dot.classList.add('amber');
      txt.textContent = 'REACQUIRING GPU CONTEXT...';
    } else if (!gl || !progPbr || meshes.length === 0) {
      dot.classList.add('amber');
      txt.textContent = '2D SCHEMATIC FALLBACK';
    } else if (state.paused) {
      dot.classList.add('paused');
      txt.textContent = 'MECHANICAL ACTUATION PAUSED';
    } else if (state.cutaway) {
      dot.classList.add('amber');
      txt.textContent = 'INTERNAL CUTAWAY DIAGNOSTICS';
    } else if (!state.coreLight) {
      txt.textContent = 'COLD STANDBY // CORE DARK';
    } else {
      txt.textContent = 'CORE CONTAINMENT NOMINAL';
    }
  }

  function syncUiButtons() {
    document.getElementById('btnCutaway').classList.toggle('amber-active', state.cutaway);
    document.getElementById('cfgCutaway').classList.toggle('active', state.cutaway);
    document.getElementById('cfgCutaway').textContent = `CUTAWAY: ${state.cutaway ? 'ON' : 'OFF'}`;

    document.getElementById('btnCoreLight').classList.toggle('amber-active', state.coreLight);
    document.getElementById('cfgCoreLight').classList.toggle('active', state.coreLight);
    document.getElementById('cfgCoreLight').textContent = `CORE LIGHT: ${state.coreLight ? 'ON' : 'OFF'}`;

    document.getElementById('btnStudioLight').classList.toggle('active', state.studioLight);
    document.getElementById('cfgStudioLight').classList.toggle('active', state.studioLight);
    document.getElementById('cfgStudioLight').textContent = `STUDIO: ${state.studioLight ? 'HIGH' : 'LOW KEY'}`;

    document.getElementById('btnPause').classList.toggle('amber-active', state.paused);
    document.getElementById('btnPause').textContent = state.paused ? 'RESUME' : 'PAUSE';
    document.getElementById('cfgPause').classList.toggle('active', state.paused);
    document.getElementById('cfgPause').textContent = `MOTION: ${state.paused ? 'PAUSED' : 'LIVE'}`;

    document.getElementById('cfgLabels').classList.toggle('active', state.showLabels);
    document.getElementById('cfgLabels').textContent = `LABELS: ${state.showLabels ? 'ON' : 'OFF'}`;

    document.getElementById('cfgOrbit').classList.toggle('active', state.autoOrbit);
    document.getElementById('cfgOrbit').textContent = `AUTO ORBIT: ${state.autoOrbit ? 'ON' : 'OFF'}`;

    document.getElementById('cfgFps').textContent = `FPS CAP: ${state.fpsCap}`;
    document.getElementById('cfgRail').classList.toggle('active', state.railVisible);
    document.getElementById('cfgRail').textContent = `TELEMETRY: ${state.railVisible ? 'ON' : 'OFF'}`;
    railEl.classList.toggle('hidden', !state.railVisible);

    document.getElementById('cfgHostSync').classList.toggle('active', state.hostSync);
    document.getElementById('cfgHostSync').textContent = `HOST LOAD LINK: ${state.hostSync ? 'ON' : 'OFF'}`;
    document.getElementById('telSourceTag').textContent = state.hostSync ? 'HOST LINK' : 'SIMULATED';
    document.getElementById('railModeTag').textContent = state.hostSync ? 'SIM + HOST' : 'SIMULATED';

    document.querySelectorAll('.dock-btn[data-view]').forEach((b) => {
      b.classList.toggle('active', b.getAttribute('data-view') === state.activeView);
    });
    syncStatusBadge();
  }

  function applyCameraView(viewKey) {
    const v = CAMERA_VIEWS[viewKey] || CAMERA_VIEWS.overview;
    state.activeView = viewKey;
    state.targetYaw = v.yaw;
    state.targetPitch = v.pitch;
    state.targetDistMul = v.distMul;
    state.baseTarget = v.target.slice();
    state.userZoomScale = 1.0;
    if (v.cutaway !== null) state.cutaway = v.cutaway;
    syncUiButtons();
  }

  function setTab(tabName) {
    state.tab = tabName;
    document.querySelectorAll('.nav-btn').forEach((b) => {
      b.classList.toggle('active', b.getAttribute('data-tab') === tabName);
    });
    internalsPanel.classList.toggle('hidden', tabName !== 'internals');
    systemsPanel.classList.toggle('hidden', tabName !== 'systems');
    cfgPanel.classList.toggle('hidden', tabName !== 'configuration');

    if (tabName === 'internals') {
      state.cutaway = true;
      if (state.activeView !== 'cutaway' && state.activeView !== 'core') applyCameraView('cutaway');
      else syncUiButtons();
    } else if (tabName === 'overview' && state.activeView === 'cutaway') {
      state.cutaway = false;
      applyCameraView('overview');
    }
  }

  // Top Nav
  document.querySelectorAll('.nav-btn').forEach((btn) => {
    btn.addEventListener('click', () => {
      const t = btn.getAttribute('data-tab');
      if (t === 'configuration' && state.tab === 'configuration') {
        setTab('overview');
      } else {
        setTab(t);
      }
    });
  });

  // Internals quick focus items
  document.querySelectorAll('#internalsList .sub-item').forEach((btn) => {
    const comp = btn.getAttribute('data-comp');
    btn.addEventListener('pointerenter', () => { state.railHoverComp = comp; });
    btn.addEventListener('pointerleave', () => { state.railHoverComp = null; });
    btn.addEventListener('click', () => selectComponent(comp, true));
  });

  // Right Telemetry row hover/click highlight
  document.querySelectorAll('.metric-row[data-comp]').forEach((row) => {
    const comp = row.getAttribute('data-comp');
    row.addEventListener('pointerenter', () => { state.railHoverComp = comp; });
    row.addEventListener('pointerleave', () => { state.railHoverComp = null; });
    row.addEventListener('click', () => selectComponent(comp, false));
  });

  // Bottom Dock Views & Actions
  document.querySelectorAll('.dock-btn[data-view]').forEach((btn) => {
    btn.addEventListener('click', () => {
      const v = btn.getAttribute('data-view');
      if (v === 'overview' && state.cutaway && state.tab === 'overview') state.cutaway = false;
      applyCameraView(v);
    });
  });

  const toggleCutaway = () => { state.cutaway = !state.cutaway; syncUiButtons(); };
  const toggleCoreLight = () => { state.coreLight = !state.coreLight; syncUiButtons(); };
  const toggleStudioLight = () => { state.studioLight = !state.studioLight; syncUiButtons(); };
  const togglePause = () => { state.paused = !state.paused; syncUiButtons(); };
  const resetAllCamera = () => { state.cutaway = false; applyCameraView('overview'); };

  document.getElementById('btnCutaway').addEventListener('click', toggleCutaway);
  document.getElementById('cfgCutaway').addEventListener('click', toggleCutaway);
  document.getElementById('inspCutawayBtn').addEventListener('click', toggleCutaway);

  document.getElementById('btnCoreLight').addEventListener('click', toggleCoreLight);
  document.getElementById('cfgCoreLight').addEventListener('click', toggleCoreLight);

  document.getElementById('btnStudioLight').addEventListener('click', toggleStudioLight);
  document.getElementById('cfgStudioLight').addEventListener('click', toggleStudioLight);

  document.getElementById('btnPause').addEventListener('click', togglePause);
  document.getElementById('cfgPause').addEventListener('click', togglePause);

  document.getElementById('btnResetCam').addEventListener('click', resetAllCamera);

  document.getElementById('inspCloseBtn').addEventListener('click', () => selectComponent(null));
  document.getElementById('inspFocusBtn').addEventListener('click', () => {
    if (state.selectedComp && COMPONENTS[state.selectedComp]) {
      applyCameraView(COMPONENTS[state.selectedComp].view);
    }
  });

  document.getElementById('cfgLabels').addEventListener('click', () => { state.showLabels = !state.showLabels; syncUiButtons(); });
  document.getElementById('cfgOrbit').addEventListener('click', () => { state.autoOrbit = !state.autoOrbit; syncUiButtons(); });
  document.getElementById('cfgFps').addEventListener('click', () => { state.fpsCap = state.fpsCap === 30 ? 60 : 30; syncUiButtons(); });
  document.getElementById('cfgRail').addEventListener('click', () => { state.railVisible = !state.railVisible; syncUiButtons(); });
  document.getElementById('cfgHostSync').addEventListener('click', () => { state.hostSync = !state.hostSync; syncUiButtons(); });

  const throttleSlider = document.getElementById('throttleSlider');
  throttleSlider.addEventListener('input', () => {
    state.throttle = Number(throttleSlider.value);
    document.getElementById('throttleVal').textContent = `${state.throttle}%`;
  });

  // Pointer Orbit, Zoom, Hover Highlight & Component Click
  stageWrap.addEventListener('pointerdown', (e) => {
    state.dragging = true;
    state.dragMoved = false;
    state.lastPx = e.clientX;
    state.lastPy = e.clientY;
  });

  let lastPickTime = 0;
  window.addEventListener('pointermove', (e) => {
    state.mx = (e.clientX / viewW) * 2 - 1;
    state.my = (e.clientY / viewH) * 2 - 1;

    if (state.dragging) {
      const dx = e.clientX - state.lastPx;
      const dy = e.clientY - state.lastPy;
      if (Math.abs(dx) > 3 || Math.abs(dy) > 3) {
        state.dragMoved = true;
        state.autoOrbit = false;
        syncUiButtons();
      }
      state.targetYaw += dx * 0.0075;
      state.targetPitch = clamp(state.targetPitch + dy * 0.0055, -0.02, 0.90);
      state.lastPx = e.clientX;
      state.lastPy = e.clientY;
      return;
    }

    // Throttle picking slightly at 30 Hz for minimal CPU impact
    const t = performance.now();
    if (e.target === stageWrap || e.target === glCanvas) {
      if (t - lastPickTime > 28) {
        lastPickTime = t;
        let hit = null;
        for (const box of calloutBoxes) {
          if (e.clientX >= box.x && e.clientX <= box.x + box.w && e.clientY >= box.y && e.clientY <= box.y + box.h) {
            hit = box.key;
            break;
          }
        }
        if (!hit) hit = pickComponent(e.clientX, e.clientY);
        state.hoverComp = hit;
        stageWrap.classList.toggle('hovering', Boolean(hit));
      }
    } else {
      state.hoverComp = null;
      stageWrap.classList.remove('hovering');
    }
  });

  window.addEventListener('pointerup', (e) => {
    if (state.dragging && !state.dragMoved) {
      let hit = null;
      for (const box of calloutBoxes) {
        if (e.clientX >= box.x && e.clientX <= box.x + box.w && e.clientY >= box.y && e.clientY <= box.y + box.h) {
          hit = box.key;
          break;
        }
      }
      if (!hit) hit = pickComponent(e.clientX, e.clientY);
      selectComponent(hit, false);
    }
    state.dragging = false;
  });

  stageWrap.addEventListener('dblclick', resetAllCamera);

  stageWrap.addEventListener('wheel', (e) => {
    state.userZoomScale = clamp(state.userZoomScale + e.deltaY * 0.0008, 0.42, 1.55);
  }, { passive: true });

  window.addEventListener('keydown', (e) => {
    if (e.code === 'Space') { e.preventDefault(); togglePause(); }
    else if (e.key === '1') applyCameraView('overview');
    else if (e.key === '2') applyCameraView('intake');
    else if (e.key === '3') applyCameraView('cutaway');
    else if (e.key === '4') applyCameraView('core');
    else if (e.key === '5') applyCameraView('rear');
    else if (e.key === 'c' || e.key === 'C') toggleCutaway();
    else if (e.key === 'r' || e.key === 'R') resetAllCamera();
  });

  resize();
  initWebGL();
  syncUiButtons();
  updateHudDom();
  setInterval(updateHudDom, 500);
  requestAnimationFrame(render);
})();

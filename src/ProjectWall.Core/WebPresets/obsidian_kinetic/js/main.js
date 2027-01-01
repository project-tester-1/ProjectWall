(() => {
  'use strict';

  const MOODS = {
    kinetic: { name: 'Kinetic',  hue: 0, sat: 1, light: [0.62, 0.35, 1.00] },
    gold:    { name: 'Solar',    hue: 0, sat: 1, light: [1.00, 0.72, 0.25] },
    blue:    { name: 'Cobalt',   hue: 0, sat: 1, light: [0.30, 0.65, 1.00] },
    silver:  { name: 'Silver',   hue: 0, sat: 1, light: [0.90, 0.92, 1.00] },
    crimson: { name: 'Crimson',  hue: 0, sat: 1, light: [1.00, 0.20, 0.25] }
  };

  const mood = (S) => MOODS[S.mood] || MOODS.kinetic;
  let charge = 0;
  let lastT = 0;

  window.ObsidianKineticEngine({
    key: 'pw.obsidian_kinetic.v1',
    size: [1920, 1080],
    glassLift: 0.04,
    defaults: {
      mood: 'kinetic',
      bloom: 1.0,
      bokeh: 1.0,
      a1: 1.0,
      a3: 1.0,
      embers: 1.0,
      eyes: 1.0,
      parallax: 0.8,
      clockPos: 'topleft',
      clockSize: 0.75
    },
    ui: [
      ['Mood', [['mood', 'seg', 'Energy Mood', Object.entries(MOODS).map(([k, m]) => [k, m.name])]]],
      ['Effects', [
        ['a1', 'range', 'Kinetic lines', 0, 2],
        ['eyes', 'range', 'Visor glow', 0, 2],
        ['a3', 'range', 'Wall light sweep', 0, 2],
        ['embers', 'range', 'Energy motes', 0, 2],
        ['bloom', 'range', 'Bloom', 0, 2],
        ['bokeh', 'range', 'Depth bokeh', 0, 2],
        ['parallax', 'range', 'Parallax', 0, 1.5]
      ]]
    ],
    accent: (S) => `rgb(${mood(S).light.map((v) => Math.round(Math.max(0.25, v) * 230)).join(',')})`,
    glassTint: (S) => mood(S).light,
    onRelease(st) {
      st.flash = 0.09;
      st.flashCol = mood(st.S).light;
      st.ca = 1.2;
      st.shake = 0.5;
    },
    frame(st) {
      const S = st.S;
      const M = mood(S);
      const t = st.t;
      const dt = Math.min(Math.max(t - lastT, 0), 0.1);
      lastT = t;
      charge += ((st.down ? 1 : 0) - charge) * Math.min(dt * (st.down ? 1.2 : 4), 1);
      const ph = (t / 4.8) % 1;
      const breath = Math.sin(ph * Math.PI * 2) * 0.5 + Math.sin(ph * Math.PI * 4 - 1.2) * 0.12;
      return {
        uZoom: 1.045 + Math.sin(t * 0.07) * 0.005,
        uParAmt: S.parallax,
        uHue: M.hue,
        uSat: M.sat,
        uLight: M.light,
        uSel: 0,
        uBloomThr: 0.55,
        uBreath: breath,
        uCharge: charge,
        uAmt: [S.a1 ?? 1, 1.0, S.a3 ?? 1, 1.0],
        uAmt2: [S.embers ?? 1, S.eyes ?? 1, S.bloom ?? 1, S.bokeh ?? 1]
      };
    },
    shader: `
uniform float uBloomThr, uParAmt, uHue, uSat, uBreath, uSel, uCharge;
uniform vec3 uLight;
uniform vec4 uAmt, uAmt2;

vec3 PH(vec2 q) {
  return texture2D(uPhoto, vec2(q.x / uImg.x, 1. - q.y / uImg.y)).rgb;
}
vec3 BLOOM(vec2 q, float thr, float r) {
  vec3 s = vec3(0.);
  for (int i = 0; i < 10; i++) {
    float fi = float(i);
    float a = fi * 2.39996 + hash(q + fract(uTime)) * 6.2832;
    float rr = r * (.25 + .75 * fract(fi * .618 + hash(q.yx) * .5));
    s += max(texture2D(uPhoto, vec2((q.x + cos(a) * rr) / uImg.x, 1. - (q.y + sin(a) * rr) / uImg.y)).rgb - thr, 0.);
  }
  return s / 10.;
}
float BOKEH(vec2 sp, float sc, float seed) {
  vec2 g = sp * sc + vec2(seed * 7.3, uTime * .015 * sc);
  vec2 id = floor(g), f = fract(g) - .5;
  float h = hash(id + seed);
  vec2 o = (vec2(hash(id + 3.1), hash(id + 5.7)) - .5) * .5 + .07 * vec2(sin(uTime * .3 + h * 6.), cos(uTime * .25 + h * 5.));
  float dd = length(f - o);
  float r = .1 + .16 * h;
  return step(.7, h) * (smoothstep(r, r * .88, dd) * .55 + smoothstep(r, 0., dd) * .45) * (.55 + .45 * sin(uTime * .4 + h * 20.));
}
vec4 AX(vec2 q) {
  return texture2D(uAux, vec2(q.x / uImg.x, 1. - q.y / uImg.y));
}

void main() {
  float asp = uRes.x / uRes.y;
  vec2 sp = vec2(vUv.x * asp, vUv.y);
  float t = uTime;
  float k = clamp(uClickT / 2., 0., 1.);
  float on = step(0., uClickT) * step(uClickT, 2.);
  float surge = on * (1. - k) * (1. - k);

  vec2 iuv = toImg(vUv) + uPar * .007 * uParAmt;
  vec2 p = vec2(iuv.x, 1. - iuv.y) * uImg;
  vec4 A = texture2D(uAux, iuv);
  vec2 d = vec2(0., -1.8 * uBreath * smoothstep(.2, .9, A.a));
  vec2 q = p - d;
  vec3 col = PH(q);
  vec4 B = AX(q);

  vec2 cc = vec2(960., 648.);
  float dist = length(q - cc);
  float wave = pow(.5 + .5 * sin(dist * .014 - t * 1.7), 14.);
  float lines = B.r;

  col += uLight * lines * (wave * .65 + .10 + uDown * .9) * uAmt.x * uIntensity;
  col += uLight * lines * (exp(-pow((dist - k * 1500.) / 130., 2.)) * 3.8 + .8) * surge * uAmt.x * uIntensity;
  col += mix(uLight, vec3(1.), .6) * B.b * (.45 + .25 * sin(t * 1.5) + surge * 1.5 + uDown * .6) * uAmt2.y * uIntensity;
  col += uLight * fxGlow(iuv, vec2(.008, .014), vec4(0., 0., 1., 0.)) * (.5 + surge * 2.) * uAmt2.y * uIntensity;

  float bs = fxBand(q.x - q.y * .45, mod(t * 150., 2900.) - 450., 130.);
  col += mix(uLight, vec3(1.), .5) * B.g * bs * .45 * uAmt.z * uIntensity;
  col += uLight * B.g * exp(-pow((dist - k * 1500.) / 150., 2.)) * surge * .6 * uAmt.z * uIntensity;
  col += uLight * fxField(sp, 18., vec2(.03, -.12), .9, .022, 3.) * .7 * uAmt2.x * (1. + uDown * 2. + surge * 2.) * uIntensity;
  col += uLight * fxBurst(sp, fxP2S(cc), k, 4., 1.2, -.1) * 1.1 * uIntensity;

  float circ = pow(.5 + .5 * sin(q.x * .014 + q.y * .019 - t * 1.3), 16.) + pow(.5 + .5 * sin(q.x * .019 - q.y * .013 + t * .9 + 2.), 16.);
  col += uLight * B.g * circ * .35 * uAmt.z * uIntensity;
  col += uLight * smoothstep(.5, .85, fbm(p * .002 + vec2(t * .02, -t * .03))) * (1. - B.a) * .12 * uAmt.z;
  col += vec3(1.) * pow(noise(q * .1 + t * 1.5), 14.) * lines * 3.5 * uAmt.x;
  col += mix(uLight, vec3(1.), .6) * (exp(-pow((q.y - 297.) / 3., 2.)) * exp(-abs(q.x - 960.) / (110. + surge * 180.))) * (.14 + surge) * uAmt2.y;

  col += (BLOOM(q, uBloomThr, 18.) * .5 + BLOOM(q, uBloomThr + .08, 48.) * .35) * uAmt2.z * (1. + surge * .5);
  col += uLight * BOKEH(sp + uPar * .05 * uParAmt, 3.2, 1.) * .09 * uAmt2.w
       + mix(uLight, vec3(1.), .4) * BOKEH(sp + uPar * .1 * uParAmt, 1.7, 2.) * .06 * uAmt2.w;

  vec3 cc0 = clamp(col, 0., 1.);
  col = mix(col, cc0 * cc0 * (3. - 2. * cc0), .18);
  vec3 hcol = hue(col, uHue);
  float selw = uSel > .5 ? clamp((col.r - max(col.g, col.b)) * 3., 0., 1.) : 1.;
  col = mix(col, hcol, selw);
  col = mix(vec3(luma(col)), col, uSat);
  gl_FragColor = vec4(max(col, 0.), 1.);
}
`
  });
})();

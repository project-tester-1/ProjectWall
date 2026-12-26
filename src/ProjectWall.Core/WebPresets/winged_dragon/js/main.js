(() => {
  'use strict';

  const screen = document.getElementById('screen');
  const xmlns = 'http://www.w3.org/2000/svg';

  let width = Math.max(1, window.innerWidth);
  let height = Math.max(1, window.innerHeight);

  function resize() {
    width = Math.max(1, window.innerWidth);
    height = Math.max(1, window.innerHeight);
  }
  window.addEventListener('resize', resize);
  resize();

  const N = 40;
  const elems = Array.from({ length: N }, () => ({ use: null, x: width * 0.5, y: height * 0.2 }));
  const pointer = { x: width * 0.5, y: height * 0.5 };
  let radm = Math.min(pointer.x, pointer.y) - 20;
  let frm = Math.random() * 10;
  let rad = 0;

  function prepend(symbolId, idx) {
    const elem = document.createElementNS(xmlns, 'use');
    elems[idx].use = elem;
    elem.setAttribute('href', '#' + symbolId);
    screen.prepend(elem);
  }

  for (let i = 1; i < N; i++) {
    if (i === 1) prepend('DragonHead', i);
    else if (i === 8 || i === 14) prepend('DragonWings', i);
    else prepend('DragonSpine', i);
  }

  window.addEventListener('mousemove', e => {
    pointer.x = e.clientX;
    pointer.y = e.clientY;
    rad = 0;
  });
  window.addEventListener('mousedown', e => {
    pointer.x = e.clientX;
    pointer.y = e.clientY;
    rad = 0;
  });
  window.addEventListener('resize', () => {
    radm = Math.max(40, Math.min(width, height) * 0.45);
  });

  function run() {
    requestAnimationFrame(run);
    const head = elems[0];
    const ax = (Math.cos(3 * frm) * rad * width) / height;
    const ay = (Math.sin(4 * frm) * rad * height) / width;
    head.x += (ax + pointer.x - head.x) / 10;
    head.y += (ay + pointer.y - head.y) / 10;

    for (let i = 1; i < N; i++) {
      const cur = elems[i];
      const prev = elems[i - 1];
      const a = Math.atan2(cur.y - prev.y, cur.x - prev.x);
      cur.x += (prev.x - cur.x + (Math.cos(a) * (100 - i)) / 5) / 4;
      cur.y += (prev.y - cur.y + (Math.sin(a) * (100 - i)) / 5) / 4;
      const scaleFactor = 0.72;
      const s = ((162 + 4 * (1 - i)) / 50) * scaleFactor;
      const deg = (180 / Math.PI) * a;
      cur.use.setAttribute(
        'transform',
        `translate(${((prev.x + cur.x) * 0.5).toFixed(2)},${((prev.y + cur.y) * 0.5).toFixed(2)}) rotate(${deg.toFixed(2)}) scale(${s.toFixed(3)},${s.toFixed(3)})`
      );
    }

    if (rad < radm) rad++;
    frm += 0.003;
    if (rad > 60) {
      pointer.x += (width * 0.5 - pointer.x) * 0.05;
      pointer.y += (height * 0.5 - pointer.y) * 0.05;
    }
  }

  // Warm up 25 steps so frame 1 opens in an elegant S-curve rather than a collapsed point
  for (let w = 0; w < 25; w++) {
    const head = elems[0];
    const ax = (Math.cos(3 * frm) * rad * width) / height;
    const ay = (Math.sin(4 * frm) * rad * height) / width;
    head.x += (ax + pointer.x - head.x) / 10;
    head.y += (ay + pointer.y - head.y) / 10;
    for (let i = 1; i < N; i++) {
      const cur = elems[i];
      const prev = elems[i - 1];
      const a = Math.atan2(cur.y - prev.y, cur.x - prev.x);
      cur.x += (prev.x - cur.x + (Math.cos(a) * (100 - i)) / 5) / 4;
      cur.y += (prev.y - cur.y + (Math.sin(a) * (100 - i)) / 5) / 4;
    }
    if (rad < radm) rad++;
    frm += 0.003;
  }

  requestAnimationFrame(run);
})();

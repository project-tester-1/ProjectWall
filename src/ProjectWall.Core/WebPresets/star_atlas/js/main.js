(() => {
  'use strict';

  const canvas = document.getElementById('skyCanvas');
  const ctx = canvas.getContext('2d', { alpha: false });
  const detailCanvas = document.getElementById('detailChart');
  const detailCtx = detailCanvas ? detailCanvas.getContext('2d') : null;

  const SKY_THEMES = {
    obsidian: {
      bgTop: '#010309',
      bgMid: '#070f24',
      bgHorizon: '#162847',
      airglow: 'rgba(56, 189, 248, 0.14)',
      nebulaA: 'rgba(79, 70, 229, 0.16)',
      nebulaB: 'rgba(14, 165, 233, 0.13)',
      dustRift: 'rgba(2, 4, 12, 0.42)',
      grid: 'rgba(148, 163, 184, 0.08)',
      equator: 'rgba(251, 191, 36, 0.16)',
      lineDim: 'rgba(148, 163, 184, 0.19)',
      lineActive: 'rgba(253, 230, 138, 0.90)',
      figureFill: 'rgba(125, 211, 252, 0.09)',
      mtnFar: '#0d1930',
      mtnMid: '#081121',
      mtnNear: '#030812',
      waterTop: '#060d1c',
      waterBot: '#02050c'
    },
    astrolabe: {
      bgTop: '#040b1d',
      bgMid: '#0e2349',
      bgHorizon: '#383059',
      airglow: 'rgba(245, 158, 11, 0.15)',
      nebulaA: 'rgba(37, 99, 235, 0.18)',
      nebulaB: 'rgba(245, 158, 11, 0.12)',
      dustRift: 'rgba(5, 8, 22, 0.40)',
      grid: 'rgba(251, 191, 36, 0.14)',
      equator: 'rgba(251, 191, 36, 0.28)',
      lineDim: 'rgba(147, 197, 253, 0.22)',
      lineActive: 'rgba(253, 224, 71, 0.94)',
      figureFill: 'rgba(251, 191, 36, 0.09)',
      mtnFar: '#1b2442',
      mtnMid: '#10172b',
      mtnNear: '#070b18',
      waterTop: '#0d152b',
      waterBot: '#040814'
    },
    aurora: {
      bgTop: '#020b0f',
      bgMid: '#082329',
      bgHorizon: '#0f3b3f',
      airglow: 'rgba(52, 211, 153, 0.22)',
      nebulaA: 'rgba(16, 185, 129, 0.20)',
      nebulaB: 'rgba(56, 189, 248, 0.16)',
      dustRift: 'rgba(2, 12, 14, 0.38)',
      grid: 'rgba(94, 234, 212, 0.11)',
      equator: 'rgba(167, 243, 208, 0.22)',
      lineDim: 'rgba(153, 246, 228, 0.20)',
      lineActive: 'rgba(167, 243, 208, 0.94)',
      figureFill: 'rgba(52, 211, 153, 0.09)',
      mtnFar: '#0c292b',
      mtnMid: '#071b1e',
      mtnNear: '#030e10',
      waterTop: '#061c1f',
      waterBot: '#020b0d'
    },
    nebula: {
      bgTop: '#0b030c',
      bgMid: '#210b22',
      bgHorizon: '#3c1532',
      airglow: 'rgba(244, 114, 182, 0.14)',
      nebulaA: 'rgba(225, 29, 72, 0.17)',
      nebulaB: 'rgba(168, 85, 247, 0.17)',
      dustRift: 'rgba(12, 4, 14, 0.42)',
      grid: 'rgba(244, 114, 182, 0.10)',
      equator: 'rgba(251, 146, 60, 0.20)',
      lineDim: 'rgba(251, 207, 232, 0.19)',
      lineActive: 'rgba(254, 215, 170, 0.94)',
      figureFill: 'rgba(244, 114, 182, 0.09)',
      mtnFar: '#261228',
      mtnMid: '#180b1b',
      mtnNear: '#0b040e',
      waterTop: '#16091a',
      waterBot: '#070209'
    }
  };

  // Real RA (hours 0..24) & Dec (degrees -90..+90) Constellation Catalog with Deep-Sky Objects & Astronomy Facts
  const CONSTELLATIONS = [
    {
      abbr: 'ORI', name: 'Orion', latin: 'Orionis', title: 'THE HUNTER',
      best: 'January', brightest: 'Rigel', dist: '860 ly', dso: 'M42 Nebula', dsoCoords: [5.59, -5.39],
      lore: 'Striding across the winter sky, guarded by fiery Betelgeuse on his shoulder and blazing blue-white Rigel at his foot.',
      facts: [
        'Orion’s Belt (Alnitak, Alnilam, Mintaka) spans nearly 3° across the celestial equator.',
        'The Orion Nebula (M42) below the Belt is a massive star-forming nursery visible to the naked eye.',
        'Red supergiant Betelgeuse is roughly 700 times wider than our Sun.'
      ],
      stars: [
        [5.92, 7.4, 0.45, 'Betelgeuse', '#ffb36b'], [5.42, 6.3, 1.64, 'Bellatrix', '#cfe4ff'],
        [5.53, 9.9, 3.39, 'Meissa', '#dbeafe'], [5.53, -0.3, 2.23, 'Mintaka', '#dbeafe'],
        [5.60, -1.2, 1.69, 'Alnilam', '#dbeafe'], [5.68, -1.9, 1.77, 'Alnitak', '#cfe4ff'],
        [5.24, -8.2, 0.13, 'Rigel', '#bae6fd'], [5.80, -9.7, 2.09, 'Saiph', '#dbeafe'],
        [6.15, 14.8, 4.1, 'Chi1 Ori', '#e2e8f0'], [5.95, 20.1, 4.4, 'Chi2 Ori', '#e2e8f0'],
        [4.83, 6.9, 3.2, 'Tabit', '#e2e8f0'], [4.90, 2.5, 3.7, 'Pi4 Ori', '#e2e8f0'],
        [4.85, 10.1, 3.8, 'Pi2 Ori', '#e2e8f0']
      ],
      lines: [[0,1],[0,2],[1,2],[0,5],[1,3],[3,4],[4,5],[3,6],[5,7],[6,7],[0,8],[8,9],[1,10],[10,12],[10,11]]
    },
    {
      abbr: 'UMA', name: 'Ursa Major', latin: 'Ursae Majoris', title: 'THE GREAT BEAR',
      best: 'April', brightest: 'Alioth', dist: '83 ly', dso: 'M81 & M82', dsoCoords: [9.93, 69.06],
      lore: 'Home to the iconic Big Dipper asterism whose pointer stars Dubhe and Merak lead directly toward Polaris, the North Star.',
      facts: [
        'Mizar and Alcor in the Dipper’s handle form one of the sky’s most famous naked-eye double stars.',
        'Contains the grand spiral galaxy M81 and starburst Cigar Galaxy M82.',
        'Five of the seven Big Dipper stars travel together through space as a loose moving group.'
      ],
      stars: [
        [11.06, 61.8, 1.79, 'Dubhe', '#fed7aa'], [11.03, 56.4, 2.37, 'Merak', '#f8fafc'],
        [11.90, 53.7, 2.44, 'Phecda', '#f8fafc'], [12.26, 57.0, 3.31, 'Megrez', '#f8fafc'],
        [12.90, 55.9, 1.77, 'Alioth', '#f8fafc'], [13.40, 54.9, 2.27, 'Mizar', '#e0f2fe'],
        [13.79, 49.3, 1.86, 'Alkaid', '#bae6fd'], [9.55, 51.7, 3.17, 'Theta UMa', '#fef3c7'],
        [8.99, 48.0, 3.14, 'Talitha', '#f8fafc'], [10.37, 41.5, 3.45, 'Tania', '#fef3c7']
      ],
      lines: [[0,1],[1,2],[2,3],[3,0],[3,4],[4,5],[5,6],[1,7],[7,8],[2,9]]
    },
    {
      abbr: 'UMI', name: 'Ursa Minor', latin: 'Ursae Minoris', title: 'THE LITTLE BEAR',
      best: 'June', brightest: 'Polaris', dist: '433 ly', dso: 'NGC 6217', dsoCoords: [16.54, 78.2],
      lore: 'Anchored at the north celestial pole by Polaris, guiding navigators across oceans and centuries around Earth’s rotational axis.',
      facts: [
        'Polaris sits within 0.7° of the north celestial pole and is actually a triple-star supergiant system.',
        'Due to Earth’s 26,000-year axial precession, Kochab was near the pole around 1000 BCE.',
        'Every star in Ursa Minor remains circumpolar (never sets) from mid-northern latitudes.'
      ],
      stars: [
        [2.53, 89.3, 1.98, 'Polaris', '#fef9c3'], [17.54, 86.6, 4.35, 'Yildun', '#f8fafc'],
        [16.77, 82.0, 4.23, 'Epsilon UMi', '#f8fafc'], [15.73, 77.8, 4.95, 'Zeta UMi', '#f8fafc'],
        [16.29, 75.8, 4.32, 'Eta UMi', '#f8fafc'], [15.35, 71.8, 3.05, 'Pherkad', '#e0f2fe'],
        [14.85, 74.2, 2.08, 'Kochab', '#fdba74']
      ],
      lines: [[0,1],[1,2],[2,3],[3,4],[4,5],[5,6],[6,3]]
    },
    {
      abbr: 'CAS', name: 'Cassiopeia', latin: 'Cassiopeiae', title: 'THE SEATED QUEEN',
      best: 'November', brightest: 'Schedar', dist: '228 ly', dso: 'Heart Nebula', dsoCoords: [2.55, 61.45],
      lore: 'Tracing a luminous crown-shaped W across the Milky Way, visible year-round in northern skies opposite the Great Bear.',
      facts: [
        'Sits directly across Polaris from the Big Dipper, helping observers locate north when one dips low.',
        'Hosts Cassiopeia A, the brightest extrasolar radio source and a 17th-century supernova remnant.',
        'Packed with rich open clusters like M52 and the Owl Cluster (NGC 457).'
      ],
      stars: [
        [0.15, 59.2, 2.27, 'Caph', '#fef3c7'], [0.68, 56.5, 2.23, 'Schedar', '#fdba74'],
        [0.95, 60.7, 2.47, 'Navi', '#bae6fd'], [1.43, 60.2, 2.68, 'Ruchbah', '#e0f2fe'],
        [1.91, 63.7, 3.37, 'Segin', '#dbeafe']
      ],
      lines: [[0,1],[1,2],[2,3],[3,4]]
    },
    {
      abbr: 'CYG', name: 'Cygnus', latin: 'Cygni', title: 'THE SWAN',
      best: 'September', brightest: 'Deneb', dist: '2615 ly', dso: 'N. America Neb.', dsoCoords: [20.98, 44.33],
      lore: 'Soaring down the luminous river of the Milky Way, headed by golden-blue double star Albireo and tail-beacon supergiant Deneb.',
      facts: [
        'Deneb is one of the most intrinsically luminous stars known—shining ~200,000 times brighter than the Sun.',
        'Contains Cygnus X-1, the first widely confirmed stellar-mass black hole.',
        'Albireo splits in small telescopes into a vivid gold-and-sapphire binary pair.'
      ],
      stars: [
        [20.69, 45.3, 1.25, 'Deneb', '#e0f2fe'], [20.37, 40.3, 2.20, 'Sadr', '#fef3c7'],
        [19.51, 27.9, 3.08, 'Albireo', '#fed7aa'], [19.75, 45.1, 2.87, 'Fawaris', '#dbeafe'],
        [20.77, 33.9, 2.46, 'Gienah', '#fdba74'], [21.21, 30.2, 3.20, 'Zeta Cyg', '#fef3c7']
      ],
      lines: [[0,1],[1,2],[3,1],[1,4],[4,5]]
    },
    {
      abbr: 'LYR', name: 'Lyra', latin: 'Lyrae', title: 'THE LYRE',
      best: 'August', brightest: 'Vega', dist: '25 ly', dso: 'M57 Ring Neb.', dsoCoords: [18.89, 33.03],
      lore: 'Orpheus’s celestial harp, crowned by dazzling sapphire-white Vega—one of the vertices of the Summer Triangle.',
      facts: [
        'Vega served as the photometric zero-point star for magnitude 0.0 and will be Earth’s North Star around 13,727 CE.',
        'Hosts the Ring Nebula (M57), a glowing planetary nebula shell cast off by a dying Sun-like star.',
        'Epsilon Lyrae is the famous "Double Double"—two binary pairs orbiting each other.'
      ],
      stars: [
        [18.62, 38.8, 0.03, 'Vega', '#bae6fd'], [18.75, 37.6, 4.3, 'Epsilon Lyr', '#f8fafc'],
        [18.83, 36.9, 4.3, 'Zeta Lyr', '#f8fafc'], [18.83, 33.4, 3.45, 'Sheliak', '#e0f2fe'],
        [18.98, 32.7, 3.24, 'Sulafat', '#dbeafe']
      ],
      lines: [[0,1],[1,2],[2,3],[3,4],[4,2]]
    },
    {
      abbr: 'AQL', name: 'Aquila', latin: 'Aquilae', title: 'THE EAGLE',
      best: 'August', brightest: 'Altair', dist: '16.7 ly', dso: 'B143 Dark Neb.', dsoCoords: [19.68, 11.0],
      lore: 'A swift raptor riding the Milky Way, anchored by rapidly spinning Altair flanked closely by Tarazed and Alshain.',
      facts: [
        'Altair rotates once every ~9 hours, flattening its poles by nearly 20% compared to its equator.',
        'At just 16.7 light-years away, Altair is one of our nearest bright stellar neighbors.',
        'Altair, Vega, and Deneb form the giant Summer Triangle overhead in July–September.'
      ],
      stars: [
        [19.85, 8.9, 0.77, 'Altair', '#f8fafc'], [19.77, 10.6, 2.72, 'Tarazed', '#fdba74'],
        [19.92, 6.4, 3.71, 'Alshain', '#fef3c7'], [19.09, 13.9, 2.99, 'Okab', '#e0f2fe'],
        [19.42, 3.1, 3.36, 'Delta Aql', '#f8fafc'], [19.02, -4.9, 3.43, 'Lambda Aql', '#dbeafe']
      ],
      lines: [[1,0],[0,2],[1,3],[0,4],[4,5]]
    },
    {
      abbr: 'TAU', name: 'Taurus', latin: 'Tauri', title: 'THE BULL',
      best: 'January', brightest: 'Aldebaran', dist: '65 ly', dso: 'M45 Pleiades', dsoCoords: [3.79, 24.12],
      lore: 'Charging toward Orion with the V-shaped Hyades cluster and fiery orange eye Aldebaran, carrying the jewel-like Pleiades on its shoulder.',
      facts: [
        'Aldebaran looks like part of the Hyades V-cluster, yet lies only half as far away at 65 light-years.',
        'The Pleiades (M45) open cluster contains over 1,000 hot blue stars veiled in reflection dust.',
        'Near horn-tip star Tianguan lies the Crab Nebula (M1), left by a supernova recorded in 1054 CE.'
      ],
      stars: [
        [4.60, 16.5, 0.85, 'Aldebaran', '#fb923c'], [4.48, 15.9, 3.40, 'Theta Tau', '#fef3c7'],
        [4.33, 15.6, 3.65, 'Gamma Tau', '#fef3c7'], [4.38, 17.5, 3.76, 'Delta Tau', '#f8fafc'],
        [4.48, 19.2, 3.53, 'Ain', '#fdba74'], [5.44, 28.6, 1.65, 'Elnath', '#bae6fd'],
        [5.63, 21.1, 3.00, 'Tianguan', '#dbeafe'], [3.79, 24.1, 2.87, 'Alcyone', '#93c5fd']
      ],
      lines: [[0,1],[1,2],[2,3],[3,4],[0,6],[4,5],[3,7]]
    },
    {
      abbr: 'GEM', name: 'Gemini', latin: 'Geminorum', title: 'THE TWINS',
      best: 'February', brightest: 'Pollux', dist: '34 ly', dso: 'M35 Cluster', dsoCoords: [6.15, 24.33],
      lore: 'Twin heroes Castor and Pollux standing shoulder to shoulder beside the winter Milky Way above Orion’s raised club.',
      facts: [
        'Castor appears as a single star to the eye but is actually a gravitationally bound sextuple (6-star) system.',
        'Orange giant Pollux hosts a confirmed exoplanet (Pollux b / Thestias) orbiting every 590 days.',
        'Radiant of the Geminids every December—one of the year’s richest meteor showers.'
      ],
      stars: [
        [7.58, 31.9, 1.58, 'Castor', '#f8fafc'], [7.76, 28.0, 1.14, 'Pollux', '#fdba74'],
        [7.07, 20.6, 3.79, 'Mekbuda', '#fef3c7'], [6.63, 16.4, 1.93, 'Alhena', '#f8fafc'],
        [6.38, 22.5, 2.88, 'Tejat', '#fb923c'], [7.34, 22.0, 3.53, 'Wasat', '#fef3c7']
      ],
      lines: [[0,1],[0,4],[4,3],[1,5],[5,2],[2,3]]
    },
    {
      abbr: 'LEO', name: 'Leo', latin: 'Leonis', title: 'THE LION',
      best: 'April', brightest: 'Regulus', dist: '79 ly', dso: 'Leo Triplet', dsoCoords: [11.33, 13.33],
      lore: 'Crowned with a backwards question-mark sickle over Regulus, the Lion commands the spring meridian before trailing to Denebola.',
      facts: [
        'Regulus sits almost directly on the ecliptic, so the Moon and planets frequently pass close by it.',
        'Home to the Leo Triplet (M65, M66, NGC 3628), three interacting spiral galaxies 35 million ly away.',
        'Algieba is a golden-yellow double star easily resolved in backyard telescopes.'
      ],
      stars: [
        [10.14, 12.0, 1.35, 'Regulus', '#bae6fd'], [10.12, 16.8, 3.52, 'Eta Leo', '#f8fafc'],
        [10.33, 19.8, 2.08, 'Algieba', '#fdba74'], [10.28, 23.4, 3.44, 'Adhafera', '#f8fafc'],
        [9.76, 23.8, 2.98, 'Ras Elased', '#fed7aa'], [11.24, 20.5, 2.56, 'Zosma', '#f8fafc'],
        [11.24, 15.4, 3.33, 'Chertan', '#f8fafc'], [11.82, 14.6, 2.14, 'Denebola', '#e0f2fe']
      ],
      lines: [[0,1],[1,2],[2,3],[3,4],[2,5],[5,7],[7,6],[6,0],[5,6]]
    },
    {
      abbr: 'SCO', name: 'Scorpius', latin: 'Scorpii', title: 'THE SCORPION',
      best: 'July', brightest: 'Antares', dist: '550 ly', dso: 'M7 & Butterfly', dsoCoords: [17.89, -34.79],
      lore: 'Sweeping across the rich galactic core with its glowing red heart Antares and coiled stinger Shaula.',
      facts: [
        'Antares ("rival of Mars") is a colossal red supergiant with a radius ~680 times our Sun.',
        'Its tail sweeps directly through bright Milky Way star clouds rich with clusters M6 and M7.',
        'In mythology, Scorpius sits on the opposite side of the sky from Orion so they never share the sky.'
      ],
      stars: [
        [16.49, -26.4, 0.96, 'Antares', '#fb7185'], [16.09, -19.8, 2.62, 'Graffias', '#dbeafe'],
        [16.01, -22.6, 2.32, 'Dschubba', '#dbeafe'], [15.98, -26.1, 2.89, 'Pi Sco', '#dbeafe'],
        [16.84, -34.3, 2.29, 'Epsilon Sco', '#fdba74'], [17.20, -43.2, 1.87, 'Sargas', '#fef3c7'],
        [17.56, -37.1, 1.63, 'Shaula', '#bae6fd'], [17.62, -43.0, 2.41, 'Girtab', '#dbeafe']
      ],
      lines: [[1,2],[2,3],[2,0],[0,4],[4,5],[5,7],[7,6]]
    },
    {
      abbr: 'SGR', name: 'Sagittarius', latin: 'Sagittarii', title: 'THE ARCHER',
      best: 'August', brightest: 'Kaus Australis', dist: '143 ly', dso: 'M8 Lagoon Neb.', dsoCoords: [18.06, -24.38],
      lore: 'Pointing its famed Teapot asterism straight into the dense star clouds of the Milky Way galactic center.',
      facts: [
        'Looking toward Sagittarius’s Teapot spout aims directly at Sagittarius A*, our galaxy’s supermassive black hole.',
        'Packed with more Messier deep-sky objects (15) than any other constellation, including M8 and M22.',
        'The Milky Way appears brightest here because we look through the dense central bulge.'
      ],
      stars: [
        [18.40, -34.4, 1.85, 'Kaus Australis', '#bae6fd'], [18.35, -29.8, 2.70, 'Kaus Media', '#fdba74'],
        [18.47, -25.4, 2.81, 'Kaus Borealis', '#fdba74'], [18.92, -26.3, 2.02, 'Nunki', '#dbeafe'],
        [19.04, -29.9, 2.60, 'Ascella', '#f8fafc'], [18.09, -30.4, 2.98, 'Alnasl', '#fdba74']
      ],
      lines: [[5,1],[1,0],[0,4],[4,3],[3,2],[2,1],[1,4],[2,5]]
    },
    {
      abbr: 'VIR', name: 'Virgo', latin: 'Virginis', title: 'THE MAIDEN',
      best: 'May', brightest: 'Spica', dist: '250 ly', dso: 'M104 Sombrero', dsoCoords: [12.67, -11.62],
      lore: 'The second-largest constellation, cradling the Virgo Galaxy Cluster and luminous blue-white binary Spica.',
      facts: [
        'Contains the Virgo Cluster—over 1,300 galaxies at the heart of our local supercluster.',
        'Spica is a close pair of massive blue stars orbiting each other every just 4 days.',
        'M87 inside Virgo houses the first black hole ever directly imaged by the Event Horizon Telescope.'
      ],
      stars: [
        [13.42, -11.2, 0.97, 'Spica', '#bae6fd'], [12.69, -1.4, 2.74, 'Porrima', '#fef9c3'],
        [13.04, 10.9, 2.83, 'Vindemiatrix', '#fed7aa'], [12.93, 3.4, 3.38, 'Auva', '#ffb36b'],
        [12.33, -0.7, 3.89, 'Zaniah', '#f8fafc'], [11.84, 1.8, 3.61, 'Zavijava', '#fef3c7']
      ],
      lines: [[0,1],[1,3],[3,2],[1,4],[4,5]]
    },
    {
      abbr: 'BOO', name: 'Boötes', latin: 'Boötis', title: 'THE HERDSMAN',
      best: 'June', brightest: 'Arcturus', dist: '37 ly', dso: 'NGC 5466', dsoCoords: [14.09, 28.53],
      lore: 'A radiant kite anchored by brilliant orange giant Arcturus—the brightest star of the northern celestial hemisphere.',
      facts: [
        'Follow the "arc" of the Big Dipper’s handle to "arc to Arcturus", the 4th-brightest star in the sky.',
        'Arcturus races perpendicular to the galactic plane at ~122 km/s, passing our solar neighborhood temporarily.',
        'Izar is nicknamed "Pulcherrima" (the loveliest) for its orange-and-blue binary contrast.'
      ],
      stars: [
        [14.26, 19.2, -0.05, 'Arcturus', '#fb923c'], [14.75, 27.1, 2.37, 'Izar', '#fed7aa'],
        [15.26, 33.3, 3.49, 'Delta Boo', '#fef3c7'], [15.03, 40.4, 3.50, 'Nekkar', '#fef3c7'],
        [14.53, 38.3, 3.03, 'Seginus', '#f8fafc'], [14.22, 46.1, 3.8, 'Kappa Boo', '#f8fafc'],
        [13.91, 18.4, 2.68, 'Muphrid', '#fef3c7']
      ],
      lines: [[0,6],[0,1],[1,2],[2,3],[3,4],[4,0],[3,5]]
    },
    {
      abbr: 'CMA', name: 'Canis Major', latin: 'Canis Majoris', title: 'THE GREAT DOG',
      best: 'February', brightest: 'Sirius', dist: '8.6 ly', dso: 'M41 Cluster', dsoCoords: [6.77, -20.73],
      lore: 'Loyal companion at Orion’s heels, blazing with Sirius—the brightest star in Earth’s entire night sky.',
      facts: [
        'Sirius shines at magnitude -1.46 because it is both luminous and only 8.6 light-years from Earth.',
        'Sirius B is a dense Earth-sized white dwarf companion orbiting Sirius A every 50 years.',
        'Open cluster M41 sits just 4° south of Sirius and spans as wide as a full Moon.'
      ],
      stars: [
        [6.75, -16.7, -1.46, 'Sirius', '#e0f2fe'], [6.38, -17.9, 1.98, 'Mirzam', '#dbeafe'],
        [7.14, -26.4, 1.84, 'Wezen', '#fef3c7'], [6.98, -28.9, 1.50, 'Adhara', '#bae6fd'],
        [7.40, -29.3, 2.45, 'Aludra', '#bae6fd'], [6.34, -30.0, 3.02, 'Furud', '#dbeafe']
      ],
      lines: [[0,1],[0,2],[2,3],[2,4],[3,5]]
    },
    {
      abbr: 'CMI', name: 'Canis Minor', latin: 'Canis Minoris', title: 'THE LESSER DOG',
      best: 'March', brightest: 'Procyon', dist: '11.4 ly', dso: 'Abell 24 Neb.', dsoCoords: [7.86, 3.0],
      lore: 'A compact pair of stars completing the Winter Triangle alongside Sirius and Betelgeuse.',
      facts: [
        'Procyon ("before the dog") rises shortly before Sirius in northern mid-latitudes.',
        'At 11.4 light-years away, Procyon is the 8th-brightest star in Earth’s night sky.',
        'Like Sirius, Procyon has a faint white dwarf companion orbiting every 40.8 years.'
      ],
      stars: [
        [7.65, 5.2, 0.34, 'Procyon', '#fef9c3'], [7.45, 8.3, 2.89, 'Gomeisa', '#dbeafe']
      ],
      lines: [[0,1]]
    },
    {
      abbr: 'AUR', name: 'Auriga', latin: 'Aurigae', title: 'THE CHARIOTEER',
      best: 'January', brightest: 'Capella', dist: '43 ly', dso: 'M36 / M37 / M38', dsoCoords: [5.87, 32.55],
      lore: 'A luminous pentagon perched above Taurus and Gemini, led by golden quadruple-star system Capella.',
      facts: [
        'Capella is a four-star system composed of two giant golden stars and a pair of red dwarfs.',
        'Shares Elnath with Taurus as part of its distinctive five-sided winter ring.',
        'Three dazzling open star clusters—M36, M37, and M38—line up across the center of Auriga.'
      ],
      stars: [
        [5.28, 46.0, 0.08, 'Capella', '#fde047'], [5.99, 44.9, 1.90, 'Menkalinan', '#e0f2fe'],
        [5.99, 37.2, 2.62, 'Theta Aur', '#f8fafc'], [5.44, 28.6, 1.65, 'Elnath', '#bae6fd'],
        [4.95, 33.2, 2.69, 'Hassaleh', '#fdba74']
      ],
      lines: [[0,1],[1,2],[2,3],[3,4],[4,0]]
    },
    {
      abbr: 'PER', name: 'Perseus', latin: 'Persei', title: 'THE HERO',
      best: 'December', brightest: 'Mirfak', dist: '510 ly', dso: 'Double Cluster', dsoCoords: [2.35, 57.13],
      lore: 'Striding along the autumn Milky Way, home to eclipsing binary Demon Star Algol and the famed Double Cluster.',
      facts: [
        'Algol visibly dims and brightens every 2.87 days as a companion star eclipses it.',
        'The Double Cluster (NGC 869 & 884) sparkles as two adjacent jewel boxes of young supergiants.',
        'Source of the August Perseid meteor shower as Earth crosses comet Swift–Tuttle’s debris trail.'
      ],
      stars: [
        [3.41, 49.9, 1.79, 'Mirfak', '#fef3c7'], [3.14, 40.9, 2.12, 'Algol', '#e0f2fe'],
        [3.90, 40.0, 2.89, 'Epsilon Per', '#dbeafe'], [3.98, 35.8, 3.8, 'Xi Per', '#dbeafe'],
        [3.90, 31.9, 2.85, 'Atik', '#dbeafe'], [2.85, 55.9, 3.76, 'Eta Per', '#fdba74']
      ],
      lines: [[5,0],[0,1],[0,2],[2,3],[3,4]]
    },
    {
      abbr: 'AND', name: 'Andromeda', latin: 'Andromedae', title: 'THE PRINCESS',
      best: 'November', brightest: 'Alpheratz', dist: '97 ly', dso: 'M31 Galaxy', dsoCoords: [0.71, 41.27],
      lore: 'Stretching eastward from the Great Square of Pegasus toward our nearest giant spiral neighbor, the Andromeda Galaxy.',
      facts: [
        'The Andromeda Galaxy (M31) is 2.5 million light-years away—the most distant object visible unaided.',
        'M31 contains ~1 trillion stars and is slowly approaching the Milky Way for a merger in ~4.5 billion years.',
        'Almach appears single to the eye but splits into gold and sapphire stars in small scopes.'
      ],
      stars: [
        [0.14, 29.1, 2.06, 'Alpheratz', '#e0f2fe'], [0.65, 30.9, 3.27, 'Delta And', '#fdba74'],
        [1.16, 35.6, 2.05, 'Mirach', '#fb923c'], [2.06, 42.3, 2.10, 'Almach', '#fdba74'],
        [0.71, 41.3, 3.44, 'M31 Core', '#fef08a']
      ],
      lines: [[0,1],[1,2],[2,3],[2,4]]
    },
    {
      abbr: 'PEG', name: 'Pegasus', latin: 'Pegasi', title: 'THE WINGED HORSE',
      best: 'October', brightest: 'Enif', dist: '690 ly', dso: 'M15 Cluster', dsoCoords: [21.50, 12.17],
      lore: 'Dominated by the crisp Great Square of autumn stars bounding skyward above the celestial equator.',
      facts: [
        '51 Pegasi in Pegasus hosted 51 Pegasi b—the first exoplanet discovered orbiting a Sun-like star (1995).',
        'Globular cluster M15 near Enif packs over 100,000 ancient stars into a shimmering sphere.',
        'The Great Square spans ~15° wide, making an easy autumn guidepost.'
      ],
      stars: [
        [23.08, 15.2, 2.49, 'Markab', '#dbeafe'], [23.06, 28.1, 2.42, 'Scheat', '#ffb36b'],
        [0.14, 29.1, 2.06, 'Alpheratz', '#e0f2fe'], [0.22, 15.2, 2.83, 'Algenib', '#dbeafe'],
        [21.74, 9.9, 2.38, 'Enif', '#fdba74'], [22.72, 10.8, 3.4, 'Homam', '#dbeafe']
      ],
      lines: [[0,1],[1,2],[2,3],[3,0],[0,5],[5,4]]
    },
    {
      abbr: 'CRU', name: 'Crux', latin: 'Crucis', title: 'THE SOUTHERN CROSS',
      best: 'May', brightest: 'Acrux', dist: '321 ly', dso: 'Jewel Box NGC 4755', dsoCoords: [12.89, -60.37],
      lore: 'The smallest yet sharpest constellation, pointing reliably toward the south celestial pole beside the dark Coal Sack nebula.',
      facts: [
        'Despite covering only 68 square degrees, Crux packs four stars brighter than magnitude 3.',
        'Extending the long axis from Gacrux through Acrux ~4.5× locates the south celestial pole.',
        'Beside Mimosa sits the Jewel Box open cluster and the stark dark Coalsack dust cloud.'
      ],
      stars: [
        [12.44, -63.1, 0.77, 'Acrux', '#bae6fd'], [12.52, -57.1, 1.59, 'Gacrux', '#fb923c'],
        [12.80, -59.7, 1.25, 'Mimosa', '#bae6fd'], [12.25, -58.7, 2.79, 'Imai', '#dbeafe']
      ],
      lines: [[0,1],[2,3]]
    },
    {
      abbr: 'CEN', name: 'Centaurus', latin: 'Centauri', title: 'THE CENTAUR',
      best: 'May', brightest: 'Alpha Centauri', dist: '4.37 ly', dso: 'Omega Centauri', dsoCoords: [13.45, -47.48],
      lore: 'Vast southern constellation harboring Alpha Centauri—our closest stellar neighbor system—and Omega Centauri.',
      facts: [
        'Proxima Centauri (part of the Alpha Centauri triple system) is just 4.24 light-years away.',
        'Omega Centauri (NGC 5139) is the Milky Way’s largest globular cluster with ~10 million stars.',
        'Centaurus A is one of the closest active radio galaxies to Earth.'
      ],
      stars: [
        [14.66, -60.8, -0.01, 'Alpha Cen', '#fde047'], [14.06, -60.4, 0.61, 'Hadar', '#bae6fd'],
        [13.66, -53.5, 2.55, 'Epsilon Cen', '#dbeafe'], [14.11, -36.4, 2.06, 'Menkent', '#fdba74'],
        [13.92, -47.3, 2.55, 'Zeta Cen', '#dbeafe']
      ],
      lines: [[0,1],[1,2],[2,4],[4,3]]
    },
    {
      abbr: 'CAR', name: 'Carina', latin: 'Carinae', title: 'THE KEEL',
      best: 'February', brightest: 'Canopus', dist: '310 ly', dso: 'Carina Nebula', dsoCoords: [10.75, -59.87],
      lore: 'Forming the gleaming keel of the ancient ship Argo, commanded by Canopus—the second-brightest star in the night sky.',
      facts: [
        'Canopus shines ~10,000 times brighter than the Sun and is used by spacecraft for attitude navigation.',
        'The Carina Nebula (NGC 3372) spans over 300 light-years and hosts luminous hypergiant Eta Carinae.',
        'Together with Puppis and Vela, Carina once formed the giant ancient constellation Argo Navis.'
      ],
      stars: [
        [6.40, -52.7, -0.74, 'Canopus', '#fef9c3'], [8.37, -59.5, 1.86, 'Avior', '#fdba74'],
        [9.22, -69.7, 1.67, 'Miaplacidus', '#e0f2fe'], [10.72, -64.4, 2.74, 'Theta Car', '#bae6fd']
      ],
      lines: [[0,1],[1,2],[2,3]]
    },
    {
      abbr: 'AQR', name: 'Aquarius', latin: 'Aquarii', title: 'THE WATER BEARER',
      best: 'October', brightest: 'Sadalsuud', dist: '540 ly', dso: 'Helix Nebula', dsoCoords: [22.49, -20.84],
      lore: 'Pouring a winding stream of faint autumn stars southward toward bright Fomalhaut across the celestial sea.',
      facts: [
        'Houses the Helix Nebula (NGC 7293), one of the closest bright planetary nebulae at ~650 light-years.',
        'TRAPPIST-1 in Aquarius hosts seven Earth-sized planets—several within its habitable zone.',
        'Saturn Nebula (NGC 7009) and globular cluster M2 also reside in Aquarius.'
      ],
      stars: [
        [21.53, -5.6, 2.90, 'Sadalsuud', '#fef3c7'], [22.10, -0.3, 2.95, 'Sadalmelik', '#fef3c7'],
        [22.48, -0.0, 3.84, 'Sadachbia', '#f8fafc'], [22.91, -15.8, 3.28, 'Skat', '#f8fafc'],
        [22.83, -7.6, 3.74, 'Lambda Aqr', '#ffb36b']
      ],
      lines: [[0,1],[1,2],[2,4],[4,3]]
    }
  ];

  function raDecToVec3(raHours, decDeg) {
    const ra = (raHours / 24) * Math.PI * 2;
    const dec = (decDeg * Math.PI) / 180;
    const cosD = Math.cos(dec);
    return [cosD * Math.cos(ra), Math.sin(dec), cosD * Math.sin(ra)];
  }

  for (const c of CONSTELLATIONS) {
    let cx = 0, cy = 0, cz = 0;
    c.vecs = c.stars.map(([ra, dec, mag, label, col]) => {
      const v = raDecToVec3(ra, dec);
      cx += v[0]; cy += v[1]; cz += v[2];
      return { v, ra, dec, mag, label, col };
    });
    const len = Math.hypot(cx, cy, cz) || 1;
    c.center = [cx / len, cy / len, cz / len];
    c.centerRa = Math.atan2(c.center[2], c.center[0]);
    if (c.centerRa < 0) c.centerRa += Math.PI * 2;
    c.centerDec = Math.asin(Math.max(-1, Math.min(1, c.center[1])));
    c.dsoVec = c.dsoCoords ? raDecToVec3(c.dsoCoords[0], c.dsoCoords[1]) : c.center;
  }

  // Rich 2,200-star spectral field + clustered galactic band
  const spectralCols = ['#93c5fd', '#bae6fd', '#e0f2fe', '#f8fafc', '#fef9c3', '#fed7aa', '#ffb36b'];
  const bgStars = Array.from({ length: 2200 }, (_, idx) => {
    let v;
    if (idx < 750) {
      // Cluster extra faint stars along Milky Way galactic plane
      const lon = Math.random() * Math.PI * 2;
      const lat = (Math.random() + Math.random() - 1) * 0.22;
      const gx = Math.cos(lat) * Math.cos(lon);
      const gy = Math.sin(lat);
      const gz = Math.cos(lat) * Math.sin(lon);
      const inc = 1.08;
      v = [gx, gy * Math.cos(inc) - gz * Math.sin(inc), gy * Math.sin(inc) + gz * Math.cos(inc)];
    } else {
      const u = Math.random() * 2 - 1;
      const phi = Math.random() * Math.PI * 2;
      const s = Math.sqrt(1 - u * u);
      v = [s * Math.cos(phi), u, s * Math.sin(phi)];
    }
    const mag = 1.4 + Math.pow(Math.random(), 2.2) * 4.2;
    return {
      v,
      size: Math.max(0.4, 2.25 - mag * 0.32),
      alpha: Math.max(0.14, 0.92 - mag * 0.14),
      col: spectralCols[Math.floor(Math.random() * spectralCols.length)],
      phase: Math.random() * 6.28
    };
  });

  // Layered Milky Way clouds + dark interstellar dust rift
  const mwNodes = Array.from({ length: 68 }, (_, i) => {
    const lon = (i / 68) * Math.PI * 2 + (Math.random() - 0.5) * 0.12;
    const lat = (Math.random() - 0.5) * 0.22;
    const gx = Math.cos(lat) * Math.cos(lon);
    const gy = Math.sin(lat);
    const gz = Math.cos(lat) * Math.sin(lon);
    const inc = 1.08;
    const v = [gx, gy * Math.cos(inc) - gz * Math.sin(inc), gy * Math.sin(inc) + gz * Math.cos(inc)];
    return { v, r: 95 + Math.random() * 140, warm: i % 3 === 0, isRift: i % 4 === 1 };
  });

  // Pre-rendered glow sprite cache (no shadowBlur!)
  const glowCache = new Map();
  function getGlowSprite(hex) {
    if (glowCache.has(hex)) return glowCache.get(hex);
    const off = document.createElement('canvas');
    off.width = 48;
    off.height = 48;
    const octx = off.getContext('2d');
    const g = octx.createRadialGradient(24, 24, 1, 24, 24, 24);
    g.addColorStop(0, '#ffffff');
    g.addColorStop(0.24, hex);
    g.addColorStop(0.65, hex + '44');
    g.addColorStop(1, hex + '00');
    octx.fillStyle = g;
    octx.fillRect(0, 0, 48, 48);
    glowCache.set(hex, off);
    return off;
  }

  // Ambient Celestial Chime SFX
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

  function playStarChime(idx) {
    if (!config.sfxEnabled) return;
    const ac = ensureAudio();
    if (!ac || ac.state !== 'running') return;
    const scale = [392.0, 440.0, 493.88, 587.33, 659.25, 783.99];
    const freq = scale[idx % scale.length];
    const now = ac.currentTime;
    const osc = ac.createOscillator();
    const gain = ac.createGain();
    osc.type = 'sine';
    osc.frequency.setValueAtTime(freq, now);
    gain.gain.setValueAtTime(0.045, now);
    gain.gain.exponentialRampToValueAtTime(0.0005, now + 0.55);
    osc.connect(gain);
    gain.connect(ac.destination);
    osc.start(now);
    osc.stop(now + 0.58);
  }

  const config = {
    theme: SKY_THEMES.obsidian,
    driftSpeed: 1.0,
    brightness: 1.0,
    intensity: 1.0,
    cursorReactive: true,
    showHorizon: true,
    showAllLines: true,
    showGrid: true,
    showMilkyWay: true,
    sfxEnabled: true
  };

  // Start looking slightly above the realistic alpine horizon toward Orion & winter Milky Way
  const cam = {
    ra: 1.48,
    dec: 0.14,
    fov: 56,
    targetRa: null,
    targetDec: null,
    targetFov: null
  };

  let hoveredIdx = -1;
  let selectedIdx = -1;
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

  function projectVec3(v) {
    const cosY = Math.cos(cam.ra), sinY = Math.sin(cam.ra);
    const x1 = -v[0] * sinY + v[2] * cosY;
    const z1 =  v[0] * cosY + v[2] * sinY;
    const y1 =  v[1];

    const cosP = Math.cos(cam.dec), sinP = Math.sin(cam.dec);
    const y2 = y1 * cosP - z1 * sinP;
    const z2 = y1 * sinP + z1 * cosP;

    if (z2 <= 0.12) return null;
    const focal = (height * 0.5) / Math.tan((cam.fov * Math.PI) / 360);
    return {
      x: width * 0.5 + (x1 / z2) * focal,
      y: height * 0.5 - (y2 / z2) * focal,
      z: z2
    };
  }

  function projectAzAlt(azRad, altRad) {
    const ca = Math.cos(altRad);
    return projectVec3([ca * Math.cos(azRad), Math.sin(altRad), ca * Math.sin(azRad)]);
  }

  // Procedural 360-degree mountain ridge height profile for realistic observatory world
  function ridgeElevation(az, layer) {
    if (layer === 0) {
      return 0.025
        + 0.065 * Math.pow(Math.abs(Math.sin(az * 2.0 + 0.4)), 1.4)
        + 0.038 * Math.sin(az * 5.0 - 0.8)
        + 0.018 * Math.cos(az * 11.0 + 1.2)
        + 0.008 * Math.sin(az * 23.0);
    }
    if (layer === 1) {
      return -0.015
        + 0.042 * Math.sin(az * 3.0 + 1.7)
        + 0.024 * Math.cos(az * 7.0 + 0.3)
        + 0.012 * Math.sin(az * 15.0);
    }
    return -0.055
      + 0.022 * Math.sin(az * 4.0 + 2.1)
      + 0.014 * Math.cos(az * 9.0)
      + 0.007 * Math.sin(az * 31.0);
  }

  function drawDetailChart(c) {
    if (!detailCtx || !detailCanvas) return;
    const cw = 304, ch = 122;
    const cDpr = Math.min(window.devicePixelRatio || 1, 2);
    detailCanvas.width = Math.round(cw * cDpr);
    detailCanvas.height = Math.round(ch * cDpr);
    detailCtx.setTransform(cDpr, 0, 0, cDpr, 0, 0);

    // Subtle deep chart background + coordinate grid
    const bg = detailCtx.createRadialGradient(cw * 0.5, ch * 0.5, 10, cw * 0.5, ch * 0.5, cw * 0.7);
    bg.addColorStop(0, '#0c1836');
    bg.addColorStop(1, '#030712');
    detailCtx.fillStyle = bg;
    detailCtx.fillRect(0, 0, cw, ch);

    detailCtx.strokeStyle = 'rgba(148, 163, 184, 0.14)';
    detailCtx.lineWidth = 0.8;
    for (let gx = 30; gx < cw; gx += 48) {
      detailCtx.beginPath(); detailCtx.moveTo(gx, 0); detailCtx.lineTo(gx, ch); detailCtx.stroke();
    }
    for (let gy = 22; gy < ch; gy += 30) {
      detailCtx.beginPath(); detailCtx.moveTo(0, gy); detailCtx.lineTo(cw, gy); detailCtx.stroke();
    }

    const n = c.center;
    const upGuess = Math.abs(n[1]) > 0.9 ? [1, 0, 0] : [0, 1, 0];
    let ex = [
      upGuess[1] * n[2] - upGuess[2] * n[1],
      upGuess[2] * n[0] - upGuess[0] * n[2],
      upGuess[0] * n[1] - upGuess[1] * n[0]
    ];
    const exLen = Math.hypot(ex[0], ex[1], ex[2]) || 1;
    ex = [ex[0] / exLen, ex[1] / exLen, ex[2] / exLen];
    const ey = [
      n[1] * ex[2] - n[2] * ex[1],
      n[2] * ex[0] - n[0] * ex[2],
      n[0] * ex[1] - n[1] * ex[0]
    ];

    const pts = c.vecs.map((s) => ({
      x: -(s.v[0] * ex[0] + s.v[1] * ex[1] + s.v[2] * ex[2]),
      y: -(s.v[0] * ey[0] + s.v[1] * ey[1] + s.v[2] * ey[2]),
      s
    }));
    const dsoPt = {
      x: -(c.dsoVec[0] * ex[0] + c.dsoVec[1] * ex[1] + c.dsoVec[2] * ex[2]),
      y: -(c.dsoVec[0] * ey[0] + c.dsoVec[1] * ey[1] + c.dsoVec[2] * ey[2])
    };

    let minX = Infinity, maxX = -Infinity, minY = Infinity, maxY = -Infinity;
    for (const p of pts) {
      if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
      if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y;
    }
    const spanX = Math.max(0.08, maxX - minX);
    const spanY = Math.max(0.08, maxY - minY);
    const padX = 48, padY = 18;
    const scale = Math.min((cw - padX * 2) / spanX, (ch - padY * 2) / spanY);
    const midX = (minX + maxX) * 0.5;
    const midY = (minY + maxY) * 0.5;

    const toPx = (pt) => ({
      x: cw * 0.5 + (pt.x - midX) * scale,
      y: ch * 0.5 + (pt.y - midY) * scale
    });

    detailCtx.strokeStyle = 'rgba(253, 230, 138, 0.72)';
    detailCtx.lineWidth = 1.3;
    detailCtx.beginPath();
    for (const [a, b] of c.lines) {
      const pa = toPx(pts[a]);
      const pb = toPx(pts[b]);
      detailCtx.moveTo(pa.x, pa.y);
      detailCtx.lineTo(pb.x, pb.y);
    }
    detailCtx.stroke();

    const dp = toPx(dsoPt);
    if (dp.x > 10 && dp.x < cw - 10 && dp.y > 10 && dp.y < ch - 10) {
      detailCtx.save();
      detailCtx.setLineDash([2, 2]);
      detailCtx.strokeStyle = 'rgba(125, 211, 252, 0.85)';
      detailCtx.lineWidth = 1;
      detailCtx.beginPath();
      detailCtx.ellipse(dp.x, dp.y, 7, 5, -0.4, 0, Math.PI * 2);
      detailCtx.stroke();
      detailCtx.restore();
      detailCtx.fillStyle = 'rgba(125, 211, 252, 0.92)';
      detailCtx.font = '600 8.5px Segoe UI, sans-serif';
      detailCtx.fillText(c.dso, Math.min(cw - 76, dp.x + 9), Math.max(11, dp.y + 3));
    }

    // Draw stars brightest-first for clean non-overlapping labels
    const placedLabels = [];
    const sortedPts = [...pts].sort((a, b) => a.s.mag - b.s.mag);
    for (const p of sortedPts) {
      const sp = toPx(p);
      const r = Math.max(1.8, 4.2 - p.s.mag * 0.6);
      const g = detailCtx.createRadialGradient(sp.x, sp.y, 0.5, sp.x, sp.y, r * 3.0);
      g.addColorStop(0, '#ffffff');
      g.addColorStop(0.35, p.s.col);
      g.addColorStop(1, 'rgba(0,0,0,0)');
      detailCtx.fillStyle = g;
      detailCtx.beginPath();
      detailCtx.arc(sp.x, sp.y, r * 3.0, 0, Math.PI * 2);
      detailCtx.fill();

      detailCtx.fillStyle = '#ffffff';
      detailCtx.beginPath();
      detailCtx.arc(sp.x, sp.y, r * 0.55, 0, Math.PI * 2);
      detailCtx.fill();

      if (p.s.label && placedLabels.length < 5) {
        const lx = Math.min(cw - 64, sp.x + r + 4);
        const ly = Math.max(11, Math.min(ch - 5, sp.y - 2));
        const collides = placedLabels.some((o) => Math.abs(o.x - lx) < 52 && Math.abs(o.y - ly) < 12);
        if (!collides) {
          placedLabels.push({ x: lx, y: ly });
          detailCtx.fillStyle = 'rgba(241, 245, 249, 0.94)';
          detailCtx.font = '600 9px Segoe UI, sans-serif';
          detailCtx.fillText(p.s.label, lx, ly);
        }
      }
    }
  }

  // UI Elements
  const coordVal = document.getElementById('coordVal');
  const infoCard = document.getElementById('infoCard');
  const cardAbbr = document.getElementById('cardAbbr');
  const cardName = document.getElementById('cardName');
  const cardLatin = document.getElementById('cardLatin');
  const cardTitle = document.getElementById('cardTitle');
  const cardLore = document.getElementById('cardLore');
  const cardFacts = document.getElementById('cardFacts');
  const cardBest = document.getElementById('cardBest');
  const cardBright = document.getElementById('cardBright');
  const cardDist = document.getElementById('cardDist');
  const cardDso = document.getElementById('cardDso');

  function selectConstellation(idx) {
    if (idx < 0 || idx >= CONSTELLATIONS.length) {
      selectedIdx = -1;
      infoCard.classList.remove('open');
      cam.targetRa = null;
      cam.targetDec = null;
      cam.targetFov = 56;
      return;
    }
    selectedIdx = idx;
    const c = CONSTELLATIONS[idx];
    // Offset slightly right in RA and keep above horizon so the whole constellation frames cleanly left of the card
    cam.targetRa = (c.centerRa + 0.08 + Math.PI * 2) % (Math.PI * 2);
    cam.targetDec = config.showHorizon ? Math.max(0.16, c.centerDec) : c.centerDec;
    cam.targetFov = 28;

    cardAbbr.textContent = c.abbr;
    cardName.textContent = c.name;
    cardLatin.textContent = c.latin;
    cardTitle.textContent = c.title;
    cardLore.textContent = c.lore;
    cardBest.textContent = c.best;
    cardBright.textContent = c.brightest;
    cardDist.textContent = c.dist;
    cardDso.textContent = c.dso;

    cardFacts.innerHTML = '';
    for (const fact of c.facts) {
      const li = document.createElement('li');
      li.textContent = fact;
      cardFacts.appendChild(li);
    }
    drawDetailChart(c);
    infoCard.classList.add('open');
    playStarChime(idx);
  }

  function hideHint() {
    const hint = document.getElementById('hint');
    if (hint) hint.style.opacity = '0';
  }

  // Dragging, hovering, clicking, and zooming
  let dragging = false;
  let dragMoved = false;
  let downX = 0, downY = 0;
  let lastX = 0, lastY = 0;
  let mouseX = -999, mouseY = -999;
  let lastHandledClickAt = 0;

  function distToSegment(px, py, ax, ay, bx, by) {
    const abx = bx - ax, aby = by - ay;
    const len2 = abx * abx + aby * aby;
    if (len2 < 1e-4) return Math.hypot(px - ax, py - ay);
    const t = Math.max(0, Math.min(1, ((px - ax) * abx + (py - ay) * aby) / len2));
    return Math.hypot(px - (ax + t * abx), py - (ay + t * aby));
  }

  function findConstellationAt(px, py) {
    if (px < 0 || py < 0 || px > width || py > height) return -1;
    let bestIdx = -1;
    let bestScore = 130 * (56 / Math.max(24, cam.fov));

    for (let idx = 0; idx < CONSTELLATIONS.length; idx++) {
      const c = CONSTELLATIONS[idx];
      const centerP = projectVec3(c.center);
      const pts = c.vecs.map(s => projectVec3(s.v));

      if (centerP) {
        const dc = Math.hypot(px - centerP.x, py - centerP.y);
        if (dc < bestScore) {
          bestScore = dc;
          bestIdx = idx;
        }
      }
      for (const pt of pts) {
        if (!pt) continue;
        const ds = Math.hypot(px - pt.x, py - pt.y);
        if (ds * 1.15 < bestScore) {
          bestScore = ds * 1.15;
          bestIdx = idx;
        }
      }
      for (const [a, b] of c.lines) {
        const pa = pts[a], pb = pts[b];
        if (!pa || !pb) continue;
        const dl = distToSegment(px, py, pa.x, pa.y, pb.x, pb.y);
        if (dl * 1.4 < bestScore && dl < 52) {
          bestScore = dl * 1.4;
          bestIdx = idx;
        }
      }
    }
    return bestIdx;
  }

  function handleCanvasClick(px, py) {
    const nowMs = performance.now();
    if (nowMs - lastHandledClickAt < 120) return;
    lastHandledClickAt = nowMs;
    mouseX = px;
    mouseY = py;
    const hitIdx = findConstellationAt(px, py);
    if (hitIdx >= 0) {
      selectConstellation(hitIdx);
    } else if (selectedIdx >= 0) {
      selectConstellation(-1);
    }
  }

  canvas.addEventListener('pointerdown', (e) => {
    hideHint();
    ensureAudio();
    mouseX = e.clientX;
    mouseY = e.clientY;
    try { canvas.setPointerCapture(e.pointerId); } catch {}
    dragging = true;
    dragMoved = false;
    downX = lastX = e.clientX;
    downY = lastY = e.clientY;
    canvas.classList.add('dragging');
  });

  window.addEventListener('pointermove', (e) => {
    mouseX = e.clientX;
    mouseY = e.clientY;
    if (!dragging) return;
    const dx = e.clientX - lastX;
    const dy = e.clientY - lastY;
    lastX = e.clientX;
    lastY = e.clientY;
    if (Math.hypot(e.clientX - downX, e.clientY - downY) > 12) {
      dragMoved = true;
      cam.targetRa = null;
      cam.targetDec = null;
      cam.targetFov = null;
    }
    if (dragMoved) {
      const scale = (cam.fov * Math.PI) / (180 * Math.max(400, height));
      cam.ra = (cam.ra - dx * scale * 1.4 + Math.PI * 2) % (Math.PI * 2);
      const minDec = config.showHorizon ? -0.24 : -1.45;
      cam.dec = Math.max(minDec, Math.min(1.45, cam.dec + dy * scale * 1.4));
    }
  });

  const endDrag = (e) => {
    if (!dragging) return;
    dragging = false;
    canvas.classList.remove('dragging');
    if (!dragMoved && e) {
      handleCanvasClick(e.clientX, e.clientY);
    }
  };
  canvas.addEventListener('pointerup', endDrag);
  window.addEventListener('pointerup', endDrag);
  canvas.addEventListener('click', (e) => {
    if (!dragMoved) handleCanvasClick(e.clientX, e.clientY);
  });

  canvas.addEventListener('wheel', (e) => {
    e.preventDefault();
    cam.targetFov = null;
    cam.fov = Math.max(18, Math.min(80, cam.fov + e.deltaY * 0.04));
  }, { passive: false });

  // Occasional shooting stars
  const meteors = [];
  let meteorTimer = 2.8;

  function updateHudCoords() {
    let raHours = (cam.ra / (Math.PI * 2)) * 24;
    if (raHours < 0) raHours += 24;
    const h = Math.floor(raHours);
    const m = Math.floor((raHours - h) * 60);
    const decDeg = Math.round((cam.dec * 180) / Math.PI);
    const sign = decDeg >= 0 ? '+' : '';
    coordVal.textContent = `RA ${String(h).padStart(2, '0')}h ${String(m).padStart(2, '0')}m • DEC ${sign}${decDeg}°`;
  }

  function drawCelestialGrid(t) {
    ctx.save();
    ctx.lineWidth = 1;
    for (let h = 0; h < 24; h += 2) {
      ctx.strokeStyle = t.grid;
      ctx.beginPath();
      let started = false;
      for (let dec = -80; dec <= 80; dec += 8) {
        const p = projectVec3(raDecToVec3(h, dec));
        if (p && p.x > -200 && p.x < width + 200 && p.y > -200 && p.y < height + 200) {
          if (!started) { ctx.moveTo(p.x, p.y); started = true; }
          else ctx.lineTo(p.x, p.y);
        } else {
          started = false;
        }
      }
      ctx.stroke();
    }
    for (let dec = -60; dec <= 60; dec += 30) {
      ctx.strokeStyle = dec === 0 ? t.equator : t.grid;
      ctx.beginPath();
      let started = false;
      for (let h = 0; h <= 24.5; h += 0.5) {
        const p = projectVec3(raDecToVec3(h % 24, dec));
        if (p && p.x > -200 && p.x < width + 200 && p.y > -200 && p.y < height + 200) {
          if (!started) { ctx.moveTo(p.x, p.y); started = true; }
          else ctx.lineTo(p.x, p.y);
        } else {
          started = false;
        }
      }
      ctx.stroke();
    }
    ctx.restore();
  }

  function drawWorldHorizon(t, time) {
    const hFov = (cam.fov * Math.PI / 180) * (width / Math.max(1, height));
    const steps = 64;
    const span = Math.min(Math.PI * 0.92, hFov * 0.78);

    // Sample shore line (alt = -0.055) to know where lake starts
    const shorePts = [];
    for (let i = 0; i <= steps; i++) {
      const az = cam.ra - span + (i / steps) * (span * 2);
      const p = projectAzAlt(az, -0.055);
      if (p) shorePts.push({ x: p.x, y: p.y, az });
    }
    if (shorePts.length < 2) return;

    const minShoreY = Math.min(...shorePts.map(pt => pt.y));

    // Atmospheric horizon airglow band just above the mountain line
    if (minShoreY > -120 && minShoreY < height + 160) {
      const airG = ctx.createLinearGradient(0, minShoreY - 170, 0, minShoreY + 20);
      airG.addColorStop(0, 'rgba(0,0,0,0)');
      airG.addColorStop(0.75, t.airglow);
      airG.addColorStop(1, 'rgba(0,0,0,0)');
      ctx.fillStyle = airG;
      ctx.fillRect(0, minShoreY - 170, width, 190);
    }

    // 3 Layered Mountain Ridges wrapping 360° in azimuth
    const layers = [
      { idx: 0, fill: t.mtnFar },
      { idx: 1, fill: t.mtnMid },
      { idx: 2, fill: t.mtnNear }
    ];
    for (const ly of layers) {
      const pts = [];
      for (let i = 0; i <= steps; i++) {
        const az = cam.ra - span + (i / steps) * (span * 2);
        const el = ridgeElevation(az, ly.idx);
        const p = projectAzAlt(az, el);
        if (p) pts.push(p);
      }
      if (pts.length < 2) continue;
      ctx.fillStyle = ly.fill;
      ctx.beginPath();
      ctx.moveTo(-40, height + 60);
      ctx.lineTo(pts[0].x, pts[0].y);
      for (let i = 1; i < pts.length; i++) ctx.lineTo(pts[i].x, pts[i].y);
      ctx.lineTo(width + 40, height + 60);
      ctx.closePath();
      ctx.fill();
    }

    // Observatory Dome perched on ridge at az = 1.66 rad
    const domePos = projectAzAlt(1.66, ridgeElevation(1.66, 1) + 0.002);
    if (domePos && domePos.x > -60 && domePos.x < width + 60 && domePos.y < height + 40) {
      const sc = 56 / Math.max(20, cam.fov);
      const dw = 22 * sc;
      ctx.fillStyle = t.mtnNear;
      ctx.fillRect(domePos.x - dw * 0.55, domePos.y - dw * 0.35, dw * 1.1, dw * 0.65);
      ctx.beginPath();
      ctx.arc(domePos.x, domePos.y - dw * 0.35, dw * 0.48, Math.PI, 0);
      ctx.fill();
      // Subtle warm observatory slit window glow
      ctx.fillStyle = 'rgba(253, 224, 71, 0.72)';
      ctx.fillRect(domePos.x - dw * 0.06, domePos.y - dw * 0.68, dw * 0.14, dw * 0.25);
    }

    // Reflective Alpine Lake below shoreline
    const lakeTop = Math.min(height, Math.max(0, minShoreY));
    if (lakeTop < height - 2) {
      ctx.save();
      ctx.beginPath();
      ctx.moveTo(-20, height + 20);
      ctx.lineTo(shorePts[0].x, shorePts[0].y);
      for (let i = 1; i < shorePts.length; i++) ctx.lineTo(shorePts[i].x, shorePts[i].y);
      ctx.lineTo(width + 20, height + 20);
      ctx.closePath();
      ctx.clip();

      const waterG = ctx.createLinearGradient(0, lakeTop, 0, height);
      waterG.addColorStop(0, t.waterTop);
      waterG.addColorStop(1, t.waterBot);
      ctx.fillStyle = waterG;
      ctx.fillRect(0, lakeTop, width, height - lakeTop);

      // Subtle mirrored shimmer ripples of the night sky
      ctx.fillStyle = t.airglow;
      for (let ry = lakeTop + 4; ry < height; ry += 7) {
        const tWave = (ry - lakeTop) / Math.max(20, height - lakeTop);
        const rx = width * (0.35 + 0.30 * Math.sin(ry * 0.14 + time * 0.7));
        const rw = 50 + tWave * 140;
        ctx.globalAlpha = 0.22 * (1 - tWave * 0.65);
        ctx.fillRect(rx - rw * 0.5, ry, rw, 1.5);
      }
      ctx.restore();
    }
  }

  let lastTime = performance.now();
  let elapsed = 0;

  function render(now) {
    requestAnimationFrame(render);
    const dt = Math.max(0.001, Math.min((now - lastTime) / 1000, 0.05));
    lastTime = now;
    elapsed += dt;

    if (cam.targetRa !== null && cam.targetDec !== null) {
      let diffRa = cam.targetRa - cam.ra;
      while (diffRa > Math.PI) diffRa -= Math.PI * 2;
      while (diffRa < -Math.PI) diffRa += Math.PI * 2;
      cam.ra = (cam.ra + diffRa * Math.min(1, dt * 4.5) + Math.PI * 2) % (Math.PI * 2);
      cam.dec += (cam.targetDec - cam.dec) * Math.min(1, dt * 4.5);
    } else if (!dragging && selectedIdx < 0) {
      cam.ra = (cam.ra + dt * 0.015 * config.driftSpeed) % (Math.PI * 2);
    }
    if (cam.targetFov !== null) {
      cam.fov += (cam.targetFov - cam.fov) * Math.min(1, dt * 4.2);
      if (Math.abs(cam.targetFov - cam.fov) < 0.05) cam.targetFov = null;
    }

    updateHudCoords();

    const t = config.theme;
    const skyG = ctx.createLinearGradient(0, 0, 0, height);
    skyG.addColorStop(0, t.bgTop);
    skyG.addColorStop(0.58, t.bgMid);
    skyG.addColorStop(1, t.bgHorizon);
    ctx.fillStyle = skyG;
    ctx.fillRect(0, 0, width, height);

    // Milky Way galactic clouds + dark interstellar dust rift
    if (config.showMilkyWay) {
      ctx.save();
      ctx.globalCompositeOperation = 'lighter';
      for (const nd of mwNodes) {
        if (nd.isRift) continue;
        const p = projectVec3(nd.v);
        if (!p) continue;
        const rad = nd.r * (54 / cam.fov);
        if (p.x < -rad || p.x > width + rad || p.y < -rad || p.y > height + rad) continue;
        const g = ctx.createRadialGradient(p.x, p.y, 0, p.x, p.y, rad);
        g.addColorStop(0, nd.warm ? t.nebulaB : t.nebulaA);
        g.addColorStop(1, 'rgba(0,0,0,0)');
        ctx.fillStyle = g;
        ctx.beginPath();
        ctx.arc(p.x, p.y, rad, 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.restore();

      for (const nd of mwNodes) {
        if (!nd.isRift) continue;
        const p = projectVec3(nd.v);
        if (!p) continue;
        const rad = nd.r * 0.65 * (54 / cam.fov);
        if (p.x < -rad || p.x > width + rad || p.y < -rad || p.y > height + rad) continue;
        const g = ctx.createRadialGradient(p.x, p.y, 0, p.x, p.y, rad);
        g.addColorStop(0, t.dustRift);
        g.addColorStop(1, 'rgba(0,0,0,0)');
        ctx.fillStyle = g;
        ctx.beginPath();
        ctx.arc(p.x, p.y, rad, 0, Math.PI * 2);
        ctx.fill();
      }
    }

    if (config.showGrid) drawCelestialGrid(t);

    // Background spectral stars
    const bright = config.brightness * config.intensity;
    for (let i = 0; i < bgStars.length; i++) {
      const st = bgStars[i];
      const p = projectVec3(st.v);
      if (!p || p.x < -4 || p.x > width + 4 || p.y < -4 || p.y > height + 4) continue;
      const tw = 0.78 + 0.22 * Math.sin(elapsed * 2.2 + st.phase);
      ctx.globalAlpha = Math.min(1, st.alpha * tw * bright);
      ctx.fillStyle = st.col;
      ctx.beginPath();
      ctx.arc(p.x, p.y, st.size * (54 / Math.max(32, cam.fov * 0.85)), 0, Math.PI * 2);
      ctx.fill();
    }
    ctx.globalAlpha = 1;

    // Meteors
    if (config.showMilkyWay) {
      meteorTimer -= dt;
      if (meteorTimer <= 0) {
        meteorTimer = 4.0 + Math.random() * 6.0;
        const ang = 0.45 + Math.random() * 0.45;
        meteors.push({
          x: Math.random() * width * 0.7 + width * 0.15,
          y: Math.random() * height * 0.35 + 20,
          vx: Math.cos(ang) * 720,
          vy: Math.sin(ang) * 720,
          life: 1.0
        });
      }
      for (let i = meteors.length - 1; i >= 0; i--) {
        const m = meteors[i];
        m.x += m.vx * dt;
        m.y += m.vy * dt;
        m.life -= dt * 2.4;
        if (m.life <= 0) { meteors.splice(i, 1); continue; }
        ctx.save();
        ctx.globalAlpha = m.life * 0.75;
        const mg = ctx.createLinearGradient(m.x, m.y, m.x - m.vx * 0.08, m.y - m.vy * 0.08);
        mg.addColorStop(0, '#ffffff');
        mg.addColorStop(1, 'rgba(186, 230, 253, 0)');
        ctx.strokeStyle = mg;
        ctx.lineWidth = 1.8;
        ctx.beginPath();
        ctx.moveTo(m.x, m.y);
        ctx.lineTo(m.x - m.vx * 0.08, m.y - m.vy * 0.08);
        ctx.stroke();
        ctx.restore();
      }
    }

    // Project constellations & find nearest hovered constellation
    hoveredIdx = dragging ? -1 : findConstellationAt(mouseX, mouseY);
    const projectedAll = CONSTELLATIONS.map((c) => ({
      c,
      centerP: projectVec3(c.center),
      pts: c.vecs.map(s => projectVec3(s.v))
    }));

    // Draw constellations (with detailed study astrolabe reticle & full labels when clicked!)
    for (let idx = 0; idx < projectedAll.length; idx++) {
      const { c, centerP, pts } = projectedAll[idx];
      const isSelected = idx === selectedIdx;
      const isFocus = idx === hoveredIdx || isSelected;
      if (!config.showAllLines && !isFocus) continue;

      if (isFocus && centerP) {
        const validPts = pts.filter(Boolean);
        if (validPts.length >= 3) {
          ctx.save();
          ctx.fillStyle = t.figureFill;
          ctx.beginPath();
          for (let i = 0; i < c.lines.length; i++) {
            const p0 = pts[c.lines[i][0]];
            const p1 = pts[c.lines[i][1]];
            if (p0 && p1) {
              if (i === 0) ctx.moveTo(p0.x, p0.y);
              ctx.lineTo(p1.x, p1.y);
            }
          }
          ctx.closePath();
          ctx.fill();
          ctx.restore();
        }
      }

      // Detailed astrolabe halo & deep-sky object reticle when selected
      if (isSelected && centerP) {
        let maxRad = 80;
        for (const pt of pts) {
          if (pt) maxRad = Math.max(maxRad, Math.hypot(pt.x - centerP.x, pt.y - centerP.y) + 34);
        }
        ctx.save();
        ctx.strokeStyle = 'rgba(253, 230, 138, 0.28)';
        ctx.lineWidth = 1;
        ctx.setLineDash([4, 6]);
        ctx.beginPath();
        ctx.arc(centerP.x, centerP.y, maxRad, 0, Math.PI * 2);
        ctx.stroke();
        ctx.setLineDash([]);

        const dsoP = projectVec3(c.dsoVec);
        if (dsoP) {
          ctx.strokeStyle = 'rgba(125, 211, 252, 0.72)';
          ctx.beginPath();
          ctx.ellipse(dsoP.x, dsoP.y, 11, 7, -0.35, 0, Math.PI * 2);
          ctx.stroke();
          ctx.fillStyle = 'rgba(125, 211, 252, 0.90)';
          ctx.font = '600 10px Segoe UI, sans-serif';
          ctx.fillText('DSO • ' + c.dso, dsoP.x + 14, dsoP.y + 3);
        }
        ctx.restore();
      }

      ctx.strokeStyle = isFocus ? t.lineActive : t.lineDim;
      ctx.lineWidth = isSelected ? 2.0 : (isFocus ? 1.55 : 0.9);
      ctx.beginPath();
      for (const [a, b] of c.lines) {
        const pa = pts[a];
        const pb = pts[b];
        if (!pa || !pb) continue;
        ctx.moveTo(pa.x, pa.y);
        ctx.lineTo(pb.x, pb.y);
      }
      ctx.stroke();

      for (let sIdx = 0; sIdx < c.vecs.length; sIdx++) {
        const pt = pts[sIdx];
        if (!pt || pt.x < -30 || pt.x > width + 30 || pt.y < -30 || pt.y > height + 30) continue;
        const st = c.vecs[sIdx];
        const magFactor = Math.max(0.55, 2.35 - st.mag * 0.35);
        const radius = magFactor * (isFocus ? 2.5 : 1.7) * (54 / Math.max(22, cam.fov * 0.85));
        const glowSz = radius * (isFocus ? 9.8 : 6.0);

        ctx.save();
        ctx.globalCompositeOperation = 'lighter';
        ctx.globalAlpha = Math.min(1, (isFocus ? 0.96 : 0.72) * bright);
        ctx.drawImage(getGlowSprite(st.col), pt.x - glowSz * 0.5, pt.y - glowSz * 0.5, glowSz, glowSz);

        // Optical 4-point diffraction spikes on brightest stars (mag < 1.1)
        if (st.mag < 1.1) {
          const spLen = radius * (isFocus ? 7.5 : 4.5);
          ctx.strokeStyle = st.col;
          ctx.lineWidth = 1;
          ctx.globalAlpha = Math.min(0.65, 0.42 * bright);
          ctx.beginPath();
          ctx.moveTo(pt.x - spLen, pt.y); ctx.lineTo(pt.x + spLen, pt.y);
          ctx.moveTo(pt.x, pt.y - spLen); ctx.lineTo(pt.x, pt.y + spLen);
          ctx.stroke();
        }
        ctx.restore();

        ctx.fillStyle = '#ffffff';
        ctx.beginPath();
        ctx.arc(pt.x, pt.y, Math.max(1.1, radius * 0.52), 0, Math.PI * 2);
        ctx.fill();

        if ((isSelected && st.label) || (isFocus && st.label && st.mag < 2.2)) {
          ctx.fillStyle = isSelected ? '#fde68a' : 'rgba(226, 232, 240, 0.88)';
          ctx.font = isSelected ? '600 11px Segoe UI, sans-serif' : '600 10px Segoe UI, sans-serif';
          const lbl = isSelected ? `${st.label} (${st.mag.toFixed(1)}m)` : st.label.toUpperCase();
          ctx.fillText(lbl, pt.x + 9, pt.y + 3);
        }
      }

      if (idx === hoveredIdx && !isSelected && centerP) {
        ctx.fillStyle = 'rgba(253, 230, 138, 0.90)';
        ctx.font = '400 14px Georgia, serif';
        ctx.textAlign = 'center';
        ctx.fillText(c.name, centerP.x, centerP.y - 16);
        ctx.textAlign = 'left';
      }
    }

    // Draw realistic alpine mountain horizon + observatory dome + lake on top of stars below horizon
    if (config.showHorizon) {
      drawWorldHorizon(t, elapsed);
    }
  }

  requestAnimationFrame(render);

  // Settings & Controls
  const toggleSettingsBtn = document.getElementById('toggleSettingsBtn');
  const settingsPanel = document.getElementById('settingsPanel');
  const themeBtns = document.querySelectorAll('#themeGrid .theme-btn');
  const speedSlider = document.getElementById('speedSlider');
  const speedValue = document.getElementById('speedValue');
  const brightSlider = document.getElementById('brightSlider');
  const brightValue = document.getElementById('brightValue');
  const toggleHorizonBtn = document.getElementById('toggleHorizonBtn');
  const toggleAllLinesBtn = document.getElementById('toggleAllLinesBtn');
  const toggleGridBtn = document.getElementById('toggleGridBtn');
  const toggleMilkyBtn = document.getElementById('toggleMilkyBtn');
  const toggleSfxBtn = document.getElementById('toggleSfxBtn');
  const cardCloseBtn = document.getElementById('cardCloseBtn');
  const cardPrevBtn = document.getElementById('cardPrevBtn');
  const cardNextBtn = document.getElementById('cardNextBtn');
  const cardZoomBtn = document.getElementById('cardZoomBtn');
  const tourNextBtn = document.getElementById('tourNextBtn');
  const resetViewBtn = document.getElementById('resetViewBtn');

  let panelOpen = false;
  toggleSettingsBtn.addEventListener('click', (e) => {
    e.stopPropagation();
    panelOpen = !panelOpen;
    settingsPanel.classList.toggle('open', panelOpen);
  });
  settingsPanel.addEventListener('pointerdown', (e) => e.stopPropagation());
  infoCard.addEventListener('pointerdown', (e) => e.stopPropagation());

  cardCloseBtn.addEventListener('click', () => selectConstellation(-1));
  cardZoomBtn.addEventListener('click', () => selectConstellation(-1));
  resetViewBtn.addEventListener('click', () => selectConstellation(-1));

  const nextConstellation = (delta) => {
    const cur = selectedIdx < 0 ? 0 : selectedIdx;
    const next = (cur + delta + CONSTELLATIONS.length) % CONSTELLATIONS.length;
    selectConstellation(next);
  };
  cardPrevBtn.addEventListener('click', () => nextConstellation(-1));
  cardNextBtn.addEventListener('click', () => nextConstellation(1));
  tourNextBtn.addEventListener('click', () => {
    hideHint();
    ensureAudio();
    const next = selectedIdx < 0 ? 0 : (selectedIdx + 1) % CONSTELLATIONS.length;
    selectConstellation(next);
  });

  themeBtns.forEach((btn) => {
    btn.addEventListener('click', () => {
      const k = btn.getAttribute('data-theme');
      if (SKY_THEMES[k]) {
        config.theme = SKY_THEMES[k];
        themeBtns.forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
      }
    });
  });

  speedSlider.addEventListener('input', (e) => {
    config.driftSpeed = parseFloat(e.target.value);
    speedValue.textContent = config.driftSpeed.toFixed(1) + 'x';
  });

  brightSlider.addEventListener('input', (e) => {
    config.brightness = parseFloat(e.target.value);
    brightValue.textContent = config.brightness.toFixed(2) + 'x';
  });

  if (toggleHorizonBtn) {
    toggleHorizonBtn.addEventListener('click', () => {
      config.showHorizon = !config.showHorizon;
      toggleHorizonBtn.classList.toggle('on', config.showHorizon);
    });
  }

  toggleAllLinesBtn.addEventListener('click', () => {
    config.showAllLines = !config.showAllLines;
    toggleAllLinesBtn.classList.toggle('on', config.showAllLines);
  });

  toggleGridBtn.addEventListener('click', () => {
    config.showGrid = !config.showGrid;
    toggleGridBtn.classList.toggle('on', config.showGrid);
  });

  toggleMilkyBtn.addEventListener('click', () => {
    config.showMilkyWay = !config.showMilkyWay;
    toggleMilkyBtn.classList.toggle('on', config.showMilkyWay);
  });

  toggleSfxBtn.addEventListener('click', () => {
    config.sfxEnabled = !config.sfxEnabled;
    toggleSfxBtn.classList.toggle('on', config.sfxEnabled);
    if (config.sfxEnabled) ensureAudio();
  });

  window.__pwInteractive = (speed, intensity, cursorReactive) => {
    if (typeof speed === 'number' && !Number.isNaN(speed)) {
      config.driftSpeed = Math.max(0.0, Math.min(2.5, speed));
      speedSlider.value = String(config.driftSpeed);
      speedValue.textContent = config.driftSpeed.toFixed(1) + 'x';
    }
    if (typeof intensity === 'number' && !Number.isNaN(intensity))
      config.intensity = Math.max(0.2, Math.min(2.0, intensity));
    if (typeof cursorReactive === 'boolean')
      config.cursorReactive = cursorReactive;
  };
})();

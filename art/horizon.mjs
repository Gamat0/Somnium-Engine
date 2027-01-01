// O Viajante e a lua. A composição ocupa 2200 × 700, com a trilha em primeiro plano
// e o céu à esquerda reservado ao texto do Hub. A semente fixa mantém o recorte estável.
export function horizon() {
  let seed = 1809
  const random = () => (seed = (Math.imul(1664525, seed) + 1013904223) >>> 0) / 4294967296
  const times = (n, fn) => Array.from({ length: n }, (_, i) => fn(i)).join('')
  const path = (d, c, props = '') => `<path d="${d}" fill="${c}" ${props}/>`
  const disc = (x, y, r, c) => `<circle cx="${x}" cy="${y}" r="${r}" fill="${c}"/>`
  const place = (x, y, s, items) => `<g transform="translate(${x} ${y}) scale(${s})">${items}</g>`
  const gradient = (id, colors, radial = false) => {
    const tag = radial ? 'radialGradient' : 'linearGradient'
    return `<${tag} id="${id}" ${radial ? '' : 'x2="0" y2="1"'}>
      ${colors.map((c, i) => `<stop offset="${i / (colors.length - 1)}" stop-color="${c}"/>`).join('')}
    </${tag}>`
  }
  const glint = (x, y, r, c) => place(x, y, r, path('M0 -13Q1 -1 10 0Q1 1 0 13Q-1 1 -10 0Q-1 -1 0 -13', c))

  function sky() {
    const x = 1645,
      y = 274
    const night = path('M0 0H2200V700H0Z', 'url(#air)') + disc(x, y, 690, 'url(#glow)')
    const stars = times(650, () => {
      const x = random() * 2200,
        y = random() * 320
      return random() < 0.035
        ? glint(x, y, 0.28 + random() * 0.53, '#deffff')
        : disc(x, y, 0.35 + random() * 1.4, '#e8fcffb0')
    })
    const meteor = (x, y, s) =>
      place(
        x,
        y,
        s,
        path('M0 0L213 -76L5 2Z', 'url(#trail)') + disc(0, 0, 27, 'url(#spark)') + glint(0, 0, 0.96, 'white'),
      )
    const moon =
      disc(x, y, 274, 'url(#halo)') +
      disc(x, y, 115, 'url(#moon)') +
      path(
        'M1552 208Q1580 164 1630 161L1606 174L1594 174L1583 190Z M1674 167L1696 184L1724 198L1702 176Z M1746 237L1757 280L1751 305L1748 268L1734 246Z',
        '#ceeef666',
      )
    const cloud = (x, y, s) =>
      place(
        x,
        y,
        s,
        path(
          'M-209 5L-52 -3L-13 -13L6 -11L61 -36L95 -33L112 -43L160 -35L202 -42L298 -36L208 -30L123 -18L96 -18L55 -3Z',
          '#b6ecff27',
        ) + path('M-140 19L14 5L89 4L211 -13L131 1L86 9Z M-164 -3L-25 -15L4 -15L-26 -10Z', '#ebfbff45'),
      )
    const flock = [
      [1487, 288, 0.65],
      [1514, 306, 0.94],
      [1541, 291, 0.8],
      [1562, 313, 0.5],
      [1591, 298, 0.4],
      [1460, 279, 0.47],
    ]
      .map(([x, y, s]) =>
        place(x, y, s, path('M-14 -6Q-5 -6 0 1Q8 -4 16 -3Q5 -1 0 6Q-4 -1 -14 -6', '#20447c')),
      )
      .join('')
    return (
      night +
      stars +
      meteor(1135, 161, 0.98) +
      meteor(1460, 126, 0.57) +
      meteor(1782, 193, 0.36) +
      moon +
      flock +
      cloud(1010, 243, 0.65) +
      cloud(1238, 299, 0.68) +
      cloud(1497, 341, 0.65) +
      cloud(1861, 239, 1.2) +
      cloud(2102, 122, 0.84)
    )
  }

  // A direção da luz muda nas encostas do lado direito da lua.
  function mountain(x, y, s, flip = false) {
    const ridge =
      path(
        'M-318 251L-252 197L-212 181L-157 112L-127 103L-83 45L-68 41L-39 10L-23 13L0 0L28 15L88 83L112 90L137 122L160 125L223 187L265 201L336 251Z',
        'url(#rock)',
      ) +
      path(
        'M0 0L-23 13L-39 11L-68 41L-83 45L-127 103L-157 112L-212 181L-252 197L-318 251L-27 251L-114 222L-57 182L-116 195L-30 128L-46 128L-6 86L-11 58L-2 51L-9 31Z',
        '#1d4176',
      ) +
      path(
        'M-157 112L-127 103L-103 94L-129 131L-91 117L-156 170L-135 135L-202 171Z M-68 41L-39 10L-23 13L-62 52L-104 85Z M-33 102L-9 63L-6 86L-44 124Z',
        '#31639a',
      ) +
      path(
        'M0 0L29 15L88 83L112 90L137 122L104 99L79 98L40 59L44 83L31 72L-4 22Z M143 127L160 125L225 189L191 170L175 170L184 165Z',
        '#b6e8f5',
      ) +
      path(
        'M-4 21L30 73L-1 48L19 99L8 92L48 163L-6 116L-11 79L-21 75L-6 55L-11 39Z M46 81L58 93L55 78L108 126L101 127L146 165L97 144L85 123L53 114Z M87 156L136 190L120 188L168 223L78 179L45 126Z',
        '#71b1da',
      ) +
      path(
        'M0 0L-23 13L-39 10L-66 40L-38 22L-36 29L-18 21L-31 40Z M-61 66L-53 44L-74 57L-122 103L-61 80L-24 43Z',
        '#548fbc',
      )
    return place(x, y, s, flip ? `<g transform="skewX(-8) scale(-.91 1)">${ridge}</g>` : ridge)
  }

  function lake() {
    return (
      path('M0 456H2200V700H0Z', 'url(#lake)') +
      times(310, () => {
        const y = 457 + random() * 210,
          x = 1645 + (random() - 0.5) * (y - 185)
        const l = 3 + random() ** 2 * 74
        return path(
          `M${x - l / 2} ${y}l${l} -1l${-l * 0.32} ${0.8 + random() * 2}Z`,
          random() > 0.5 ? '#e9ffff62' : '#68d6ff7a',
        )
      }) +
      times(90, () => {
        const y = 454 + random() * 216,
          x = 1645 + (random() - 0.5) ** 3 * (y + 210)
        return path(`M${x} ${y}h${4 + random() * 20}l-12 2Z`, '#ecffffb0')
      })
    )
  }

  const fir = (x, y, s, c) =>
    place(
      x,
      y,
      s,
      path(
        'M0 -118L-5 -93L-3 -94L-12 -78L-5 -81L-14 -65L-8 -67L-19 -54L-9 -57L-24 -38L-14 -40L-20 -34L-12 -35L-25 -21L-12 -24L-31 -6L-4 -12L-4 2H3L4 -13L25 -7L18 -16L28 -14L11 -33L24 -29L14 -42L20 -41L10 -57L18 -55L6 -76L11 -73L4 -89L7 -88Z',
        c,
      ),
    )

  function shore(side, layer) {
    const color = ['#346599', '#204678', '#142f56', '#0b1d37'][layer]
    const edge = 1650 + side * (52 + layer * 89)
    const level = 462 + layer * 35
    let d = `M${edge} ${level}`,
      trees = ''
    for (let i = 0; i < 100; i++) {
      const x = edge + side * 9 * i
      const y = level - i * (1 + layer * 0.88 + Math.sin(i / 8) * 0.64) - random() * 5
      d += `L${x} ${y}`
      if (i > 0)
        trees += fir(
          x,
          y + 6,
          (0.12 + random() ** 2 * 0.65) * (0.5 + layer * 0.34) * Math.min(i / 22, 1.7),
          color,
        )
    }
    if (side < 0) d += 'L366 87L204 137L162 106L0 176'
    return (
      path(d + `V${level + 6}Z`, color) +
      trees +
      path(`M${edge} ${level}l${side * 840} 4v64l${-side * 660} -47Z`, '#16285538')
    )
  }

  function traveler() {
    return place(
      1414,
      499,
      1.04,
      path('M-18 -30L-6 -22L-12 -1L-25 0Z M0 -34L13 -26L15 -7L21 -2L1 -1Z', '#091834') +
        path('M-16 -75Q-34 -47 -61 -31Q-28 -30 -26 -15L-3 -9L19 -21L10 -66Z', '#d44934') +
        path('M-11 -71L-27 -44L-46 -33L-28 -34L-26 -21L-1 -14L13 -25L16 -19L21 -22L11 -65Z', '#ff8043') +
        path('M-1 -59L-13 -15L5 -15L19 -25L18 -53L11 -67Z', '#ffc564') +
        path('M18 -66L6 -44L11 -27L19 -32L17 -57L24 -63Z M14 -33L15 -8L20 -4L17 -24Z', '#ffe9a7') +
        path('M-9 -69Q-45 -84 -71 -68Q-91 -57 -136 -78Q-93 -42 -65 -57Q-43 -71 -11 -55Z', '#ff6333') +
        path('M-9 -69Q-42 -87 -74 -68Q-98 -61 -135 -79Q-94 -51 -62 -68Q-41 -78 -9 -63Z', '#ffbd60') +
        path(
          'M-31 -74Q-25 -88 -25 -90Q-19 -110 1 -110Q23 -112 28 -84L30 -73Q27 -54 8 -53Q-18 -52 -31 -74Z',
          '#ff9e42',
        ) +
        path('M-29 -77Q-38 -58 -9 -56L2 -56L-3 -62L-1 -90L-13 -103L-21 -91Z', '#f57b36') +
        path('M-26 -86Q-17 -116 3 -111Q24 -112 30 -80L27 -69Q17 -101 -4 -105Q-21 -102 -26 -86Z', '#ffeda2') +
        path('M5 -56Q32 -62 30 -84Q26 -100 14 -88Q5 -79 5 -56Z', '#18294a') +
        path('M22 -80Q26 -83 24 -72L21 -70Z', '#fffaac') +
        path('M-23 -62Q8 -50 26 -66L21 -55L-5 -46L-24 -56Z', '#bc3333') +
        path('M-22 -63Q10 -54 25 -66L18 -60L-7 -53Z', '#ffe493'),
    )
  }

  function foreground() {
    return (
      path(
        'M0 420L199 343L304 361L357 353L413 377L537 302L572 312L662 300L859 401L1065 425L1160 466L1270 483L1360 491L1431 493L1462 506L1494 513L1471 551L1420 572L1414 607L1341 627L1315 677L1250 700H0Z',
        '#0a142b',
      ) +
      path(
        'M1052 439L1193 463L1290 479L1322 487L1397 494L1433 490L1460 503L1495 513L1439 514L1372 505L1275 510L1233 493L1150 484Z',
        '#244574',
      ) +
      path(
        'M1410 513L1494 513L1471 551L1417 571L1388 573L1447 549L1462 535Z M1350 570L1419 572L1414 608L1341 627L1315 672L1240 696L1271 638L1368 593Z M1269 515L1363 511L1343 530Z',
        '#15294b',
      ) +
      path(
        'M1317 485L1383 491L1431 488L1461 502L1427 496L1371 500Z M1451 503L1496 513L1481 517Z',
        '#63aee2',
      ) +
      times(42, (i) => fir(620 + i * 16, 395 + i * 2.8, 0.43 + Math.pow(random(), 2) * 2.1, '#0a142b')) +
      fir(1000, 479, 3.12, '#09152c') +
      fir(1119, 472, 1.82, '#09152c') +
      fir(2130, 549, 4.55, '#08172c') +
      fir(2045, 560, 2.8, '#08172c') +
      times(120, () => {
        const x = 1020 + random() * 366,
          y = 469 + (x - 1080) * 0.102
        return place(x, y, random() * 0.8 + 0.23, path('M-14 -19L-3 -9L-4 -26L2 -8L13 -18L6 8H0Z', '#0a142b'))
      }) +
      traveler() +
      times(25, () => {
        const x = 1058 + random() * 320,
          y = 355 + random() * 186
        return disc(x, y, 8, 'url(#ember)') + disc(x, y, 0.45 + random() * 1.7, '#ffdc8a')
      })
    )
  }

  return `<svg xmlns="http://www.w3.org/2000/svg" width="2200" height="700">
    <defs>
      ${gradient('air', ['#0e102d', '#22366f', '#3866a8', '#74c0ce', '#c2ecff'])}
      ${gradient('glow', ['#c5efff', '#4c9fe6', '#305dda48', '#2353bf00'], true)}
      ${gradient('halo', ['#e2ffff', '#dbffff2a', '#a9fbff00'], true)}
      ${gradient('spark', ['#46ebffdc', '#57b4ff00'], true)}
      ${gradient('ember', ['#ffcc7452', '#ffbe5700'], true)}
      ${gradient('moon', ['#fffffe', '#e9fdff', '#cff0ff'])}
      ${gradient('rock', ['#3651a2', '#4a8abc', '#366fa5'])}
      ${gradient('lake', ['#78caf4', '#4a8ebc', '#24487d', '#112446'])}
      <linearGradient id="trail"><stop stop-color="#ebffff"/><stop offset="1" stop-color="#82edff00"/></linearGradient>
    </defs>
    ${sky()}
    ${path('M0 418L1175 341L1316 315L1402 349L1466 338L1556 398L1651 344L1683 358L1757 286L1802 296L1898 252L2200 381V520H0Z', '#71b5dc')}
    ${mountain(1283, 269, 0.87)}${mountain(1516, 363, 0.51)}${mountain(1042, 148, 1.37)}
    ${mountain(1744, 314, 0.74, true)}${mountain(1926, 195, 1.33, true)}${mountain(2129, 228, 1.05, true)}
    ${lake()}
    ${times(4, (i) => shore(-1, i) + shore(1, i))}
    ${foreground()}
  </svg>`
}

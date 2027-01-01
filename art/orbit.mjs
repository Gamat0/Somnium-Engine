import { Resvg } from '@resvg/resvg-js'
import { writeFileSync } from 'node:fs'
function generate(name, w, h, body) {
  const image =
    '<svg xmlns="http://www.w3.org/2000/svg" width="' +
    w +
    '" height="' +
    h +
    '" viewBox="0 0 ' +
    w +
    ' ' +
    h +
    '">' +
    body +
    '</svg>'
  writeFileSync('build/art/' + name + '.png', new Resvg(image).render().asPng())
}
let seed = 1147
const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647
const stars = Array.from(
  { length: 1100 },
  () =>
    '<circle cx="' +
    rnd() * 1600 +
    '" cy="' +
    rnd() * 900 +
    '" r="' +
    (0.3 + rnd() ** 3 * 2.3) +
    '" fill="#fff7ee" opacity="' +
    (0.35 + rnd() * 0.65) +
    '"/>',
).join('')
generate(
  'cosmos',
  1600,
  900,
  `<defs>
  <linearGradient id="bg" x1="0" y1="1" x2=".85" y2="0"><stop stop-color="#141829"/><stop offset=".6" stop-color="#212454"/><stop offset="1" stop-color="#5e427e"/></linearGradient>
  <linearGradient id="planet" x1="0" y1="0" x2="1" y2=".86"><stop stop-color="#ffd49c"/><stop offset=".25" stop-color="#d57583"/><stop offset=".7" stop-color="#523070"/><stop offset="1" stop-color="#291c49"/></linearGradient>
  <radialGradient id="haze"><stop stop-color="#ce83d4" stop-opacity=".63"/><stop offset="1" stop-color="#b841c4" stop-opacity="0"/></radialGradient>
  <clipPath id="circle"><circle r="198"/></clipPath>
</defs>
<path fill="url(#bg)" d="M0 0H1600V900H0Z"/>
<g transform="rotate(-27 780 430)"><ellipse cx="870" cy="438" rx="1110" ry="290" fill="url(#haze)"/><ellipse cx="1290" cy="468" rx="1160" ry="90" fill="url(#haze)"/></g>
${stars}
<g transform="translate(1286 400) rotate(-28)">
  <circle r="395" fill="url(#haze)"/>
  <g stroke="#faa89f" fill="none"><ellipse rx="357" ry="59" stroke-width="27"/><ellipse rx="384" ry="66" stroke-width="3"/></g>
  <circle r="198" fill="url(#planet)"/>
  <g clip-path="url(#circle)" opacity=".25" fill="#722d60">
    <path d="M-242 -116Q-46 -31 245 -147V-96Q-56 -22 -254 -90Z"/>
    <path d="M-242 -68Q-46 22 245 -90V-74Q-56 -4 -254 -55Z"/>
    <path d="M-242 83Q-46 140 245 74V101Q-56 170 -254 102Z"/>
  </g>
  <path d="M-357 0C-357 79 357 79 357 0" fill="none" stroke="#ffbc96" stroke-width="27"/>
  <path d="M-384 0C-384 89 384 89 384 0" fill="none" stroke="#fff0b6" stroke-width="3"/>
  <circle cx="234" cy="-176" r="44" fill="url(#planet)"/>
</g>
<path d="M173 729L214 666 314 685 349 770 282 821 197 811Z" fill="#222043"/><path d="M173 729L214 666 314 685 234 748Z" fill="#615282"/>
<path d="M1539 809L1660 723 1671 921 1417 940Z" fill="#251f46"/><path d="M1539 809L1660 723 1660 767 1550 832 1417 940Z" fill="#ab6a84"/>`,
)
generate(
  'ship',
  148,
  160,
  `<path fill="#7447a6" d="M34 85L74 156 114 85Z"/>
<path fill="#9ceeff" d="M45 85L74 140 103 85Z"/>
<path fill="#f9ffff" d="M53 85L74 118 95 85Z"/>
<path fill="#495aac" d="M73 3L105 67 144 98 137 123 95 104 74 101 51 104 11 123 4 98 43 67Z"/>
<path fill="#e8efff" d="M74 2L105 67 145 98 134 111 94 94 74 101 51 94 12 111 3 98 43 67Z"/>
<path fill="#919acb" d="M74 2L105 67 145 98 134 111 94 94 74 101Z"/>
<path fill="#fa7261" d="M74 2L101 94 74 101 47 94Z"/>
<path fill="#37326d" d="M74 40Q93 58 90 84L74 90 58 84Q55 58 74 40Z"/>
<path fill="#7be7ed" d="M74 48Q89 61 86 81L74 85 62 81Q59 61 74 48Z"/>`,
)
generate(
  'drone',
  132,
  112,
  `<path fill="#812750" d="M5 12L35 28 66 18 98 28 128 12 113 75 66 105 19 75Z"/>
<path fill="#ff5d78" d="M4 7L35 23 66 12 98 23 128 7 107 65 66 90 25 65Z"/>
<path fill="#ffa782" d="M4 7L35 23 66 12 99 23 129 6 89 44 43 44Z"/>
<path fill="#341f57" d="M19 22L66 42 113 22 88 61 66 69 44 61Z"/>
<path fill="#ffe785" d="M36 38L60 46 57 57 47 54Z M96 38L72 46 75 57 85 54Z"/>`,
)

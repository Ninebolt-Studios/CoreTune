// The illustrated PC. Drawn on a 1000 x 1000 grid, with light from the top left.
const fan = (x, y, r, blade, hub) => `<circle cx="${x}" cy="${y}" r="${r}" fill="#24222a"/>` +
  [0, 1, 2, 3, 4, 5, 6].map((i) => `<path d="M0 0C${r * .25} ${-r * .3} ${r * .2} ${-r * .8} ${r * .55} ${-r * .72}C${r * .8} ${-r * .45} ${r * .5} ${-r * .05} 0 0Z" transform="translate(${x} ${y}) rotate(${i * 360 / 7})" fill="${blade}"/>`).join("") +
  `<circle cx="${x}" cy="${y}" r="${r * .24}" fill="${hub}"/>`;
const rect = (x, y, w, h, fill, r = 0) => `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${r}" fill="${fill}"/>`;

const gpu = (body, edge, blade, hub) => rect(205, 478, 560, 132, body, 12) + rect(205, 478, 560, 16, edge, 8) +
  [300, 460, 620].map((x) => fan(x, 552, 50, blade, hub)).join("") + rect(690, 520, 56, 10, edge, 5) + rect(690, 540, 56, 10, edge, 5) + rect(690, 560, 34, 10, edge, 5);
const cooler = (metal, line, blade, hub) => rect(286, 196, 176, 214, metal, 8) + Array.from({ length: 13 }, (_, i) => rect(286, 208 + i * 15.5, 176, 5, line)).join("") + fan(374, 303, 74, blade, hub);
const net = (body, edge, chip) => rect(205, 640, 268, 62, body, 8) + rect(205, 640, 268, 10, edge, 5) + rect(300, 662, 46, 28, chip, 4) + rect(366, 662, 28, 28, chip, 4) +
  rect(96, 646, 34, 12, edge, 4) + rect(96, 682, 34, 12, edge, 4) + rect(70, 560, 16, 104, body, 8) + rect(42, 596, 16, 104, body, 8) + rect(74, 646, 30, 12, body, 4) + rect(46, 682, 58, 12, body, 4);
const waves = [26, 48, 70].map((r) => `<path d="M${64 - r * .8} ${556 - r * .62}A${r} ${r} 0 0 1 ${64 + r * .8} ${556 - r * .62}" fill="none" stroke="#d8382e" stroke-width="9" stroke-linecap="round"/>`).join("");

const base = `<ellipse cx="520" cy="962" rx="430" ry="26" fill="#d9a417"/>` +
  rect(180, 926, 90, 34, "#33313a", 8) + rect(770, 926, 90, 34, "#33313a", 8) +
  rect(130, 60, 780, 876, "#fbf7ee", 26) + `<path d="M884 60a26 26 0 0 1 26 26v824a26 26 0 0 1-26 26z" fill="#e2d9c6"/>` + rect(130, 906, 780, 30, "#e2d9c6", 15) +
  rect(166, 98, 706, 800, "#33313a", 12) + `<path d="M166 110a12 12 0 0 1 12-12h682l-60 34H200v766h-22a12 12 0 0 1-12-12z" fill="#29272f"/>` +
  // Mainboard
  rect(200, 132, 440, 596, "#4b4956", 10) + ["M230 440H600V250", "M500 440V620H620", "M240 160H470V190", "M230 740V620"].map((d) => `<path d="${d}" fill="none" stroke="#5e5b6b" stroke-width="5"/>`).join("") +
  rect(218, 196, 40, 170, "#67646f", 6) + rect(300, 146, 150, 32, "#67646f", 6) + rect(270, 180, 208, 246, "#3c3a45", 8) +
  [496, 522, 548, 574].map((x) => rect(x, 186, 18, 230, "#c9c5bd", 4) + rect(x, 186, 18, 26, "#8f8b84", 4)).join("") +
  rect(500, 652, 120, 26, "#67646f", 4) + rect(510, 658, 30, 14, "#24222a", 2) + rect(550, 658, 30, 14, "#24222a", 2) +
  // Front fans, drives and power supply
  [212, 372].map((y) => rect(690, y - 72, 146, 146, "#3c3a45", 12) + fan(763, y, 62, "#67646f", "#8f8b84")).join("") +
  rect(676, 640, 170, 42, "#c9c5bd", 6) + rect(676, 690, 170, 42, "#c9c5bd", 6) + rect(690, 654, 60, 14, "#8f8b84", 3) + rect(690, 704, 60, 14, "#8f8b84", 3) +
  rect(166, 756, 706, 10, "#4b4956") + rect(200, 780, 300, 104, "#67646f", 8) + rect(200, 780, 300, 14, "#8f8b84", 7) + rect(226, 814, 120, 48, "#4b4956", 4) +
  `<path d="M500 820C600 820 580 700 640 640S660 540 700 520" fill="none" stroke="#24222a" stroke-width="16" stroke-linecap="round"/>` +
  gpu("#d3cec4", "#efeae0", "#8f8b84", "#c9c5bd") + cooler("#c9c5bd", "#a8a49c", "#8f8b84", "#c9c5bd") + net("#c9c5bd", "#efeae0", "#67646f");

// Each lit part is its own picture, cut to size, so only its opacity has to change while scrolling.
const lit = {
  gpu: [200, 472, 570, 144, gpu("#d8382e", "#ff7a63", "#ffd9cf", "#fff")],
  net: [-16, 476, 500, 236, waves + net("#d8382e", "#ff7a63", "#7e1711")],
  cpu: [280, 190, 188, 226, cooler("#d8382e", "#a82219", "#ffd9cf", "#fff")],
};

export const pc = `<svg viewBox="0 0 1000 1000" aria-hidden="true">${base}</svg>` +
  Object.entries(lit).map(([name, [x, y, w, h, art]]) =>
    `<i class="lit ${name}" style="left:${x / 10}%;top:${y / 10}%;width:${w / 10}%;height:${h / 10}%"><b><svg viewBox="${x} ${y} ${w} ${h}" aria-hidden="true">${art}</svg></b></i>`).join("");

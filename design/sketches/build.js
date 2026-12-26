// Builds the training-screen sketches as 1440x900 SVG scenes: node design/sketches/build.js
// Render each .html with a headless browser to get the .png beside it.
const fs = require('fs');
const path = require('path');

let random = 7;
const next = () => (random = (random * 16807) % 2147483647) / 2147483647;

const rect = (x, y, w, h, r, fill, extra = '') => `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${r}" fill="${fill}" ${extra}/>`;
const text = (x, y, value, size, fill, extra = '') => `<text x="${x}" y="${y}" font-size="${size}" fill="${fill}" text-anchor="middle" ${extra}>${value}</text>`;
const serif = 'font-family="Georgia"';
const at = (x, y, angle, body) => `<g transform="translate(${x} ${y}) rotate(${angle})">${body}</g>`;

const gradient = (id, stops, attrs = 'x1="0" y1="0" x2="0" y2="1"') =>
	`<linearGradient id="${id}" ${attrs}>${stops.map(([o, c, a = 1]) => `<stop offset="${o}" stop-color="${c}" stop-opacity="${a}"/>`).join('')}</linearGradient>`;
const glow = (id, stops, attrs) =>
	`<radialGradient id="${id}" ${attrs}>${stops.map(([o, c, a = 1]) => `<stop offset="${o}" stop-color="${c}" stop-opacity="${a}"/>`).join('')}</radialGradient>`;

// Speckle keeps only the alpha of the noise, so it shades whatever lies below.
const speckle = (id, frequency, seed, rgb, strength) =>
	`<filter id="${id}" x="0" y="0" width="100%" height="100%"><feTurbulence type="fractalNoise" baseFrequency="${frequency}" numOctaves="3" seed="${seed}"/><feColorMatrix values="0 0 0 0 ${rgb[0]} 0 0 0 0 ${rgb[1]} 0 0 0 0 ${rgb[2]} ${strength} 0 0 0 ${-strength * 0.45}"/><feComposite in2="SourceGraphic" operator="in"/></filter>`;

const shared = [
	speckle('fibreDark', 0.85, 7, [0, 0, 0], 1.1),
	speckle('fibreLight', 0.6, 3, [1, 0.95, 0.8], 0.55),
	speckle('paperGrain', 0.5, 21, [0.35, 0.25, 0.1], 0.5),
	speckle('woodDark', '0.0015 0.05', 11, [0.12, 0.06, 0.01], 1.2),
	speckle('woodLight', '0.002 0.07', 29, [1, 0.85, 0.6], 0.6),
	...[4, 10, 24, 60].map(n => `<filter id="blur${n}" x="-60%" y="-60%" width="220%" height="220%"><feGaussianBlur stdDeviation="${n}"/></filter>`),
	gradient('gold', [[0, '#fff0bd'], [0.45, '#d9b158'], [0.55, '#b98d38'], [1, '#e8c875']]),
	gradient('steel', [[0, '#ffffff'], [0.5, '#aeb6bd'], [1, '#e7ebee']], 'x1="0" y1="0" x2="1" y2="1"'),
	gradient('paper', [[0, '#fffaf0'], [1, '#efe3c6']], 'x1="0" y1="0" x2="1" y2="1"'),
	gradient('blade', [[0, '#f7fafc'], [0.45, '#8f99a2'], [0.55, '#dfe5ea'], [1, '#6d767f']]),
	gradient('handle', [[0, '#c9d0d6'], [0.5, '#4b535b'], [1, '#9aa3ab']], 'x1="0" y1="0" x2="1" y2="1"'),
].join('');

const textured = (shape, fill, ...filters) => shape(fill) + filters.map(f => shape('#000', `filter="url(#${f})"`)).join('');
const panel = (x, y, w, h, r, fill, ...filters) => textured((paint, extra = '') => rect(x, y, w, h, r, paint, extra), fill, ...filters);

const shadow = (w, h, lift, opacity = 0.45) => rect(-w / 2 + lift * 0.4, -h / 2 + lift, w, h, 18, '#000', `opacity="${opacity}" filter="url(#blur${lift > 20 ? 24 : 10})"`);

function cardBack(w, h, back) {
	const x = -w / 2, y = -h / 2;
	return rect(x, y, w, h, 16, '#f3ead2') +
		panel(x + 9, y + 9, w - 18, h - 18, 10, back.base, 'fibreDark') +
		rect(x + 9, y + 9, w - 18, h - 18, 10, `url(#${back.pattern})`) +
		rect(x + 17, y + 17, w - 34, h - 34, 7, 'none', 'stroke="url(#gold)" stroke-width="2"') +
		at(0, 0, 45, rect(-19, -19, 38, 38, 4, back.base, 'stroke="url(#gold)" stroke-width="2.5"')) +
		text(0, 9, '♣', 26, 'url(#gold)');
}

const patterns = [
	['ruby', '#e7b85d'], ['navy', '#9fc3ff'],
].map(([id, color]) => `<pattern id="${id}" width="18" height="18" patternUnits="userSpaceOnUse"><path d="M9 0 18 9 9 18 0 9Z" fill="none" stroke="${color}" stroke-opacity=".28"/><circle cx="9" cy="9" r="1.6" fill="${color}" fill-opacity=".35"/></pattern>`).join('');

const ruby = { base: '#7a1526', pattern: 'ruby' };
const navy = { base: '#17356b', pattern: 'navy' };

function deck(x, y, back, count) {
	let body = shadow(230, 156, 26);
	for (let i = 0; i < 9; i++) body += rect(-115, -78 + (9 - i) * 3, 230, 156, 16, i % 2 ? '#d9cca9' : '#f3ead2');
	return at(x, y, -6, body + cardBack(230, 156, back)) + text(x, y + 142, `${count} в колоде`, 17, 'var(--muted)');
}

// Cards thrown down carelessly; nothing is drawn while the pile is empty.
function discard(x, y, back, count) {
	random = 11;
	let body = '';
	for (let i = 0; i < count; i++) {
		body += at(x + (next() - 0.5) * 80, y + (next() - 0.5) * 56, (next() - 0.5) * 70, shadow(190, 128, 9, 0.35) + cardBack(190, 128, back));
	}
	return body + text(x, y + 142, `Отбой · ${count}`, 17, 'var(--muted)');
}

// Without a word the card is a blank face, used as a texture.
function word(x, y, angle, scale, lift, blank = false) {
	const face = shadow(500, 330, lift, 0.5) +
		rect(-250, -160, 500, 330, 20, '#cdbd95') +
		panel(-250, -165, 500, 330, 20, 'url(#paper)', 'paperGrain') +
		rect(-233, -148, 466, 296, 12, 'none', 'stroke="url(#gold)" stroke-width="5"') +
		rect(-224, -139, 448, 278, 8, 'none', 'stroke="#8d1c30" stroke-width="1.5"') +
		[[-224, -139, '♠'], [224, -139, '♥'], [-224, 139, '♦'], [224, 139, '♣']].map(([cx, cy, suit]) =>
			`<circle cx="${cx}" cy="${cy}" r="17" fill="#8d1c30" stroke="url(#gold)" stroke-width="3"/>` + text(cx, cy + 7, suit, 19, '#ffe9b0')).join('') +
		(blank ? '' : text(0, -80, 'E N G L I S H', 13, '#a4813c') +
		text(0, 26, 'serendipity', 66, '#2b1d10', serif) +
		text(0, 108, 'нажмите или ↑, чтобы перевернуть', 14, '#2b1d1070'));
	return at(x, y, angle, `<g transform="scale(${scale})">${face}</g>`);
}

// Steel scissors lying open on the table, seen from above.
function scissors(x, y, hot) {
	const half = (tilt, side) => at(0, 0, tilt,
		// Tapered blade with a bright ridge along the spine.
		`<path d="M-6 ${-9 * side} L112 ${-3 * side} L126 ${1 * side} L4 ${8 * side} Z" fill="url(#blade)" stroke="#4d545b" stroke-width=".8"/>` +
		`<path d="M2 ${-5 * side} L114 ${-1 * side}" stroke="#fff" stroke-opacity=".8" stroke-width="1.4"/>` +
		// Shank and finger loop.
		`<path d="M4 ${6 * side} C-20 ${12 * side} -30 ${16 * side} -46 ${20 * side}" fill="none" stroke="url(#blade)" stroke-width="11" stroke-linecap="round"/>` +
		`<ellipse cx="-70" cy="${27 * side}" rx="28" ry="19" transform="rotate(${12 * side} -70 ${27 * side})" fill="none" stroke="url(#handle)" stroke-width="10"/>` +
		`<ellipse cx="-70" cy="${24 * side}" rx="28" ry="19" transform="rotate(${12 * side} -70 ${27 * side})" fill="none" stroke="#fff" stroke-opacity=".28" stroke-width="1.5"/>`);
	const body = half(-13, 1) + half(13, -1) +
		'<circle r="8" fill="url(#blade)" stroke="#3f454b"/><path d="M-4 3 4 -3" stroke="#3f454b" stroke-width="2"/>';
	return at(x, y, 0,
		(hot ? '<ellipse rx="160" ry="80" fill="#ff5a4a" opacity=".5" filter="url(#blur24)"/>' : '') +
		`<g transform="translate(7 13) rotate(-9)" opacity=".42" filter="url(#blur4)" style="color:#000">${body.replace(/url\(#(blade|handle)\)/g, '#000').replace(/stroke="#fff"/g, 'stroke="none"')}</g>` +
		`<g transform="rotate(-9)">${body}</g>` +
		text(10, 94, 'Удалить слово · Del', 15, 'var(--ink)', 'font-weight="600"'));
}

// Large round chips: easy to hit with a finger.
function chip(x, y, color, label, key, symbol) {
	const spots = Array.from({ length: 8 }, (_, i) => at(0, 0, i * 45, rect(-8, -52, 16, 14, 2, '#f6eeda'))).join('');
	return at(x, y, 0, `<ellipse cy="12" rx="52" ry="48" fill="#000" opacity=".5" filter="url(#blur10)"/><circle cy="5" r="52" fill="#00000080"/>` +
		`<circle r="52" fill="${color}"/>${spots}<circle r="36" fill="${color}" stroke="url(#gold)" stroke-width="3"/><circle r="52" fill="#fff" filter="url(#fibreDark)" opacity=".5"/>` +
		text(0, 11, symbol, 34, '#fff3d0')) +
		text(x, y + 80, label, 17, 'var(--ink)', 'font-weight="600"') + text(x, y + 99, key, 13, 'var(--muted)');
}

const buttons = [['↶', 'Назад', '←'], ['⇅', 'Перевернуть', '↑'], ['✓', 'Помню', '→']];

const controls = (undo) => buttons
	.map(([symbol, label, key], i) => (i || undo) ? chip(560 + i * 160, 744, ['#3b4252', '#4a2f86', '#146b41'][i], label, key, symbol) : '')
	.join('');

// Evening: stitched dark leather in a thin brass frame.
const leatherButtons = () => buttons.map(([symbol, label, key], i) => at(546 + i * 220, 782, 0,
	'<rect x="-98" y="-30" width="196" height="76" rx="16" fill="#000" opacity=".55" filter="url(#blur10)"/>' +
	rect(-100, -40, 200, 76, 16, 'url(#hide)') + rect(-100, -40, 200, 76, 16, '#000', 'filter="url(#fibreDark)" opacity=".7"') +
	rect(-100, -40, 200, 76, 16, 'none', 'stroke="url(#brass)" stroke-width="2.5"') +
	rect(-92, -32, 184, 60, 10, 'none', 'stroke="#d9ae6a" stroke-opacity=".35" stroke-dasharray="5 4"') +
	text(0, -2, `${symbol}  ${label}`, 19, '#f6ddb0', serif) + text(0, 20, key, 13, '#b59a76'))).join('');

// Day: thick linen paper labels with ink lettering and a coloured edge.
const paperButtons = () => buttons.map(([symbol, label, key], i) => at(546 + i * 220, 782, [-1.4, 0.6, 1.2][i],
	'<rect x="-96" y="-28" width="196" height="76" rx="8" fill="#4a2f10" opacity=".35" filter="url(#blur10)"/>' +
	rect(-100, -37, 200, 76, 8, '#cbbd9c') + panel(-100, -40, 200, 76, 8, 'url(#paper)', 'paperGrain') +
	rect(-100, -40, 9, 76, 4, ['#5b6270', '#3d5f9e', '#3f7d55'][i]) +
	text(4, -2, `${symbol}  ${label}`, 20, '#2f2414', serif) + text(4, 20, key, 13, '#8a7550'))).join('');

function chrome(rail) {
	const icons = ['\uE8EC', '\uE8F1', '\uE8FD', '\uE790'];
	return rect(0, 0, 92, 900, 0, rail) +
		icons.map((glyph, i) => (i ? '' : rect(16, 24, 60, 60, 16, '#00000055', 'stroke="url(#gold)"')) + text(46, 63 + i * 78, glyph, 24, i ? 'var(--muted)' : '#f0cd77', 'font-family="Segoe MDL2 Assets"')).join('') +
		text(46, 864, '\uE77B', 24, 'var(--muted)', 'font-family="Segoe MDL2 Assets"') +
		`<g text-anchor="start">${text(128, 58, 'English · B2 ▾', 28, 'var(--ink)', `${serif} style="text-anchor:start"`)}${text(128, 84, 'Интервальное повторение', 15, 'var(--muted)', 'style="text-anchor:start"')}</g>` +
		[['17', 'повторить', 1216], ['3', 'новых', 1306], ['12', 'сегодня', 1388]].map(([n, label, x]) => text(x, 60, n, 30, 'var(--ink)', serif) + text(x, 82, label, 13, 'var(--muted)')).join('');
}

// ---- Scenes -----------------------------------------------------------------

const clubTable = () => {
	const felt = panel(92, 0, 1348, 900, 0, 'url(#felt)', 'fibreDark', 'fibreLight');
	const lines = `<g fill="none" stroke="#e8c875" stroke-opacity=".30"><path d="M250 150Q766 -20 1282 150" stroke-width="3"/><path d="M262 166Q766 4 1270 166"/><path d="M190 640Q766 800 1342 640" stroke-width="3"/></g>` +
		`<path id="arc" d="M360 636Q766 716 1172 636" fill="none"/><text font-size="19" letter-spacing="9" fill="#e8c875" fill-opacity=".55" font-family="Georgia"><textPath href="#arc" startOffset="50%" text-anchor="middle">VOCABULARY CLUB ♠ КАЖДОЕ СЛОВО НА СЧЁТУ</textPath></text>`;
	// Padded leather edge along the bottom, like a casino table.
	const edge = panel(60, 872, 1420, 80, 30, 'url(#leather)', 'fibreDark', 'fibreLight') + rect(92, 868, 1348, 5, 2, 'url(#gold)') +
		`<path d="M110 887H1420" stroke="#e8c875" stroke-opacity=".35" stroke-width="2" stroke-dasharray="10 8"/>`;
	return felt + lines + edge;
};
const clubDefs = glow('felt', [[0, '#1f8a5b'], [0.6, '#0f6040'], [1, '#063021']], 'cx=".5" cy=".42" r=".7"') +
	gradient('leather', [[0, '#5a1420'], [0.35, '#3c0c15'], [1, '#1b0509']]) +
	gradient('clubRail', [[0, '#1b0b0e'], [1, '#3b1219']], 'x1="0" y1="0" x2="1" y2="0"');

const club = {
	file: 'a1-club', ink: '#fbf1d5', muted: '#c4d6bd', defs: clubDefs,
	body: clubTable() + chrome('url(#clubRail)') + deck(290, 420, ruby, 24) + scissors(470, 180, false) + word(766, 430, -1.2, 1, 34) + controls(false),
};

const drag = {
	file: 'a2-drag', ink: '#fbf1d5', muted: '#c4d6bd', defs: clubDefs,
	body: clubTable() + chrome('url(#clubRail)') + deck(290, 420, ruby, 23) + discard(1196, 420, ruby, 6) +
		// Drop zones appear while a card is held.
		rect(1052, 262, 310, 320, 26, '#ffe29a18', 'stroke="#ffe29a" stroke-width="3" stroke-dasharray="12 10"') +
		text(1207, 244, 'Помню → в отбой', 18, '#ffe29a', 'font-weight="600"') +
		scissors(470, 180, false) + controls(true) + word(962, 436, 9, 0.82, 56) +
		`<circle cx="1052" cy="520" r="30" fill="#fff" opacity=".22"/><circle cx="1052" cy="520" r="13" fill="#fff" opacity=".7"/>`,
};

const evening = {
	file: 'b-evening', ink: '#f7e3bd', muted: '#b59a76',
	defs: gradient('desk', [[0, '#4a2a16'], [1, '#27140a']]) + gradient('brass', [[0, '#f3d58c'], [0.5, '#a67c34'], [1, '#5f431a']], 'x1="0" y1="0" x2="1" y2="1"') +
		gradient('hide', [[0, '#4a2a1a'], [1, '#23120a']]) +
		glow('pool', [[0, '#ffcf85', 0.46], [0.5, '#ffac52', 0.15], [1, '#ffb45a', 0]], 'cx=".5" cy=".5" r=".5"') +
		glow('night', [[0.3, '#02040a', 0], [0.75, '#02040a', 0.72], [1, '#010206', 0.95]], 'gradientUnits="userSpaceOnUse" cx="740" cy="430" r="900"') +
		gradient('eveningRail', [[0, '#0a0706'], [1, '#1c120d']], 'x1="0" y1="0" x2="1" y2="0"'),
	body: panel(92, 0, 1348, 900, 0, 'url(#desk)', 'woodDark', 'woodLight') +
		// The lamp is out of frame: only its dim warm pool on the desk.
				`<ellipse cx="740" cy="460" rx="620" ry="420" fill="url(#pool)"/>` +
		deck(290, 420, navy, 24) + discard(1160, 440, navy, 4) + scissors(470, 180, false) + word(766, 440, 1.0, 1, 30) +
		`<rect x="92" width="1348" height="900" fill="url(#night)"/>` + chrome('url(#eveningRail)') + leatherButtons(),
};

function leaves() {
	random = 23;
	return Array.from({ length: 46 }, () => at(1150 + next() * 330, -40 + next() * 330, next() * 180, `<ellipse rx="${24 + next() * 22}" ry="${9 + next() * 8}"/>`)).join('');
}

function cup() {
	return at(1268, 690, 0, `<ellipse cx="34" cy="26" rx="84" ry="74" fill="#6b4a22" opacity=".35" filter="url(#blur10)"/>` +
		`<circle r="80" fill="#f7f4ec" stroke="#d9d2c2" stroke-width="2"/><circle r="56" fill="#e9e3d4"/><path d="M38 -8h42a22 22 0 0 1 0 30H44" fill="none" stroke="#fbf8f1" stroke-width="15" stroke-linecap="round"/>` +
		`<circle r="48" fill="#fbf8f1"/><circle r="39" fill="url(#coffee)"/><path d="M-22 -12Q-8 -30 18 -24" fill="none" stroke="#fff" stroke-opacity=".35" stroke-width="5" stroke-linecap="round"/>`);
}

const day = {
	file: 'c-day', ink: '#33240f', muted: '#705a3a',
	defs: gradient('oak', [[0, '#eccf9e'], [1, '#c99c62']], 'x1="0" y1="0" x2="1" y2="1"') +
		glow('coffee', [[0, '#8a5326'], [1, '#3c1f0a']], 'cx=".4" cy=".35" r=".7"') +
		gradient('sun', [[0, '#fff6d8', 0.85], [1, '#fff6d8', 0]], 'x1="0" y1="0" x2="1" y2="1"') +
		gradient('dayRail', [[0, '#f4ecdc'], [1, '#e6dac2']], 'x1="0" y1="0" x2="1" y2="0"'),
	body: panel(92, 0, 1348, 900, 0, 'url(#oak)', 'woodDark') + panel(92, 0, 1348, 900, 0, '#ffffff00', 'woodLight') +
		[225, 450, 675].map(y => rect(92, y, 1348, 2, 0, '#5a3a15', 'opacity=".25"')).join('') +
		// Sunlight through a window: two panes of light and the shadow of leaves.
		`<g filter="url(#blur10)"><path d="M92 0H520L1010 900H470Z" fill="url(#sun)"/><path d="M590 0H840L1340 900H1070Z" fill="url(#sun)"/></g>` +
		deck(290, 420, navy, 24) + discard(1180, 430, navy, 4) + scissors(470, 180, false) + word(766, 430, -0.8, 1, 26) + cup() +
		// A pencil lying by the deck.
		at(300, 700, -16, `<rect x="-130" y="6" width="270" height="12" rx="6" fill="#000" opacity=".3" filter="url(#blur4)"/><rect x="-120" y="-9" width="220" height="18" fill="#e8a522"/><rect x="-120" y="-3" width="220" height="6" fill="#f6bd3c"/><rect x="-142" y="-9" width="24" height="18" rx="5" fill="#d9767a"/><path d="M100 -9 136 0 100 9Z" fill="#e7c391"/><path d="M124 -3 136 0 124 3Z" fill="#333"/>`) +
		`<g fill="#54461f" opacity=".22" filter="url(#blur10)">${leaves()}</g>` +
		chrome('url(#dayRail)') + paperButtons(),
};

for (const scene of [club, drag, evening, day]) {
	const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="1440" height="900" viewBox="0 0 1440 900" font-family="Segoe UI" style="--ink:${scene.ink};--muted:${scene.muted};display:block">` +
		`<defs>${shared}${patterns}${scene.defs}</defs>${scene.body}</svg>`;
	fs.writeFileSync(path.join(__dirname, `${scene.file}.html`), `<!doctype html><meta charset="utf-8"><body style="margin:0">${svg.replace(/fill="var\(--(ink|muted)\)"/g, (_, name) => `fill="${scene[name]}"`)}`);
}

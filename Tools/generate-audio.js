// Génère toutes les musiques et tous les effets sonores de MeltOut (synthèse, aucun échantillon externe).
//   node Tools/generate-audio.js            → Assets/Resources/Audio/{Music,Sfx}/*.wav
// Les fichiers peuvent être remplacés un par un par de vrais enregistrements : garder le même nom suffit.
// Musiques : boucle de LOOP secondes + TAIL secondes de résonance ; GameAudio relance la boucle suivante pendant la résonance.
const fs = require('fs'), path = require('path');
const OUT = path.join(__dirname, '..', 'Assets', 'Resources', 'Audio');
const TAU = Math.PI * 2;

let seed = 1;
const rnd = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
const clamp = (v, a, b) => Math.min(b, Math.max(a, v));

function save(dir, name, buf, sr, peak) {
  let m = 0;
  for (const v of buf) m = Math.max(m, Math.abs(v));
  const k = peak / (m || 1), n = buf.length, b = Buffer.alloc(44 + n * 2);
  b.write('RIFF', 0); b.writeUInt32LE(36 + n * 2, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20);
  b.writeUInt16LE(1, 22); b.writeUInt32LE(sr, 24); b.writeUInt32LE(sr * 2, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34);
  b.write('data', 36); b.writeUInt32LE(n * 2, 40);
  for (let i = 0; i < n; i++) b.writeInt16LE(Math.round(clamp(buf[i] * k, -1, 1) * 32767), 44 + i * 2);
  fs.mkdirSync(path.join(OUT, dir), { recursive: true });
  fs.writeFileSync(path.join(OUT, dir, name + '.wav'), b);
}

const WAVE = {
  sin: p => Math.sin(p * TAU),
  tri: p => 1 - 4 * Math.abs(((p + 0.25) % 1) - 0.5),
  sq: p => Math.tanh(4 * Math.sin(p * TAU)),
  saw: p => { let s = 0; for (let h = 1; h <= 6; h++) s += Math.sin(p * TAU * h) / h; return s * 0.6; },
};

class Synth {
  constructor(sec, sr) { this.sr = sr; this.b = new Float32Array(Math.ceil(sec * sr)); }
  // f : fréquence de départ, g : fréquence d'arrivée (glissement), a : attaque, d : durée, hold : part tenue avant le déclin
  tone({ t = 0, d = 0.3, f = 440, g = f, w = 'sin', v = 1, a = 0.004, hold = 0, vib = 0, vibF = 6, fm = 0, fmR = 2 }) {
    const { sr, b } = this, n = Math.floor(d * sr), o = Math.floor(t * sr), fn = WAVE[w];
    let p = 0;
    for (let i = 0; i < n && o + i < b.length; i++) {
      const s = i / sr, k = i / n;
      p += f * Math.pow(g / f, k) * (1 + vib * Math.sin(s * TAU * vibF)) / sr;
      const e = Math.min(1, s / a) * (k < hold ? 1 : Math.exp(-5.5 * (k - hold) / (1 - hold))) * Math.min(1, (n - i) / (0.004 * sr));
      b[o + i] += fn(p + (fm ? fm * Math.exp(-4 * k) * Math.sin(p * TAU * fmR) / TAU : 0)) * e * v;
    }
    return this;
  }
  // bruit filtré ; m : 'bp' bande, 'lp' grave, 'hp' aigu ; f→g : fréquence du filtre
  noise({ t = 0, d = 0.3, f = 1000, g = f, q = 1, m = 'bp', v = 1, a = 0.003, hold = 0, trem = 0, tremF = 20 }) {
    const { sr, b } = this, n = Math.floor(d * sr), o = Math.floor(t * sr);
    let lo = 0, ba = 0;
    for (let i = 0; i < n && o + i < b.length; i++) {
      const k = i / n, fc = 2 * Math.sin(Math.PI * Math.min(0.22, f * Math.pow(g / f, k) / sr));
      const x = rnd() * 2 - 1, hi = x - lo - ba / q;
      ba += fc * hi; lo += fc * ba;
      const s = i / sr, e = Math.min(1, s / a) * (k < hold ? 1 : Math.exp(-5 * (k - hold) / (1 - hold))) * Math.min(1, (n - i) / (0.004 * sr));
      b[o + i] += (m === 'bp' ? ba : m === 'lp' ? lo : hi) * e * v * (1 - trem * (0.5 + 0.5 * Math.sin(s * TAU * tremF)));
    }
    return this;
  }
  bell(t, f, v, d = 2.2) { [[1, 1], [2.01, 0.45], [2.99, 0.25], [4.2, 0.14], [5.4, 0.08]].forEach(([r, a]) => this.tone({ t, f: f * r, d: d / (0.6 + r * 0.4), v: v * a, a: 0.002 })); return this; }
  pluck(t, f, v, d = 1.4) { return this.tone({ t, f, d, v, w: 'tri', a: 0.003 }).tone({ t, f: f * 2, d: d * 0.5, v: v * 0.35 }).tone({ t, f: f * 3.01, d: d * 0.25, v: v * 0.18 }); }
  pad(t, f, v, d) {
    const { sr, b } = this, n = Math.floor(d * sr), o = Math.floor(t * sr);
    for (const det of [0.996, 1, 1.0045]) {
      let p = rnd();
      for (let i = 0; i < n && o + i < b.length; i++) {
        p += f * det / sr;
        const k = i / n, e = Math.pow(Math.sin(Math.PI * Math.min(1, k)), 0.8), br = 0.5 + 0.3 * Math.sin(i / sr * 0.9);
        b[o + i] += (Math.sin(p * TAU) + br * 0.4 * Math.sin(p * TAU * 2) + br * 0.22 * Math.sin(p * TAU * 3)) * e * v * 0.33;
      }
    }
    return this;
  }
  reverb(mix = 0.3, size = 1) {
    const { sr, b } = this, wet = new Float32Array(b.length);
    for (const [ms, fb] of [[43.7, 0.8], [51.1, 0.78], [59.3, 0.76], [67.9, 0.74]]) {
      const L = Math.floor(ms * size * sr / 1000), z = new Float32Array(L);
      let lp = 0, j = 0;
      for (let i = 0; i < b.length; i++) { const y = z[j]; lp += 0.45 * (y - lp); z[j] = b[i] + lp * fb; j = (j + 1) % L; wet[i] += y * 0.25; }
    }
    for (const ms of [7.3, 3.1]) {
      const L = Math.floor(ms * sr / 1000), z = new Float32Array(L);
      let j = 0;
      for (let i = 0; i < b.length; i++) { const y = z[j] - 0.6 * wet[i]; z[j] = wet[i] + 0.6 * y; wet[i] = y; j = (j + 1) % L; }
    }
    for (let i = 0; i < b.length; i++) b[i] = b[i] * (1 - mix * 0.4) + wet[i] * mix;
    return this;
  }
}

// ---------- Effets ----------
const SR = 32000;
function sfx(name, sec, peak, build) { seed = 7 + name.length * 131 + name.charCodeAt(0); const s = new Synth(sec, SR); build(s); save('Sfx', name, s.b, SR, peak); }
const arp = (s, notes, step, v, d, kind = 'bell') => notes.forEach((f, i) => s[kind](i * step, f, v, d));

sfx('menu_deplacer', 0.12, 0.35, s => s.pluck(0, 620, 1, 0.11));
sfx('menu_valider', 0.5, 0.5, s => arp(s, [587, 880], 0.07, 1, 0.4));
sfx('menu_retour', 0.25, 0.4, s => s.pluck(0, 440, 1, 0.12).pluck(0.07, 330, 1, 0.16));
sfx('decompte', 0.35, 0.55, s => s.bell(0, 440, 1, 0.33));
sfx('depart', 1.1, 0.7, s => { arp(s, [440, 659, 880], 0.05, 1, 1); s.noise({ d: 0.7, f: 500, g: 3500, v: 0.5, a: 0.05 }); });

sfx('hache', 0.32, 0.6, s => s.noise({ d: 0.3, f: 350, g: 1400, q: 2.5, v: 2, a: 0.08 }).tone({ d: 0.22, f: 150, g: 70, v: 0.6, a: 0.05 }));
sfx('dague', 0.16, 0.45, s => s.noise({ d: 0.14, f: 2200, g: 5200, q: 3, v: 2, a: 0.02 }));
sfx('tourbillon', 0.6, 0.75, s => s.noise({ d: 0.58, f: 400, g: 1800, q: 2, v: 2, a: 0.05, trem: 0.7, tremF: 12 }).tone({ d: 0.4, f: 200, g: 60, v: 0.8 }));
sfx('bond', 0.35, 0.6, s => s.noise({ d: 0.33, f: 900, g: 3600, q: 2, v: 2, a: 0.05 }).tone({ d: 0.2, f: 260, g: 620, v: 0.3 }));
sfx('poussee', 0.28, 0.65, s => s.tone({ d: 0.22, f: 190, g: 60, v: 1 }).noise({ d: 0.12, f: 700, g: 250, v: 1 }));
sfx('vent', 0.55, 0.55, s => s.noise({ d: 0.53, f: 400, g: 1500, q: 1.6, v: 2, a: 0.12 }));
sfx('boule_feu', 0.5, 0.6, s => s.noise({ d: 0.45, f: 1500, g: 350, q: 1, v: 1.8, a: 0.015 }).tone({ d: 0.25, f: 320, g: 110, v: 0.6 }));
sfx('grosse_boule_feu', 0.8, 0.8, s => s.noise({ d: 0.75, f: 1100, g: 180, q: 0.9, v: 2, a: 0.02 }).tone({ d: 0.5, f: 220, g: 55, v: 1 }));
sfx('explosion', 0.8, 0.8, s => { s.noise({ d: 0.75, f: 2200, g: 120, m: 'lp', v: 1.8 }).tone({ d: 0.45, f: 130, g: 38, v: 1.2 }); for (let i = 0; i < 9; i++) s.noise({ t: 0.12 + rnd() * 0.5, d: 0.03, f: 2500 + rnd() * 2500, q: 3, v: 0.9 }); });
sfx('touche', 0.25, 0.7, s => s.noise({ d: 0.1, f: 1800, g: 500, v: 1.6 }).tone({ d: 0.2, f: 240, g: 80, v: 1, w: 'tri' }));
sfx('bouclier', 0.6, 0.65, s => { [520, 1310, 2140, 3370].forEach((f, i) => s.tone({ d: 0.55 / (1 + i * 0.4), f, v: 0.7 / (1 + i) })); s.noise({ d: 0.06, f: 3000, v: 1.2 }); });
sfx('garde_brisee', 0.6, 0.75, s => { s.noise({ d: 0.35, f: 3000, g: 500, v: 1.6 }); [780, 1170, 1890].forEach(f => s.tone({ d: 0.4, f, g: f * 0.7, v: 0.4 })); });
sfx('contre', 0.6, 0.7, s => s.bell(0, 1245, 1, 0.55).bell(0.05, 1865, 0.7, 0.5).noise({ d: 0.05, f: 4500, v: 1 }));
sfx('charge_prete', 0.45, 0.5, s => s.bell(0, 988, 1, 0.4).bell(0.06, 1319, 0.8, 0.38));
sfx('etourdi', 0.8, 0.5, s => s.tone({ d: 0.75, f: 900, g: 420, vib: 0.06, vibF: 9, v: 1, hold: 0.4 }));
sfx('rage', 1, 0.75, s => s.tone({ d: 0.95, f: 70, g: 150, w: 'saw', v: 1, a: 0.15, hold: 0.4, vib: 0.03, vibF: 24 }).noise({ d: 0.9, f: 300, g: 1200, v: 0.9, a: 0.2, hold: 0.3 }));
sfx('foudre_visee', 0.55, 0.45, s => s.tone({ d: 0.53, f: 260, g: 1500, w: 'saw', v: 0.7, a: 0.1, hold: 0.8, vib: 0.04, vibF: 40 }).noise({ d: 0.53, f: 3000, g: 6000, v: 0.6, a: 0.2, hold: 0.8, trem: 0.9, tremF: 35 }));
sfx('foudre', 0.9, 0.85, s => { s.noise({ d: 0.12, f: 5000, m: 'hp', v: 1.6 }).noise({ d: 0.85, f: 1800, g: 110, m: 'lp', v: 1.6, trem: 0.5, tremF: 31 }).tone({ d: 0.3, f: 1600, g: 90, w: 'saw', v: 0.7 }); });
sfx('marque', 0.6, 0.65, s => s.tone({ d: 0.55, f: 330, g: 165, w: 'tri', v: 1 }).bell(0.04, 494, 0.6, 0.5).noise({ d: 0.1, f: 2600, v: 0.9 }));
sfx('dash', 0.45, 0.65, s => s.noise({ d: 0.42, f: 300, g: 2400, q: 1.5, v: 2, a: 0.03 }).tone({ d: 0.3, f: 110, g: 260, v: 0.5 }));
sfx('preparation', 0.6, 0.4, s => s.tone({ d: 0.58, f: 180, g: 520, w: 'tri', v: 1, a: 0.1, hold: 0.8, vib: 0.03, vibF: 18 }));
sfx('teleport_charge', 1, 0.5, s => { for (let i = 0; i < 8; i++) s.bell(i * 0.1, 392 * Math.pow(2, [0, 3, 7, 10, 12, 15, 19, 22][i] / 12), 0.5, 0.4); });
sfx('teleport', 0.7, 0.6, s => s.tone({ d: 0.5, f: 1400, g: 180, v: 0.7, vib: 0.05, vibF: 22 }).bell(0.12, 1175, 0.7, 0.5).noise({ d: 0.4, f: 4000, g: 700, v: 0.5 }));
sfx('portail', 0.7, 0.55, s => s.tone({ d: 0.6, f: 300, g: 900, v: 0.7, vib: 0.06, vibF: 14, a: 0.05 }).noise({ d: 0.6, f: 600, g: 3000, v: 0.9, a: 0.1 }));
sfx('percute', 0.6, 0.85, s => s.tone({ d: 0.4, f: 120, g: 36, v: 1.4 }).noise({ d: 0.3, f: 900, g: 150, m: 'lp', v: 1.6 }));
sfx('mur_touche', 0.25, 0.5, s => s.noise({ d: 0.2, f: 900, g: 300, v: 1.6 }).tone({ d: 0.12, f: 170, g: 90, v: 0.8 }));
sfx('mur_detruit', 1, 0.8, s => { s.noise({ d: 0.6, f: 900, g: 130, m: 'lp', v: 1.8 }).tone({ d: 0.35, f: 95, g: 40, v: 1 }); for (let i = 0; i < 12; i++) s.noise({ t: 0.08 + rnd() * 0.7, d: 0.06, f: 500 + rnd() * 1800, q: 2.5, v: 0.8 }); });
sfx('scie', 0.5, 0.65, s => s.tone({ d: 0.45, f: 1250, g: 820, w: 'sq', v: 0.35, vib: 0.05, vibF: 45 }).noise({ d: 0.45, f: 4200, g: 2500, q: 2, v: 1.3 }));
sfx('cire', 0.4, 0.5, s => arp(s, [659, 988], 0.06, 1, 0.28, 'pluck'));
sfx('mort', 1.3, 0.75, s => s.noise({ d: 0.9, f: 3200, g: 250, v: 1.3, a: 0.02 }).tone({ d: 0.9, f: 330, g: 82, w: 'tri', v: 0.8 }).tone({ t: 0.1, d: 0.9, f: 311, g: 78, w: 'tri', v: 0.5 }));
sfx('rallume', 0.9, 0.55, s => { s.noise({ d: 0.5, f: 500, g: 2600, v: 1, a: 0.1 }); [392, 523, 784].forEach((f, i) => s.bell(0.12 + i * 0.09, f, 0.7, 0.6)); });
sfx('arbre_feu', 1, 0.6, s => { s.noise({ d: 0.95, f: 400, g: 1100, v: 1, a: 0.15, hold: 0.4 }); for (let i = 0; i < 16; i++) s.noise({ t: rnd() * 0.85, d: 0.02, f: 2000 + rnd() * 3500, q: 4, v: 1.1 }); });
sfx('averse', 2, 0.45, s => s.noise({ d: 1.95, f: 2500, m: 'hp', v: 0.5, a: 0.6, hold: 0.4 }).noise({ d: 1.95, f: 700, v: 0.6, a: 0.7, hold: 0.4 }));
sfx('zone_bientot', 0.3, 0.45, s => s.pluck(0, 523, 1, 0.26));
sfx('zone_ouverte', 2, 0.8, s => { [196, 294, 392, 587].forEach((f, i) => s.bell(i * 0.06, f, 1, 1.9)); s.noise({ d: 1.2, f: 300, g: 2200, v: 0.5, a: 0.3 }); });
sfx('zone_prise', 1.1, 0.7, s => arp(s, [392, 494, 587, 784], 0.08, 1, 0.8));
sfx('zone_perdue', 1, 0.6, s => arp(s, [587, 466, 349], 0.12, 1, 0.7));
sfx('zone_point', 0.2, 0.3, s => s.pluck(0, 880, 1, 0.18));
sfx('manche_gagnee', 2, 0.75, s => { arp(s, [392, 494, 587, 784, 988], 0.11, 1, 1.4); s.pad(0.4, 196, 0.6, 1.5); });
sfx('victoire', 3.6, 0.8, s => { arp(s, [294, 370, 440, 587, 740, 880, 1175], 0.14, 1, 1.8); [294, 370, 440, 587].forEach(f => s.pad(0.8, f, 0.4, 2.7)); s.tone({ t: 0.98, d: 1.2, f: 73, v: 0.9 }); });

// ---------- Musiques (72 à la noire, 12 mesures à 4 temps = 40 s, toutes superposables à la couche « zone ») ----------
const MR = 24000, BEAT = 60 / 72, BAR = BEAT * 4, BARS = 12, LOOP = BAR * BARS, TAIL = 4;
const N = { C: 0, Db: 1, D: 2, Eb: 3, E: 4, F: 5, Gb: 6, G: 7, Ab: 8, A: 9, Bb: 10, B: 11 };
const hz = (note, oct) => 440 * Math.pow(2, (N[note] - 9) / 12 + oct - 4);
const CH = { Dm: ['D', 'F', 'A'], Bb: ['Bb', 'D', 'F'], Gm: ['G', 'Bb', 'D'], A: ['A', 'Db', 'E'], F: ['F', 'A', 'C'], C: ['C', 'E', 'G'], Em: ['E', 'G', 'B'], G: ['G', 'B', 'D'], D: ['D', 'Gb', 'A'], Am: ['A', 'C', 'E'] };

function music(name, peak, sd, build) { seed = sd; const s = new Synth(LOOP + TAIL, MR); build(s); save('Music', name, s.b, MR, peak); }
// nappe + basse sur une grille d'accords
function bed(s, chords, { pad = 0.5, bass = 0.5, oct = 3 }) {
  chords.forEach((c, b) => {
    CH[c].forEach(n => s.pad(b * BAR, hz(n, oct), pad, BAR * 1.45));
    s.tone({ t: b * BAR, d: BAR * 1.1, f: hz(CH[c][0], 2), v: bass, a: 0.08, hold: 0.45 });
  });
}

// Menu : boîte à musique à la lueur des bougies
music('menu', 0.7, 11, s => {
  const ch = ['Dm', 'Bb', 'F', 'C', 'Dm', 'Bb', 'Gm', 'A', 'F', 'C', 'Gm', 'A'];
  bed(s, ch, { pad: 0.42, bass: 0.45 });
  ch.forEach((c, b) => [0, 1, 2, 1, 0, 2, 1, 2].forEach((k, i) => s.pluck(b * BAR + i * BEAT / 2, hz(CH[c][k], i === 4 ? 6 : 5), 0.26 + (i % 4 === 0 ? 0.08 : 0), 1.3)));
  [['A', 5, 0, 2], ['F', 5, 2, 2], ['G', 5, 4, 1.5], ['E', 5, 6, 2], ['D', 5, 8, 3], ['F', 5, 16, 2], ['A', 5, 18, 2], ['Bb', 5, 24, 2], ['A', 5, 28, 3], ['C', 6, 32, 2], ['G', 5, 36, 2], ['Bb', 5, 40, 2], ['Db', 5, 44, 3]]
    .forEach(([n, o, t, d]) => s.bell(t * BEAT, hz(n, o), 0.42, d));
  s.reverb(0.45, 1.2);
});

// Labyrinthe : bourdon grave, cloches rares, pas feutrés
music('labyrinthe', 0.7, 23, s => {
  const ch = ['Dm', 'Dm', 'Bb', 'Bb', 'Gm', 'Gm', 'A', 'A', 'Dm', 'F', 'Gm', 'A'];
  bed(s, ch, { pad: 0.5, bass: 0.75, oct: 3 });
  ch.forEach((c, b) => {
    [0, 3, 4, 6].forEach((i, k) => s.pluck(b * BAR + i * BEAT / 2, hz(CH[c][k % 3], 4), 0.3, 0.9));
    s.tone({ t: b * BAR, d: 0.5, f: 70, g: 42, v: 0.7 });
    s.tone({ t: b * BAR + BEAT * 2.5, d: 0.4, f: 62, g: 40, v: 0.45 });
  });
  [['D', 5, 2], ['Eb', 5, 6], ['D', 5, 10], ['F', 5, 14.5], ['G', 5, 18], ['Bb', 4, 22], ['A', 4, 26], ['Db', 5, 30], ['D', 5, 34], ['C', 5, 37], ['Bb', 4, 42], ['A', 4, 46]]
    .forEach(([n, o, t]) => s.bell(t * BEAT, hz(n, o), 0.4, 3));
  s.reverb(0.55, 1.5);
});

// Forêt : kalimba et nappes claires en mi mineur
music('foret', 0.7, 37, s => {
  const ch = ['Em', 'Em', 'C', 'G', 'Am', 'Em', 'D', 'D', 'C', 'G', 'Am', 'D'];
  bed(s, ch, { pad: 0.42, bass: 0.6, oct: 3 });
  ch.forEach((c, b) => {
    [[0, 0, 4], [1, 2, 4], [3, 1, 5], [4, 0, 5], [6, 2, 4], [7, 1, 4]].forEach(([i, k, o]) => s.pluck(b * BAR + i * BEAT / 2, hz(CH[c][k], o), 0.36, 0.8));
    [1, 3].forEach(i => s.noise({ t: b * BAR + i * BEAT, d: 0.09, f: 5000, q: 1.5, v: 0.12 }));
    s.tone({ t: b * BAR, d: 0.4, f: 85, g: 50, v: 0.5 });
  });
  [['B', 5, 1], ['G', 5, 5], ['E', 5, 8], ['D', 5, 13], ['E', 5, 16], ['G', 5, 21], ['Gb', 5, 25], ['A', 5, 29], ['G', 5, 33], ['D', 5, 37], ['E', 5, 41], ['Gb', 5, 45]]
    .forEach(([n, o, t]) => s.tone({ t: t * BEAT, d: 2, f: hz(n, o), v: 0.24, a: 0.12, hold: 0.3, vib: 0.006, vibF: 5 }));
  s.reverb(0.42, 1.2);
});

// Couche de percussions ajoutée quand la zone est ouverte (sans hauteur précise : compatible avec les deux cartes)
music('zone', 0.75, 51, s => {
  for (let b = 0; b < BARS; b++) {
    const t = b * BAR;
    [0, 1.5, 2, 3.5].forEach((i, k) => s.tone({ t: t + i * BEAT, d: 0.45, f: 95, g: 45, v: k % 2 ? 0.6 : 1 }));
    [1, 3].forEach(i => s.tone({ t: t + i * BEAT, d: 0.3, f: 190, g: 110, v: 0.5, w: 'tri' }).noise({ t: t + i * BEAT, d: 0.1, f: 1500, v: 0.35 }));
    for (let i = 0; i < 16; i++) s.noise({ t: t + i * BEAT / 4, d: 0.05, f: 6000, q: 1.2, v: i % 4 === 2 ? 0.28 : 0.12 });
    if (b % 4 === 3) for (let i = 0; i < 6; i++) s.tone({ t: t + BEAT * 3 + i * BEAT / 6, d: 0.25, f: 130 + i * 18, g: 70, v: 0.4 + i * 0.08, w: 'tri' });
  }
  s.reverb(0.18, 0.8);
});

// Ambiances : fondu d'entrée et de sortie de TAIL secondes, pour se recouvrir sans trou
function ambience(name, peak, sd, build) {
  seed = sd;
  const s = new Synth(LOOP + TAIL, MR);
  build(s);
  for (let i = 0; i < s.b.length; i++) { const t = i / MR; s.b[i] *= Math.sqrt(clamp(t / TAIL, 0, 1)) * Math.sqrt(clamp((LOOP + TAIL - t) / TAIL, 0, 1)); }
  save('Music', name, s.b, MR, peak);
}
const flat = { a: 0.001, hold: 0.999 };
ambience('ambiance_labyrinthe', 0.6, 71, s => {
  s.noise({ d: LOOP + TAIL, f: 110, m: 'lp', q: 1.2, v: 0.9, ...flat });
  for (let i = 0; i < 520; i++) s.noise({ t: rnd() * (LOOP + TAIL - 0.1), d: 0.006 + rnd() * 0.02, f: 1200 + rnd() * 4500, q: 2, v: 0.15 + 0.7 * Math.pow(rnd(), 4) });   // crépitement des torches
  for (let i = 0; i < 7; i++) s.tone({ t: 2 + rnd() * (LOOP - 2), d: 0.18, f: 900 + rnd() * 500, g: 1500, v: 0.22 });   // gouttes
  s.reverb(0.3, 1.4);
});
ambience('ambiance_foret', 0.6, 83, s => {
  for (let i = 0; i < 9; i++) s.noise({ t: i * 5, d: 8.5, f: 300 + rnd() * 250, g: 350 + rnd() * 300, q: 0.9, v: 0.5 + rnd() * 0.4, a: 3, hold: 0.45 });   // vent
  for (let k = 0; k < 3; k++) { const f = 3300 + k * 420; for (let t = k * 0.9; t < LOOP + TAIL - 1; t += 1.6 + rnd() * 2.4) for (let i = 0; i < 4; i++) s.tone({ t: t + i * 0.055, d: 0.045, f, v: 0.07, a: 0.008 }); }   // grillons
  for (const t of [7, 23]) [0, 0.55, 0.95].forEach((o, i) => s.tone({ t: t + o, d: i ? 0.35 : 0.45, f: 392, g: 350, v: 0.16, a: 0.06, hold: 0.4 }));   // chouette
  s.reverb(0.35, 1.5);
});
console.log('Audio généré dans ' + OUT);

// Generates the bundled demo library: original instrumental pieces in Arabic maqamat (oud-like plucked strings,
// darbuka rhythms, a drone), fully synthesized from a fixed seed, so the music is ours and free to broadcast (CC0).
// Usage: node generate.mjs <outDir>   → writes WAV files + manifest.json; encode with ffmpeg (see README).
import { mkdirSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'

const SR = 32000
const out = process.argv[2] ?? 'out'
mkdirSync(out, { recursive: true })

const MAQAMS = {
  hijaz: [0, 100, 400, 500, 700, 800, 1000],
  nahawand: [0, 200, 300, 500, 700, 800, 1100],
  kurd: [0, 100, 300, 500, 700, 800, 1000],
  bayati: [0, 150, 300, 500, 700, 800, 1000],
  rast: [0, 200, 350, 500, 700, 900, 1050],
  ajam: [0, 200, 400, 500, 700, 900, 1100],
}
// 16 steps per bar: D = doum, T = tek, k = ka.
const RHYTHMS = {
  maqsoum: 'D.T...T.D...T...',
  baladi: 'D.D...T.D...T...',
  saidi: 'D.T...D.D...T...',
  malfuf: 'D.....T.....T...',
}
const TRACKS = [
  { file: 'layl-amman.mp3', title: 'ليل عمّان · Amman Nights', maqam: 'hijaz', rhythm: 'maqsoum', bpm: 96, tonic: 146.83, seconds: 165 },
  { file: 'darb-al-batra.mp3', title: 'درب البترا · The Petra Road', maqam: 'kurd', rhythm: 'baladi', bpm: 104, tonic: 138.59, seconds: 150 },
  { file: 'shams-al-aqaba.mp3', title: 'شمس العقبة · Aqaba Sun', maqam: 'ajam', rhythm: 'malfuf', bpm: 118, tonic: 130.81, seconds: 140 },
  { file: 'raml-wadi-rum.mp3', title: 'رمل وادي رم · Wadi Rum Sand', maqam: 'bayati', rhythm: 'saidi', bpm: 92, tonic: 146.83, seconds: 170 },
  { file: 'amidat-jerash.mp3', title: 'أعمدة جرش · Jerash Columns', maqam: 'nahawand', rhythm: 'maqsoum', bpm: 100, tonic: 164.81, seconds: 155 },
  { file: 'saj-al-subh.mp3', title: 'صاج الصبح · Morning Saj', maqam: 'rast', rhythm: 'baladi', bpm: 110, tonic: 130.81, seconds: 145 },
]

function rng(seed) {
  return () => {
    seed |= 0; seed = (seed + 0x6d2b79f5) | 0
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed)
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296
  }
}

// Karplus–Strong plucked string with a fractional-delay allpass for accurate (quarter-tone) tuning.
function pluck(buf, start, freq, dur, amp, rand, decay = 0.996, bright = 0.6) {
  const period = SR / freq
  const n = Math.max(2, Math.floor(period - 0.5))
  const d = period - n - 0.5
  const c = (1 - d) / (1 + d)
  const line = new Float32Array(n)
  let prev = 0
  for (let i = 0; i < n; i++) { prev += bright * (rand() * 2 - 1 - prev); line[i] = prev }
  const len = Math.floor((dur + 0.08) * SR)
  let apIn = 0, apOut = 0
  for (let i = 0; i < len && start + i < buf.length; i++) {
    const idx = i % n
    const y = line[idx]
    const avg = decay * 0.5 * (y + line[(idx + 1) % n])
    const ap = c * avg + apIn - c * apOut
    apIn = avg; apOut = ap; line[idx] = ap
    const release = i > dur * SR ? Math.max(0, 1 - (i - dur * SR) / (0.08 * SR)) : 1
    buf[start + i] += y * amp * release
  }
}

function drum(buf, start, kind, amp, rand) {
  const len = Math.floor((kind === 'D' ? 0.35 : 0.12) * SR)
  let phase = 0, hp = 0, last = 0
  for (let i = 0; i < len && start + i < buf.length; i++) {
    const t = i / SR
    let s
    if (kind === 'D') {
      phase += (2 * Math.PI * (65 + 90 * Math.exp(-t / 0.03))) / SR
      s = Math.sin(phase) * Math.exp(-t / 0.16) + (rand() * 2 - 1) * 0.3 * Math.exp(-t / 0.004)
    } else {
      const noise = rand() * 2 - 1
      hp = 0.85 * (hp + noise - last); last = noise
      phase += (2 * Math.PI * 820) / SR
      s = (hp * 0.7 * Math.exp(-t / 0.02) + Math.sin(phase) * 0.5 * Math.exp(-t / 0.035)) * (kind === 'k' ? 0.5 : 1)
    }
    buf[start + i] += s * amp
  }
}

function reverb(x) {
  const combs = [1557, 1617, 1491, 1422].map((d) => ({ b: new Float32Array(Math.floor((d * SR) / 44100)), i: 0, f: 0 }))
  const aps = [225, 556].map((d) => ({ b: new Float32Array(Math.floor((d * SR) / 44100)), i: 0 }))
  const y = new Float32Array(x.length)
  for (let n = 0; n < x.length; n++) {
    let s = 0
    for (const c of combs) {
      const o = c.b[c.i]; c.f = o * 0.7 + c.f * 0.3; c.b[c.i] = x[n] * 0.015 + c.f * 0.8; c.i = (c.i + 1) % c.b.length; s += o
    }
    for (const a of aps) { const o = a.b[a.i]; const v = s + o * 0.5; a.b[a.i] = v; a.i = (a.i + 1) % a.b.length; s = o - v * 0.5 }
    y[n] = x[n] + s * 0.25
  }
  return y
}

function compose(spec, seed) {
  const rand = rng(seed)
  const scale = MAQAMS[spec.maqam]
  const note = (deg) => {
    const oct = Math.floor(deg / 7), i = ((deg % 7) + 7) % 7
    return spec.tonic * 2 ** (oct + scale[i] / 1200)
  }
  const buf = new Float32Array(spec.seconds * SR)
  const step = 60 / spec.bpm / 4
  const bar = step * 16
  const cells = [[4, 4, 4, 4], [2, 2, 4, 4, 4], [6, 2, 4, 4], [3, 3, 2, 4, 4], [2, 2, 2, 2, 8], [4, 2, 2, 8]]
  const motif = (end) => {
    const notes = []
    let deg = 7 + Math.floor(rand() * 3)
    for (let b = 0; b < 2; b++) {
      const cell = cells[Math.floor(rand() * cells.length)]
      for (const len of cell) {
        const r = rand()
        deg += r < 0.6 ? (rand() < 0.5 ? -1 : 1) : r < 0.85 ? (rand() < 0.5 ? -2 : 2) : r < 0.95 ? 0 : (rand() < 0.5 ? -3 : 3)
        deg = Math.min(12, Math.max(3, deg))
        notes.push({ deg, len })
      }
    }
    notes[notes.length - 1].deg = end
    return notes
  }
  const a = motif(11), a2 = a.map((n, i) => (i === a.length - 1 ? { ...n, deg: 7 } : n)), b = motif(9)
  const form = [a, a2, b, a2]

  // Intro: free taqsim over a drone.
  let t = 0.3
  let deg = 7
  while (t < 9) {
    deg = Math.min(11, Math.max(5, deg + (rand() < 0.5 ? -1 : 1)))
    const dur = 0.2 + rand() * 0.5
    pluck(buf, Math.floor(t * SR), note(deg), dur, 0.45, rand)
    t += dur
  }
  pluck(buf, Math.floor(t * SR), note(7), 1.2, 0.5, rand)
  const start = Math.ceil((t + 1.2) / bar) * bar
  for (let i = 0; i < buf.length; i++) {
    const tt = i / SR
    buf[i] += 0.035 * Math.min(1, tt / 3) * (Math.sin(2 * Math.PI * spec.tonic / 2 * tt) + 0.5 * Math.sin(2 * Math.PI * spec.tonic * 0.75 * tt))
  }

  const pattern = RHYTHMS[spec.rhythm]
  const end = spec.seconds - 4
  let barIndex = 0
  for (let bt = start; bt + bar <= end; bt += bar * 2, barIndex += 2) {
    const m = form[(barIndex / 2) % form.length]
    let s = 0
    for (const n of m) {
      const octave = barIndex % 16 >= 8 && m === b ? 7 : 0
      pluck(buf, Math.floor((bt + s * step) * SR), note(n.deg + octave), n.len * step * 0.95, 0.42 + rand() * 0.08, rand)
      if (n.len >= 6 && rand() < 0.5) pluck(buf, Math.floor((bt + (s + 2) * step) * SR), note(n.deg + octave), step, 0.2, rand)
      s += n.len
    }
    for (let k = 0; k < 2; k++) {
      const fill = (barIndex + k) % 8 === 7
      for (let i = 0; i < 16; i++) {
        const at = Math.floor((bt + k * bar + i * step + (i % 2 ? step * 0.08 : 0)) * SR)
        const c = fill && i >= 8 ? (i % 2 ? 'k' : 'T') : pattern[i]
        if (c === 'D') { drum(buf, at, 'D', 0.55, rand); pluck(buf, at, note(rand() < 0.7 ? 0 : 4) / 2, step * 3, 0.3, rand, 0.995, 0.4) }
        else if (c === 'T') drum(buf, at, 'T', 0.3, rand)
        else if (i % 2 === 0 && rand() < 0.25) drum(buf, at, 'k', 0.18, rand)
      }
    }
  }
  pluck(buf, Math.floor((end + 0.2) * SR), note(0), 3, 0.6, rand)
  drum(buf, Math.floor((end + 0.2) * SR), 'D', 0.6, rand)

  const wet = reverb(buf)
  let peak = 0
  for (let i = 0; i < wet.length; i++) { wet[i] = Math.tanh(wet[i] * 1.2); peak = Math.max(peak, Math.abs(wet[i])) }
  const fadeIn = SR * 0.5, fadeOut = SR * 3
  for (let i = 0; i < wet.length; i++) {
    const g = Math.min(1, i / fadeIn, (wet.length - i) / fadeOut)
    wet[i] = (wet[i] / peak) * 0.89 * g
  }
  return wet
}

function wav(samples) {
  const data = Buffer.alloc(44 + samples.length * 2)
  data.write('RIFF', 0); data.writeUInt32LE(36 + samples.length * 2, 4); data.write('WAVEfmt ', 8)
  data.writeUInt32LE(16, 16); data.writeUInt16LE(1, 20); data.writeUInt16LE(1, 22); data.writeUInt32LE(SR, 24)
  data.writeUInt32LE(SR * 2, 28); data.writeUInt16LE(2, 32); data.writeUInt16LE(16, 34); data.write('data', 36)
  data.writeUInt32LE(samples.length * 2, 40)
  for (let i = 0; i < samples.length; i++) data.writeInt16LE(Math.round(samples[i] * 32767), 44 + i * 2)
  return data
}

const manifest = []
TRACKS.forEach((spec, i) => {
  writeFileSync(join(out, spec.file.replace('.mp3', '.wav')), wav(compose(spec, 1000 + i * 77)))
  manifest.push({
    file: spec.file,
    title: spec.title,
    artist: 'استوديو غماس بلدي · Ghmaas Baladi Studio',
    licenseSource: 'Original composition, synthesized for this project (CC0 1.0)',
    licenseUrl: 'https://creativecommons.org/publicdomain/zero/1.0/',
  })
  console.log(`generated ${spec.file}`)
})
writeFileSync(join(out, 'manifest.json'), JSON.stringify(manifest, null, 2) + '\n')

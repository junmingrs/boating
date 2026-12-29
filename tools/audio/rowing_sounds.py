# Makes every rowing and water sound. python rowing_sounds.py OUTDIR
# Water is built from thousands of tiny ringing air bubbles, which is what makes real water sound wet.
import sys, wave, numpy as np
R = 44100; O = sys.argv[1]; rng = np.random.default_rng(7)
def band(n, lo, hi, tilt=0):
    s = np.fft.rfft(rng.normal(size=n)); f = np.fft.rfftfreq(n, 1 / R); g = 1 / (1 + (lo / np.maximum(f, 1)) ** 4) / (1 + (f / hi) ** 4)
    a = np.fft.irfft(s * np.sqrt(g) * (np.maximum(f, 20) / 1000) ** tilt, n); return a / a.std()
def bubble(f, rise=.1):
    d = .13 * f / 3 + .0072 * f ** 1.5 / 5; n = int(min(6 / d, .25) * R) + 8; t = np.arange(n) / R
    return np.sin(2 * np.pi * f * (t + rise * d * t * t / 2)) * np.exp(-d * t) * np.minimum(t * f / .7, 1)
def bubbles(out, times, freqs, amps, loop=False):
    for t, f, a in zip(times, freqs, amps):
        b = bubble(f, rng.uniform(0, .25)) * a; i = int(t * R)
        if loop: np.add.at(out, (i + np.arange(len(b))) % len(out), b)
        else: m = min(len(b), len(out) - i); out[i:i + m] += b[:m] if m > 0 else 0
    return out
def pitch(n, lo, hi): return np.exp(rng.uniform(np.log(lo), np.log(hi), n))
def slow(n, rate, low=0): # a smooth random swell that repeats without a seam
    k = int(max(2, n / R * rate)); p = rng.uniform(low, 1, k); x = np.arange(n) / n * k; i = x.astype(int); u = x - i; u = u * u * (3 - 2 * u); return p[i % k] * (1 - u) + p[(i + 1) % k] * u
def save(name, a, peak=None, rms=None):
    a = np.asarray(a, float); a = a - a.mean(0); a = a * (10 ** (rms / 20) / a.std() if rms else peak / np.abs(a).max()); a = np.tanh(a * 1.05) if np.abs(a).max() > .95 else a
    w = wave.open(f'{O}/{name}.wav', 'wb'); w.setnchannels(1 if a.ndim == 1 else 2); w.setsampwidth(2); w.setframerate(R); w.writeframes((np.clip(a, -1, 1) * 32700).astype('<i2').tobytes()); w.close()
def fade(a, out=.12): n = int(out * R); a = a.copy(); a[-n:] *= np.linspace(1, 0, n) ** 2; a[:40] *= np.linspace(0, 1, 40); return a

for k in range(6): # the blade bites: a slap, a rush of spray, then a gulp of bubbles
    n = int(1.1 * R); t = np.arange(n) / R; c = rng.uniform(.9, 1.15)
    a = 1.1 * band(n, 180, 900) * np.minimum(t / .006, 1) * np.exp(-t * 17 * c) + .75 * band(n, 1400, 9000) * np.minimum(t / .018, 1) * np.exp(-t * 11 * c) + .22 * band(n, 2500, 12000) * np.minimum(t / .08, 1) * np.exp(-t * 5)
    m = 210; bubbles(a, .01 + rng.exponential(.13, m).clip(0, .9), pitch(m, 350, 3200), rng.uniform(.15, .8, m)); m = 26; bubbles(a, rng.uniform(.15, .85, m), pitch(m, 1800, 6000), rng.uniform(.1, .4, m))
    save(f'Oar{k + 1}', fade(a), peak=.92)
for k in range(4): # the blade drags through the water
    n = int(.75 * R); t = np.arange(n) / R; e = np.sin(np.pi * np.clip(t / .7, 0, 1)) ** 1.3
    a = (band(n, 250, 1300) + .35 * band(n, 1200, 6000)) * e * (.6 + .4 * slow(n, 14)); m = 90; w = rng.beta(2.2, 2, m) * .68; bubbles(a, w, pitch(m, 260, 1500), rng.uniform(.3, 1.1, m)); save(f'Pull{k + 1}', fade(a), peak=.8)
for k in range(5): # drops falling off the lifted blade
    n = int(1.2 * R); a = .10 * band(n, 1500, 8000) * np.exp(-np.arange(n) / R * 14); m = 34; w = np.sort(rng.exponential(.28, m).clip(0, 1.05)); bubbles(a, w, pitch(m, 900, 5200), rng.uniform(.2, 1, m) * np.exp(-w * 1.1)); save(f'Drip{k + 1}', fade(a), peak=.8)
for k in range(4): # the wooden oar knocks and creaks in its rowlock
    n = int(.6 * R); t = np.arange(n) / R; ex = np.zeros(n); x = .05
    while x < .38: ex[int(x * R)] += rng.uniform(.3, 1) * np.sin(np.pi * (x - .05) / .33) ** .7; x += rng.uniform(.007, .012) * (1 + 1.2 * (x - .05))
    ex[0] = 3.2; ex[int(.42 * R)] = 1.8; a = np.zeros(n); q = rng.uniform(.92, 1.1)
    for f, d, g in ((170, 38, .35), (390, 55, 1), (735, 75, .7), (1180, 110, .45), (2150, 190, .3), (3400, 300, .14)): h = np.exp(-d * t) * np.sin(2 * np.pi * f * q * t); a += g * np.fft.irfft(np.fft.rfft(ex, 2 * n) * np.fft.rfft(h, 2 * n), 2 * n)[:n]
    save(f'Rowlock{k + 1}', fade(a), peak=.8)
def loop(sec, rate, lo, hi, amp, hiss, body): # body and hiss of moving water under a stream of bubbles
    n = int(sec * R); a = body * band(n, 160, 900, -.3) * (.7 + .3 * slow(n, .8)) + hiss * band(n, 1500, 9000) * (.55 + .45 * slow(n, 1.3)); m = int(rate * sec); g = slow(n, 1.6, .15); w = rng.uniform(0, sec, m); return bubbles(a, w, pitch(m, lo, hi), amp * rng.exponential(1, m) * g[(w * R).astype(int) % n], True)
save('River', np.stack([loop(20, 260, 380, 4200, .85, .28, .32) for _ in 'LR'], 1), rms=-19)
save('HullWash', loop(10, 420, 300, 2600, .7, .75, .7), rms=-17)
def lap(sec=18): # small waves slapping and gurgling under the planks
    n = int(sec * R); a = .05 * band(n, 200, 1500); x = .3
    while x < sec - .05:
        s = rng.uniform(.35, 1); m = int(rng.uniform(16, 40)); bubbles(a, x + rng.gamma(2, .07, m), pitch(m, 240, 1500), s * rng.uniform(.3, 1.2, m), True); k = int(.5 * R); t = np.arange(k) / R; np.add.at(a, (int(x * R) + np.arange(k)) % n, s * .9 * band(k, 180, 1100) * np.minimum(t / .03, 1) * np.exp(-t * 12)); x += rng.uniform(.55, 1.5)
    return a
save('HullLap', np.stack([lap(), lap()], 1), rms=-20)

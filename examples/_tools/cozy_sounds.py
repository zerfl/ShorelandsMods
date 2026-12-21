"""Builds examples/cozy_sounds (footsteps per ground with variants, game menus, a few server message sounds, snow) and
the sound files of the Lua examples sales_ledger and server_alerts. All synthesised here, in the way sound_pack.py
makes its sounds (same loudness, fades, Ogg Vorbis): `python cozy_sounds.py` builds and measures,
`python cozy_sounds.py measure` only measures. Needs numpy, Pillow (sound_pack.py imports it) and ffmpeg with
libvorbis."""
import sys

import numpy as np

from common import EXAMPLES
from sound_pack import RATE, active_rms, db, decode, env, finish, note, seq, t_of, write_ogg

MOD = EXAMPLES / "cozy_sounds"
SOUNDS = MOD / "sounds"
VARIANTS = 4  # files per footstep folder; the host never plays the same one twice in a row


def rng(name, variant=0):
    """A random source of its own per sound and variant, so a change to one sound leaves the others as they are."""
    return np.random.default_rng([sum(map(ord, name)) * 7919 + len(name), variant])


def shaped(x, lo, hi, slope=2):
    """Band-limits x in the frequency domain with smooth edges at lo and hi (Hz). Padded, so nothing wraps around
    from the start to the end."""
    n = len(x)
    spec = np.fft.rfft(x, 2 * n)
    f = np.fft.rfftfreq(2 * n, 1 / RATE)
    gain = np.ones_like(f)
    if lo:
        gain *= (f / lo) ** slope / (1 + (f / lo) ** slope)
    if hi:
        gain /= 1 + (f / hi) ** slope
    return np.fft.irfft(spec * gain, 2 * n)[:n]


def noise(r, seconds, lo, hi, slope=2):
    x = shaped(r.standard_normal(int(seconds * RATE)), lo, hi, slope)
    return x / np.sqrt(np.mean(x**2))


def burst(r, seconds, lo, hi, attack, decay, slope=2):
    """A puff of band-limited noise: rises over attack, dies away with time constant decay."""
    x = noise(r, seconds, lo, hi, slope)
    return x * env(len(x), attack, 0.01, decay)


def thump(f, seconds, decay, drop=0.25):
    """A low sine whose pitch falls a little: the weight of a foot."""
    t = t_of(seconds)
    freq = f * (1 + drop * np.exp(-t / 0.01))
    return np.sin(2 * np.pi * np.cumsum(freq) / RATE) * env(len(t), 0.002, 0.01, decay)


def modes(freqs, decays, amps, seconds):
    """Damped sines: the ring of a struck board, stone or sheet of ice."""
    t = t_of(seconds)
    x = np.zeros(len(t))
    for f, d, a in zip(freqs, decays, amps):
        x += a * np.sin(2 * np.pi * f * t) * np.exp(-t / d)
    return x * env(len(t), 0.0008, 0.01)


def grains(r, seconds, count, lo, hi, shape_attack, shape_decay):
    """Tiny clicks at random times inside a swelling and fading cloud: crunch, grit, sand."""
    n = int(seconds * RATE)
    clicks = np.zeros(n)
    cloud = env(n, shape_attack, 0.01, shape_decay)
    for _ in range(count):
        i = r.integers(0, n)
        clicks[i] += r.exponential(1.0) * cloud[i] * r.choice([-1, 1])
    x = shaped(clicks, lo, hi)
    return x / max(1e-9, np.abs(x).max())


# ---- footsteps: each a heel and a lighter toe, a little different every variant ----

def step_grass(r):  # soft brushy: blades swishing against each other, a faint weight under it
    heel = burst(r, 0.16, 1400, 6500, r.uniform(0.008, 0.014), r.uniform(0.035, 0.05))
    toe = burst(r, 0.14, 1800, 7000, 0.01, r.uniform(0.03, 0.045)) * r.uniform(0.45, 0.65)
    blades = grains(r, 0.18, 40, 2500, 8000, 0.01, 0.05) * 0.25
    weight = thump(r.uniform(80, 105), 0.08, 0.018) * 0.35
    return shaped(seq([(0.0, heel), (r.uniform(0.03, 0.05), toe), (0.0, blades), (0.0, weight)], 0.22), 0, 7000)


def step_snow(r):  # crunchy: the packed snow giving way in many tiny cracks, then a soft squeak of the last bit
    n_heel = int(r.uniform(180, 260))
    crunch = grains(r, 0.2, n_heel, 700, 4500, r.uniform(0.015, 0.025), r.uniform(0.06, 0.075))
    crunch2 = grains(r, 0.14, n_heel // 2, 900, 5000, 0.01, 0.045) * r.uniform(0.45, 0.6)
    pack = burst(r, 0.14, 250, 1100, 0.012, 0.04, slope=4) * 0.3
    weight = thump(r.uniform(75, 95), 0.08, 0.02) * 0.3
    return shaped(seq([(0.0, crunch), (0.0, pack), (0.0, weight), (r.uniform(0.08, 0.1), crunch2)], 0.28), 0, 7000)


def step_wood(r):  # hollow knock: a board ringing over the space under it, heel then toe
    f0 = r.uniform(165, 215)

    def knock(f, level):
        body = modes([f, f * 2.27, f * 3.93, f * 5.6], [0.07, 0.045, 0.025, 0.015], [1.0, 0.55, 0.3, 0.15], 0.2)
        hollow = thump(f * 0.55, 0.12, 0.05, drop=0.1) * 0.6
        click = burst(r, 0.02, 1200, 4500, 0.0005, 0.003) * 0.25
        return seq([(0.0, body), (0.0, hollow), (0.0, click)], 0.2) * level

    x = seq([(0.0, knock(f0, 1.0)), (r.uniform(0.035, 0.05), knock(f0 * r.uniform(1.06, 1.14), 0.45))], 0.26)
    return shaped(x, 60, 5000)


def step_sand(r):  # a soft "shff": grains sliding under the sole, hardly any weight
    slide = burst(r, 0.2, 450, 3500, r.uniform(0.02, 0.03), r.uniform(0.05, 0.07), slope=3)
    grit = grains(r, 0.2, 160, 2000, 6000, 0.02, 0.06) * 0.2
    weight = thump(r.uniform(70, 90), 0.08, 0.02) * 0.25
    return shaped(seq([(0.0, slide), (0.0, grit), (0.0, weight)], 0.22), 0, 5000)


def step_stone(r):  # a firm tap on a path stone, a little grit under it
    def tap(level, pitch):
        click = burst(r, 0.02, 2000, 8000, 0.0004, 0.002) * 0.5
        ring = modes([900 * pitch, 1730 * pitch, 2650 * pitch], [0.014, 0.009, 0.006], [1.0, 0.5, 0.3], 0.06) * 0.5
        weight = thump(120 * pitch, 0.06, 0.014) * 0.7
        return seq([(0.0, click), (0.0, ring), (0.0, weight)], 0.06) * level

    grit = burst(r, 0.08, 2500, 7000, 0.003, 0.02) * 0.12
    pitch = r.uniform(0.9, 1.12)
    x = seq([(0.0, tap(1.0, pitch)), (0.0, grit), (r.uniform(0.03, 0.045), tap(0.5, pitch * 1.08))], 0.14)
    return shaped(x, 70, 7000)


def step_dirt(r):  # a dull thud on packed earth with a few crumbs
    thud = burst(r, 0.12, 90, 1000, 0.003, r.uniform(0.025, 0.035), slope=4)
    weight = thump(r.uniform(80, 100), 0.1, 0.025) * 0.6
    crumbs = grains(r, 0.1, 25, 800, 2500, 0.01, 0.03) * 0.15
    return seq([(0.0, thud), (0.0, weight), (0.01, crumbs)], 0.16)


def step_ice(r):  # glassy: a hard tap on a clear sheet that rings for a moment
    f0 = r.uniform(1700, 2300)
    ring = modes([f0, f0 * 1.59, f0 * 2.41, f0 * 3.17], [0.05, 0.035, 0.025, 0.015], [1.0, 0.45, 0.25, 0.12], 0.2)
    click = burst(r, 0.02, 3000, 9000, 0.0003, 0.0015) * 0.3
    weight = thump(r.uniform(90, 110), 0.07, 0.015) * 0.5
    toe = modes([f0 * 1.12, f0 * 1.78], [0.035, 0.02], [1.0, 0.4], 0.12) * 0.35
    return shaped(seq([(0.0, ring * 0.55), (0.0, click), (0.0, weight), (r.uniform(0.04, 0.06), toe)], 0.22), 60, 9000)


def step(r):  # any other ground (tilled soil, indoor floors, ...): a soft, neutral pat
    pat = burst(r, 0.1, 150, 2500, 0.003, r.uniform(0.022, 0.03), slope=4)
    weight = thump(r.uniform(85, 105), 0.08, 0.02) * 0.5
    toe = burst(r, 0.08, 200, 2800, 0.003, 0.02, slope=4) * 0.4
    return seq([(0.0, pat), (0.0, weight), (r.uniform(0.035, 0.05), toe)], 0.15)


STEPS = {"step_grass": step_grass, "step_snow": step_snow, "step_wood": step_wood, "step_sand": step_sand,
         "step_stone": step_stone, "step_dirt": step_dirt, "step_ice": step_ice, "step": step}


# ---- game menus ----

def marimba(f, seconds=0.25, decay=0.07):
    """A soft wooden bar: the fundamental and its fourth partial, which dies away fast."""
    t = t_of(seconds)
    x = np.sin(2 * np.pi * f * t) + 0.3 * np.sin(2 * np.pi * f * 3.93 * t) * np.exp(-t / (decay * 0.25))
    return x * env(len(t), 0.002, 0.02, decay)


def menu_open():  # two wooden notes going up
    return seq([(0.0, marimba(note("G5"))), (0.055, marimba(note("C6")))], 0.3)


def menu_close():  # the same, going down and a little duller
    return shaped(seq([(0.0, marimba(note("C6"))), (0.055, marimba(note("G5")))], 0.3), 0, 3000)


def rustle(r, seconds, puffs):
    """Cloth moving: short noise puffs at random strengths, close together."""
    parts = []
    for i in range(puffs):
        start = i * seconds / (puffs + 1) + r.uniform(0, 0.015)
        parts.append((start, burst(r, 0.07, 1500, 7000, 0.006, 0.018) * r.uniform(0.4, 1.0)))
    return seq(parts, seconds)


def menu_open_inventory():  # the bag's flap and a rustle inside
    r = rng("menu_open_inventory")
    return seq([(0.0, rustle(r, 0.22, 5)), (0.17, marimba(note("E6"), 0.18, 0.05) * 0.35)], 0.36)


def menu_close_inventory():  # a short rustle and the bag set down
    r = rng("menu_close_inventory")
    return seq([(0.0, rustle(r, 0.14, 3)), (0.1, thump(110, 0.1, 0.03) * 0.6)], 0.24)


def small_bell(f, seconds, decay):
    """A little handbell: strong inharmonic partials, a long soft ring."""
    t = t_of(seconds)
    x = np.zeros(len(t))
    for ratio, amp, d in [(1.0, 1.0, decay), (2.76, 0.4, decay * 0.5), (5.4, 0.2, decay * 0.25), (8.9, 0.08, decay * 0.12)]:
        x += amp * np.sin(2 * np.pi * f * ratio * t) * np.exp(-t / d)
    return x * env(len(t), 0.001, 0.05)


def menu_open_shop():  # the shop's door bell, one soft ring
    return seq([(0.0, small_bell(1320, 0.7, 0.22)), (0.09, small_bell(1320 * 1.26, 0.6, 0.18) * 0.5)], 0.75)


MENUS = {"menu_open": menu_open, "menu_close": menu_close, "menu_open_inventory": menu_open_inventory,
         "menu_close_inventory": menu_close_inventory, "menu_open_shop": menu_open_shop}


# ---- server messages ----

def coin(f, seconds=0.3, decay=0.08):
    """A small coin: a bright tone with a quick metallic partial."""
    t = t_of(seconds)
    x = np.sin(2 * np.pi * f * t) + 0.35 * np.sin(2 * np.pi * f * 2.42 * t) * np.exp(-t / (decay * 0.3))
    return x * env(len(t), 0.001, 0.03, decay)


def msg_inventory_full():  # a gentle "no room": two soft low notes going down
    return shaped(seq([(0.0, marimba(note("E5"), 0.22, 0.06)), (0.09, marimba(note("C5"), 0.3, 0.08))], 0.42), 0, 2500)


def msg_market_sold():  # a koi sold: three coins and a sparkle
    parts = [(0.0, coin(note("G6"))), (0.06, coin(note("B6"))), (0.12, coin(note("D7"), 0.45, 0.14))]
    parts.append((0.2, small_bell(note("G7"), 0.4, 0.12) * 0.15))
    return seq(parts, 0.62)


def msg_market_sold_while_away():  # the same news at login: calmer, two coins
    return seq([(0.0, coin(note("D6"), 0.35, 0.1)), (0.1, coin(note("G6"), 0.5, 0.15))], 0.62)


def doorbell():
    """Ding-dong: two bell tones a major third apart, each ringing on."""
    return seq([(0.0, small_bell(note("E5"), 1.0, 0.35)), (0.42, small_bell(note("C5"), 1.2, 0.45))], 1.6)


MESSAGES = {"msg_inventory_full": msg_inventory_full, "msg_market_sold": msg_market_sold,
            "msg_market_sold_while_away": msg_market_sold_while_away, "msg_island_visitor_arrived": doorbell}


# ---- snow: a soft wind and the odd ice crystal ----

def wind_bed(n, r):
    """Low, soft wind, periodic over n samples (a seamless loop)."""
    spec = np.fft.rfft(r.standard_normal(n))
    f = np.fft.rfftfreq(n, 1 / RATE)
    shape = 1 / np.maximum(f, 30)  # brown-ish: mostly low
    shape *= (f / 120) ** 2 / (1 + (f / 120) ** 2)  # no rumble
    shape /= 1 + (f / 1400) ** 3  # no hiss
    x = np.fft.irfft(spec * shape, n)
    air = np.fft.irfft(np.fft.rfft(r.standard_normal(n)) * (f / 3000) ** 2 / (1 + (f / 3000) ** 2) / (1 + (f / 8000) ** 4), n)
    x = x / np.sqrt(np.mean(x**2)) + 0.12 * air / np.sqrt(np.mean(air**2))
    return x


def crystals(n, r, per_second, wrap):
    """Faint high tinks at random times (wrapped around the end for a loop)."""
    out = np.zeros(n)
    for _ in range(int(per_second * n / RATE)):
        f = r.uniform(3500, 6500)
        tink = modes([f, f * 1.5], [0.04, 0.02], [1.0, 0.3], 0.12) * r.uniform(0.1, 0.3)
        idx = r.integers(0, n) + np.arange(len(tink))
        idx = idx % n if wrap else idx
        ok = idx < n
        np.add.at(out, idx[ok], tink[ok])
    return out


def snow_loop():
    n = int(10.0 * RATE)
    r = rng("snow_loop")
    t = np.arange(n) / RATE
    # Gusts that swell and settle, periodic over the loop so the seam cannot be heard.
    gust = 1 + 0.35 * np.sin(2 * np.pi * t / 10.0) + 0.15 * np.sin(2 * np.pi * 3 * t / 10.0 + 1.0)
    return wind_bed(n, r) * gust + crystals(n, r, 1.2, wrap=True) * 3


def snow_start():  # the wind rising and a little falling sparkle
    n = int(2.2 * RATE)
    r = rng("snow_start")
    bed = wind_bed(n, r) * np.linspace(0, 1, n) ** 1.5
    sparkle = seq([(i * 0.12, small_bell(note(nn), 0.5, 0.12) * 0.12) for i, nn in enumerate(["E7", "B6", "G6", "E6"])], 1.0)
    return seq([(0.0, bed * env(n, 0.05, 0.3)), (0.6, sparkle)], 2.2)


def snow_stop():  # the wind settling, the sparkle going up and away
    n = int(2.2 * RATE)
    r = rng("snow_stop")
    bed = wind_bed(n, r) * np.linspace(1, 0, n) ** 1.5
    sparkle = seq([(i * 0.12, small_bell(note(nn), 0.5, 0.12) * 0.12) for i, nn in enumerate(["E6", "G6", "B6", "E7"])], 1.0)
    return seq([(0.0, bed * env(n, 0.05, 0.3)), (0.3, sparkle)], 2.2)


# ---- files of the Lua examples (played with SoundPlay) ----

def sales_coin():  # sales_ledger: a coin dropping into a purse
    parts = [(0.0, coin(note("E6"), 0.25, 0.06)), (0.05, coin(note("A6"), 0.25, 0.06) * 0.8),
             (0.1, coin(note("C#7"), 0.4, 0.11) * 0.9), (0.02, thump(180, 0.08, 0.02) * 0.3)]
    return seq(parts, 0.5)


def announce():  # server_alerts: a calm three-note chime that asks for a moment of attention
    parts = [(i * 0.22, small_bell(note(nn), 1.0, 0.3) * amp) for i, (nn, amp) in enumerate([("G5", 1.0), ("C6", 0.9), ("E6", 0.8)])]
    return seq(parts, 1.5)


LUA_FILES = {
    EXAMPLES / "sales_ledger" / "files" / "coin.ogg": sales_coin,
    EXAMPLES / "server_alerts" / "files" / "announce.ogg": announce,
    EXAMPLES / "server_alerts" / "files" / "doorbell.ogg": doorbell,
}

SOUNDS_XML = """<Sounds>
  <!-- volume 0..1 (1 = as loud as the file), cooldown: seconds before the same sound plays again.
       A folder (sounds/step_grass/) is one sound: its line covers every file in it. -->
  <Sound name="step_grass" volume="0.35" />
  <Sound name="step_snow" volume="0.4" />
  <Sound name="step_wood" volume="0.4" />
  <Sound name="step_sand" volume="0.35" />
  <Sound name="step_stone" volume="0.35" />
  <Sound name="step_dirt" volume="0.4" />
  <Sound name="step_ice" volume="0.3" />
  <Sound name="step" volume="0.35" />
  <Sound name="menu_open" volume="0.5" />
  <Sound name="menu_close" volume="0.45" />
  <Sound name="menu_open_inventory" volume="0.5" />
  <Sound name="menu_close_inventory" volume="0.45" />
  <Sound name="menu_open_shop" volume="0.45" />
  <Sound name="msg_inventory_full" volume="0.6" cooldown="2" />
  <Sound name="msg_market_sold" volume="0.7" cooldown="0.5" />
  <Sound name="msg_market_sold_while_away" volume="0.6" cooldown="1" />
  <Sound name="msg_island_visitor_arrived" volume="0.6" cooldown="2" />
  <Sound name="snow_start" volume="0.5" cooldown="5" />
  <Sound name="snow_stop" volume="0.5" cooldown="5" />
  <Sound name="snow_loop" volume="0.45" />
</Sounds>
"""


def build():
    for name, fn in STEPS.items():
        for v in range(1, VARIANTS + 1):
            write_ogg(finish(fn(rng(name, v))), SOUNDS / name / f"{v}.ogg")
    for name, fn in {**MENUS, **MESSAGES, "snow_start": snow_start, "snow_stop": snow_stop}.items():
        write_ogg(finish(fn()), SOUNDS / f"{name}.ogg")
    write_ogg(finish(snow_loop(), loop=True), SOUNDS / "snow_loop.ogg")
    (SOUNDS / "sounds.xml").write_text(SOUNDS_XML)
    for path, fn in LUA_FILES.items():
        write_ogg(finish(fn()), path)


def measure():
    files = sorted(SOUNDS.rglob("*.ogg")) + sorted(LUA_FILES)
    print(f"{'file':44} {'s':>5} {'peak dB':>8} {'audible RMS':>11} {'centroid Hz':>11} {'KB':>5}")
    total = 0
    for path in files:
        x = decode(path)
        spec = np.abs(np.fft.rfft(x * np.hanning(len(x))))
        f = np.fft.rfftfreq(len(x), 1 / RATE)
        size = path.stat().st_size
        total += size if path.is_relative_to(MOD) else 0
        line = (f"{str(path.relative_to(EXAMPLES)):44} {len(x) / RATE:5.2f} {db(np.abs(x).max()):8.1f} "
                f"{db(active_rms(x)):11.1f} {(spec * f).sum() / spec.sum():11.0f} {size / 1024:5.1f}")
        if path.stem == "snow_loop":
            line += f"  loop seam step {abs(x[-1] - x[0]) / np.median(np.abs(np.diff(x))):.2f}x the median step"
        print(line)
    print(f"cozy_sounds: {total / 1024:.0f} KB of sound")


if __name__ == "__main__":
    if sys.argv[1:] != ["measure"]:
        build()
    measure()

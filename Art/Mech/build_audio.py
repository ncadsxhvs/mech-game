"""Makes the game's combat sounds from nothing but arithmetic, so there is no recording to license.

Run it with any Python 3, from the project folder:

    python3 Art/Mech/build_audio.py

It writes one mono 16 bit WAV per sound into Assets/Mech/Audio. Every sound is a mix of filtered noise
and a few tones, each with its own loudness curve. The same seed gives the same files every time.
"""

import math
import os
import random
import struct
import wave

RATE = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(os.path.dirname(os.path.dirname(HERE)), "Assets", "Mech", "Audio")


def silence(seconds):
    return [0.0] * int(seconds * RATE)


def noise(seconds, rng):
    return [rng.uniform(-1.0, 1.0) for _ in range(int(seconds * RATE))]


def lowpass(samples, cutoff):
    """One pole low pass. cutoff is in hertz, or a function of time in seconds for a moving filter."""
    out, y = [], 0.0
    for i, x in enumerate(samples):
        f = cutoff(i / RATE) if callable(cutoff) else cutoff
        a = 1.0 - math.exp(-2.0 * math.pi * f / RATE)
        y += a * (x - y)
        out.append(y)
    return out


def highpass(samples, cutoff):
    low = lowpass(samples, cutoff)
    return [x - l for x, l in zip(samples, low)]


def tone(seconds, freq, shape="sine"):
    """A tone. freq is in hertz, or a function of time in seconds for a pitch that moves."""
    out, phase = [], 0.0
    for i in range(int(seconds * RATE)):
        f = freq(i / RATE) if callable(freq) else freq
        phase += f / RATE
        p = phase % 1.0
        if shape == "sine":
            out.append(math.sin(2.0 * math.pi * p))
        elif shape == "square":
            out.append(1.0 if p < 0.5 else -1.0)
        else:  # saw
            out.append(2.0 * p - 1.0)
    return out


def shaped(samples, curve):
    """Multiplies by a loudness curve, a function of time in seconds."""
    return [x * curve(i / RATE) for i, x in enumerate(samples)]


def decay(rate, attack=0.002):
    """Quick rise, then an exponential fall."""
    return lambda t: min(1.0, t / attack) * math.exp(-rate * t)


def hump(seconds, peak=0.5, power=1.0):
    """Rises to a peak part of the way through and falls back to nothing."""
    def curve(t):
        x = t / seconds
        if x >= 1.0:
            return 0.0
        v = x / peak if x < peak else (1.0 - x) / (1.0 - peak)
        return max(0.0, v) ** power
    return curve


def mix(*layers):
    """Adds (samples, gain) layers, each starting at time zero."""
    length = max(len(s) for s, _ in layers)
    out = [0.0] * length
    for samples, gain in layers:
        for i, x in enumerate(samples):
            out[i] += x * gain
    return out


def delayed(samples, seconds):
    return silence(seconds) + samples


def finish(samples, peak=0.9, fade=0.01):
    """Scales to a peak level and fades the last few milliseconds so the sound never ends on a click."""
    top = max(1e-9, max(abs(x) for x in samples))
    n, tail = len(samples), int(fade * RATE)
    return [x / top * peak * min(1.0, (n - i) / tail) for i, x in enumerate(samples)]


def save(name, samples):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + ".wav")
    with wave.open(path, "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(RATE)
        f.writeframes(b"".join(struct.pack("<h", int(max(-1.0, min(1.0, x)) * 32767)) for x in samples))
    print(f"AUDIO {name}.wav {len(samples) / RATE:.2f}s")


def build():
    rng = random.Random(20261219)

    # Rifle: a short crack with a low thump under it.
    save("Shot_Rifle", finish(mix(
        (shaped(highpass(noise(0.16, rng), 900), decay(45)), 1.0),
        (shaped(tone(0.16, lambda t: 190 - 500 * t), decay(30)), 0.9),
        (shaped(lowpass(noise(0.16, rng), 2500), decay(22)), 0.5))))

    # Sniper: a hard crack, then a long roll of thunder falling in pitch.
    save("Shot_Sniper", finish(mix(
        (shaped(highpass(noise(0.7, rng), 1500), decay(60)), 1.0),
        (shaped(tone(0.7, lambda t: 120 * math.exp(-3 * t) + 45), decay(7)), 1.0),
        (shaped(lowpass(noise(0.7, rng), lambda t: 3000 * math.exp(-6 * t) + 200), decay(6)), 0.9))))

    # Bazooka: a thump out of the tube and the rocket motor catching.
    save("Shot_Bazooka", finish(mix(
        (shaped(tone(0.8, lambda t: 90 * math.exp(-5 * t) + 38), decay(8)), 1.0),
        (shaped(lowpass(noise(0.8, rng), lambda t: 500 + 2600 * min(1.0, t / 0.35)), hump(0.8, 0.3)), 0.8),
        (shaped(highpass(noise(0.1, rng), 2000), decay(50)), 0.4))))

    # Jammer: an electric zap sliding down, with a buzz in it.
    zap = tone(0.36, lambda t: 1700 * math.exp(-7 * t) + 180, "saw")
    buzz = tone(0.36, 63, "square")
    save("Shot_Jammer", finish(mix(
        (shaped([z * (0.6 + 0.4 * b) for z, b in zip(zap, buzz)], decay(8)), 1.0),
        (shaped(highpass(noise(0.36, rng), 3000), decay(14)), 0.25))))

    # Beam sword swings: a rush of air with the hum of the blade passing. Two takes, one a little higher.
    for name, pitch in (("Swing_1", 1.0), ("Swing_2", 1.18)):
        air = lowpass(highpass(noise(0.32, rng), 500 * pitch),
                      lambda t: (700 + 3800 * math.sin(math.pi * min(1.0, t / 0.32))) * pitch)
        hum = tone(0.32, lambda t: (95 + 130 * math.sin(math.pi * min(1.0, t / 0.32))) * pitch, "saw")
        save(name, finish(mix((shaped(air, hump(0.32, 0.45, 1.5)), 1.0),
                              (shaped(lowpass(hum, 900), hump(0.32, 0.45)), 0.55))))

    # A blade landing: a crunch and a short metallic ring.
    ring = [a * b for a, b in zip(tone(0.3, 740), tone(0.3, 1130))]
    save("Hit_Blade", finish(mix(
        (shaped(lowpass(noise(0.3, rng), 4200), decay(34)), 1.0),
        (shaped(ring, decay(16)), 0.5),
        (shaped(tone(0.3, lambda t: 150 - 250 * t), decay(26)), 0.8))))

    # A shot landing on armour: a tick with a ping.
    save("Hit_Shot", finish(mix(
        (shaped(highpass(noise(0.12, rng), 1800), decay(70)), 1.0),
        (shaped(tone(0.12, 1480), decay(38)), 0.35),
        (shaped(tone(0.12, lambda t: 240 - 900 * t), decay(50)), 0.6))))

    # Explosions: a blast that rolls off into a rumble. The big one is lower and longer.
    for name, seconds, low in (("Explosion_Small", 0.9, 60), ("Explosion_Big", 1.5, 42)):
        save(name, finish(mix(
            (shaped(lowpass(noise(seconds, rng), lambda t: 5000 * math.exp(-7 * t / seconds * 1.5) + 180),
                    decay(4.5 / seconds, 0.004)), 1.0),
            (shaped(tone(seconds, lambda t: low * (1.0 + math.exp(-9 * t))), decay(4.0 / seconds, 0.004)), 0.9),
            (shaped(highpass(noise(0.08, rng), 2500), decay(60)), 0.5))))

    # A mech destroyed: the big blast, a groan of metal falling in pitch, and debris crackling after it.
    groan = tone(1.9, lambda t: 210 * math.exp(-1.6 * t) + 40, "saw")
    crackle = [x if rng.random() < 0.02 else 0.0 for x in noise(1.9, rng)]
    save("Destroyed", finish(mix(
        (shaped(lowpass(noise(1.9, rng), lambda t: 4500 * math.exp(-4 * t) + 150), decay(2.6, 0.004)), 1.0),
        (shaped(tone(1.9, lambda t: 40 * (1.0 + math.exp(-7 * t))), decay(2.4, 0.004)), 1.0),
        (shaped(lowpass(groan, 700), hump(1.9, 0.2)), 0.35),
        (shaped(lowpass(crackle, 5000), hump(1.9, 0.35)), 0.6)), fade=0.05))

    # Thrusters lighting for a boost dash: a burst of flame that settles.
    save("Boost", finish(mix(
        (shaped(lowpass(highpass(noise(0.55, rng), 250), lambda t: 900 + 3600 * math.exp(-7 * t)),
                lambda t: min(1.0, t / 0.015) * (0.35 + 0.65 * math.exp(-6 * t)) * min(1.0, (0.55 - t) / 0.18)), 1.0),
        (shaped(tone(0.55, lambda t: 70 + 60 * math.exp(-8 * t), "saw"), decay(5)), 0.3))))

    # Lock complete: two quick rising beeps.
    beep = lambda f: shaped(tone(0.07, f, "square"), hump(0.07, 0.1, 0.5))
    save("Lock", finish(mix((lowpass(beep(1320), 5000), 1.0), (delayed(lowpass(beep(1760), 5000), 0.09), 1.0)), peak=0.6))

    # Reload: the magazine out, the magazine in.
    click = lambda f: mix((shaped(highpass(noise(0.06, rng), f), decay(90)), 1.0),
                          (shaped(tone(0.06, f / 6), decay(70)), 0.6))
    save("Reload", finish(mix((click(2200), 0.8), (delayed(click(1500), 0.22), 1.0)), peak=0.7))

    # Special move: power gathering, then let go.
    save("Special", finish(mix(
        (shaped(tone(0.9, lambda t: 160 * math.exp(2.6 * min(t, 0.6)), "saw"), hump(0.9, 0.66, 2.0)), 0.6),
        (shaped(tone(0.9, lambda t: 240 * math.exp(2.6 * min(t, 0.6))), hump(0.9, 0.66, 2.0)), 0.6),
        (delayed(shaped(lowpass(noise(0.3, rng), 5000), decay(12)), 0.6), 0.9)), fade=0.03))

    # Using an item: a soft double chime going up.
    chime = lambda f: shaped(mix((tone(0.22, f), 1.0), (tone(0.22, f * 2), 0.3)), decay(14, 0.004))
    save("Item", finish(mix((chime(660), 1.0), (delayed(chime(990), 0.08), 1.0)), peak=0.6))

    # Knocked down: a heavy body hitting the road.
    save("Knockdown", finish(mix(
        (shaped(tone(0.45, lambda t: 80 * math.exp(-6 * t) + 36), decay(9, 0.003)), 1.0),
        (shaped(lowpass(noise(0.45, rng), 900), decay(14)), 0.8),
        (delayed(shaped(lowpass(noise(0.2, rng), 2500), decay(30)), 0.16), 0.35))))

    # Flashbang: a bang and the ringing in the ears it leaves.
    save("Flashbang", finish(mix(
        (shaped(highpass(noise(1.1, rng), 700), decay(26)), 1.0),
        (shaped(tone(1.1, lambda t: 110 - 60 * min(1.0, t * 4)), decay(14)), 0.8),
        (shaped(mix((tone(1.1, 3150), 1.0), (tone(1.1, 3190), 0.7)), lambda t: min(1.0, t / 0.03) * math.exp(-3 * t)), 0.22)),
        fade=0.05))

    # Menus: a click for a button.
    save("Ui_Click", finish(mix(
        (shaped(tone(0.06, 880, "square"), decay(60)), 0.5),
        (shaped(highpass(noise(0.06, rng), 3000), decay(110)), 0.5)), peak=0.45))

    # The characters' own guns. They draw from a generator of their own, so the sounds above stay the same.
    rng = random.Random(20261224)

    # Shotgun: a wide, dull blast with a heavy boom under it and the pump racking after.
    rack = mix((shaped(highpass(noise(0.05, rng), 2500), decay(90)), 0.6),
               (delayed(shaped(highpass(noise(0.05, rng), 1800), decay(90)), 0.07), 0.5))
    save("Shot_Shotgun", finish(mix(
        (shaped(lowpass(noise(0.45, rng), lambda t: 4500 * math.exp(-9 * t) + 300), decay(11)), 1.0),
        (shaped(tone(0.45, lambda t: 75 * math.exp(-4 * t) + 40), decay(10)), 1.0),
        (delayed(rack, 0.34), 0.5))))

    # Missile salvo: four quick whooshes, each a little later and higher than the one before.
    whoosh = lambda pitch: shaped(lowpass(highpass(noise(0.4, rng), 400 * pitch),
                                          lambda t: (900 + 3500 * min(1.0, t / 0.12)) * pitch), hump(0.4, 0.2, 1.2))
    save("Shot_Missiles", finish(mix(*[(delayed(whoosh(1.0 + 0.08 * i), 0.07 * i), 0.8) for i in range(4)])))

    # Heal gun: a soft rising chirp with a shimmer, quiet enough to hear many a second.
    save("Shot_Heal", finish(mix(
        (shaped(tone(0.14, lambda t: 820 + 2400 * t), decay(22, 0.004)), 1.0),
        (shaped(tone(0.14, lambda t: 1640 + 4800 * t), decay(30, 0.004)), 0.3),
        (shaped(highpass(noise(0.14, rng), 5000), decay(40)), 0.15)), peak=0.5))

    # Shield projector: a low thrum that rises into a bright ping, like a bell struck under glass.
    save("Shot_Shield", finish(mix(
        (shaped(tone(0.35, lambda t: 180 + 500 * min(1.0, t / 0.08)), decay(10, 0.004)), 0.8),
        (shaped(mix((tone(0.35, 1480), 1.0), (tone(0.35, 2230), 0.5)), decay(12, 0.01)), 0.5),
        (shaped(highpass(noise(0.35, rng), 4000), decay(35)), 0.12)), peak=0.55))

    # Arcane staff: a bright zip that falls away, with a glassy sparkle on top.
    save("Shot_Arcane", finish(mix(
        (shaped(tone(0.2, lambda t: 1500 - 3000 * t), decay(18, 0.003)), 0.8),
        (shaped(tone(0.2, lambda t: 3200 - 4000 * t), decay(26, 0.003)), 0.3),
        (shaped(highpass(noise(0.2, rng), 6000), decay(30)), 0.15)), peak=0.5))

    # Hex staff: a low, throaty pulse with a growl of noise under it.
    save("Shot_Hex", finish(mix(
        (shaped(tone(0.45, lambda t: 140 - 60 * t, "saw"), decay(7, 0.01)), 0.6),
        (shaped(tone(0.45, lambda t: 280 - 120 * t), decay(9, 0.01)), 0.5),
        (shaped(lowpass(noise(0.45, rng), 900), decay(8, 0.01)), 0.5)), peak=0.6))

    # Summon: a rising sweep with two voices a fifth apart, swelling and then ringing off.
    save("Summon", finish(mix(
        (shaped(tone(0.9, lambda t: 220 + 440 * min(1.0, t / 0.5)), hump(0.9, 0.45, 1.0)), 0.7),
        (shaped(tone(0.9, lambda t: 330 + 660 * min(1.0, t / 0.5)), hump(0.9, 0.5, 1.2)), 0.4),
        (shaped(highpass(noise(0.9, rng), 5000), hump(0.9, 0.55, 2.0)), 0.12)), peak=0.6))

    # Evolve: a deep boom under a chord that climbs an octave, with a bright shimmer at the top.
    climb = lambda base: (lambda t: base * (1.0 + min(1.0, t / 0.8)))
    save("Evolve", finish(mix(
        (shaped(lowpass(noise(1.4, rng), 160), decay(3, 0.01)), 0.9),
        (shaped(tone(1.4, 55), decay(2.5, 0.01)), 0.6),
        (shaped(tone(1.4, climb(220)), hump(1.4, 0.6, 1.0)), 0.45),
        (shaped(tone(1.4, climb(277)), hump(1.4, 0.6, 1.0)), 0.35),
        (shaped(tone(1.4, climb(330)), hump(1.4, 0.6, 1.0)), 0.35),
        (shaped(highpass(noise(1.4, rng), 6000), hump(1.4, 0.7, 2.0)), 0.12)), peak=0.75))

    # Heal beam: a soft two-note hum with a shimmer that swells six times a second. It is played in a loop,
    # so every part repeats a whole number of times in its one second and the ends meet without a click.
    hum = mix((tone(1.0, 220), 1.0), (tone(1.0, 330), 0.6),
              (shaped(tone(1.0, 1320), lambda t: 0.5 + 0.5 * math.sin(2 * math.pi * 6 * t)), 0.25))
    top = max(abs(x) for x in hum)
    save("Beam_Heal", [x / top * 0.4 for x in hum])

    # The fortune slips. Their own random numbers, so adding them changes none of the sounds above.
    frng = random.Random(8)

    # Sticks rattling in a bamboo cylinder: short hollow clacks, faster and louder as the shaking builds.
    def clack(freq):
        return mix((shaped(tone(0.05, freq), decay(90, 0.0005)), 0.7),
                   (shaped(highpass(lowpass(noise(0.05, frng), 5000), 900), decay(140, 0.0005)), 0.6))
    rattle, t = [0.0] * int(1.5 * RATE), 0.0
    while t < 1.42:
        gap = 0.11 - 0.07 * (t / 1.42) + frng.uniform(-0.012, 0.012)
        hit = clack(frng.uniform(700, 1150))
        loud = 0.45 + 0.55 * (t / 1.42)
        start = int(t * RATE)
        for i, x in enumerate(hit):
            if start + i < len(rattle):
                rattle[start + i] += x * loud
        t += max(0.025, gap)
    save("Fortune_Rattle", finish(rattle, peak=0.7))

    # One stick leaping out: a sharp clack and a rising whoosh.
    save("Fortune_Stick", finish(mix(
        (clack(980), 1.0),
        (shaped(highpass(noise(0.45, frng), 1800), hump(0.45, 0.35, 1.5)), 0.45),
        (shaped(tone(0.45, lambda t: 500 + 900 * t), hump(0.45, 0.3, 2.0)), 0.08)), peak=0.65))

    # Upper slip: a bright temple bell, two partials ringing a long time over a soft shimmer.
    save("Fortune_Upper", finish(mix(
        (shaped(tone(2.2, 880), decay(1.8, 0.004)), 0.6),
        (shaped(tone(2.2, 1318.5), decay(2.4, 0.004)), 0.35),
        (shaped(tone(2.2, 2349), decay(4.0, 0.004)), 0.18),
        (shaped(tone(2.2, 440), decay(1.4, 0.01)), 0.25),
        (shaped(highpass(noise(2.2, frng), 7000), hump(2.2, 0.15, 2.0)), 0.06)), peak=0.6, fade=0.08))

    # Lower slip: a low, dull gong with a slow beat in it, falling away.
    save("Fortune_Lower", finish(mix(
        (shaped(tone(2.2, lambda t: 98 - 6 * t), decay(1.6, 0.01)), 0.8),
        (shaped(tone(2.2, lambda t: 101 - 6 * t), decay(1.6, 0.01)), 0.6),
        (shaped(tone(2.2, 196), decay(2.6, 0.01)), 0.3),
        (shaped(lowpass(noise(2.2, frng), 400), decay(5, 0.005)), 0.3)), peak=0.7, fade=0.08))

    # The beam cannon. Its own random numbers too, so adding it changes none of the sounds above.
    brng = random.Random(23)

    # Shot: a hard electric snap, a bright tone falling away, and a hiss of air where the beam went.
    save("Shot_Beam", finish(mix(
        (shaped(highpass(noise(0.6, brng), 2500), decay(70)), 1.0),
        (shaped(tone(0.6, lambda t: 2400 * math.exp(-9 * t) + 160, "saw"), decay(9)), 0.55),
        (shaped(tone(0.6, lambda t: 90 * math.exp(-4 * t) + 40), decay(8)), 0.8),
        (shaped(highpass(noise(0.6, brng), 6000), decay(5, 0.01)), 0.25)), peak=0.85))

    # Dirge's death knell. Its own random numbers too, so adding it changes none of the sounds above.
    krng = random.Random(31)

    # One toll of a great funeral bell: a heavy strike, a deep hum with a slow beat in it and an
    # out of tune upper ring, all dying away over three seconds.
    save("Knell_Toll", finish(mix(
        (shaped(lowpass(noise(3.0, krng), 900), decay(40, 0.001)), 0.5),
        (shaped(tone(3.0, 110), decay(1.1, 0.004)), 0.75),
        (shaped(tone(3.0, 112.5), decay(1.1, 0.004)), 0.5),
        (shaped(tone(3.0, 220), decay(1.5, 0.004)), 0.45),
        (shaped(tone(3.0, 264), decay(2.0, 0.004)), 0.35),
        (shaped(tone(3.0, 330), decay(2.4, 0.004)), 0.25),
        (shaped(tone(3.0, 598), decay(3.4, 0.004)), 0.14)), peak=0.8, fade=0.2))


build()

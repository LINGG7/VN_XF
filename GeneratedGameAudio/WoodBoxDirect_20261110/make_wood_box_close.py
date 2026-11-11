"""Standalone wooden-box closing Foley approximation; Python standard library only."""

from pathlib import Path
import array
import hashlib
import json
import math
import random
import sys
import wave


RATE = 48000
SECONDS = 0.85
CONTACT = 0.245
SEED = 20261110
OUTPUT = Path(__file__).with_name("wood_box_close_direct_v1.wav")


def make_sound():
    rng = random.Random(SEED)
    samples = [0.0] * round(RATE * SECONDS)

    # Quiet, irregular wood-on-wood rubbing as the lid approaches the rim.
    slow = fast = 0.0
    start, end = round(0.025 * RATE), round((CONTACT - 0.006) * RATE)
    for i in range(start, end):
        u = (i - start) / (end - start)
        white = rng.uniform(-1.0, 1.0)
        fast += 0.27 * (white - fast)
        slow += 0.032 * (white - slow)
        uneven = 0.65 + 0.22 * math.sin(2 * math.pi * 8.7 * u)
        envelope = math.sin(math.pi * u) ** 1.4
        samples[i] += 0.018 * (fast - slow) * envelope * uneven

    # A tiny contact patch drives a set of strongly damped wooden-panel modes.
    # These are noise-excited resonators, rather than a pitched notification tone.
    excite = [0.0] * len(samples)
    hit = round(CONTACT * RATE)
    patch = round(0.0026 * RATE)
    lp = 0.0
    for j in range(patch):
        lp += 0.40 * (rng.uniform(-1.0, 1.0) - lp)
        excite[hit + j] = lp * math.sin(math.pi * (j + 0.5) / patch)
    excite[hit] += 0.32

    modes = [
        (185, 0.09, 0.018),
        (330, 0.28, 0.034),
        (550, 0.22, 0.024),
        (915, 0.12, 0.017),
        (1480, 0.07, 0.011),
        (2570, 0.025, 0.005),
    ]
    stop = round((CONTACT + 0.34) * RATE)
    for frequency, weight, decay in modes:
        theta = 2 * math.pi * frequency / RATE
        radius = math.exp(-1 / (RATE * decay))
        feedback = 2 * radius * math.cos(theta)
        previous = older = 0.0
        for i in range(hit, stop):
            value = feedback * previous - radius * radius * older
            value += math.sin(theta) * excite[i]
            samples[i] += weight * value
            older, previous = previous, value

    # The rim's dry clack and a much quieter settling contact a moment later.
    for offset, strength in [(0.0, 0.060), (0.017, 0.009)]:
        at = hit + round(offset * RATE)
        low = high = 0.0
        for j in range(round(0.026 * RATE)):
            t = j / RATE
            white = rng.uniform(-1.0, 1.0)
            high += 0.53 * (white - high)
            low += 0.065 * (white - low)
            env = min(1.0, t / 0.0004) * math.exp(-t / 0.0037)
            samples[at + j] += strength * (high - low) * env

    # A very small number of early reflections; no long metallic ringing.
    dry = samples[:]
    for delay, level in [(0.009, 0.055), (0.018, 0.020), (0.031, 0.008)]:
        shift = round(delay * RATE)
        for i in range(shift, len(samples)):
            samples[i] += level * dry[i - shift]

    # End the quiet decay gently, leaving a clean silent tail in the preview.
    for i in range(len(samples)):
        t = i / RATE
        if t > 0.56:
            samples[i] *= max(0.0, 1.0 - (t - 0.56) / 0.10) ** 2
    peak = max(map(abs, samples))
    assert peak > 0
    scale = 10 ** (-8 / 20) / peak
    pcm = array.array("h", (round(value * scale * 32767) for value in samples))
    if sys.byteorder != "little":
        pcm.byteswap()
    return pcm, modes


def main():
    pcm, modes = make_sound()
    # Exclusive creation keeps previous previews intact.
    with OUTPUT.open("xb") as handle:
        with wave.open(handle, "wb") as audio:
            audio.setnchannels(1)
            audio.setsampwidth(2)
            audio.setframerate(RATE)
            audio.writeframes(pcm.tobytes())

    with wave.open(str(OUTPUT), "rb") as audio:
        assert (audio.getnchannels(), audio.getsampwidth(), audio.getframerate()) == (1, 2, RATE)
        assert audio.getnframes() == round(RATE * SECONDS)
        check = array.array("h", audio.readframes(audio.getnframes()))
    if sys.byteorder != "little":
        check.byteswap()
    clipped = sum(abs(value) >= 32767 for value in check)
    rms = math.sqrt(sum(value * value for value in check) / len(check)) / 32767
    peak = max(map(abs, check)) / 32767
    assert clipped == 0 and rms > 0.001
    assert check[0] == 0 and not any(check[-round(0.1 * RATE):])
    report = {
        "output": str(OUTPUT),
        "method": "Standalone Python: friction noise, noise-excited damped panel resonators and contact transients",
        "seed": SEED,
        "sample_rate": RATE,
        "channels": 1,
        "bit_depth": 16,
        "duration_seconds": len(check) / RATE,
        "lid_contact_seconds": CONTACT,
        "peak_dbfs": round(20 * math.log10(peak), 2),
        "rms_dbfs": round(20 * math.log10(rms), 2),
        "clipped_samples": clipped,
        "last_100ms_silent": True,
        "modes_frequency_weight_decay": modes,
        "sha256": hashlib.sha256(OUTPUT.read_bytes()).hexdigest(),
        "audition": "Numeric checks passed; listening has not been verified",
    }
    with OUTPUT.with_suffix(".qc.json").open("x", encoding="utf-8") as handle:
        json.dump(report, handle, ensure_ascii=False, indent=2)
    print(json.dumps(report, ensure_ascii=False))


if __name__ == "__main__":
    main()

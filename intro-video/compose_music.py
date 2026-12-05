from pathlib import Path
import base64
import json
import re
import subprocess
import sys
import wave
import numpy as np
from scipy.signal import butter, sosfilt

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT.parent / 'intro-video-tools'))
import imageio_ffmpeg
FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()
RATE = 44100
SECONDS = 59.6
RNG = np.random.default_rng(5122026)
LIBRARY = {}
CACHE = {}
EVENTS = []
MIX = np.zeros((round(SECONDS * RATE), 2), dtype=np.float64)

def note_name(midi):
    return ['C','Db','D','Eb','E','F','Gb','G','Ab','A','Bb','B'][midi%12] + str(midi//12-1)

def sample(instrument, midi):
    key = (instrument, midi)
    if key in CACHE:
        return CACHE[key].copy()
    if instrument not in LIBRARY:
        source = (ROOT / 'music-samples' / f'{instrument}.js').read_text()
        start = source.index('{', source.index(f'MIDI.Soundfont.{instrument} ='))
        serialized = re.sub(r',\s*}', '}', source[start:source.rindex('}')+1])
        LIBRARY[instrument] = json.loads(serialized)
    encoded = LIBRARY[instrument][note_name(midi)].split(',')[1]
    pcm = subprocess.check_output([FFMPEG, '-v', 'error', '-i', 'pipe:0', '-f', 'f32le', '-ar', str(RATE), '-ac', '1', 'pipe:1'], input=base64.b64decode(encoded))
    audio = np.frombuffer(pcm, dtype='<f4').astype(np.float64)
    CACHE[key] = audio
    return audio.copy()

def sustained(source, count):
    if count <= len(source):
        return source[:count].copy()
    # Crossfaded sustain loops keep the sampled attack without repeating it.
    head = min(round(.4*RATE), len(source)//4)
    loop = source[head:min(round(1.25*RATE), len(source)//2)]
    cross = min(round(.045*RATE), len(loop)//5)
    result = source[:head].copy()
    while len(result) < count:
        blend = np.linspace(0, 1, cross)
        joint = result[-cross:] * (1-blend) + loop[:cross] * blend
        result = np.concatenate([result[:-cross], joint, loop[cross:]])
    return result[:count]

def play(instrument, midi, start, duration, level, pan=0, sustain=False):
    start = max(0, start)
    count = round((duration + .65) * RATE)
    source = sample(instrument, midi)
    if sustain:
        signal = sustained(source, count)
        attack = min(.42, duration*.22)
        envelope = np.minimum(np.arange(count)/RATE/attack, 1)
        envelope *= np.clip((duration+.65-np.arange(count)/RATE)/.65, 0, 1)
        signal *= envelope
    else:
        signal = np.zeros(count)
        signal[:min(count,len(source))] = source[:count]
        signal *= np.clip((duration+.65-np.arange(count)/RATE)/.65, 0, 1)
    peak = np.max(np.abs(signal))
    if peak > 0:
        signal *= level / max(.18, peak)
    index = round(start * RATE)
    length = min(len(signal), len(MIX)-index)
    if length <= 0:
        return
    gains = np.sqrt([(1-pan)/2, (1+pan)/2])
    MIX[index:index+length] += signal[:length,None] * gains
    EVENTS.append(dict(instrument=instrument, midi=midi, start=round(start,3), duration=round(duration,3), level=level))

def chord(start, duration, notes, mood):
    for i, note in enumerate(notes):
        play('string_ensemble_1', note, start+i*.027, duration, .045 if mood=='light' else .057, (i-1.5)*.22, True)
    bass = notes[0]-24
    if bass < 21:
        bass += 12
    play('contrabass', bass, start, duration, .038, -.12, True)
    if mood != 'light':
        for note in [notes[0], notes[-1]]:
            play('choir_aahs', note, start+.14, duration-.1, .026 if mood=='dark' else .014, .3, True)
    if mood in ['light','heroic','hope']:
        pattern = [notes[0]+12, notes[2]+12, notes[1]+12, notes[-1]+12]
        for j in range(max(1, round(duration/.63))):
            play('orchestral_harp', pattern[j%4], start+j*.63, .9, .042 if mood=='light' else .03, -.55)

def main():
    # Original score: an open, pastoral motif turns Phrygian at the ritual,
    # broadens for the party, collapses on failure, then leaves a fragile fifth.
    harmony = [
        (0,3.0,[50,57,62,65],'light'), (3.0,3.0,[46,53,58,62],'light'),
        (6.0,3.0,[53,60,65,69],'light'), (9.0,2.23,[48,55,60,64],'light'),
        (11.23,3.77,[50,57,62,65],'dark'), (15.0,3.2,[51,58,63,67],'dark'),
        (18.2,3.37,[45,52,58,61],'dark'),
        (21.57,3.43,[50,57,62,65],'heroic'), (25.0,3.2,[53,60,65,69],'heroic'),
        (28.2,3.0,[43,50,58,62],'heroic'),
        (32.4,4.07,[50,51,57,62],'dark'),
        (36.47,4.73,[46,53,58,62],'dark'), (41.2,4.0,[43,50,58,62],'hope'),
        (45.2,4.0,[50,57,62,65],'hope'), (49.2,4.0,[45,52,59,62],'dark'),
        (53.2,4.4,[50,57,62,69],'hope')]
    for start,duration,notes,mood in harmony:
        chord(start, duration, notes, mood)
    for start, note, length in [(1,74,1.2),(2.4,77,.9),(4.1,76,1.1),(5.5,74,1.1),(7.1,72,1.0),(8.35,69,1.3),(10,74,1.0)]:
        play('flute',note,start,length,.055,-.18,True)
    for start,note,length in [(22.1,62,1.0),(23.35,65,1.25),(25.3,69,1.7),(27.1,67,.8),(28.3,65,1),(29.6,62,1.25)]:
        play('french_horn',note,start,length,.067,.15,True)
    for start,note,length in [(42.0,74,1.3),(43.5,77,1.2),(45.6,76,1.4),(47.3,74,1.3),(53.6,69,1.3),(55.1,74,1.7)]:
        play('flute',note,start,length,.038,-.2,True)
    for start,level,note in [(11.23,.12,38),(15,.055,38),(18.2,.075,33),(21.57,.09,38),(24,.045,38),(27,.06,38),(30,.055,33),(32.4,.22,38),(36.47,.095,34),(49.2,.065,33)]:
        play('timpani',note,start,2.4,level,.2)
    # A restrained low roll pulls into the paper rupture and the failure accent.
    for boundary in [11.23,32.4]:
        for j in range(9):
            play('timpani',38,boundary-1.2+j*.13,.5,.018+j*.004,.18)
    time = np.arange(len(MIX))/RATE
    # The score ducks under each narrated sentence, rising gently in the gaps.
    duck = np.ones(len(MIX))
    for start,end in [(1.4,10.63),(12.43,20.47),(22.47,29.63),(30.83,36.57),(39.07,47.17),(48.17,56.1)]:
        inside = np.minimum(np.clip((time-start+.25)/.35,0,1), np.clip((end+.35-time)/.45,0,1))
        duck = np.minimum(duck, 1-.44*inside)
    # Leave a breath of near silence before “failed”.
    breath = 1-.8*np.minimum(np.clip((time-31.25)/.3,0,1),np.clip((32.4-time)/.15,0,1))
    MIX[:] *= duck[:,None] * breath[:,None]
    wet = np.zeros_like(MIX)
    for delay,amount in [(.071,.15),(.119,.12),(.181,.1),(.293,.08),(.431,.055),(.617,.035)]:
        samples = round(delay*RATE)
        wet[samples:,0] += MIX[:-samples,1]*amount
        wet[samples:,1] += MIX[:-samples,0]*amount
    MIX[:] += sosfilt(butter(2,3800,fs=RATE,output='sos'),wet,axis=0)
    fade = np.minimum(time/1.7,1)*np.clip((SECONDS-time)/2.8,0,1)
    MIX[:] *= fade[:,None]
    peak = np.max(np.abs(MIX))
    MIX[:] *= .26/max(peak,1e-8)
    destination = ROOT/'public/fantasy-score.wav'
    with wave.open(str(destination),'wb') as output:
        output.setnchannels(2); output.setsampwidth(2); output.setframerate(RATE)
        output.writeframes((np.clip(MIX,-.97,.97)*32767).astype('<i2').tobytes())
    (ROOT/'score-events.json').write_text(json.dumps(EVENTS,indent=2))
    print('Original fantasy score:',len(EVENTS),'notes;',SECONDS,'seconds; peak',round(float(np.max(np.abs(MIX))),3),flush=True)

if __name__=='__main__':
    main()

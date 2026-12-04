from pathlib import Path
import asyncio
import json
import sys
from PIL import Image

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT.parent / 'intro-video-tools'))
PUBLIC = ROOT / 'public'
PUBLIC.mkdir(exist_ok=True)

LINES = [
    'A long, long time ago, a beautiful kingdom, whose name is now remembered only by the gods, flourished.',
    'But an evil god, whose name must never be spoken, sought to invade the realm through a terrible ritual.',
    'A legendary party of adventurers set out to stop the ritual and save this beautiful world.',
    'They... failed. And became its sacrifices.',
    'Only the party\'s wizard, a descendant of a great hero of old, survived by a miracle of the gods.',
    'Now he must escape the dungeon, bring word of their failure... and give the world one last chance.',
]

def prepare():
    source = Image.open(r'C:\Users\user\Downloads\Gemini_Generated_Image_agtrdxagtrdxagtr.jfif').convert('RGB')
    print('Source size', source.size)
    # Coordinates exclude the comic gutters and panel borders.
    boxes = [(35, 33, 987, 979), (1058, 33, 2011, 979),
             (35, 1055, 987, 2000), (1058, 1055, 2011, 2000)]
    for name, box in zip(['kingdom', 'god', 'party', 'wizard'], boxes):
        source.crop(box).save(PUBLIC / f'{name}.jpg', quality=97)
    (ROOT / 'narration.json').write_text(json.dumps(LINES, indent=2), encoding='utf-8')

async def narrate():
    import edge_tts
    for index, text in enumerate(LINES):
        target = PUBLIC / f'voice-{index + 1}.mp3'
        if target.exists() and target.stat().st_size > 1000:
            continue
        print('Narrating', index + 1, flush=True)
        voice = edge_tts.Communicate(text, 'en-GB-RyanNeural', rate='-20%', pitch='-12Hz', volume='+0%')
        await asyncio.wait_for(voice.save(str(target)), timeout=45)
        print('Saved', target.name, target.stat().st_size, flush=True)

if __name__ == '__main__':
    prepare()
    if '--voice' in sys.argv:
        asyncio.run(narrate())

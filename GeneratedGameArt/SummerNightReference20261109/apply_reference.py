"""Narrowly edit the requested existing prefab; never delete assets or replace its hierarchy."""
from pathlib import Path
import hashlib
import json
import math
import os
import re
import shutil
import stat
import uuid

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'GeneratedGameArt/SummerNightReference20261109'
PREFAB = ROOT / 'Assets/Resources/VNovelizerRes/VNPrefabs/Transitions/SummerNightTransition.prefab'
ART = ROOT / 'Assets/ArtResources/UI/SummerNightTransition'
GENERATED = Path('C:/Users/Administrator.DESKTOP-DSV4CTL/.codex/generated_images/01a1bf55-2c4b-7953-90f2-b435966043ce')

def safe(path):
    path = path.absolute()
    if not path.is_relative_to(ROOT):
        raise RuntimeError(f'Outside workspace: {path}')
    for ancestor in (path, *path.parents):
        if ancestor.exists() and os.lstat(ancestor).st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
            raise RuntimeError(f'Reparse point: {ancestor}')
    return path

def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def once(pattern, replacement, text):
    text, count = re.subn(pattern, replacement, text, count=0, flags=re.M)
    if count != 1:
        raise RuntimeError(f'Expected one match, found {count}: {pattern}')
    return text

def main():
    safe(PREFAB)
    safe(PREFAB.with_suffix('.prefab.meta'))
    safe(OUT)
    before = PREFAB.read_text(encoding='utf-8')
    if (OUT / 'before.prefab.txt').exists():
        raise RuntimeError('Already applied; inspect the existing backup instead of replacing it.')
    assets = [
        ('ReferenceLake20261109', 'exec-3ffacf29-c623-4bdc-9ec5-4b2d5f8f6536.png'),
        ('ReferenceTitle20261109', 'exec-7bb1c32c-4384-4f09-b339-8446e4cba614.png'),
    ]
    for name, filename in assets:
        for path in [ART / (name + '.png'), ART / (name + '.png.meta'), OUT / (name + '.png')]:
            safe(path)
            if path.exists():
                raise RuntimeError(f'New asset already exists: {path}')
        if not (GENERATED / filename).is_file():
            raise RuntimeError(f'Missing generated source: {filename}')
    template = (ART / 'WheelRotor.png.meta').read_text(encoding='utf-8')
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / 'before.prefab.txt').write_text(before, encoding='utf-8')
    guid_map = {}
    manifest = {'route': 'built-in image_gen', 'reference': 'user attached codex-clipboard-57f2cc22-5a97-4ea1-bf23-a7be15bc27ea.png', 'assets': []}
    for name, filename in assets:
        target = ART / (name + '.png')
        shutil.copyfile(GENERATED / filename, target)
        shutil.copyfile(GENERATED / filename, OUT / (name + '.png'))
        guid = uuid.uuid4().hex
        meta = once(r'^guid: [a-f0-9]+$', 'guid: ' + guid, template)
        meta = once(r'    spriteID: [a-f0-9]+$', '    spriteID: ' + uuid.uuid4().hex, meta)
        meta = meta.replace('spriteMeshType: 1', 'spriteMeshType: 0')
        target.with_suffix('.png.meta').write_text(meta, encoding='utf-8')
        guid_map[name] = guid
        manifest['assets'].append({'path': str(target.relative_to(ROOT)), 'guid': guid, 'sha256': digest(target), 'generatedSource': filename})

    matches = list(re.finditer(r'^--- !u!(\d+) &(\d+)\n', before, re.M))
    blocks = {}
    order = []
    for index, match in enumerate(matches):
        identifier = match[2]
        order.append(identifier)
        blocks[identifier] = [int(match[1]), before[match.start(): matches[index + 1].start() if index + 1 < len(matches) else len(before)]]
    names = {}
    for identifier, (kind, body) in blocks.items():
        if kind == 1:
            name = re.search(r'^  m_Name: (.+)$', body, re.M)[1]
            names[name] = identifier

    def component(name, kind, contains=None):
        game_object = names[name]
        candidates = [identifier for identifier, (k, body) in blocks.items()
                      if k == kind and f'  m_GameObject: {{fileID: {game_object}}}\n' in body
                      and (contains is None or contains in body)]
        if len(candidates) != 1:
            raise RuntimeError(f'Ambiguous component {name}/{kind}: {candidates}')
        return candidates[0]

    def edit(identifier, pattern, replacement):
        blocks[identifier][1] = once(pattern, replacement, blocks[identifier][1])

    def rect(name, x, y, w, h):
        identifier = component(name, 224)
        edit(identifier, r'^  m_AnchoredPosition: .+$', f'  m_AnchoredPosition: {{x: {x:.6f}, y: {y:.6f}}}')
        edit(identifier, r'^  m_SizeDelta: .+$', f'  m_SizeDelta: {{x: {w:.6f}, y: {h:.6f}}}')

    def color(name, r, g, b, alpha):
        edit(component(name, 114, '  m_Sprite:'), r'^  m_Color: .+$', f'  m_Color: {{r: {r}, g: {g}, b: {b}, a: {alpha}}}')

    # Keep all existing objects, IDs, scripts, references and user-edited timing/audio.
    rect('Horizon', 0, 0, 1920, 1080)
    edit(component('Horizon', 114, '  m_Sprite:'), r'^  m_Sprite: .+$',
         f'  m_Sprite: {{fileID: 21300000, guid: {guid_map["ReferenceLake20261109"]}, type: 3}}')
    rect('Title', -145, 102, 840, 438)
    edit(component('Title', 114, '  m_Sprite:'), r'^  m_Sprite: .+$',
         f'  m_Sprite: {{fileID: 21300000, guid: {guid_map["ReferenceTitle20261109"]}, type: 3}}')
    color('Title', 1, 1, 1, 1)
    for name in ['Sunset', 'Cloud']:
        edit(component(name, 114, '  m_Sprite:'), r'^  m_Enabled: 1$', '  m_Enabled: 0')
    rect('Glow', -585, -230, 700, 520)
    color('Glow', 1, 0.72, 0.42, 0.12)
    rect('WheelRotor', 506, -7, 550, 550)
    rect('WheelSupport', 506, -127, 370, 310)
    color('WheelRotor', 1, 0.86, 0.67, 1)
    color('WheelSupport', 1, 0.86, 0.67, 1)
    for index in range(12):
        angle = index * math.pi * 2 / 12
        rect(f'Cabin{index:02d}', math.cos(angle) * 230.645161, math.sin(angle) * 230.645161, 44.354839, 57.661290)
        color(f'Cabin{index:02d}', 1, 0.86, 0.67, 1)
    for index in range(18):
        identifier = component(f'Particle{index:02d}', 224)
        size = 4 + index % 3
        edit(identifier, r'^  m_SizeDelta: .+$', f'  m_SizeDelta: {{x: {size}, y: {size}}}')
    root_rect = component('SummerNightTransition', 224)
    children = ['Horizon', 'Glow', 'Sunset', 'Cloud', 'WheelSupport', 'WheelRotor', 'Particles', 'Title']
    child_list = '  m_Children:\n' + ''.join(f'  - {{fileID: {component(name, 224)}}}\n' for name in children)
    edit(root_rect, r'  m_Children:\n(?:  - \{fileID: \d+\}\n)+', child_list)
    after = before[:matches[0].start()] + ''.join(blocks[identifier][1] for identifier in order)
    # All objects/components and user custom settings survive the edit exactly.
    assert set(re.findall(r'^--- !u!\d+ &(\d+)', before, re.M)) == set(re.findall(r'^--- !u!\d+ &(\d+)', after, re.M))
    for field in ['fadeDuration', 'holdDuration', 'defaultSoundName', 'degreesPerSecond']:
        assert re.search(rf'^  {field}:.*$', before, re.M)[0] == re.search(rf'^  {field}:.*$', after, re.M)[0]
    assert PREFAB.read_text(encoding='utf-8') == before, 'Concurrent prefab change; refuse to overwrite.'
    PREFAB.write_text(after, encoding='utf-8', newline='\n')
    manifest['prefab'] = str(PREFAB.relative_to(ROOT))
    manifest['prefabBeforeSha256'] = hashlib.sha256(before.encode()).hexdigest()
    manifest['prefabAfterSha256'] = digest(PREFAB)
    manifest['verification'] = 'Same hierarchy/component IDs; animation and user timing/audio fields preserved; Unity render pending.'
    (OUT / 'provenance.json').write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding='utf-8')
    print(json.dumps(manifest, ensure_ascii=False, indent=2))

if __name__ == '__main__':
    main()

"""Create new, editable SVG UI ornaments. Never overwrites existing art."""
from pathlib import Path
import json, math

ROOT = Path(__file__).resolve().parent
SRC = ROOT / 'src'
SRC.mkdir(parents=True, exist_ok=True)
GOLD = '#d7ac6b'

def save(name, w, h, body):
    path = SRC / f'{name}.svg'
    if path.exists():
        raise RuntimeError(f'Refusing to overwrite {path}')
    path.write_text(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}"><title>{name}</title>{body}</svg>', encoding='utf-8')

save('Sunset', 480, 480, '''
<defs><radialGradient id="sun"><stop stop-color="#ffe2a0"/><stop offset=".66" stop-color="#d49a58"/><stop offset="1" stop-color="#8d4d34" stop-opacity=".12"/></radialGradient>
<linearGradient id="fade" x2="0" y2="1"><stop stop-color="white"/><stop offset=".55" stop-color="white"/><stop offset=".9" stop-color="black"/></linearGradient>
<mask id="m"><rect width="480" height="480" fill="url(#fade)"/></mask></defs>
<g id="disc" mask="url(#m)"><circle cx="240" cy="240" r="168" fill="url(#sun)" opacity=".5"/><circle cx="240" cy="240" r="168" fill="none" stroke="#f4c478" stroke-width="1.8" opacity=".8"/>
<path d="M86 263H394M99 280H381M116 297H364M140 314H340M178 331H302" stroke="#080504" stroke-width="4" opacity=".6"/></g>''')
save('Glow', 1000, 760, '''<defs><radialGradient id="glow"><stop stop-color="#d49046" stop-opacity=".26"/><stop offset=".3" stop-color="#a2592b" stop-opacity=".16"/><stop offset=".72" stop-color="#582415" stop-opacity=".055"/><stop offset="1" stop-color="#32180d" stop-opacity="0"/></radialGradient></defs><ellipse id="halo" cx="500" cy="380" rx="490" ry="370" fill="url(#glow)"/>''')
save('Horizon', 1920, 350, '''<defs><linearGradient id="line"><stop stop-color="#bb8550" stop-opacity="0"/><stop offset=".18" stop-color="#dbb679" stop-opacity=".45"/><stop offset=".52" stop-color="#c09056" stop-opacity=".2"/><stop offset="1" stop-color="#b78350" stop-opacity="0"/></linearGradient></defs>
<g id="shore"><path d="M0 174L70 172 150 167 210 172 270 166 310 170 350 167 410 171 470 168 540 175 620 171 700 174 780 169 870 175 950 171 1040 176 1110 173 1220 178 1390 172 1520 177 1640 171 1770 176 1920 170" fill="none" stroke="url(#line)" stroke-width="1.6"/>
<path d="M240 194H660M184 211H520M300 228H710M90 247H650M310 269H560M150 291H720M480 310H840M1040 234H1220M1170 256H1510M1300 282H1780" stroke="url(#line)" stroke-width="1.1" opacity=".65"/></g>''')

parts = [f'<g id="rims" fill="none" stroke="{GOLD}"><circle cx="360" cy="360" r="302" stroke-width="2.6"/><circle cx="360" cy="360" r="292" stroke-width=".9" opacity=".56"/><circle cx="360" cy="360" r="280" stroke-width=".7" opacity=".2"/></g>']
spokes=[]; bulbs=[]
for i in range(24):
    angle=math.tau*i/24
    x,y=360+292*math.cos(angle),360+292*math.sin(angle)
    spokes.append(f'<path d="M360 360L{x:.3f} {y:.3f}"/>')
for i in range(48):
    angle=math.tau*i/48
    x,y=360+302*math.cos(angle),360+302*math.sin(angle)
    bulbs.append(f'<circle cx="{x:.3f}" cy="{y:.3f}" r="{2.3 if i%4==0 else 1.35}"/>')
parts += [f'<g id="spokes" fill="none" stroke="{GOLD}" stroke-width=".85" opacity=".45">'+''.join(spokes)+'</g>', '<g id="lights" fill="#ffdc98" opacity=".8">'+''.join(bulbs)+'</g>', f'<g id="hub" fill="#16100b" stroke="{GOLD}"><circle cx="360" cy="360" r="18" stroke-width="1.5"/><circle cx="360" cy="360" r="7" stroke-width="1"/></g>']
save('WheelRotor',720,720,''.join(parts))
save('WheelSupport',620,520,f'''<g id="stand" fill="none" stroke="{GOLD}" stroke-linejoin="round"><path d="M310 60L128 482H158L310 107L462 482H492Z" fill="#100d0a" fill-opacity=".75" stroke-width="2"/><path d="M220 306H400M190 376H430M158 452H462" stroke-width="1" opacity=".5"/><path d="M100 484H520M122 490H499" stroke-width="1.5" opacity=".7"/></g>''')
save('Cabin',72,94,f'''<g id="gondola" stroke="{GOLD}" fill="none" stroke-linejoin="round"><path d="M36 4V20M18 31L26 20H46L54 31" stroke-width="1.5"/><path d="M13 33Q36 28 59 33L54 72Q36 83 18 72Z" fill="#16100b" fill-opacity=".95" stroke-width="1.7"/><path d="M17 37H55L52 56H20Z" fill="#a1703e" fill-opacity=".2" stroke-width=".7"/><path d="M36 36V57M19 61H53" stroke-width="1"/><path d="M24 77H48" stroke-width="1"/></g>''')
save('Cloud',700,150,f'''<defs><linearGradient id="mist"><stop stop-color="{GOLD}" stop-opacity="0"/><stop offset=".35" stop-color="{GOLD}" stop-opacity=".19"/><stop offset=".67" stop-color="{GOLD}" stop-opacity=".13"/><stop offset="1" stop-color="{GOLD}" stop-opacity="0"/></linearGradient></defs><g id="wisps" fill="none" stroke="url(#mist)" stroke-linecap="round"><path d="M20 64Q160 52 264 65T540 61L680 64" stroke-width="5"/><path d="M80 92Q240 82 350 90T670 88" stroke-width="2"/><path d="M90 46Q200 39 370 44T600 40" stroke-width="1.5"/></g>''')
save('Dust',64,64,'''<defs><radialGradient id="p"><stop stop-color="#fff1c9"/><stop offset=".18" stop-color="#efc27a" stop-opacity=".75"/><stop offset="1" stop-color="#ad6a30" stop-opacity="0"/></radialGradient></defs><circle id="particle" cx="32" cy="32" r="29" fill="url(#p)"/>''')
style={'art_source':'code','skill':'game-svg-art','purpose':'layered black/gold title-card UI ornaments','canvas':[1920,1080],'palette':['#000000','#d7ac6b','#ffe2a0','#8d4d34'],'stroke':'0.7–2.6 design units','title_source':'Assets/Resources/VNovelizerRes/Backgrounds/致永不重启的夏夜.png','assets':[p.name for p in SRC.glob('*.svg')], 'prefab_output_proposal':'Assets/Resources/VNovelizerRes/VNPrefabs/Transitions/SummerNightTransition.prefab'}
(ROOT/'style.json').write_text(json.dumps(style,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'created':len(style['assets']),'source':str(SRC)},ensure_ascii=False))

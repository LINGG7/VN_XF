from pathlib import Path
from PIL import Image
import json, math, base64

ROOT=Path(__file__).resolve().parent
layout={'size':[1920,1080], 'layers':[
    {'name':'Glow','x':405,'y':670,'w':1100,'h':836,'alpha':0.85},
    {'name':'Sunset','x':405,'y':710,'w':480,'h':480,'alpha':0.8},
    {'name':'Horizon','x':960,'y':885,'w':1920,'h':350,'alpha':1},
    {'name':'Cloud','x':610,'y':640,'w':850,'h':182,'alpha':0.8},
    {'name':'WheelSupport','x':1500,'y':730,'w':620,'h':520,'alpha':0.8},
    {'name':'WheelRotor','x':1500,'y':530,'w':620,'h':620,'alpha':0.8},
    {'name':'Title','x':900,'y':455,'w':660,'h':393,'alpha':1}],
    'cabins':{'count':12,'center':[1500,530],'radius':260,'size':[50,65]},
    'motion':{'wheelDegreesPerSecond':10,'glowFrequency':0.2,'cloudDrift':40,'holdSeconds':4.5}}
(ROOT/'layout.json').write_text(json.dumps(layout,indent=2),encoding='utf-8')
project=ROOT.parent.parent
assets={p.stem:Image.open(p).convert('RGBA') for p in (ROOT/'png').glob('*.png')}
assets['Title']=Image.open(project/'Assets/Resources/VNovelizerRes/Backgrounds/致永不重启的夏夜.png').convert('RGBA')

def put(canvas,im,cx,cy,w,h,alpha=1):
    im=im.resize((round(w),round(h)),Image.Resampling.LANCZOS)
    if alpha!=1: im.putalpha(im.getchannel('A').point(lambda value:round(value*alpha)))
    canvas.alpha_composite(im,(round(cx-w/2),round(cy-h/2)))

def frame(t):
    canvas=Image.new('RGBA',(1920,1080),'black')
    for layer in layout['layers']:
        if layer['name']=='Title':continue
        name=layer['name'];im=assets[name]
        if name=='WheelRotor':im=im.rotate(-t*10,resample=Image.Resampling.BICUBIC)
        x=layer['x']+(math.sin(t*0.11)*40 if name=='Cloud' else 0)
        a=layer['alpha']*(.88+.12*math.sin(t*.2*math.tau) if name=='Glow' else 1)
        put(canvas,im,x,layer['y'],layer['w'],layer['h'],a)
    for i in range(12):
        angle=math.tau*i/12+math.radians(t*10)
        x,y=1500+260*math.cos(angle),530+260*math.sin(angle)
        put(canvas,assets['Cabin'],x,y+32.5,50,65,.85)
    for i in range(18):
        x=190+(i*173)%1480+math.sin(t*.3+i)*10
        cycle=(t/8+i*.137)%1
        y=850-270*cycle-(i%3)*80
        put(canvas,assets['Dust'],x,y,10+(i%3)*3,10+(i%3)*3,math.sin(cycle*math.pi)*.5)
    title=layout['layers'][-1]
    put(canvas,assets['Title'],title['x'],title['y'],title['w'],title['h'])
    return canvas.convert('RGB')

frame(0).save(ROOT/'preview.png')
frame(3).save(ROOT/'preview-t3.png')
frames=[frame(i/12).resize((960,540),Image.Resampling.LANCZOS) for i in range(48)]
frames[0].save(ROOT/'preview.gif',save_all=True,append_images=frames[1:],duration=83,loop=0,optimize=True)

def data(name):
    path=project/'Assets/Resources/VNovelizerRes/Backgrounds/致永不重启的夏夜.png' if name=='Title' else ROOT/'png'/f'{name}.png'
    return 'data:image/png;base64,'+base64.b64encode(path.read_bytes()).decode()
encoded={name:data(name) for name in assets}
html='''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><title>Summer Night Transition Preview</title>
<style>body{margin:0;background:#111;color:#e2cfb0;font:15px system-ui}header{padding:16px 24px;display:flex;gap:24px;align-items:center}button{padding:8px 18px;background:#352b20;color:#f0d6a5;border:1px solid #786044;border-radius:5px}canvas{display:block;width:min(100%,1536px);height:auto;margin:auto;background:black}small{opacity:.7}</style>
<header><strong>夏夜 · 动态过渡预览</strong><button id="pause">暂停</button><input id="time" type="range" min="0" max="36" step="0.05" value="0"><small>落日呼吸 · 摩天轮慢转 · 座舱保持竖直 · 金色光点</small></header><canvas width="1920" height="1080" id="scene"></canvas>
<script>const layout=LAYOUT,urls=URLS;const canvas=document.querySelector('canvas'),ctx=canvas.getContext('2d');let running=true,t=0,last=performance.now();const images={};
Promise.all(Object.entries(urls).map(([name,url])=>new Promise(resolve=>{let image=new Image;image.onload=()=>{images[name]=image;resolve()};image.src=url}))).then(()=>requestAnimationFrame(draw));
function put(name,x,y,w,h,a=1,angle=0){ctx.save();ctx.globalAlpha=a;ctx.translate(x,y);ctx.rotate(angle);ctx.drawImage(images[name],-w/2,-h/2,w,h);ctx.restore()}
function draw(now){if(running)t+=(now-last)/1000;last=now;ctx.fillStyle='#000';ctx.fillRect(0,0,1920,1080);for(const p of layout.layers){if(p.name==='Title')continue;let x=p.x+(p.name==='Cloud'?Math.sin(t*.11)*40:0),a=p.alpha*(p.name==='Glow'?.88+.12*Math.sin(t*.2*Math.PI*2):1);put(p.name,x,p.y,p.w,p.h,a,p.name==='WheelRotor'?t*10*Math.PI/180:0)}for(let i=0;i<12;i++){let a=i*Math.PI/6+t*10*Math.PI/180;put('Cabin',1500+260*Math.cos(a),530+260*Math.sin(a)+32.5,50,65,.85)}for(let i=0;i<18;i++){let c=(t/8+i*.137)%1;put('Dust',190+(i*173)%1480+Math.sin(t*.3+i)*10,850-270*c-(i%3)*80,10+(i%3)*3,10+(i%3)*3,Math.sin(c*Math.PI)*.5)}let p=layout.layers.at(-1);put('Title',p.x,p.y,p.w,p.h);document.querySelector('#time').value=t%36;requestAnimationFrame(draw)}document.querySelector('#pause').onclick=e=>{running=!running;e.target.textContent=running?'暂停':'继续'};document.querySelector('#time').oninput=e=>{t=Number(e.target.value)};</script></html>'''.replace('LAYOUT',json.dumps(layout)).replace('URLS',json.dumps(encoded))
(ROOT/'preview.html').write_text(html,encoding='utf-8')
print(json.dumps({'preview':str(ROOT/'preview.png'),'animation':str(ROOT/'preview.gif'),'interactive':str(ROOT/'preview.html')}))

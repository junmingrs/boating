"""Draws the splash textures and writes the Effekseer projects.

Copy Burst_0..2.png here into Texture, run python splashes.py, then for each project:
Effekseer.exe -cui -in OarSplash.efkproj -o OarSplash.efkefc
Copy the .efkefc files and Texture folder to Assets/VFX/Rowing. Speeds are metres per frame at 60 fps.
"""
import os
os.makedirs("Texture", exist_ok=True)
import numpy as np
from PIL import Image
r=np.random.default_rng(3)
def grid(n): y,x=np.mgrid[0:n,0:n]; return (x+.5)/n*2-1,(y+.5)/n*2-1
def noise(n,octs,seed):
    g=np.random.default_rng(seed); out=0; a=.5
    for o in octs: out=out+a*np.asarray(Image.fromarray((g.random((o,o))*255).astype('u1')).resize((n,n),Image.BICUBIC),float)/255; a*=.55
    return out/out.max()
def save(name,alpha,light=None):
    l=np.full_like(alpha,1.) if light is None else light
    Image.fromarray((np.dstack([l,l,l,alpha]).clip(0,1)*255).astype('u1'),'RGBA').save('Texture/'+name+'.png')
x,y=grid(64); d=np.hypot(x,y); save('Drop',np.clip((1-d)*3,0,1)*(.55+.45*np.clip((d-.3)*2,0,1)),.72+.28*np.clip(1-np.hypot(x+.3,y+.35)*2.2,0,1)*1)
x,y=grid(128); d=np.hypot(x,y); save('Mist',np.clip(1-d,0,1)**1.4*noise(128,(4,9,20,40),1)**1.6)
# Burst_0..2.png are water photographed in Blender: see tools/blender/cards.py. The game draws the rings itself.
# They end in a straight opaque line at the waterline (row 374), so dissolve the base, rounded like the rim it stands on.
y,x=np.mgrid[0:512,0:512]; t=np.clip((374-y-40*((x-256)/200)**2)/64,0,1); soft=t*t*(3-2*t)*255
for i in range(3):
    b=np.array(Image.open(f'Texture/Burst_{i}.png')); b[...,3]=np.minimum(b[...,3],soft) # a cap, so running this twice changes nothing
    Image.fromarray(b).save(f'Texture/Burst_{i}.png')

def rnd(lo,hi): return f"<Center>{(lo+hi)/2:.5f}</Center><Max>{hi:.5f}</Max><Min>{lo:.5f}</Min>"
def vec(x=(0,0),y=(0,0),z=(0,0)): return "".join(f"<{n}>{rnd(*v)}</{n}>" for n,v in zip("XYZ",(x,y,z)))
def node(name,count,life,tex,rgba,scale,grow,pos=None,vel=None,acc=None,every=.01,delay=0,shrink=0,aspect=None,flat=False,upright=False,spin=0,fade=10,fadein=0,order=1):
    s=f"""<Node><CommonValues><MaxGeneration><Value>{count}</Value></MaxGeneration><Life>{rnd(*life).replace('.00000','').replace('.50000','')}</Life>
<GenerationTime>{rnd(every,every)}</GenerationTime><GenerationTimeOffset>{rnd(delay,delay)}</GenerationTimeOffset></CommonValues>
<LocationValues><Type>1</Type><PVA><Location>{vec(**(pos or {}))}</Location><Velocity>{vec(**(vel or {}))}</Velocity><Acceleration>{vec(**(acc or {}))}</Acceleration></PVA></LocationValues>"""
    if flat: s+="<RotationValues><Type>1</Type><PVA><Rotation>"+vec((90,90),(0,0),(0,0))+"</Rotation></PVA></RotationValues>"
    elif spin: s+="<RotationValues><Type>1</Type><PVA><Rotation>"+vec((0,0),(0,0),(-180,180))+"</Rotation><Velocity>"+vec((0,0),(0,0),(-spin,spin))+"</Velocity></PVA></RotationValues>"
    s+=f"<ScalingValues><Type>3</Type><SinglePVA><Scale>{rnd(*scale)}</Scale><Velocity>{rnd(*grow)}</Velocity><Acceleration>{rnd(-shrink,-shrink)}</Acceleration></SinglePVA></ScalingValues>"
    s+=f"<RendererCommonValues><ColorTexture>Texture/{tex}.png</ColorTexture><AlphaBlend>1</AlphaBlend><FadeOutType>1</FadeOutType><FadeOut><Frame>{fade}</Frame></FadeOut>"
    if fadein: s+=f"<FadeInType>1</FadeInType><FadeIn><Frame>{fadein}</Frame></FadeIn>"
    c="".join(f"<{k}>{v}</{k}>" for k,v in zip("RGBA",rgba))
    # Billboards: 0 faces the camera, 1 turns about Y only, 2 stays fixed, 3 faces the camera and spins.
    s+=f"</RendererCommonValues><DrawingValues><Type>2</Type><Sprite><Billboard>{2 if flat else 1 if upright else 3 if spin else 0}</Billboard>"
    # The waterline in the Blender pictures is 27% of the way up.
    if upright: s+="<Position>1</Position><Position_Fixed_LL><X>-0.5</X><Y>-0.27</Y></Position_Fixed_LL><Position_Fixed_LR><X>0.5</X><Y>-0.27</Y></Position_Fixed_LR><Position_Fixed_UL><X>-0.5</X><Y>0.73</Y></Position_Fixed_UL><Position_Fixed_UR><X>0.5</X><Y>0.73</Y></Position_Fixed_UR>"
    return s+f"</Sprite><ColorAll><Fixed>{c}</Fixed></ColorAll></DrawingValues><Name>{name}</Name><Children /></Node>"
def project(name,nodes,end):
    open(name+'.efkproj','w',encoding='utf-8').write(f'<?xml version="1.0" encoding="utf-8"?>\n<EffekseerProject><Root><Name>Root</Name><Children>{"".join(nodes)}</Children></Root><ToolVersion>1.80</ToolVersion><Version>3</Version><StartFrame>0</StartFrame><EndFrame>{end}</EndFrame><IsLoop>True</IsLoop></EffekseerProject>')
G=-.00272 # 9.8 m/s^2 in metres per frame squared at 60 frames a second
water=(176,190,200)
def crown(stage,scale,life,delay,grow,alpha,**k): # base of the water sits just under the surface
    return node(f'Water {stage}',1,life,f'Burst_{stage}',(255,255,255,alpha),scale,(grow*.8,grow),delay=delay,upright=True,fade=k.pop('fade',7),fadein=k.pop('fadein',2),pos=dict(y=(0,.01),**k))
# Pictures must be first used in alphabetical order, or Unity hands them to the wrong layers.
project('OarSplash',[
 crown(0,(.66,.78),(12,13),0,.026,255),
 crown(1,(.98,1.12),(15,17),7,.016,255,fadein=4),
 crown(2,(1.16,1.34),(19,23),16,.009,245,fadein=5,fade=10),
 node('Drops',58,(20,40),'Drop',(250,253,255,240),(.008,.027),(-.0002,0),pos=dict(x=(-.10,.10),y=(0,.04),z=(-.10,.10)),vel=dict(x=(-.020,.020),y=(.018,.070),z=(-.020,.020)),acc=dict(y=(G,G)),every=.10,fade=8),
 node('Mist',3,(24,36),'Mist',(*water,80),(.26,.42),(.007,.011),pos=dict(x=(-.08,.08),y=(.04,.12),z=(-.08,.08)),vel=dict(x=(-.003,.003),y=(.002,.006),z=(-.003,.003)),spin=.6,every=2,fade=22,fadein=4)],60)
project('BowSpray',[
 node('Curl',1,(13,17),'Burst_1',(255,255,255,225),(.42,.56),(.007,.011),upright=True,pos=dict(x=(.02,.06),y=(0,.01),z=(-.08,.05)),vel=dict(x=(.007,.012)),fade=9,fadein=3),
 node('Drops',26,(18,38),'Drop',(250,253,255,230),(.006,.020),(-.0002,0),pos=dict(x=(-.02,.05),y=(0,.04),z=(-.16,.10)),vel=dict(x=(.006,.030),y=(.016,.046),z=(-.004,.030)),acc=dict(y=(G,G)),every=.4,fade=7),
 node('Mist',1,(16,22),'Mist',(*water,60),(.18,.28),(.005,.009),pos=dict(x=(.02,.07),y=(.02,.05),z=(-.10,.05)),vel=dict(x=(.007,.014),y=(.001,.005)),spin=.8,fade=15,fadein=3)],40)

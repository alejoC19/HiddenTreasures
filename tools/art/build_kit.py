# Genera los sprites de Resources/UI/Kit a partir de Kenney UI Pack - Adventure (CC0). Descargar el zip de kenney.nl y descomprimirlo en ./kenney_ui-pack-adventure; salida en ./kit_out (mkdir antes).
from PIL import Image
import colorsys, numpy as np
D='./kenney_ui-pack-adventure/PNG/Double/'
def load(n): return Image.open(D+n+'.png').convert('RGBA')
def nine(src, b, size):
    w,h=src.size; W,H=size
    out=Image.new('RGBA',size,(0,0,0,0))
    xs=[0,b,w-b,w]; ys=[0,b,h-b,h]; XS=[0,b,W-b,W]; YS=[0,b,H-b,H]
    for i in range(3):
        for j in range(3):
            piece=src.crop((xs[i],ys[j],xs[i+1],ys[j+1]))
            tw,th=XS[i+1]-XS[i],YS[j+1]-YS[j]
            if tw<=0 or th<=0: continue
            out.alpha_composite(piece.resize((tw,th),Image.LANCZOS),(XS[i],YS[j]))
    return out
def grade(img, hue=None, sat=1.0, val=1.0):
    a=np.array(img).astype(float)/255; rgb=a[...,:3]; al=a[...,3:]
    flat=rgb.reshape(-1,3); out=np.empty_like(flat)
    for k,(r,g,b) in enumerate(flat):
        h,s,v=colorsys.rgb_to_hsv(r,g,b)
        if hue is not None: h=hue
        out[k]=colorsys.hsv_to_rgb(h,min(1,s*sat),min(1,v*val))
    return Image.fromarray((np.concatenate([out.reshape(rgb.shape),al],axis=2)*255).astype('uint8'),'RGBA')
O='./kit_out/'
# tintes: tan claro (seleccion), oliva apagado (disponible), rojo apagado (roto)
def variants(src,prefix,make):
    base=make(src)
    base.save(O+prefix+'grey.png')
    make(grade(src,None,0.75,1.28)).save(O+prefix+'yellow.png')
    make(grade(src,0.27,0.38,0.97)).save(O+prefix+'green.png')
    make(grade(src,0.02,0.9,0.95)).save(O+prefix+'red.png')
btn=load('button_brown')
variants(btn,'rect_',lambda s: nine(s,16,(192,64)))
rnd=load('round_brown')
variants(rnd,'round_',lambda s: s.resize((64,64),Image.LANCZOS))
sq=load('panel_brown_dark')
variants(sq,'square_',lambda s: nine(s,22,(64,64)))
nine(load('panel_brown_dark_corners_a'),30,(192,64)).save(O+'panel_grey.png')
# barras: relleno verde/rojo/dorado y fondo
def bar(n,g=None):
    s=load(n); s=s.rotate(90,expand=True) if s.height>s.width else s   # 32x64 -> 64x32 horizontal
    s=nine(s,14,(96,16)) if False else s.resize((96,16),Image.LANCZOS)
    return grade(s,*g) if g else s
bar('progress_transparent').save(O+'bar_back.png')
bar('progress_green').save(O+'bar_green.png')
bar('progress_red').save(O+'bar_red.png')
g=bar('progress_white'); a=np.array(g).astype(float); a[...,0]*=1.0; a[...,1]*=0.72; a[...,2]*=0.28; Image.fromarray(a.clip(0,255).astype('uint8'),'RGBA').save(O+'bar_yellow.png')

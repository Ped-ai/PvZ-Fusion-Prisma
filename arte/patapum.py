#!/usr/bin/env python3
"""Arte de la Paraplanta Patapum -> arte/pata_*.png, al doble de tamaño que el juego.
Como las demás fusiones de la Paraplanta: su misma silueta con la piel de la Patatapum, más la antena y las piedras de esta.
Uso: patapum.py <carpeta>, con los sprites volcados (Umbrellaleaf/, PotatoMine/)."""
import os,sys
from PIL import Image,ImageDraw,ImageFilter
import numpy as np
V=sys.argv[1].rstrip('/')+'/'; AQUI=os.path.dirname(os.path.abspath(__file__))+'/'
K=2
def abre(d,n):
    i=Image.open(f'{V}{d}/{n}.png').convert('RGBA'); return i.resize((i.width*K,i.height*K),3)
def tenir(im,T):
    """Cada brillo del original pasa al color que le toca en la tabla (brillo, color)."""
    a=np.asarray(im).astype(float); l=a[...,:3].max(2); o=np.zeros_like(a)
    for c in range(3): o[...,c]=np.interp(l,[t[0] for t in T],[t[1][c] for t in T])
    o[...,3]=a[...,3]; return Image.fromarray(o.astype('uint8'))
HOJA=[(0,(12,8,2)),(45,(46,28,4)),(90,(92,60,8)),(130,(136,94,16)),(165,(168,121,26)),(200,(204,157,50)),(230,(232,196,98)),(255,(250,230,160))]
TALLO=[(0,(14,9,2)),(60,(84,58,16)),(120,(150,112,40)),(180,(206,166,80)),(215,(232,200,116)),(245,(247,226,156)),(255,(255,250,225))]
def pon(c,i,x,y,ox,oy): c.alpha_composite(i,(round(ox+x*100*K-i.width/2),round(oy-y*100*K-i.height/2)))
def cuerpo():
    """El tallo de la Paraplanta en color patata, con las piedras de la Patatapum al pie. Lienzo de 3 x 2.8, suelo a .3 de abajo."""
    c=Image.new('RGBA',(300*K,280*K)); ox,oy=150*K,250*K
    for n,x,y,r in (('2c',-.42,.20,0),('4c',.48,.20,0)): 
        i=abre('PotatoMine','PotatoMine_rock'+n); pon(c,i.resize((int(i.width*.62),int(i.height*.62)),3).rotate(r,expand=True,resample=3),x,y,ox,oy)
    t=abre('Umbrellaleaf','Umbrellaleaf_body'); u=np.asarray(tenir(t,TALLO)).astype(float); q=np.asarray(t).astype(float)
    mx,mn=q[...,:3].max(2),q[...,:3].min(2); yy,xx=np.mgrid[0:t.height,0:t.width]  # los ojos, que son lo único sin color, se quedan como están
    w=np.clip((.5-(mx-mn)/np.maximum(mx,1))/.25,0,1)*((yy>.5*t.height)&(yy<.72*t.height)&(xx>.2*t.width)&(xx<.8*t.width))
    w=np.maximum(w,np.clip((110-mx)/40,0,1)*(w.max()>0)*((yy>.5*t.height)&(yy<.72*t.height)&(xx>.2*t.width)&(xx<.8*t.width)))[...,None]
    g=q.copy(); g[...,:3]=mx[...,None]*np.array([1,.97,.9]); u=u*(1-w)+g*w; u[...,3]=q[...,3]
    pon(c,Image.fromarray(u.astype('uint8')),0,1.03,ox,oy)
    for n,x,y,r,e in (('6a',-.72,.06,200,.8),('3a',.70,.07,190,.8),('5a',-.34,-.04,0,.8),('1a',.02,-.06,190,.95),('6b',.36,-.03,0,.85)):
        i=abre('PotatoMine','PotatoMine_rock'+n); pon(c,i.resize((int(i.width*e),int(i.height*e)),3).rotate(r,expand=True,resample=3),x,y,ox,oy)
    return c
def antena(roja):
    """Bola y varilla. Lienzo de 2.4 x 2.6; la bola, en el centro de los 2.4 de arriba."""
    L=240*K; c=Image.new('RGBA',(L,260*K)); m=L//2; b=abre('PotatoMine','PotatoMine_light1')
    d=ImageDraw.Draw(c); x0,x1,y0,y1=m-17*K,m+17*K,m+40*K,m+104*K
    d.rounded_rectangle((x0,y0,x1,y1),6*K,fill=(20,16,14,255))
    for x in range(x0+5*K,x1-5*K):
        v=(x-x0-5*K)/(x1-x0-10*K); g=int(np.interp(v,(0,.3,.55,1),(150,250,215,120))); d.line((x,y0,x,y1-5*K),fill=(g,g,g,255))
    if roja:
        h=Image.new('RGBA',c.size); r=72*K; ImageDraw.Draw(h).ellipse((m-r,m-r,m+r,m+r),fill=(255,50,40,200)); h=h.filter(ImageFilter.GaussianBlur(11*K)); h.alpha_composite(c); c=h
        a=np.asarray(b).astype(float); l=a[...,:3].mean(2); o=a.copy()
        for ch,v in enumerate(((20,120,236,255,255),(0,0,28,150,255),(0,0,20,135,250))): o[...,ch]=np.interp(l,(0,60,150,215,250),v)
        b=Image.fromarray(o.astype('uint8'))
    c.alpha_composite(b,(m-b.width//2,m-b.height//2)); return c
def enterrada():
    """Lo que asoma mientras está bajo tierra: la bola apagada entre las piedras. Lienzo de 3.6 x 2.8, suelo a .4 de abajo."""
    c=Image.new('RGBA',(360*K,280*K)); ox,oy=180*K,240*K
    def piedra(n,x,y,r,e):
        i=abre('PotatoMine','PotatoMine_rock'+n); pon(c,i.resize((int(i.width*e),int(i.height*e)),3).rotate(r,expand=True,resample=3),x,y,ox,oy)
    for p in (('2c',-.72,.34,0,.85),('4c',.74,.34,0,.85),('4b',0,.42,0,.85)): piedra(*p)
    a=antena(False); pon(c,a,0,.95,ox,oy)
    for p in (('3b',-.30,.20,16,1),('4b',.34,.18,-6,.75),('6a',-1.15,.12,203,.95),('5b',-.72,.02,6,.95),('1a',-.22,-.04,193,1),('5a',.22,-.06,0,.95),('6b',.72,.0,0,1),('3a',1.14,.12,194,.9)): piedra(*p)
    return c
POS={1:(.60,1.45),2:(-.65,1.73),7:(1.24,2.32),3:(-1.03,2.47),6:(.98,2.82),4:(-.84,3.26),5:(.58,3.21)}
LUZ=(.06,3.72)   # centro del lienzo de la antena: el mismo en ParaplantaPatapum.cs
if __name__=='__main__':
    hojas={i:tenir(abre('Umbrellaleaf',f'Umbrellaleaf_leaf{i}'),HOJA) for i in POS}; b=cuerpo()
    for i,h in hojas.items(): h.save(f'{AQUI}pata_hoja{i}.png')
    b.save(AQUI+'pata_cuerpo.png'); enterrada().save(AQUI+'pata_tierra.png'); antena(False).save(AQUI+'pata_luz0.png'); antena(True).save(AQUI+'pata_luz.png')
    W,A=720*K,640*K; c=Image.new('RGBA',(W,A)); ox,oy=W//2,A-40*K  # montada, para la carta y el cursor
    pon(c,b,0,1.1,ox,oy)
    for i in (5,4,6,3,7,2,1): pon(c,hojas[i],*POS[i],ox,oy)
    pon(c,antena(True),*LUZ,ox,oy); c.crop((95*K,125*K,625*K,630*K)).save(AQUI+'pata_vista.png')

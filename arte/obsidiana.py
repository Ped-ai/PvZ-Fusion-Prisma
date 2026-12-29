# Convierte la nuez mecánica rosada en obsidiana: facetas de cristal, púas y metal oscuro.
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFilter
D=sys.argv[1]; OUT=sys.argv[2]
W,H=800,960; MX,MY,MW,MH=100,250,600,680
rng=np.random.default_rng(11)
def carga(i): 
    c=Image.new('RGBA',(W,H)); c.alpha_composite(Image.open(f'{D}/SuperMachineNut_yuan{i}.png').convert('RGBA').resize((MW,MH),Image.LANCZOS),(MX,MY)); return np.array(c).astype(float)
base=carga(1)
yy,xx=np.mgrid[0:H,0:W]
# facetas (Voronoi) comunes a los tres estados
P=[]
while len(P)<58:
    p=rng.uniform([MX+30,MY+10],[MX+MW-30,MY+MH-5])
    if all((p[0]-q[0])**2+(p[1]-q[1])**2>62**2 for q in P) or rng.random()<.002: P.append(p)
P=np.array(P)
d=np.stack([(np.hypot(xx-p[0]+.35*(yy-p[1]),(yy-p[1])*.62)) for p in P]); o=np.argsort(d,0)[:2]
id1=o[0]; d1=np.take_along_axis(d,o[:1],0)[0]; d2=np.take_along_axis(d,o[1:2],0)[0]; borde=d2-d1
ang=rng.uniform(0,2*np.pi,len(P)); tono=rng.uniform(-.24,.22,len(P))
grad=((xx-P[id1,0])*np.cos(ang[id1])+(yy-P[id1,1])*np.sin(ang[id1]))/60
def rampa(l,cols):
    l=np.clip(l,0,1)*(len(cols)-1); i=np.minimum(l.astype(int),len(cols)-2); f=(l-i)[...,None]; c=np.array(cols,float); return c[i]*(1-f)+c[i+1]*f
ROSA=[(24,6,28),(72,14,62),(138,30,96),(206,66,132),(255,168,206)]
AZUL=[(12,10,34),(34,26,84),(66,54,150),(116,102,214),(206,198,255)]
def pua(dr,x,y,ang,l,w,cols,esc=1):
    a=np.radians(ang); u=np.array([np.cos(a),-np.sin(a)]); n=np.array([-u[1],u[0]]); b=np.array([x,y],float); l*=esc
    t=b+u*l; z=b-u*l*.35; bi=z+n*w*.5; bd=z-n*w*.5; mi=b+u*l*.42+n*w*.56; md=b+u*l*.36-n*w*.52; c=b+u*l*.22+n*w*.05
    f=lambda ps,col: dr.polygon([tuple(q) for q in ps],fill=col+(255,))
    cont=[bi,mi,t,md,bd]
    dr.line([tuple(q) for q in cont],fill=(8,4,14,255),width=15,joint='curve')
    f([bi,mi,t,c],cols[0]); f([bd,md,t,c],cols[1]); f([bi,c,bd],cols[2])
    f([mi,t,b+u*l*.55+n*w*.18],cols[3])
    dr.line([tuple(c),tuple(t)],fill=cols[3]+(255,),width=3)
CR=[(150,44,112),(66,16,66),(44,10,50),(238,130,184)]; CA=[(84,70,168),(34,26,88),(22,16,58),(170,158,240)]
# x,y,ángulo,largo,ancho,color ; detrás
TR=[(395,320,97,300,92,CR),(300,335,113,265,84,CA),(480,350,76,290,90,CR),(250,400,130,250,88,CA),(530,430,56,280,88,CR),(225,480,152,222,84,CA),(570,520,30,235,84,CR),(350,315,106,215,60,CR),(445,315,86,200,58,CA),(200,620,168,185,76,CA),(590,650,10,195,78,CA),(210,780,186,190,82,CR),(580,790,-4,205,84,CA)]
DE=[(150,900,146,150,84,CR),(640,900,36,150,84,CR),(300,935,104,130,92,CR),(485,938,78,120,88,CR),(215,915,122,175,92,CA),(570,920,60,180,92,CA),(390,945,93,85,84,CA)]
ROTAS={1:{},2:{0:.72,4:.5,7:.6},3:{0:.45,1:.55,3:.45,4:.35,7:.4,8:.5,10:.4}}
def capa(ps,rot):
    k=2; im=Image.new('RGBA',(W*k,H*k)); dr=ImageDraw.Draw(im)
    for j,(x,y,a,l,w,c) in enumerate(ps): pua(dr,x*k,y*k,a,l*k,w*k,c,rot.get(j,1))
    return im.resize((W,H),Image.LANCZOS)
def estado(i):
    m=carga(i); r,g,b,al=[m[...,j] for j in range(4)]; mx=m[...,:3].max(-1); mn=m[...,:3].min(-1); sat=(mx-mn)/np.maximum(mx,1)
    lum=(r*.35+g*.4+b*.25)/255
    amar=(r>150)&(g>120)&(b<g*.8)
    rosa=(r>b*1.12)&(sat>.28)&~amar; azul=(b>r*1.12)&(sat>.22)&~amar
    ce=lambda M,n:np.array(Image.fromarray((M*255).astype('uint8')).filter(ImageFilter.MaxFilter(n)).filter(ImageFilter.MinFilter(n)))>127
    amar=ce(amar,35)
    rosa=ce(rosa,1)|((ce(rosa,45))&(lum>.62)&~amar&(yy<460)&(np.hypot(xx-280,yy-370)<60))|((ce(rosa,45))&(lum>.55)&(yy>600)&~amar)
    rosa=rosa|((((xx-292)/42)**2+((yy-372)/62)**2<1)&(al>200)&(xx>268+ (yy-330)*-.15)&(sat<.35)&(lum>.4))
    s=lambda M:np.array(Image.fromarray((M*255).astype('uint8')).filter(ImageFilter.MedianFilter(5)).filter(ImageFilter.GaussianBlur(1)))/255.
    R,A=s(rosa),s(azul); cu=np.clip(R+A,0,1)
    suave=np.array(Image.fromarray((np.clip(lum,0,1)*255).astype('uint8')).filter(ImageFilter.GaussianBlur(5)))/255.
    det=lum-suave
    vol=np.where(R>A,(suave-.18)*1.5,(suave-.12)*1.7)
    luz=.22*(1-(yy-MY)/MH)-.10*np.abs((xx-380)/300)
    l=vol*.72+luz+tono[id1]+grad*.15+det*1.6
    cl=tono[id1]>tono[o[1]]; l=l+np.clip(1-borde/5,0,1)*np.where(cl,.26,-.16)
    col=rampa(l,ROSA)*R[...,None]+rampa(l,AZUL)*A[...,None]
    met=np.clip(m[...,:3]*np.array([.62,.52,.74]),0,255); met[amar]=np.clip(m[...,:3][amar]*np.array([1.06,.92,1.0]),0,255)
    c=col+met*(1-cu)[...,None]
    if i>1: # grietas encendidas siguiendo las aristas
        sel=rng2.random(len(P))<(.16 if i==2 else .36); br=np.clip(1-borde/(3.2 if i==2 else 4.2),0,1)*(sel[id1])*cu
        c=c*(1-br[...,None])+np.array([255,120,190])*br[...,None]
        ha=np.array(Image.fromarray((br*255).astype('uint8')).filter(ImageFilter.GaussianBlur(9)))/255.*cu
        c=np.clip(c+ha[...,None]*np.array([150,30,90]),0,255)
    nuez=Image.fromarray(np.dstack([np.clip(c,0,255),al]).astype('uint8'),'RGBA')
    f=capa(TR,ROTAS[i]); ct=Image.fromarray(al.astype('uint8')).point(lambda v:255 if v>150 else 0).filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(1)); cn=Image.new('RGBA',(W,H),(8,4,14,0)); cn.putalpha(ct); f.alpha_composite(cn); f.alpha_composite(nuez)
    # brillo de vidrio
    br=Image.new('L',(W,H)); q=ImageDraw.Draw(br); q.polygon([(255,560),(285,500),(300,640),(272,700)],fill=120); q.polygon([(312,470),(322,455),(326,540),(316,560)],fill=0)
    bl=Image.new('RGBA',(W,H),(255,225,245,0)); bl.putalpha(Image.fromarray((np.array(br.filter(ImageFilter.GaussianBlur(3)))*cu).astype('uint8'))); f.alpha_composite(bl)
    f.alpha_composite(capa(DE,{} if i<3 else {1:.6,3:.6})); z=np.array(f).astype(float); lim=940-62*np.abs((xx-395)/330)**2.2+7*np.sin(xx/23.)  # base redondeada con contorno
    z[...,:3]*=np.clip((lim-yy)/9,0,1)[...,None]*.96+.04; z[...,3]*=np.clip(lim-yy+1,0,1); return Image.fromarray(z.astype('uint8'))
res=[]
for i in (1,2,3):
    rng2=np.random.default_rng(5); c=estado(i); c.save(f'{OUT}/skin{i}.png'); res.append(c)
S=Image.new('RGBA',(W*3,H),(120,170,70,255))
for j,c in enumerate(res): S.alpha_composite(c,(j*W,0))
S.resize((1500,600),Image.LANCZOS).convert('RGB').save(f'{OUT}/muestra.png')

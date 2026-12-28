"""Comparación de dos ejecutables locales. Requiere numpy y Pillow."""
from pathlib import Path
from PIL import Image
import csv, numpy as np, re, sys, subprocess, xml.etree.ElementTree as xml
base, candidate=map(lambda x:Path(x).resolve(),sys.argv[1:3])
dst=Path("target/lineas-eval")
dst.mkdir(parents=True,exist_ok=True)

def sample(svg):
    root=xml.parse(svg)
    path=next(e.attrib['d'] for e in root.iter() if e.tag.endswith('}path') and e.get('fill')=='#000000')
    assert not re.search(r'[^MLCZ0-9., \-]',path)
    pts=[]
    for op,values in re.findall(r'([MLC])([^MLCZ]*)',path):
        a=np.array([float(v) for v in re.findall(r'-?\d+(?:\.\d+)?',values)]).reshape(-1,2)
        if op=='M':
            cur=a[0]; continue
        t=np.linspace(0,1, max(12,int(np.linalg.norm(cur-a[-1])*3)))[:,None]
        if op=='C':
            b,c,d=a
            pts.append((1-t)**3*cur+3*t*(1-t)**2*b+3*t*t*(1-t)*c+t**3*d)
        else:pts.append((1-t)*cur+t*a[-1])
        cur=a[-1]
    return len(pts),np.concatenate(pts)

def run(k,kind,m,phase,exe,suffix):
    label=f'{kind}-{k:03}'
    png=dst/(label+'.png')
    svg=dst/(label+suffix+'.svg')
    def center(x):
        t=(x-20)/216
        return 130+phase+m*(x-128)+(0 if kind=='recta' else
          (6*np.sin(t*2*np.pi) if kind=='onda' else 12*(1-np.abs(2*t-1))))
    y,x=np.mgrid[:260,:256]+.5
    mask=(x>=20)&(x<236)&(abs(y-center(x))<=15)
    Image.fromarray(np.where(mask,0,255).astype('uint8')).convert('RGB').save(png)
    subprocess.run([str(exe),str(png),str(svg),'--preset','binary','--mode','spline','--precision','3'],stdout=subprocess.DEVNULL,check=True)
    n,p=sample(svg)
    xs=np.arange(26,231,.5)
    diffs=[]
    for sign in [-1,1]:
        u,v=p.T
        keep=(u>21)&(u<235)&((v-center(u))*sign>0)
        idx=np.argsort(u[keep])
        assert np.ptp(u[keep])>205
        diffs.extend(np.interp(xs,u[keep][idx],v[keep][idx])-center(xs)-sign*15)
    return n,np.mean(np.square(diffs))**.5,max(abs(np.array(diffs))),svg.stat().st_size

rng=np.random.default_rng(int(sys.argv[3]) if len(sys.argv)>3 else 50261)
rows=[]
for kind in ['recta','onda','esquina']:
    for k in range(40):
        args=(k,kind,rng.uniform(-.81,.81),rng.random())
        rows.append([kind,k,*run(*args,base,'A'),*run(*args,candidate,'B')])
    matrix=np.array([r[2:] for r in rows if r[0]==kind])
    print(kind,'segmentos, RMSE px, pico px, bytes (medias A y B)',np.round(matrix.mean(axis=0),4),'peor error B',round(matrix[:,6].max(),3))
with (dst/'resultados.csv').open('w',newline='') as f:
    csv.writer(f).writerows([['tipo','id','segmentosA','rmseA','maxA','bytesA','segmentosB','rmseB','maxB','bytesB'],*rows])

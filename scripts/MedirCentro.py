"""Regresión de líneas centrales. Ejecutar desde la raíz con Python, NumPy y Pillow."""
from pathlib import Path
import xml.etree.ElementTree as ET
import csv,re,subprocess,sys
from tempfile import TemporaryDirectory
import numpy as np
from PIL import Image
cli=Path(sys.argv[1] if len(sys.argv)>1 else 'target/release/vectorkai-cli.exe').resolve()
out=Path('target/ejes')
out.mkdir(parents=True,exist_ok=True)
rows=[]
y,x=np.mgrid[:256,:256]+.5
with TemporaryDirectory() as tmp:
    src=Path(tmp)/'entrada.png'
    svg=Path(tmp)/'salida.svg'
    for deg in range(0,180,6):
        angle=np.deg2rad(deg)
        forward=np.array([np.cos(angle),np.sin(angle)])
        normal=np.array([-forward[1],forward[0]])
        t=(x-128)*forward[0]+(y-128)*forward[1]
        d=(x-128)*normal[0]+(y-128)*normal[1]
        for width in (3,5,9,17):
            gray=255*np.clip(np.hypot(np.maximum(0,abs(t)-92),d)-width*.5+.5,0,1)
            inv=deg%12==6
            Image.fromarray(np.uint8(255-gray if inv else gray)).save(src)
            if svg.exists():svg.unlink()
            subprocess.run([cli,src,svg,'--centerline']+(['--invert-ink'] if inv else []),check=True,stdout=subprocess.DEVNULL)
            paths=ET.parse(svg).findall('.//{*}path')
            p=np.array([float(n) for v in paths for n in re.findall(r'[\d.]+',v.attrib['d'])]).reshape(-1,2)-128
            rows.append([deg,width,len(paths),len(p),max(abs(p@normal)),np.ptp(p@forward)])
with (out/'mediciones.csv').open('w',newline='') as f:
    csv.writer(f).writerows([['angulo','ancho','rutas','puntos','errorMaxPx','longitudProyectadaPx'],*rows])
a=np.array(rows)
print('Una sola ruta:',int(sum(a[:,2]==1)),'de',len(a))
print('Máxima distancia al eje:',np.max(a[:,4]),'px. Longitud proyectada mínima:',np.min(a[:,5]),'de 184 px')
print('Peor caso:',a[a[:,4].argmax()])

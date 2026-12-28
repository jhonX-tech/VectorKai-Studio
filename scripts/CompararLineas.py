"""Genera un visor autocontenido de los SVG de la prueba de MedirLineas.py."""
from pathlib import Path
import csv, json, re, xml.etree.ElementTree as ET
d=Path('target/lineas-eval')
rows=list(csv.DictReader((d/'resultados.csv').open()))
for row in rows:
    for key in ['A','B']:
        svg=d/f"{row['tipo']}-{int(row['id']):03}{key}.svg"
        path=next(e.attrib['d'] for e in ET.parse(svg).iter() if e.tag.endswith('}path') and e.get('fill')=='#000000')
        assert re.fullmatch(r'[MLCZ0-9., \-]+',path)
        row[key]=path
html="""<!doctype html><html lang=es><meta charset=utf-8><meta name=viewport content="width=device-width,initial-scale=1">
<title>VectorKai · Laboratorio de líneas</title><style>
*{box-sizing:border-box}body{background:#121316;color:#f4f3f2;font:16px/1.5 Segoe UI,Arial;margin:4% auto;width:min(1120px,92%)}
b{color:#ff904f}h1{font-size:clamp(32px,5vw,56px);line-height:1.1;letter-spacing:-.04em;margin:22px 0}p{color:#babdc7;max-width:76ch}
section,nav{display:flex;gap:20px;align-items:center}nav{flex-wrap:wrap;margin:28px 0}article{flex:1;background:#202126;border-radius:14px;padding:18px;min-width:0}
select,input,button{font:inherit;background:#25262b;padding:8px;color:white;border:1px solid #555;border-radius:8px;accent-color:#fe7529}
svg{background:#fff;width:100%;border-radius:8px;margin:12px 0;display:block;cursor:crosshair}path{fill:#222438}article+article path{fill:#cf530b}
small{color:#c3c6d2}button{cursor:pointer}footer{color:#c3c6d2;margin-top:20px} @media(max-width:700px){section{display:block}article{margin-bottom:16px}}
</style><body>
<b>VectorKai Studio &nbsp; / &nbsp; Beta 0.5.1</b>
<h1>Reconocimiento de líneas</h1>
<p>Compara la misma silueta exportada por ambos motores. Las vistas usan los trazados SVG originales en colores distintos para identificar cada versión.</p>
<nav><select id="tipo" aria-label="Familia"><option>recta</option><option>onda</option><option>esquina</option></select>
<label>Caso <select id="caso"></select></label><label>Zoom <input type=range min=1 max=20 value=1 id="zoom"></label><button id="reset">Centrar</button></nav>
<section><article>0.5.0 · Anterior<svg viewBox="0 0 256 260"><path/></svg><small></small></article>
<article><b>0.5.1 · Entrenado</b><svg viewBox="0 0 256 260"><path/></svg><small></small></article></section>
<footer>Haz clic sobre un borde para ampliarlo en ambas vistas. Los segmentos corresponden al contorno negro. El error mide la desviación vertical respecto a la geometría de referencia en píxeles.</footer>
<script>
const rows=DATA, t=document.querySelector('#tipo'), c=document.querySelector('#caso'), z=document.querySelector('#zoom'), views=document.querySelectorAll('svg')
for(let i=0;i<40;i++)c.add(new Option(i+1,i))
let x=128,y=130
function show(){let row=rows[t.selectedIndex*40+Number(c.value)]
 views.forEach((v,i)=>{let k=i?'B':'A';v.setAttribute('viewBox',[x-128/z.value,y-130/z.value,256/z.value,260/z.value].join(' '));v.firstElementChild.setAttribute('d',row[k]);v.nextElementSibling.textContent=row['segmentos'+k]+' segmentos · RMSE '+Number(row['rmse'+k]).toFixed(3)+' px · Pico '+Number(row['max'+k]).toFixed(3)+' px'})}
function reset(){x=128;y=130;z.value=1;show()}
views.forEach(v=>v.onclick=e=>{let p=new DOMPoint(e.clientX,e.clientY).matrixTransform(v.getScreenCTM().inverse());x=p.x;y=p.y;z.value=Math.max(5,+z.value);show()})
t.onchange=c.onchange=document.querySelector('#reset').onclick=reset;z.oninput=show;show()
</script></body></html>"""
Path('target/Comparador.html').write_text(html.replace('DATA',json.dumps(rows)),encoding='utf-8')

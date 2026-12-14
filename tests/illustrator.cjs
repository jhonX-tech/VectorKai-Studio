// Prueba local de la organización de capas con un documento simulado.
// Ejecutar desde la raíz con node tests/illustrator.cjs.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
// Illustrator interpreta #target. Node necesita el cuerpo sin la directiva, tanto con LF como con CRLF.
const jsx = fs.readFileSync('scripts/CapasIllustrator.jsx','utf8').replace(/^#target.*\r?\n/,'');
const svg = fs.readFileSync('pruebas/Diseno.svg','utf8');
const groups = [...svg.matchAll(/<g id="([^"]+)"/g)].map(m=>m[1]);
assert.equal(groups.length,19);

function run(names, text, expected, labels) {
    const alerts = [], created = [];
    const exported = [...text.matchAll(/<g id="([^"]+)"/g)].map(m=>m[1]);
    const src = {
        fullName: {name:'Diseno.svg', exists:true, open:mode=>mode==='r', read:()=>text, close(){}},
        artboards:[{artboardRect:[11,700,971,160]}],
        documentColorSpace:'RGB',
        pageItems:names.map((name,i)=>({
            name, geometricBounds:[11+i,700-i,71+i,660-i],
            duplicate(layer, placement) {
                assert.equal(placement,'first');
                assert.ok(!layer.content);
                layer.content = name;
                return {
                    geometricBounds:[5,12,65,-28],
                    translate(x,y,art,patterns,gradients,strokes) {
                        assert.ok(art && patterns && gradients && strokes);
                        assert.equal(x,i-5); assert.equal(y,528-i);
                    }
                };
            }
        }))
    };
    const app = {
        activeDocument:src,
        documents:{length:1, add(space,w,h) {
            assert.deepEqual([space,w,h],['RGB',960,540]);
            const layers = [{}];
            layers.add=()=>{layers.unshift({});return layers[0]};
            const dest = {layers, artboards:[{artboardRect:[0,h,w,0]}],activate(){}};
            created.push(dest);
            return dest;
        }}
    };
    vm.runInNewContext(jsx,{app,ElementPlacement:{PLACEATBEGINNING:'first'},alert:s=>alerts.push(s)});
    assert.equal(alerts.length,1);
    assert.equal(created.length,expected,alerts[0]);
    if(expected) {
        assert.ok(alerts[0].includes(exported.length+' capas'));
        const layers=created[0].layers;
        assert.deepEqual(layers.map(x=>x.name),exported.map(x=>(labels && labels[x]) || x.replaceAll('-',' ')).reverse());
        assert.ok(layers.every(x=>x.content));
    }
}
run(groups.slice().reverse(),svg,1);
run(groups.map(x=>'obj-'+x.slice(-3)),svg,1);
run(groups.slice(1),svg,0);
run(groups.slice(1),svg.replace(/<g id="Fondo-001"[\s\S]*?<\/g>/,''),1);
run(groups,'<svg><g id="color-1"></g></svg>',0);
const copy = 'layer-' + 'a'.repeat(32);
const custom = '<svg><g id="Circulo-005" data-shapes="1" data-lock="1"></g>' +
    '<g id="Fondo-001" inkscape:label="Luz &amp; color" data-name="1" data-shapes="2"></g>' +
    '<g id="'+copy+'" inkscape:label="Duplicado" data-shapes="1" data-name="1"></g></svg>';
run([copy,'Fondo-001','obj-005'],custom,1,{'Fondo-001':'Luz & color',[copy]:'Duplicado'});
run([copy,'obj-001','obj-005'],custom,0);
console.log('Simulación de Illustrator correcta');

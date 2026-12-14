#target illustrator
// VectorKai Studio Beta 0.1. Ejecutar con el SVG recién abierto en Illustrator.
// Solo lee el original y duplica el contenido en un documento sin guardar.
(function () {
    function fail(message) { throw new Error(message); }
    function readGroups(src) {
        var file = src.fullName;
        if (!file || !/\.svg$/i.test(file.name) || !file.exists)
            fail("Abre primero el SVG que guardaste en el modo Illustrator de VectorKai.");
        file.encoding = "UTF-8";
        if (!file.open("r")) fail("No se pudo leer el SVG abierto.");
        var text;
        try { text = file.read(); } finally { file.close(); }
        var groups = [], match;
        var re = /<g\s+([^>]+)>/g;
        while ((match = re.exec(text)) !== null) {
            var attr = match[1];
            var key = /(?:^|\s)id="([a-zA-Z0-9_-]+)"/.exec(attr);
            if (!key || !/\sdata-shapes="[1-9][0-9]*"/.test(attr)) fail("Faltan identificadores de VectorKai.");
            var id = key[1];
            var standard = /^(?:Fondo|Circulo|Cuadrado|Rectangulo|Hexagono|Contorno|Sombra)(?:-Degradado)?-(\d+)$/.exec(id);
            if (!standard && !/^(?:layer-[0-9a-f]{32}|capa-[a-z0-9-]+)$/.test(id)) fail("Grupo de origen desconocido.");
            var label = /\sinkscape:label="([^"]+)"/.exec(attr);
            var name = id.replace(/-/g, " ");
            if (label && (/\sdata-name="1"/.test(attr) || !standard))
                name = label[1].replace(/&quot;/g,'"').replace(/&lt;/g,"<").replace(/&gt;/g,">").replace(/&apos;/g,"'").replace(/&amp;/g,"&");
            groups.push({name:id, label:name, number:standard && /\sdata-shapes="1"/.test(attr) ? standard[1] : null});
        }
        if (!groups.length || groups.length !== (text.match(/<g /g) || []).length)
            fail("Usa un SVG original de VectorKai con objetos separados. El trazado clásico conserva su propia agrupación.");
        return groups;
    }

    function locate(src, groups) {
        var items = src.pageItems;
        // Priorizar el grupo completo. El objeto individual sólo es válido si contiene una figura.
        var byId = {};
        for (var k = 0; k < groups.length; k++) {
            var g = groups[k];
            if (byId[g.name]) fail("Hay identificadores duplicados.");
            byId[g.name] = g;
            if (g.number) byId["obj-" + g.number] = g;
        }
        for (var i = 0; i < items.length; i++) {
            var name = String(items[i].name || "").replace(/[_ ]/g, "-");
            var group = byId[name];
            if (!group || !group.name) continue;
            if (name === group.name || !group.item) group.item = items[i];
        }
        for (var j = 0; j < groups.length; j++) {
            if (!groups[j].item)
                fail("Illustrator no conservó todos los nombres. Puedes seguir editando los grupos del SVG abierto.");
            groups[j].bounds = groups[j].item.geometricBounds;
        }
    }

    try {
        if (!app.documents.length) fail("Abre primero un SVG de VectorKai en Illustrator.");
        var src = app.activeDocument;
        var groups = readGroups(src);
        locate(src, groups);
        var board = src.artboards[0].artboardRect;
        var dest = app.documents.add(src.documentColorSpace, board[2] - board[0], board[1] - board[3]);
        var target = dest.artboards[0].artboardRect;
        // SVG enumera de fondo a frente. Cada nueva capa aparece encima.
        for (var k = 0; k < groups.length; k++) {
            var group = groups[k];
            var layer = k === 0 ? dest.layers[0] : dest.layers.add();
            layer.name = group.label;
            var copy = group.item.duplicate(layer, ElementPlacement.PLACEATBEGINNING);
            var b = copy.geometricBounds;
            var dx = target[0] + group.bounds[0] - board[0] - b[0];
            var dy = target[1] + group.bounds[1] - board[1] - b[1];
            if (Math.abs(dx) + Math.abs(dy) > 0.001)
                copy.translate(dx, dy, true, true, true, true);
        }
        dest.activate();
        alert("VectorKai creó " + groups.length + " capas. Revisa el documento nuevo y guárdalo como .ai.");
    } catch (error) {
        alert("VectorKai\n" + error.message + "\nEl SVG original se conserva.");
    }
}());

VectorKai Studio Beta 0.5.2 · Producción para Windows x64
=======================================================

Abre VectorKai.exe. En Inicio pulsa Producción, o usa Archivo → Producción en el editor. El atajo inicial es Ctrl + Mayús + B. Esta beta mantiene el motor de trazado 0.14.0 y el formato VKP. No necesita conexión para vectorizar, generar copias ni exportar.

Primer recorrido
----------------

1. Abre Geometría desde Inicio y espera a que aparezca el vector. En Comparar, arrastra la división o usa Alt + izquierda/derecha. Alt + Inicio la centra.
2. En Capas, oculta lo que no quieras exportar. Para reducir nodos de una zona, selecciona su capa y usa Optimizar nodos. Revisa la curva a gran aumento. Ctrl + Z deshace el cambio.
3. Abre Producción → Corte DXF. Indica el ancho del lienzo completo en milímetros, incluyendo márgenes. La altura conserva la proporción. El ejemplo de 960 × 600 a 200 mm de ancho mide 125 mm de alto.
4. El naranja identifica líneas abiertas y el azul repeticiones. Omitir duplicados actúa sobre polilíneas coincidentes con la misma secuencia de vértices, incluso invertidas. No detecta solapamientos parciales. Cerrar huecos une con una recta extremos a 0,2 mm o menos en rutas con tres o más vértices. Puede cerrar líneas intencionadamente abiertas. Revisa el contador y la vista previa. Ninguna opción cambia el VKP.
5. El DXF usa LWPOLYLINE con unidades en mm, origen inferior izquierdo y una capa por forma. Aproxima curvas mediante segmentos con aplanamiento de 0,15 px en coordenadas de origen. No conserva rellenos ni grosores. También exporta el fondo si está visible. No controla el plotter. Importa al 100 %, verifica medidas y haz una prueba física antes de producir.

Lotes SVG
---------

Arrastra imágenes PNG, JPG, BMP o WebP al área de la lista. También puedes seleccionarlas desde Añadir imágenes. Indica una carpeta de salida y pulsa Convertir a SVG. El lote usa los parámetros del editor y el motor local sin OCR, ComfyUI ni edición posterior. Se ejecuta un archivo cada vez. Detener espera a que termine el actual.

Si dos entradas tienen el mismo nombre base, el primer SVG creado se conserva y los siguientes se omiten. Usa otra carpeta o cambia el nombre para obtener ambas versiones. Vuelve a ejecutar para reintentar fallos sin sobrescribir los éxitos. Cerrar Producción vacía la cola.

Color PNG
---------

Exporta un ZIP de PNG transparentes a tamaño original. Agrupa por color RGB visible y conserva los solapamientos, incluso las partes cubiertas por otros objetos. Todos los degradados van juntos en Gradients.png. Es una separación por objeto para edición. No simula tintas físicas, sobreimpresión, tramas ni CMYK. Admite de 1 a 32 grupos y los límites PNG de 8192 px por lado y 32 MP.

Mi espacio
----------

Guarda y aplica perfiles XML de parámetros de vectorización. Aplicar un perfil con una imagen abierta solicita otra vectorización. Guarda antes el VKP si necesitas conservar una versión. Elige Ctrl + Mayús + B, D o K para abrir Producción. La cifra RAM corresponde al proceso de la interfaz, sin el motor de consola.

Las copias automáticas están activadas al iniciar por primera vez. Cada minuto se comprueban cambios pendientes mientras el editor está activo y estable. No se guarda un trazo sin terminar. Un diálogo abierto, la portada o una conversión pueden aplazar la copia. La compresión de documentos grandes puede pausar la interfaz. Copia local permite crear una instantánea inmediata.

Recuperar VKP abre una copia desde %LOCALAPPDATA%\VectorKai Studio\Studio05\Recovery. Guarda el proyecto recuperado con otro nombre fuera de esa carpeta. Se conserva una instantánea actualizable por documento abierto. Las copias incluyen la imagen original y no se purgan automáticamente. Revisa el espacio y elimina las que ya no necesites. Desactivar las copias no borra las existentes.

Las opciones de IA y conversión avanzada de Illustrator siguen siendo opcionales. Las instalaciones 0.4 y 0.5 usan carpetas distintas y comparten preferencias anteriores. No elimines la carpeta de preferencias si quieres mantener tu configuración.
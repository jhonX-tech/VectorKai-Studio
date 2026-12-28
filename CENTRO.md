# VectorKai Studio 0.5.2 · Línea central

La versión 0.5.2 mantiene el clasificador entrenado en 0.5.1 y añade un modo geométrico independiente para pasar de trazos gruesos a ejes. La extracción usa la imagen original y no las ediciones posteriores del vector.

## Probar en cinco pasos

1. Abre [Trazos.png](pruebas/Trazos.png) del [paquete de muestras](https://github.com/jhonX-tech/VectorKai-Studio/releases/download/v0.5.2-beta/VectorKai-0.5.2-Muestras.zip) en VectorKai.exe y espera a que termine la vectorización inicial.
2. Pulsa Ctrl + Mayús + B o entra en Archivo → Producción → Línea central.
3. Pulsa Calcular eje. El umbral 128 es un punto de partida. Si faltan zonas claras aumenta el umbral. Si aparecen manchas redúcelo. Para tinta clara sobre fondo oscuro activa Invertir tinta y vuelve a calcular.
4. Activa Ver original para comparar. Crear versión añade el eje al historial de hasta 12 versiones. Si ya hay doce, guarda primero un VKP para conservar la más antigua. Ctrl + Mayús + S guarda el proyecto y Ctrl + S guarda el SVG.
5. Si necesitas DXF, abre Producción → Corte DXF, indica el ancho del lienzo y deja desactivado el cierre de huecos para mantener las líneas abiertas. Comprueba la escala y los movimientos antes de usar una máquina.

## Límites

El algoritmo binariza según luminosidad y transparencia, aplica adelgazamiento de Zhang-Suen y recorre cada arista del esqueleto. Convierte el resultado en polilíneas SVG con trazo oscuro de 1 px y sin relleno. Ajusta la dirección y recupera extremos en rectas aisladas largas. Conserva bucles cerrados. No recupera presión ni orden manual de los trazos. Los cruces se dividen por ramas y pueden incluir conexiones cortas. Los puntos sueltos y áreas compactas pueden desaparecer. Las fotos, los fondos ruidosos y las figuras rellenas pueden generar ramificaciones. La entrada admite hasta 12 MP y 16 000 px por lado. Se limita el resultado a 20 000 rutas y un millón de puntos de esqueleto.

## Consola y validación

    .\vectorkai-cli.exe entrada.png eje.svg --centerline --binary-threshold 128
    .\vectorkai-cli.exe blanco.png eje-inverso.svg --centerline --invert-ink

Elige una salida nueva. La conversión central no sobrescribe un SVG existente. El motor de consola conserva el número de paquete 0.14.0.

En scripts/MedirCentro.py se generan 120 rectas con extremos redondos, 30 ángulos, grosores de 3, 5, 9 y 17 px y polaridad alternada. Todas dieron un único recorrido de dos puntos. Desviación perpendicular máxima de 0,5 px respecto a la recta ideal. La longitud proyectada mínima fue 182 px para una referencia de 184. No son cifras de precisión para dibujos reales. Muestras/mediciones.csv contiene los resultados. Para reproducir la evaluación desde las fuentes, compila y ejecuta python scripts/MedirCentro.py con Pillow y NumPy.

El ejemplo Comparar.html contiene la imagen y las rutas del SVG, con color y grosor ajustados para visualizar el eje. No se ha realizado una prueba física en plotter, láser ni CNC.

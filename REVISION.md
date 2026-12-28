# VectorKai Studio Beta 0.5.2

[Cómo extraer líneas centrales y validar sus rutas](CENTRO.md)

# VectorKai Studio 0.5.1

[Entrenamiento, límites y validación del reconocimiento de rectas](LINEAS.md)

# VectorKai Studio Beta 0.5.0

[Guía de las funciones nuevas](PRODUCCION.md). Conserva las correcciones de exportación segura y lotes de la revisión local 0.4.2.

# VectorKai Studio Beta 0.4.2 · jhonX-tech

13 de diciembre de 2026 · Pluma y edición de nodos para Windows x64

- **Ayuda → Licencias** permite consultar MIT, Apache 2.0 y los avisos de terceros sin conexión. Las pruebas comparan los textos del visor con los archivos del proyecto en español, inglés, chino simplificado y japonés. La versión portátil y el instalador incluyen los tres archivos.

- **P** crea líneas abiertas con grosor y contornos cerrados con relleno. Cada trazado ocupa una capa. La herramienta **N** permite insertar, convertir y eliminar nodos, y modificar el grosor de una línea.
- La prueba de interfaz comprueba el borrador en los cuatro idiomas, la cancelación, la protección de capas bloqueadas, el historial, la selección por contorno, la transparencia PNG y la reapertura de un proyecto VKP. La división de una curva Bézier se verifica en 101 posiciones. El ejemplo de círculo conserva su degradado y recupera su geometría original al deshacer.
- La verificación de AI reabre con VectorCraft la versión moderna y la clásica de una curva sin relleno. Se comprueban el grosor, el color, las ocho capas y los cuatro degradados. Sigue pendiente la comprobación en Adobe Illustrator.
- Los proyectos con trazos abiertos requieren 0.4.2 o posterior. [Ver la herramienta](pruebas/Pluma.png).

# VectorKai Studio Beta 0.4.1 · jhonX-tech

13 de diciembre de 2026 · Parche de interfaz para Windows x64

- Se reprodujo la excepción de ContextMenuStrip al cerrar el globo. El menú de idiomas se conserva hasta cerrar la ventana. Los menús temporales de capas y paleta se liberan una vez entregado el clic.
- La prueba de interfaz pulsa el globo, elige y cancela opciones, verifica la persistencia y repite el cambio desde Ajustes en los cuatro idiomas.
- La herramienta T añade y modifica líneas de texto en el lienzo. La revisión OCR conserva la opción de corregir solo la transcripción. Se prueba la creación sin OCR, la edición de una línea reconocida, el historial, la reapertura del proyecto y la exportación con tipografía.
- Se mantiene el motor de trazado de la beta 0.4. Los nuevos proyectos que incluyen estilo de texto requieren 0.4.1 o posterior.

# VectorKai Studio Beta 0.4 · jhonX-tech

13 de diciembre de 2026 · Windows x64 · Motor Rust 0.14.0

## Geometría y degradados

El clasificador selecciona un perfil de trazado y calibra la decisión entre tinta plana y degradado. El código geométrico determina las figuras. Para obtener un triángulo se estiman los extremos del contorno y se ajustan tres rectas a sus píxeles. Las intersecciones dan los vértices. Se compara el área y la distancia al borde antes de aceptar el polígono. Un triángulo recortado puede conservarse como un trazado si el ajuste falla.

Se entrenó con 2 112 muestras sintéticas. Las 384 nuevas corresponden a seis series de 64. Se calibró el umbral de degradado en 0,61 con 1 280 diseños. Las pruebas siguientes usan otras semillas de los mismos generadores. No miden la precisión en fotografías, marcas desconocidas ni imágenes con compresión fuerte.

| Serie de control | Perfil | Figura | Relleno | Error máximo |
| --- | ---: | ---: | ---: | ---: |
| Círculo plano | 32/32 | 32/32 | 32/32 | 0,968 px |
| Círculo lineal | 32/32 | 32/32 | 32/32 | 0,950 px |
| Círculo radial | 32/32 | 32/32 | 32/32 | 0,880 px |
| Triángulo plano | 32/32 | 32/32 | 32/32 | 1,709 px |
| Triángulo lineal | 32/32 | 32/32 | 32/32 | 1,700 px |
| Triángulo radial | 32/32 | 32/32 | 32/32 | 1,701 px |

Para los círculos se toma el mayor entre la distancia al centro esperado y la variación del radio. Para cada vértice original se calcula la distancia al vértice más cercano del polígono exportado. Se comprueba el tipo de relleno y que esté aplicado al objeto. La prueba no cuantifica el error cromático de cada parada.

- En los otros 480 diseños sintéticos, 476 perfiles, 480 estructuras de relleno y 360 de las 360 geometrías evaluables fueron correctos. El perfil falló en cuatro sombras. La beta 0.3.1 había acertado en 477 perfiles con el ajuste personal. Esta distribución usa solo muestras sintéticas.
- Validación general del selector de perfiles en el entrenamiento, 187/200. Serie sintética adicional, 234/250. El control de 224 diseños que imprime el entrenador se solapa con parte de las series de diseño y no debe sumarse a ellas.
- Sin transcripciones, preferencias ni modelos de siluetas personales en el instalador ni en el repositorio.

## Repetir las pruebas

En Windows, desde la raíz del proyecto y después de descargar las dependencias de Rust con la primera compilación.

~~~powershell
.\Compilar.ps1 -Offline -Pruebas
.\scripts\Entrenar.ps1
.\scripts\ValidarFormas.ps1
.\scripts\ValidarDisenos.ps1 -IncluirValidacion
.\scripts\ValidarDisenos.ps1 -IncluirValidacion -Nuevos
.\scripts\ValidarDisenos.ps1 -Control
.\scripts\CrearInstalador.ps1 -Probar
python -B tests\test_comfy.py
node tests\illustrator.cjs
~~~

El entrenamiento regenera los datos bajo target\entrenamiento y deja el modelo compilado intacto. El archivo control04\resultados.csv contiene las 192 mediciones. Para incorporar un modelo nuevo, consulta [README](README.md).

## Aplicación y distribución

- Pasaron 47 pruebas del núcleo y cinco de formatos, la revisión de formato Rust, Clippy y la prueba de interfaz fuera de pantalla. Se comprobó OCR de Windows en español y la apertura y edición de proyectos VKP.
- El ejemplo Geometría genera tres círculos, tres polígonos de tres puntos y un fondo. Hay dos degradados lineales y dos radiales. Se comprobaron las siete capas y los cuatro degradados tras reabrir los AI moderno y clásico con VectorCraft. También pasaron los cuatro archivos de Diseño y Capas visibles y el ejemplo moderno de Texto. Falta validar la interpretación en Adobe Illustrator.
- El script para Illustrator y el puente opcional para ComfyUI se probaron mediante simulaciones. Se necesita un conversor VectorCraft separado para AI moderno. El modo AI 7 clásico tiene limitaciones de transparencia y caracteres.
- El instalador en español usa la cuenta de Windows actual y crea accesos opcionales. La prueba aislada verifica la extracción, los hashes, los accesos, el rechazo de sobrescritura y la desinstalación con y sin archivos modificados. Omite el registro del sistema y no instala permanentemente el programa. El ejecutable está sin firma digital.

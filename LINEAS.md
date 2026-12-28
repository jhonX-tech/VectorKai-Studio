# VectorKai Studio Beta 0.5.1 · Reconocimiento de rectas

La red de contornos se genera en el motor Rust de vectorización. El nuevo árbol de decisión local, de 207 nodos, interviene en la primera simplificación del modo Spline. Reconoce tramos rectos con escalones de píxeles y ajusta la posición de vértices internos mediante regresión, con desplazamiento de hasta 0,75 px. Conserva las uniones terminales abiertas. El renderizador de pantalla, los modelos de perfiles y el OCR se mantienen separados.

## Cómo probarlo

Abre una imagen PNG de alto contraste, selecciona el perfil blanco y negro y el ajuste de curvas Spline con tolerancia de 0,9 px. Exporta a SVG y revisa las diagonales con la herramienta de nodos. Para reproducir exactamente el banco usa la consola con --preset binary --mode spline --precision 3 y sin --editable. La interfaz puede aplicar reconocimiento de objetos adicional. El modelo se activa desde epsilon 0,75 en Spline, para intervalos con al menos 33 muestras y cuerda entre 24 y 4096 px. Para preservar más detalle baja la tolerancia a 0,55. Los modos píxel y polígono no usan el árbol.

Se reconocen bordes de regiones. Una franja gruesa seguirá teniendo dos bordes. La conversión de un dibujo al trazo central de una sola línea es una tarea diferente.

## Validación

Se entrenó el árbol con 32 000 tramos sintéticos equilibrados, semilla 510031, y se reservaron 8 000 de la misma distribución, semilla 908197. Incluyen peldaños, ruido, arcos, ondas, picos y esquinas. Se seleccionaron casos ambiguos de desviación máxima entre 0,54 y 1,35 px después del filtro geométrico. No representan todas las imágenes. El conjunto de 8 000 se consultó durante el desarrollo.

En la decisión inicial de simplificar un tramo completo con epsilon 0,9 se aceptaron 2838 de 4000 rectas frente a 76 con la regla previa. Los falsos positivos pasaron de 196 a 213 sobre 4000 no rectas. El árbol aislado aceptó 3068 rectas y 18 no rectas. La integración conserva el criterio anterior y establece un límite adicional de desviación para decisiones nuevas. Esta medición no equivale a precisión global del programa.

## Comparación completa PNG a SVG

Se usaron 120 imágenes de desarrollo (semilla 50261) para corregir el sesgo de extremos. La evaluación final usa 120 imágenes nuevas (semilla 771923), con 40 bandas de cada clase. Cada imagen es de 256 × 260 px. Se miden los dos bordes del trazado negro en el intervalo interior x de 26 a 230,5 cada medio píxel. No se evalúan los extremos verticales. El RMSE es la raíz del promedio de los errores verticales al cuadrado, calculada por imagen y después promediada.

| Familia | RMSE 0.5.0 | RMSE 0.5.1 | Segmentos anteriores | Segmentos nuevos |
|---|---:|---:|---:|---:|
| Rectas | 0,3027 px | 0,0648 px | 314,525 | 21,150 |
| Ondas | 0,3090 px | 0,2697 px | 277,950 | 178,575 |
| Esquinas | 0,3184 px | 0,1884 px | 278,300 | 23,125 |

En la segunda tanda, 116 imágenes mejoraron su RMSE y cuatro quedaron iguales a tolerancia 1e-7. Un RMSE menor no garantiza mejorar cada punto. En el desarrollo se observó un error puntual de 1,705 px en una esquina. Antes de usar para corte, comprueba picos, curvas suaves y escala. No hay validación externa con escaneos reales etiquetados ni con plotters físicos.

## Reproducir en PowerShell

Desde las fuentes de esta versión, con Rust y Python con NumPy y Pillow para la medición, ejecuta los comandos siguientes. Sustituye la ruta de la versión anterior por la de tu equipo.

    New-Item -ItemType Directory target -Force
    rustc --edition=2021 -O scripts/EntrenarLineas.rs -o target/lineas.exe
    ./target/lineas.exe target/replica.rs
    (Get-FileHash target/replica.rs).Hash -eq (Get-FileHash crates/vectorkai-core/src/line_model.rs).Hash
    ./Compilar.ps1 -Pruebas
    python scripts/MedirLineas.py ../VK05/vectorkai-cli.exe ./vectorkai-cli.exe 771923
    python scripts/CompararLineas.py

El motor conserva la versión de paquete 0.14.0. Identifica esta compilación por la versión 0.5.1 del programa y el manifiesto SHA256SUMS. El modelo está compilado dentro del ejecutable de consola. No se necesitan pesos externos, conexión ni GPU.

# VectorKai Studio · Beta 0.5.2

**De un diseñador para diseñadores.** Convertí un PNG, JPG, WebP o BMP en un SVG editable en tu PC. Ajustá los colores por capa, retocá las curvas con la pluma y guardá el proyecto para continuar después. El trazado funciona sin conexión y sin cuenta.

**From a designer, for designers.** Turn a PNG, JPG, WebP or BMP into an editable SVG on your PC. Recolor individual layers, refine curves with the pen tool, and save your project for later. Tracing works offline without an account.

**Windows 10 / 11 · x64** &nbsp; · &nbsp; [Instalador / Installer](https://github.com/jhonX-tech/VectorKai-Studio/releases/download/v0.5.2-beta/VectorKai-0.5.2-Setup-x64.exe) &nbsp; · &nbsp; [Portátil / Portable ZIP](https://github.com/jhonX-tech/VectorKai-Studio/releases/download/v0.5.2-beta/VectorKai-0.5.2-portatil-x64.zip) &nbsp; · &nbsp; [SHA-256](https://github.com/jhonX-tech/VectorKai-Studio/releases/download/v0.5.2-beta/SHA256SUMS.txt)

[![Apoyar VectorKai en Ko-fi / Support VectorKai on Ko-fi](.github/ko-fi.svg)](https://ko-fi.com/jhonxtech)

| 1 · Vectorizar / Trace | 2 · Capas / Layers | 3 · Pluma / Pen |
| :---: | :---: | :---: |
| [![Comparación entre los píxeles del original y el SVG](pruebas/01-Vectorizar.png)](pruebas/01-Vectorizar.png) | [![Variantes de color de una misma ilustración](pruebas/02-Capas.png)](pruebas/02-Capas.png) | [![Edición del contorno de un ojo con curvas Bézier](pruebas/03-Curvas.png)](pruebas/03-Curvas.png) |

[Instalación](#instalar-la-beta-052) · [English quick start](#english-quick-start) · [Licencias](#licencias) · [Reportar un fallo / Report a bug](https://github.com/jhonX-tech/VectorKai-Studio/issues)

## Línea central · Centerline tracing

![El eje naranja sobre cada trazo original](pruebas/Comparar.png)

Abrí la [imagen de prueba](pruebas/Trazos.png) y elegí **Archivo → Producción → Línea central**. Pulsá **Calcular eje** y después **Crear versión** para editar los recorridos sin relleno. En los cruces pueden aparecer varias ramas. Revisá el resultado y la escala antes de cortar.

Open the [sample image](pruebas/Trazos.png) and choose **File → Production → Centerline**. Select **Trace centerline**, then **Create version**. Intersections can split into several paths. Check the paths and physical scale before cutting.

- [Línea central y uso desde consola](CENTRO.md)
- [Lotes SVG, corte DXF, separación RGB y recuperación](PRODUCCION.md)
- [Entrenamiento y evaluación del reconocimiento de rectas](LINEAS.md)

## English quick start

1. On 64-bit Windows 10 or 11 with .NET Framework 4.8, run the installer or unzip the portable edition into a new folder and open **VectorKai.exe**. These beta builds are unsigned. Check the SHA-256 file before running them. If an older 0.5 beta is installed, use a separate portable folder or uninstall that version before installing this one.
2. Choose **English** from the globe menu. Drag in a logo or try the geometry sample. Compare the original with the trace, then change a color in **Layers**.
3. Press **P** to draw a path, **N** to edit nodes, or **T** to add text. Save a **VKP** project to keep editing in VectorKai. Export **SVG** to work in another vector editor.

VectorKai is free and open source under your choice of [MIT](LICENSE-MIT) or [Apache 2.0](LICENSE-APACHE). [Supporting development on Ko-fi](https://ko-fi.com/jhonxtech) is optional. All features are available to everyone.

## Comunidad

VectorKai es el primer proyecto de **jhonX-tech** para la comunidad de diseño gráfico. Podés ayudar [compartiendo una idea o un fallo](https://github.com/jhonX-tech/VectorKai-Studio/issues) o [invitándome a un café](https://ko-fi.com/jhonxtech). Los aportes son voluntarios y todas las funciones están disponibles para todos.

## Guía en español


Vectorizador local de PNG, JPG, BMP y WebP a SVG editable. El motor de trazado está escrito en Rust y la interfaz en C# para Windows. Puedes usar la aplicación sin internet, cuentas, créditos ni servidores de IA.

**Automático** e **Illustrator** están activos al iniciar. [Inicio](pruebas/Inicio.png) · [Editor](pruebas/Illustrator.png) · [Capas](pruebas/Capas.png) · [Imagen de prueba](pruebas/Diseno.png) · [SVG con seis degradados](pruebas/Diseno.svg)

![Inicio de VectorKai](pruebas/Inicio.png)

## Licencias

© 2026 jhonX-tech. Puedes usar el código de VectorKai bajo la [licencia MIT](LICENSE-MIT) o la [licencia Apache 2.0](LICENSE-APACHE), a tu elección. La expresión SPDX del proyecto es `MIT OR Apache-2.0`.

Consulta [Ayuda → Licencias](pruebas/Licencias.png) para leer los textos originales sin conexión. Las dependencias externas conservan sus propias licencias. Los [avisos de terceros](THIRD-PARTY-NOTICES.txt) identifican los paquetes de Cargo.lock, sus versiones y los términos correspondientes.

## Instalar la beta 0.5.2

Windows 10 u 11 de 64 bits con .NET Framework 4.8. Elige una de estas opciones.

- **Asistente**. Abre **VectorKai-0.5.2-Setup-x64.exe**. Elige si quieres accesos en Inicio y en el escritorio. La instalación se guarda en %LOCALAPPDATA%\Programs\VectorKai Studio Beta 0.5. Si ya tienes la beta 0.5 instalada, usa la edición portátil en una carpeta independiente o retira la versión anterior antes de ejecutar este instalador. Conserva tus archivos VKP en Documentos.
- **Portátil**. Extrae **VectorKai-0.5.2-portatil-x64.zip** en una carpeta nueva y abre **VectorKai.exe**. Mantén los archivos juntos.
- **Código fuente**. Sigue [Compilar y comprobar](#compilar-y-comprobar). Los ejecutables se distribuyen aparte del repositorio.

[Ver el asistente de instalación](pruebas/Asistente.png). Esta distribución está sin firma digital. Compara el SHA-256 del archivo con el indicado en SHA256SUMS.txt. Para desinstalar usa Aplicaciones instaladas de Windows. Puedes conservar tus proyectos en Documentos. Al retirar la beta se conservan los proyectos, las preferencias y los archivos modificados.

## Dibujar con la pluma

Abre **Geometría.png** en Inicio y espera a que aparezca el vector. Pulsa **P** o elige la pluma situada entre la flecha y la **T**. La barra superior permite elegir el color y un grosor de 0,5 a 64 px para las líneas abiertas.

1. Haz clic para colocar un punto. Arrastra al colocar el siguiente para crear una curva Bézier. Mantén **Mayús** para ajustar la dirección a múltiplos de 45° o **Alt** al arrastrar para sacar un solo tirador.
2. Usa **Retroceso** o el botón derecho para retirar el último punto. **Ctrl + Z** y **Ctrl + Y** deshacen y rehacen puntos del borrador. **Esc** cancela el dibujo.
3. Con dos puntos o más, pulsa **Intro** o **Terminar** para crear una línea sin relleno. Con tres o más, pulsa **Cerrar** o toca el primer punto para crear una figura con relleno sólido. Cada trazado se guarda en una capa independiente. Pulsa **P** para empezar otro.
4. Pulsa **N** y selecciona la figura. Haz doble clic en su borde para insertar un nodo sin cambiar la curva. Selecciona un nodo y usa **S** para suavizarlo, **C** para convertirlo en esquina o **Supr** para eliminarlo. También puedes usar el clic derecho. Los extremos de una línea abierta no admiten suavizado automático. Deben quedar al menos dos puntos en una línea y tres en una figura cerrada.
5. Haz clic derecho con la línea seleccionada para ajustar el **Grosor del trazo**. Para cambiar el color, usa la muestra en **Capas**. Termina el dibujo antes de guardar o exportar. Los proyectos VKP con trazos abiertos requieren VectorKai 0.4.2 o posterior.

![Pluma con controles de color, grosor y cierre](pruebas/Pluma.png)

## Idiomas y editor de texto

Cambia entre español, inglés, chino simplificado y japonés desde el globo de Inicio o en **Ajustes → Idioma**. El idioma se guarda en tu cuenta de Windows. Los idiomas de reconocimiento óptico de caracteres dependen de los paquetes de Windows.

1. Abre una imagen y espera a que termine el trazado. Pulsa **T** o abre **Capas → Editor de texto**.
2. En **Capa de texto**, selecciona **Nuevo texto** o una línea compatible. Escribe hasta 256 caracteres. Elige una fuente instalada, altura, color y negrita. **Aplicar al lienzo** crea una capa centrada o recompone la línea seleccionada. Una fuente diferente puede cambiar el ancho y el aspecto de las letras.
3. Pulsa **N** y arrastra el interior de las letras para moverlas. **Ctrl + Z** recupera el estado anterior. Guarda un **VKP** para seguir editando el texto en esta versión. Las versiones anteriores pueden rechazar proyectos con estos nuevos atributos.
4. **Capas → Revisar texto** permite corregir la transcripción sin redibujar los contornos. Desde ese diálogo usa **SVG** o **Illustrator AI** para exportar una copia con texto editable. Los botones habituales de guardado conservan las curvas. Para mantener la tipografía al cambiar de equipo, instala también la fuente en el equipo de destino.

Las líneas artísticas, giradas, ocultas, bloqueadas o con rellenos complejos conservan sus contornos. Si no hay texto reconocido, se puede crear una línea nueva o usar **Marcar como texto** en la selección de capas compatibles.

![Editor de texto](pruebas/EditorTexto.png)

## Prueba las nuevas figuras

1. Abre **Geometría.png** desde Inicio y deja activados **Automático** e **Illustrator**.
2. En **Capas**, selecciona uno de los tres triángulos. Ocúltalo con el icono del ojo para comprobar que es independiente. Vuelve a mostrarlo y pulsa la muestra de color para editar el relleno.
3. Exporta el [ejemplo en SVG](pruebas/Geometria.svg). Tiene tres círculos, tres triángulos de tres vértices, un fondo y cuatro degradados. También puedes exportar AI 7 clásico. El AI moderno requiere tu propio conversor VectorCraft.

![Círculos y triángulos en capas independientes](pruebas/GeometriaCapas.png)

El motor reconoce triángulos de distintos ángulos y orientaciones. Si el contorno se aleja de tres lados rectos, conserva el trazado. Consulta las [pruebas y limitaciones](REVISION.md). Si encuentras un fallo, comparte una muestra que tengas permiso para publicar, la versión de Windows, el perfil elegido y el resultado esperado.

## Entrenamiento con diseños propios

El selector de perfiles reserva centros para las muestras personales de cada categoría. Se conservan los centros sintéticos. La aplicación busca de forma opcional un segundo archivo en modelos/capas.vkm junto al ejecutable. Aprende grupos de contornos a partir de siluetas, proporciones, color y posición. Se necesita más de una zona coincidente. Las composiciones diferentes, las formas unidas o la recompresión intensa pueden impedir una coincidencia.

El archivo de capas es personal. El paquete general excluye las transcripciones y las imágenes de entrenamiento. En el editor, usa **Capas → Revisar texto** para comprobar el resultado. El lector de Windows sigue disponible. Las inscripciones en arco o artísticas se guardan como curvas con texto para consultar y copiar. La exportación editable de líneas rectas puede unificar variaciones pequeñas del mismo color.

### Entrenador de capas

Después de compilar, crea una versión de tu imagen con la CLI y solicita la lista de piezas.

~~~powershell
.\vectorkai-cli.exe ejemplo.jpg ejemplo.svg --preset auto --editable
.\target\release\EntrenarCapas.exe listar ejemplo.svg
.\target\release\EntrenarCapas.exe etiquetas.tsv personal\capas.vkm
~~~

El archivo etiquetas.tsv se escribe en UTF-8 con cuatro columnas separadas por tabuladores. Cada fila contiene la ruta al SVG relativa al TSV, el tipo de grupo, su nombre o transcripción y la lista de índices separados por comas. El tipo puede ser object para una pieza, text para texto recto o art para letras en curvas o artísticas. Por ejemplo, una fila puede contener `ejemplo.svg`, `object`, `Ojo izquierdo` e `8,9`. Verifica los índices en la salida de listar. Se requieren dos grupos y tres piezas distintas por imagen. El modelo generado sustituye al archivo de salida indicado. Conserva una copia del anterior antes de integrarlo en modelos/capas.vkm. Carga otra vez la imagen para probarlo.

## Personajes, texto y dibujo

Abre **VectorKai.exe** y arrastra una imagen al editor. El reconocimiento de objetos y texto está activo de forma predeterminada para nuevas vectorizaciones con capas. Puedes desactivarlo en **Ajustes → Reconocer objetos y texto al vectorizar** durante la sesión. Las versiones guardadas conservan la estructura de sus capas. El proceso por lotes de VectorKai.bat y la CLI siguen usando el trazador de Rust.

### Personajes

Prueba [Personaje.vkp](pruebas/Personaje.vkp) y abre **Capas**. Oculta un ojo, cambia el color del cuerpo o pulsa **F2** para corregir un nombre. Izquierda y derecha corresponden a la posición en la pantalla. En dibujos frontales se busca una pareja de ojos, se compara con los rasgos centrales y se identifican las piezas compatibles con cara, boca, nariz, mejillas y cuerpo. Si varias partes están conectadas pueden seguir en una sola pieza. Las formas inciertas mantienen su agrupación de origen.

### Texto

1. Abre [Texto.vkp](pruebas/Texto.vkp) o carga [Rotulo.png](pruebas/Rotulo.png). Ve a **Capas → Revisar texto** y compara cada línea con el recorte original. Puedes corregirla, copiarla o dejarla vacía para conservar únicamente los trazados. **Aplicar** actualiza la transcripción y el nombre de la capa. Guarda el proyecto para conservarlos.
2. Si faltan palabras, selecciona las capas de una línea con **Ctrl + clic**. Haz clic derecho y elige **Marcar como texto…**. Escribe la frase. Usa figuras visibles del mismo color y opacidad, sin transformar ni bloquear. Esta operación se puede deshacer con **Ctrl + Z**.
3. Para editar las letras con el teclado en otro programa, elige la fuente y la negrita en **Revisar texto**. Los botones **SVG** e **Illustrator AI** aplican la corrección y exportan una copia con texto real. [Ver ejemplo SVG](pruebas/Texto.svg) · [Ver panel](pruebas/Revisar.png).
4. Los botones habituales de exportación mantienen las letras en curvas. El documento original y los proyectos VKP también conservan los contornos. La copia de texto editable usa una fuente aproximada, ajustada al espacio de la línea. Revisa la tipografía y el espaciado. Las figuras bloqueadas, transformadas, con degradados o de varios colores quedan como curvas. Las ocultas se excluyen de la exportación.

Se usa el OCR instalado en Windows, con preferencia por el idioma de la interfaz. Si falta un lector compatible, sigue disponible la entrada manual. El OCR puede fallar en fuentes decorativas, texto pequeño, rotado o de bajo contraste. Revisa siempre precios, teléfonos y nombres. Los nombres de las capas y la transcripción se guardan en los archivos del proyecto y en los SVG de esas capas. Los proyectos con transcripciones requieren Studio 0.3 o posterior.

### Motor gráfico

[**KaiEngire_for_vector 0.1**](KaiEngire_for_vector/README.md) controla el dibujo del vector en el lienzo, las consultas de selección y el PNG. Consulta **Ayuda → Motor gráfico**. En la flecha de **Guardar SVG**, **Exportar PNG a 2×…** genera una imagen al doble del tamaño original por lado con un límite de 8192 píxeles por lado y 32 megapíxeles en total. Oculta el fondo antes de exportar si quieres transparencia.

## Probar la beta en un minuto

Abre **VectorKai.exe** y pulsa **Abrir proyecto**. Selecciona [pruebas/Diseno.vkp](pruebas/Diseno.vkp). **Versiones** muestra dos variantes. Edita el degradado de **Sol** y desbloquea **Hexágono**. Guarda con otro nombre para conservar el ejemplo. [Ver editor](pruebas/Studio.png).

| Acción | Atajo | Resultado |
| --- | --- | --- |
| Abrir proyecto | Ctrl + Mayús + O | Recupera la imagen incorporada, las versiones y la vista |
| Guardar VKP | Ctrl + Mayús + S | Guarda hasta 12 versiones con sus ajustes y sus SVG completos |
| Exportar AI | Ctrl + Mayús + A | Crea un .ai compatible con PDF con datos de edición de Illustrator |
| Guardar SVG | Ctrl + S | Exporta las capas visibles de la versión activa para Illustrator |
| Deshacer y rehacer | Ctrl + Z y Ctrl + Y | Recorre los cambios de la versión durante la sesión |

En una ventana estrecha, usa **Archivo → Guardar proyecto…**. Puedes soltar un proyecto en la ventana o sobre VectorKai.bat. Guarda antes de cerrar o cambiar de imagen. Cada proyecto incluye una copia PNG de la imagen cargada y conserva nodos, rellenos, degradados, orden, opacidad, nombres, bloqueos y visibilidad. También guarda el zoom y el modo de vista. La lista de acciones de Deshacer se inicia vacía al volver a abrirlo. Studio y la edición estable usan carpetas de preferencias separadas.

El programa prepara un archivo temporal y reemplaza el proyecto al terminar. Al abrir, comprueba el formato antes de sustituir la sesión. VKP 1 admite hasta 64 millones de píxeles de referencia, 128 MiB por recurso y 256 MiB descomprimidos en conjunto. Los proyectos grandes pueden tardar en abrirse. Un proyecto contiene también las capas ocultas. Para compartir solo el resultado visible, exporta AI, SVG o PNG.

## Capas y optimización

- Arrastra el nombre de una capa o usa las flechas inferiores para ordenar. Haz **Ctrl + clic** para seleccionar varias y abre **Más** o el menú contextual. **F2** cambia el nombre y **Supr** elimina la selección cuando la lista tiene el foco. Conserva al menos una capa.
- El candado protege las figuras de la capa y permite ocultarla. Cada copia tiene degradados independientes y aparece en la misma posición. Usa **N** para mover las figuras.
- **Opacidad** se aplica a cada figura de las capas elegidas. **Combinar capas** reúne las figuras seleccionadas en la posición de la capa superior. Al agrupar capas no contiguas puede variar su superposición. Para cambiar sus colores por separado, hazlo antes de combinarlas o deshaz la unión.
- **Archivo → Optimizar nodos…** trabaja sobre trazados visibles y desbloqueados. Para limitarlo a la selección, usa **Capas → Más → Optimizar nodos…**. Empieza con **0,25 px** y revisa el resultado con zoom. La barra inferior muestra los nodos eliminados. Se conservan las primitivas y se mantienen separados los contornos y huecos de las letras. Cada ejecución aplica la tolerancia a la geometría actual.
- [Estudio.vkp](pruebas/Estudio.vkp) incluye degradados, una capa oculta y una copia bloqueada al 55 % de opacidad.

## Inicio e idiomas

El encabezado muestra **Creado por jhonX-tech** con la corona y el nombre de la marca. El botón del globo en Inicio y **Ajustes → Idioma** permiten elegir Español, English, 简体中文 (chino simplificado) o 日本語 (japonés). El cambio es inmediato y conserva el diseño, las versiones, el zoom y los cambios. La preferencia se guarda en `%LOCALAPPDATA%\VectorKai Studio\idioma.txt`. Los nombres de archivos, el contenido del dibujo, los identificadores de exportación y los parámetros de la CLI permanecen intactos. Los cuadros nativos de Windows, los mensajes de servicios externos y la consola pueden usar su propio idioma.

Pulsa la **×** a la derecha del nombre de la imagen, **Archivo → Quitar imagen** o **Ctrl + W** para cerrar el trabajo. Se cancela el trazado en curso, se limpia el historial de esa imagen y se vuelve a Inicio. El archivo de origen y las exportaciones se conservan. Si hay ediciones de figuras o colores pendientes, se pide confirmación antes de quitarlas. La **×** de una miniatura solo quita esa entrada de Recientes. Para ir a Inicio y mantener el trabajo abierto, pulsa el gato de la cabecera.

## Transformar figuras

Pulsa **N** y selecciona el interior de una figura. Arrástrala para desplazarla o usa las flechas del teclado con el lienzo enfocado. Cada pulsación desplaza un píxel del documento. Con Mayús se mueve diez. La barra de la esquina superior derecha del lienzo permite reflejar horizontal o verticalmente y girar 90° en cualquiera de los dos sentidos alrededor del centro de la figura. [Ver herramientas](pruebas/Transformar.png).

Las transformaciones se aplican a la figura seleccionada, incluido su degradado. Las sombras independientes permanecen en su lugar. El tamaño de la mesa de trabajo se mantiene fijo. Comprueba que el dibujo quede dentro del lienzo antes de exportar. Puedes deshacer y rehacer los cambios con Ctrl + Z y Ctrl + Y.

## Editar el vector en VectorKai

1. En Inicio, abre **Diseño.png**. En **Capas**, pulsa el nombre del círculo para ver sus puntos. También puedes pulsar **N** o elegir la flecha debajo de la mano y hacer clic sobre una figura.
2. Arrastra un cuadrado para mover el nodo y sus tiradores. Si el tramo es una curva, selecciona el nodo y arrastra uno de los círculos naranjas para modificar la curva. Amplía con la rueda si hay puntos muy próximos. **Esc** cancela el arrastre en curso o sale de la herramienta. [Ver la edición de nodos](pruebas/Nodos.png).
3. Pulsa el recuadro de color de una capa. Puedes escribir un código HEX, elegir uno de los colores rápidos o abrir **Más colores…**. En un degradado, selecciona cada parada que quieras cambiar y pulsa **Aplicar** al terminar. Se mantiene la opacidad original. El código HEX situado a la derecha de una capa plana sirve para copiarlo. [Ver el selector](pruebas/Selector.png).
4. Usa **Ctrl + Z** y **Ctrl + Y** para deshacer o rehacer los cambios de forma y color. Verás el resultado en el lienzo y al exportar o copiar el SVG. El primer cambio incorpora el resultado al historial si aún no estaba en él. Ajustar los parámetros del motor vuelve a trazar la imagen de origen. Puedes recuperar la edición previa en **Versiones**.
5. Guarda el proyecto con **Ctrl + Mayús + S** para continuar en VectorKai Studio. Exporta un AI con **Ctrl + Mayús + A** o un SVG con **Ctrl + S** para continuar en Illustrator. Studio abre imágenes de mapa de bits y proyectos VKP.

## Espacio de trabajo de jhonX-tech

- Pulsa el gato con corona para volver a Inicio. Puedes abrir uno de los tres ejemplos o arrastrar un archivo. Cuando ya has abierto imágenes, Inicio muestra las tres más recientes de la sesión. Las miniaturas y las rutas se descartan al cerrar. Abrir otra imagen inicia un historial nuevo.
- La barra flotante permite mover, ampliar, encajar, inspeccionar contornos y alternar el fondo de vista. Las guías, la cuadrícula y la marca de la interfaz quedan fuera de los archivos exportados.
- En **Capas**, pulsa el ojo para ocultar un grupo. Con el teclado, selecciona la fila con las flechas y pulsa Espacio o Intro. Para copiar el color de una capa de relleno plano, pulsa su código hexadecimal.
- Guardar o copiar el SVG y exportar el PNG incluye solo los grupos visibles. Si ocultas todos, la exportación queda desactivada. **Mostrar todas** recupera el dibujo completo mientras sigues trabajando. Cada versión del historial recuerda su propia visibilidad. El archivo ya exportado contiene únicamente la selección que guardaste.

## Exportar a Adobe Illustrator

Abre una imagen o un proyecto VKP y comprueba las capas visibles. Pulsa **Exportar AI** en la barra superior o **Ctrl + Mayús + A**. También está en **Archivo → Exportar a Illustrator (.ai)…** y en la flecha junto a **Guardar SVG**. Puedes guardar el proyecto VKP por separado para conservar las capas ocultas y las versiones. Los textos trazados continúan como contornos editables.

### AI moderno con datos de edición

La conversión usa [VectorCraft CLI](https://github.com/storytold/vectorcraft/releases) en el equipo. La beta se probó con la versión 0.25.3 para Windows. El ZIP de Studio no incluye ese ejecutable. En otro equipo o tras actualizar VectorCraft, entra en **Ajustes → Elegir conversor AI…** y selecciona **vectorcraft-cli.exe** de una instalación de confianza. La ruta y la huella SHA-256 se guardan en la carpeta local de preferencias de Studio. Si cambia el ejecutable, selecciónalo de nuevo.

Studio pasa al conversor una copia temporal del SVG visible y usa el modo sin complementos. Comprueba el encabezado PDF, los marcadores de edición de Illustrator y el fin de archivo antes de reemplazar el destino. En el ejemplo moderno de Diseño se verificaron 19 capas, cinco trazados compuestos y seis degradados. Los resultados se comprobaron reabriendo la información editable con VectorCraft y renderizando la página con Poppler. Falta validar la importación en Adobe Illustrator. La compatibilidad exacta puede variar con el lector.

### AI 7 clásico sin conversor

**Archivo → Exportar AI 7 clásico…** usa el escritor integrado basado en la [especificación de Illustrator 7 de Adobe](https://13thmonkey.org/documentation/fonts/AI7FileFormat.pdf#page=18). Conserva capas, rellenos, curvas, huecos y degradados. En esta salida se mezclan las transparencias sobre blanco. Las sombras sobre colores, los degradados elípticos y los nombres fuera de Windows-1252 pueden verse diferentes. Usa el formato moderno para conservar transparencias y nombres internacionales.

### Flujo alternativo mediante SVG

1. Arrastra un dibujo a **VectorKai.exe**. Deja **Automático** en **Modo de trazado** e **Illustrator** en **Formato de salida**. Abre **Capas** para revisar las figuras detectadas. La barra inferior indica cuántos degradados encontró el motor.
2. Elige **Guardar SVG** y abre el archivo desde Illustrator. Usa la selección directa para ajustar los nodos de una figura o cambiar su relleno. Busca nombres como `Circulo-Degradado-006` y `Sombra-002`. El fondo se puede quitar antes de exportar. Cada sombra detectada tiene su propio degradado de opacidad.
3. Si quieres una capa nativa por grupo, con el SVG recién abierto usa **Archivo → Scripts** y elige la opción para buscar [CapasIllustrator.jsx](scripts/CapasIllustrator.jsx) en el disco. El script intenta duplicar los objetos en otro documento, respetando el orden de los grupos. Revisa ese documento y guárdalo como `.ai`. El script deja el original intacto y avisa si faltan identificadores. [Guía de scripts de Adobe](https://helpx.adobe.com/es/illustrator/desktop/automate-visualize-data/automate-actions/install-and-run-scripts.html).

Los grupos SVG se pueden editar sin ejecutar el script. La organización que muestra Illustrator al abrir el SVG puede variar. La prueba automatizada del script simula su interfaz de programación. Falta comprobarlo dentro de Illustrator.

El motor reconoce círculos, triángulos, cuadrados, rectángulos y hexágonos regulares. Los textos se convierten en contornos vectoriales. Los huecos como los de la B o el 8 pertenecen al mismo trazado compuesto. Los puntos y acentos separados pueden quedar en otro grupo. Desde la beta 0.3 se pueden agrupar los contornos reconocidos y preparar una copia con texto editable en **Capas → Revisar texto**.

El análisis de relleno reconoce transiciones lineales o radiales de dos o tres colores en figuras limpias, incluidos centros desplazados. La aplicación calcula la posición de las paradas y permite editar sus colores. Las sombras suaves, oscuras y elípticas se reconocen mejor separadas de la figura, sobre blanco o transparencia. Una sombra que cruza otros objetos, una textura o una mezcla de muchos tonos pueden requerir retoque. Si aparece **Trazado clásico**, el programa conservó el método por regiones. También puedes elegir **SVG clásico** para controlar la agrupación y los niveles de color.

## Aprender mientras trabajas

1. Abre una imagen en **Automático** y revisa el resultado. Si te gusta, guárdalo como de costumbre.
2. Si quieres cambiar el trazado, pulsa **Manual**. Se mantienen los valores que usó el motor. Ajusta el perfil, la paleta, los contornos o **Detalle avanzado**.
3. Guarda el SVG o exporta un PNG. Cuando el archivo se guarda correctamente en Manual, VectorKai aprende esos parámetros. También puedes pulsar **Aprender estos ajustes** sin exportar.
4. Vuelve a **Automático**. El panel muestra si ha reconocido la misma imagen o ha usado el ejemplo de una imagen similar. [Ver un ejemplo aprendido](pruebas/Aprendizaje.png).

El programa recuerda hasta 256 ejemplos recientes en `%LOCALAPPDATA%\VectorKai Studio\ejemplos-v1.txt`. Guarda una huella numérica, las dimensiones, once medidas y los parámetros de trazado. Las imágenes, sus nombres y sus rutas quedan fuera de esa memoria. Una nueva corrección del mismo original sustituye a la anterior. Los controles de fondo y agrupación de capas se mantienen separados para que puedas elegirlos en cada trabajo.

**Ajustes → Pausar aprendizaje local** desactiva el registro y la consulta de preferencias. Puedes reanudarlos o usar **Borrar aprendizaje…** para eliminar los ejemplos. Las versiones del historial no entrenan por sí solas. La memoria adapta las preferencias de trazado mediante ejemplos cercanos. El modelo de fábrica y las reglas geométricas se conservan.

## Primer diseño

1. Abre **VectorKai.exe** y arrastra tu imagen al lienzo. Mantén **vectorkai-cli.exe** en la misma carpeta.
2. En **Automático**, el panel muestra el perfil, la paleta y el tipo de contorno. Se analiza cada imagen nueva. Para ajustar el resultado, selecciona **Manual** y modifica los valores o elige otro perfil. Vuelve a **Automático** para analizar otra vez la imagen.
3. En **Comparar**, arrastra la línea naranja para ver el original y el trazado. Usa la rueda sobre un detalle, arrastra para desplazarte y haz doble clic para volver a encajar. El 100 % indica el encuadre completo.
4. En **SVG clásico**, con **Quitar fondo** se busca un color similar en tres esquinas y se elimina el área conectada al borde. Los colores encerrados se conservan. Si la detección falla, desactiva **Quitar fondo**.
5. Haz clic en una muestra para copiar su código. **Capas** muestra los colores y los degradados. En **Manual**, **Ajustes de trazado** permite elegir polígonos, curvas Bézier o píxeles.
6. **Añadir versión** conserva una variante tras cambiar un ajuste. El menú **Versiones** recupera hasta 12 resultados de la imagen abierta. Guarda el proyecto VKP para recuperar estas versiones más adelante. Al superar el límite se descarta la más antigua.
7. Pulsa **Guardar SVG** para conservar tu trabajo. La flecha permite exportar un AI, copiar el código o exportar un PNG con transparencia y lado mayor de 1600 píxeles. El SVG conserva sus dimensiones de origen y se puede ampliar.

| Atajo | Acción |
| --- | --- |
| P | Dibujar con la pluma |
| Intro con la pluma | Terminar una línea abierta |
| N | Editar nodos |
| S, C o Supr con un nodo seleccionado | Suavizar, convertir en esquina o eliminar |
| Esc | Cancelar el borrador o el arrastre, o salir de nodos |
| Ctrl + Z | Deshacer la última edición |
| Ctrl + Y o Ctrl + Mayús + Z | Rehacer la edición |
| C con una fila de Capas enfocada | Editar el color de la capa |
| Ctrl + O | Abrir imagen |
| Ctrl + W | Quitar imagen y volver a Inicio |
| Flechas o Mayús + flechas con la figura seleccionada | Mover 1 o 10 píxeles |
| Ctrl + S | Guardar SVG |
| Ctrl + Mayús + A | Exportar AI |
| Ctrl + Mayús + C | Copiar SVG |
| Flechas izquierda y derecha | Ajustar un deslizador o un selector enfocado |

## Qué perfil usar en Manual

| Perfil | Uso recomendado |
| --- | --- |
| Logotipo | Marcas y símbolos de color plano. Paleta automática de hasta 16 tonos. |
| Póster | Ilustraciones con sombras. La composición apilada admite varios niveles. |
| Fotografía | Simplificación por zonas de color. Puede producir muchos trazados y consumir bastante memoria. |
| Píxel art | Coordenadas enteras y contornos rectilíneos. |
| Blanco y negro | Sellos, firmas y dibujos de línea. El umbral de luz controla el corte. |

En **SVG clásico**, el modo Mosaico ajusta una sola vez las fronteras que comparten dos regiones. Apilado pinta de grueso a fino y usa el límite de colores en el nivel de detalle final. El total de colores del SVG apilado puede superar ese límite. Los degradados se aproximan con áreas de relleno y los textos quedan como contornos. El canal alfa usa un corte de 128 para distinguir píxeles visibles y transparentes.

En Automático se conserva el fondo por defecto. Puedes activar **Quitar fondo** en ambos modos. El selector de agrupación aparece en **SVG clásico**. El modo Automático también distingue la cuadrícula de píxel art de las transiciones suaves. En dibujos muy pequeños o con ruido puede ser necesario corregir el perfil a mano.

## Terminal y lotes

La CLI usa Logotipo cuando se omite el perfil, por compatibilidad. Con `--preset auto` se analiza la imagen y se respetan los parámetros que indiques explícitamente. El BAT usa Automático con salida `--editable` para cada archivo del lote y consulta tus ejemplos si el aprendizaje está activo. La CLI por sí sola solo consulta preferencias con `--preferences <ruta>`.

```powershell
.\vectorkai-cli.exe ".\dibujo.png" ".\dibujo.svg" --preset auto --editable
.\vectorkai-cli.exe ".\mi logo.png" ".\marca.svg" --preset logo --colors auto --remove-background
.\vectorkai-cli.exe ".\sello.jpg" ".\sello.svg" --preset binary --binary-threshold 145
.\vectorkai-cli.exe ".\arte.webp" ".\arte.svg" --preset poster --levels 3 --colors 12
.\vectorkai-cli.exe --help
```

La CLI escribe en la ruta indicada y puede reemplazar el SVG existente. Al arrastrar varios archivos a **VectorKai.bat** se genera un SVG junto a cada imagen y se omiten las salidas existentes. Al abrir el BAT sin archivos se inicia la interfaz.

## Compilar y comprobar

Se necesita Rust estable con Cargo, herramientas de enlace MSVC y .NET Framework 4.8 con el compilador de C# de Windows x64. Para compilar el OCR se usa Windows SDK 10 u 11 con el archivo Windows.winmd. El ejecutable compilado usa las funciones locales de Windows 10 u 11. La dependencia `image` y sus bibliotecas se usan en la CLI para leer formatos. El núcleo `vectorkai-core` se compila sin paquetes de terceros. La primera compilación requiere tener las dependencias de Cargo disponibles.

```powershell
.\Compilar.ps1
.\Compilar.ps1 -Offline -Pruebas
cargo build -p vectorkai-core --release --target wasm32-unknown-unknown
```

Para generar el instalador y la edición portátil ejecuta **.\scripts\CrearInstalador.ps1 -Probar** después de compilar. La salida está en target\distribucion052. La prueba usa una carpeta temporal sin registrar la aplicación y comprueba la instalación con y sin accesos, la desinstalación y la conservación de archivos modificados.

Cierra la aplicación antes de recompilar. La opción de pruebas ejecuta rustfmt, pruebas de Rust, Clippy y una prueba de ventana fuera de pantalla. Genera ejemplos y capturas en `target\qa`. Para compilar WebAssembly se necesita el destino de Rust correspondiente. El espacio de trabajo Rust declara MIT o Apache-2.0 en Cargo.toml. La portada y los identificadores de marca se mantienen separados del código.

El fragmento visible de la portada se incluye como recurso local en assets/Portada.png. La firma **jhonX-tech** se dibuja en gui/StudioMark.cs y se comparte con el instalador. El icono y la marca de la cabecera se dibujan desde `gui/Mascot.cs`. Para regenerar el icono después de modificar el dibujo, ejecuta lo siguiente desde la carpeta del proyecto y vuelve a compilar.

```powershell
New-Item -ItemType Directory -Path .\target -Force | Out-Null
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /define:BUILD_ICON /out:target\Icono.exe gui\Mascot.cs
.\target\Icono.exe
.\Compilar.ps1 -Offline -Pruebas
```

## Opcional para desarrolladores · Reentrenar el clasificador base

El [entrenador en Rust](crates/vectorkai-cli/examples/train_auto.rs) aprende a elegir perfil y calibra el umbral para separar tonos planos y degradados. La segmentación por color y el ajuste de curvas siguen siendo algoritmos geométricos. El clasificador de fábrica es independiente de las preferencias que guarda la interfaz.

Para añadir ejemplos, crea una carpeta con subcarpetas `logo`, `poster`, `photo`, `pixel` o `binary`. Pon en cada una imágenes PNG, JPG, BMP o WebP que se vectoricen bien con ese perfil. Puedes usar solo las clases que quieras reforzar. No incluyas otros archivos. Usa las imágenes con la orientación ya aplicada.

```powershell
.\scripts\Entrenar.ps1 -Muestras ".\mis ejemplos"
```

El entrenamiento de fábrica usa 2 112 ejemplos sintéticos. Hay 800 dibujos generales, 32 rampas de dos ejes y 896 ejemplos de texto, tinta, círculos, cuadrados, hexágonos, degradados lineales y radiales, y sombras. Además hay 384 ejemplos de círculos y triángulos con tres tipos de relleno. Para cada una de las seis series nuevas se usan las imágenes 00–63 para entrenar y 64–95 para control. Cada una de las ocho categorías anteriores del [generador](scripts/Muestras.cs) aporta 112 PNG de entrenamiento (00–47 y 68–131). Las otras 60 imágenes de cada categoría se reservan para evaluar el modelo. Los índices 156–171 son el control independiente.

El generador usa fuentes de Windows y el resultado puede variar según la instalación. El parámetro -Muestras permite sumar ejemplos propios etiquetados. El entrenador requiere las dependencias de Cargo en caché y deja el resultado en target\entrenamiento\auto_model.rs.

Para incorporar el resultado al programa, guarda una copia del modelo actual, copia el nuevo al núcleo y recompila.

```powershell
Copy-Item .\crates\vectorkai-core\src\auto_model.rs .\target\entrenamiento\anterior.rs
Copy-Item .\target\entrenamiento\auto_model.rs .\crates\vectorkai-core\src\auto_model.rs
.\Compilar.ps1 -Offline -Pruebas
.\scripts\ValidarDisenos.ps1
.\scripts\ValidarFormas.ps1
```

Usa el parámetro -IncluirValidacion en scripts\ValidarDisenos.ps1 para medir los 160 diseños iniciales. Añade -Nuevos para evaluar la segunda serie de 192 diseños. Con -Control se procesan las 128 imágenes independientes. El detalle y la comparación figuran en [REVISION.md](REVISION.md).

Para repetir la comprobación de edición de los AI, define la variable de entorno VECTORKAI_TEST_CONVERTER con la ruta completa de vectorcraft-cli.exe, ejecuta Compilar.ps1 -Offline -Pruebas y después scripts\ValidarAI.ps1. Sin conversor se comprueba el exportador clásico. El comando node tests/illustrator.cjs prueba el script opcional para SVG con una simulación de Illustrator.

## ComfyUI opcional

1. Abre la imagen en **Vectorizar**. VectorKai genera una primera versión local.
2. Si la imagen es pequeña, inicia ComfyUI en el mismo equipo en `127.0.0.1:8188`. La integración usa Python 3.10 o posterior mediante el comando `python`.
3. Abre **ComfyUI** al final del panel **Vectorizar** o en **Ajustes → ComfyUI local**. Pulsa **↻** si lo abriste antes de iniciar el servidor. Empieza con **Ampliar 2× · Lanczos**, que interpola la imagen sin instalar modelos adicionales. **Ampliar 4× · UltraSharp** requiere que ComfyUI ofrezca `4x-UltraSharp.pth`. Puede modificar detalles pequeños.
4. Pulsa **Procesar con ComfyUI**. VectorKai recibe el resultado del escalado y genera el SVG con el motor local. Abre **Versiones** para comparar los dos resultados. Guarda el que prefieras. Si el proceso falla, se conserva la versión anterior.

El panel consulta el estado al abrirse. Solo el botón de procesamiento envía la imagen al servidor local, que puede conservar archivos en sus carpetas de entrada y salida. Los dos flujos incluidos utilizan una imagen, sin instrucciones de texto. Si eliges un boceto, se envía ese archivo en lugar del original. Los resultados del preproceso quedan fuera del aprendizaje. Al cambiar los ajustes de vectorización se trabaja de nuevo sobre el original.

Para añadir otros flujos, coloca solo archivos de confianza en formato API en `workflows` y reinicia VectorKai. El panel de texto aparece si el flujo contiene `CLIPTextEncode`. Los flujos de terceros pueden tener requisitos o conexiones propios.

Lee [REVISION.md](REVISION.md) para ver los resultados medidos, las pruebas y las limitaciones.

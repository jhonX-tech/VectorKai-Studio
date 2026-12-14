# KaiEngire_for_vector 0.1

Motor gráfico 2D local de jhonX-tech para VectorKai Studio. El código C# administra el dibujo, la selección y el índice espacial. Usa GDI+ en Windows para rasterizar las curvas y componer los píxeles en CPU. El trazador de Rust sigue generando las formas vectoriales desde el original.

## Componentes

- **Renderer.cs** contiene la figura, las transformaciones, el recorte de la vista, el orden de pintura, la selección y la salida PNG. Cada documento controla la vida de sus rutas. Los filtros de visibilidad y selección se reciben desde el editor.
- **Gradient.cs** calcula los rellenos lineales y radiales, incluidos los puntos de color y su opacidad.
- **SpatialIndex.cs** organiza las figuras en una jerarquía de rectángulos. En documentos de 256 figuras o más, las vistas que cubren menos del 60 % del área usan el índice. La búsqueda por posición también lo utiliza. Las figuras candidatas recuperan el orden original antes de pintarse. Para seleccionar se recorre la lista en sentido inverso.

## Integración

El adaptador de gui/SvgPreview.cs comparte las rutas con el motor. Después de modificar una ruta o su matriz se llama a Measure y Refit. Cuando se sustituye la estructura del documento, se descarta el índice y la siguiente consulta lo vuelve a construir. El color y la visibilidad se consultan al dibujar. Las vistas pequeñas o completas pueden usar el recorrido directo.

Se compila con el resto del proyecto mediante Compilar.ps1. La prueba TestEngine en tests/UiSmoke.cs coteja el resultado con el recorrido completo y comprueba la selección de piezas superpuestas antes y después de trasladarlas. La prueba TestRecognition verifica la exportación PNG a 2×.

Esta primera versión utiliza un hilo de dibujo por escena. No incorpora un dispositivo GPU ni requiere controladores adicionales.

use crate::error::Error;

/// Etiqueta reservada para el exterior o píxeles transparentes.
pub const OUTSIDE: u32 = u32::MAX;

#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash, Default)]
pub struct Color {
    pub r: u8,
    pub g: u8,
    pub b: u8,
    pub a: u8,
}

impl Color {
    pub const fn new(r: u8, g: u8, b: u8, a: u8) -> Self {
        Self { r, g, b, a }
    }

    pub fn to_hex(&self) -> String {
        format!("#{:02x}{:02x}{:02x}", self.r, self.g, self.b)
    }

    pub fn luma(&self) -> f64 {
        0.2126 * self.r as f64 + 0.7152 * self.g as f64 + 0.0722 * self.b as f64
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash)]
pub struct PointI32 {
    pub x: i32,
    pub y: i32,
}

impl PointI32 {
    pub const fn new(x: i32, y: i32) -> Self {
        Self { x, y }
    }
}

#[derive(Debug, Clone, Copy, PartialEq)]
pub struct PointF64 {
    pub x: f64,
    pub y: f64,
}

impl PointF64 {
    pub const fn new(x: f64, y: f64) -> Self {
        Self { x, y }
    }

    pub fn dist_sq(self, other: Self) -> f64 {
        let dx = self.x - other.x;
        let dy = self.y - other.y;
        dx * dx + dy * dy
    }
}

/// Imagen RGBA en memoria (sin dependencias de I/O).
#[derive(Debug, Clone)]
pub struct ColorImage {
    pub width: u32,
    pub height: u32,
    pub pixels: Vec<u8>,
}

impl ColorImage {
    pub fn from_rgba(width: u32, height: u32, pixels: Vec<u8>) -> Result<Self, Error> {
        if width == 0 || height == 0 {
            return Err(Error::EmptyImage);
        }
        let n = u64::from(width) * u64::from(height);
        if width > i32::MAX as u32
            || height > i32::MAX as u32
            || n >= u64::from(OUTSIDE)
            || n * 4 != pixels.len() as u64
        {
            return Err(Error::InvalidDimensions {
                width,
                height,
                len: pixels.len(),
            });
        }
        Ok(Self {
            width,
            height,
            pixels,
        })
    }

    #[inline]
    pub fn get_pixel(&self, x: u32, y: u32) -> Color {
        let idx = ((y as usize) * (self.width as usize) + (x as usize)) * 4;
        Color::new(
            self.pixels[idx],
            self.pixels[idx + 1],
            self.pixels[idx + 2],
            self.pixels[idx + 3],
        )
    }
}

/// Partición plana de la imagen por regiones (una etiqueta por píxel).
#[derive(Debug, Clone)]
pub struct LabelMap {
    pub width: u32,
    pub height: u32,
    pub labels: Vec<u32>,
    pub colors: Vec<Color>,
}

impl LabelMap {
    #[inline]
    pub fn label_at(&self, x: i32, y: i32) -> u32 {
        if x < 0 || y < 0 || x >= self.width as i32 || y >= self.height as i32 {
            OUTSIDE
        } else {
            self.labels[(y as usize) * (self.width as usize) + (x as usize)]
        }
    }
}

/// Geometría ajustada de un contorno o frontera compartida.
#[derive(Debug, Clone)]
pub enum FittedGeom {
    Polyline(Vec<PointF64>),
    Beziers(Vec<[PointF64; 4]>),
}

impl FittedGeom {
    /// Inversión exacta de geometría: garantiza cero grietas en bordes compartidos.
    pub fn reversed(&self) -> Self {
        match self {
            FittedGeom::Polyline(pts) => FittedGeom::Polyline(pts.iter().copied().rev().collect()),
            FittedGeom::Beziers(curves) => {
                let mut rev = Vec::with_capacity(curves.len());
                for c in curves.iter().rev() {
                    rev.push([c[3], c[2], c[1], c[0]]);
                }
                FittedGeom::Beziers(rev)
            }
        }
    }
}

#[derive(Debug, Clone)]
pub enum PathCmd {
    MoveTo(PointF64),
    LineTo(PointF64),
    CubicTo(PointF64, PointF64, PointF64),
    Close,
}

#[derive(Debug, Clone)]
pub struct VectorShape {
    pub color: Color,
    pub region_id: u32,
    pub pixel_count: usize,
    pub level: usize,
    pub subpaths: Vec<Vec<PathCmd>>,
}

#[derive(Debug, Clone)]
pub struct VectorDoc {
    pub width: u32,
    pub height: u32,
    pub shapes: Vec<VectorShape>,
}

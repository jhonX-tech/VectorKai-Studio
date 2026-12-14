use std::fmt;

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Error {
    EmptyImage,
    InvalidDimensions { width: u32, height: u32, len: usize },
    InvalidConfig(String),
}

impl fmt::Display for Error {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        match self {
            Error::EmptyImage => write!(f, "La imagen está vacía"),
            Error::InvalidDimensions { width, height, len } => write!(
                f,
                "Dimensiones inválidas: {}x{} espera {} bytes RGBA, recibidos {}",
                width,
                height,
                (*width as usize) * (*height as usize) * 4,
                len
            ),
            Error::InvalidConfig(msg) => write!(f, "Configuración inválida: {}", msg),
        }
    }
}

impl std::error::Error for Error {}

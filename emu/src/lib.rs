pub mod contra;
pub mod cpu;
pub mod movie;
pub mod nes;
pub use nes::*;

pub fn rom_path() -> String {
    std::env::var("CONTRA_ROM").unwrap_or_else(|_| "rom/contra.nes".into())
}

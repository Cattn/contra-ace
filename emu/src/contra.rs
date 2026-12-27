use crate::nes::*;
use std::sync::Arc;

fn start(mut n: Nes) -> Nes {
    for i in 0..0x800 {
        n.ram[i] = if i & 4 != 0 { 0xFF } else { 0 };
    }
    n.resync_ppu();
    n.render = false;
    n
}

pub fn bizhawk(rom: &Arc<Rom>) -> Nes {
    let mut n = Nes::new(rom.clone(), 0, 5, 1);
    n.dmc_timer = 1012;
    start(n)
}

pub fn mesen(rom: &Arc<Rom>) -> Nes {
    offset(rom, 89325, true)
}

pub fn offset(rom: &Arc<Rom>, dots: u32, mesen: bool) -> Nes {
    let mut n = Nes::new(rom.clone(), 0, dots, 0);
    n.mesen = mesen;
    n.conflicts = mesen;
    n.odd ^= mesen;
    n.dmc_timer = if mesen { 427 } else { 1012 };
    start(n)
}

pub fn bank(n: &Nes) -> u8 {
    (n.prg_map[0] / 0x4000) as u8
}

use contraemu::*;

fn main() {
    let a: Vec<String> = std::env::args().skip(1).collect();
    let pads = movie::load(&a[0]);
    let rom = Rom::load(&rom_path());
    let mesen = a.get(3).map_or(false, |x| x == "mesen");
    let (from, count): (u32, u32) = (a[1].parse().unwrap(), a[2].parse().unwrap());
    let next = std::sync::atomic::AtomicU32::new(0);
    let out = std::sync::Mutex::new(vec![]);
    std::thread::scope(|s| {
        for _ in 0..4 {
            let (next, out, pads, rom) = (&next, &out, &pads, &rom);
            s.spawn(move || loop {
                let z = next.fetch_add(1, std::sync::atomic::Ordering::Relaxed);
                if z > count {
                    return;
                }
                let mut n = match (z, mesen) {
                    (0, true) => contra::mesen(rom),
                    (0, false) => contra::bizhawk(rom),
                    _ => contra::offset(rom, from + z - 1, mesen),
                };
                let name = match (z, mesen) {
                    (0, true) => "Mesen's own".to_string(),
                    (0, false) => "BizHawk's own".to_string(),
                    _ => (from + z - 1).to_string(),
                };
                let (mut boss, mut code, mut ending) = (None, None, None);
                for i in 0..pads.len() + 60 {
                    n.pads = pads.get(i).copied().unwrap_or([0, 0]);
                    let f = n.frame;
                    while n.frame == f && !n.jammed {
                        if n.pc < 0x2000 && code.is_none() {
                            code = Some(format!("${:04X}", n.pc));
                        }
                        n.step();
                    }
                    if n.ram[0x64] == 12 && boss.is_none() {
                        boss = Some(i);
                    }
                    if n.ram[0x18] == 6 && ending.is_none() {
                        ending = Some(i);
                    }
                }
                let show = |x: Option<usize>| x.map_or("never".to_string(), |x| format!("frame {}", x));
                out.lock().unwrap().push((z, format!("{:13} boss {:10} lives {} {} code in memory {} ending {}", name, show(boss), n.ram[0x32], n.ram[0x33], code.unwrap_or("none".into()), show(ending))));
            });
        }
    });
    let mut o = out.into_inner().unwrap();
    o.sort();
    for x in &o {
        println!("{}", x.1);
    }
}

use contraemu::*;

fn main() {
    let a: Vec<String> = std::env::args().skip(1).collect();
    let pads = movie::load(&a[0]);
    let mut n = contra::bizhawk(&Rom::load(&rom_path()));
    n.log_on = true;
    let mut o = String::new();
    let mut c = 0;
    let mut ending = None;
    for i in 0..pads.len() + 60 {
        n.pads = pads.get(i).copied().unwrap_or([0, 0]);
        let f = n.frame;
        while n.frame == f {
            n.step();
        }
        for _ in &n.log[c..] {
            o.push_str(&format!("|..|{}|{}|\n", movie::pad_str(n.pads[0]), movie::pad_str(n.pads[1])));
        }
        c = n.log.len();
        if n.ram[0x18] == 6 && ending.is_none() {
            ending = Some(i);
        }
    }
    println!("inputs {} records {} ending on frame {:?}", pads.len(), c, ending);
    std::fs::create_dir_all(std::path::Path::new(&a[1]).parent().unwrap()).unwrap();
    std::fs::write(&a[1], o).unwrap();
}

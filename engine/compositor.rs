use super::{Rgb, EFFECTS};
use std::sync::RwLock;

#[repr(C)]
#[derive(Clone, Copy)]
pub struct Layer {
    pub effect: i32,
    pub rgb: u32,
    pub blend: i32,
    pub reverse: i32,
    pub opacity: f64,
    pub start: f64,
    pub end: f64,
    pub from: f64,
    pub to: f64,
    pub delay: f64,
    pub zone_start: f64,
    pub zone_end: f64,
}
static LAYERS: RwLock<Vec<Layer>> = RwLock::new(Vec::new());
#[no_mangle]
pub unsafe extern "C" fn layers(buffer: *const Layer, count: i32) {
    let mut current = LAYERS.write().unwrap();
    current.clear();
    if !buffer.is_null() && (1..=64).contains(&count) {
        current.extend_from_slice(std::slice::from_raw_parts(buffer, count as usize));
    }
}
pub fn read() -> std::sync::RwLockReadGuard<'static, Vec<Layer>> {
    LAYERS.read().unwrap()
}
pub fn sample(layers: &[Layer], x: f64, t: f64) -> Rgb {
    let mut out = [0.; 3];
    for l in layers {
        if !(0..13).contains(&l.effect) || x < l.zone_start || x > l.zone_end {
            continue;
        }
        let u = (t - l.delay).rem_euclid(1.);
        if u < l.start || u > l.end {
            continue;
        }
        let phase = (u - l.start) / (l.end - l.start).max(0.001);
        let alpha = (l.opacity * (l.from + (l.to - l.from) * phase)).clamp(0., 1.);
        let local = (x - l.zone_start) / (l.zone_end - l.zone_start).max(0.001);
        let rgb = [(l.rgb >> 16) & 255, (l.rgb >> 8) & 255, l.rgb & 255].map(|c| c as f64);
        let top =
            EFFECTS[l.effect as usize](if l.reverse != 0 { 1. - local } else { local }, phase, rgb);
        for j in 0..3 {
            let a: f64 = out[j];
            let b = top[j];
            let target = match l.blend {
                1 => (a + b).min(255.),
                2 => a * b / 255.,
                3 => 255. - (255. - a) * (255. - b) / 255.,
                4 => a.max(b),
                _ => b,
            };
            out[j] = a + (target - a) * alpha;
        }
    }
    out
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn layers_respect_timeline_and_zone() {
        let l = Layer {
            effect: 0,
            rgb: 0xff0000,
            blend: 0,
            reverse: 0,
            opacity: 1.,
            start: 0.,
            end: 1.,
            from: 0.,
            to: 1.,
            delay: 0.,
            zone_start: 0.5,
            zone_end: 1.,
        };
        assert_eq!(sample(&[l], 0., 0.5), [0.; 3]);
        assert_eq!(sample(&[l], 1., 0.5), [127.5, 0., 0.]);
    }
}

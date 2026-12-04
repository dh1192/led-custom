mod compositor;
mod inputs;
mod options;
use std::f64::consts::TAU;
use std::sync::{LazyLock, Mutex};
use std::time::Instant;

struct Clock {
    mark: Instant,
    position: f64,
    speed: f64,
}
impl Clock {
    fn sample(&self) -> f64 {
        self.position + self.mark.elapsed().as_secs_f64() * self.speed
    }
}
static CLOCK: LazyLock<Mutex<Clock>> = LazyLock::new(|| {
    Mutex::new(Clock {
        mark: Instant::now(),
        position: 0.,
        speed: 0.25,
    })
});
#[no_mangle]
pub extern "C" fn position() -> f64 {
    CLOCK.lock().unwrap().sample()
}
#[no_mangle]
pub extern "C" fn speed(value: f64) {
    let mut clock = CLOCK.lock().unwrap();
    clock.position = clock.sample();
    clock.mark = Instant::now();
    clock.speed = value.clamp(0.01, 4.);
}
type Rgb = [f64; 3];
type Pixel = fn(f64, f64, Rgb) -> Rgb;
fn gain(c: Rgb, k: f64) -> Rgb {
    c.map(|v| v * k.clamp(0., 1.))
}
fn hue(h: f64) -> Rgb {
    [0., 4., 2.].map(|n| {
        let k = (h * 6. + n).rem_euclid(6.);
        255. * ((k - 3.).abs() - 1.).clamp(0., 1.)
    })
}
fn noise(x: u32) -> f64 {
    let mut n = x.wrapping_mul(0x7feb352d);
    n ^= n >> 16;
    n = n.wrapping_mul(0x846ca68b);
    (n ^ (n >> 16)) as f64 / u32::MAX as f64
}
fn solid(_: f64, _: f64, c: Rgb) -> Rgb {
    c
}
fn breath(_: f64, t: f64, c: Rgb) -> Rgb {
    gain(c, 0.55 + 0.45 * (t * TAU).cos())
}
fn rainbow(_: f64, t: f64, _: Rgb) -> Rgb {
    hue(t)
}
fn wave(x: f64, t: f64, _: Rgb) -> Rgb {
    hue(x - t)
}
fn cycle(_: f64, t: f64, c: Rgb) -> Rgb {
    let a = [c, [c[2], c[0], c[1]], [c[1], c[2], c[0]]];
    let q = t.rem_euclid(1.) * 3.;
    let i = q as usize;
    std::array::from_fn(|j| a[i][j] + (a[(i + 1) % 3][j] - a[i][j]) * q.fract())
}
fn gradient(x: f64, _: f64, c: Rgb) -> Rgb {
    std::array::from_fn(|i| c[i] * (1. - x) + c[(i + 1) % 3] * x)
}
fn meteor(x: f64, t: f64, c: Rgb) -> Rgb {
    gain(c, (-16. * (t - x).rem_euclid(1.)).exp())
}
fn comet(x: f64, t: f64, c: Rgb) -> Rgb {
    gain(c, (1. - (t - x).rem_euclid(1.) * 2.8).max(0.).powi(2))
}
fn ripple(x: f64, t: f64, c: Rgb) -> Rgb {
    gain(
        c,
        0.1 + 0.9 * (TAU * ((x - 0.5).abs() * 3. - t)).cos().max(0.).powi(3),
    )
}
fn chase(x: f64, t: f64, c: Rgb) -> Rgb {
    gain(
        c,
        if (x * 4. - t).rem_euclid(1.) < 0.32 {
            1.
        } else {
            0.04
        },
    )
}
fn scanner(x: f64, t: f64, c: Rgb) -> Rgb {
    let head = 1. - (2. * t.rem_euclid(1.) - 1.).abs();
    gain(c, (-(x - head).abs() * 16.).exp())
}
fn fire(x: f64, t: f64, _: Rgb) -> Rgb {
    let p = (x * 20.) as u32;
    let k = (t * 12.).floor() as u32;
    let heat = |n: u32| {
        0.5 * noise(p ^ n.wrapping_mul(73))
            + 0.25 * noise(p.wrapping_add(1) ^ n.wrapping_mul(73))
            + 0.25 * (1. - x)
    };
    let h = heat(k) + (heat(k.wrapping_add(1)) - heat(k)) * (t * 12.).fract();
    [255. * h.sqrt(), 225. * h * h, 80. * h.powi(5)]
}
fn sparkle(x: f64, t: f64, c: Rgb) -> Rgb {
    let p = (x * 511.) as u32;
    let beat = t * 6. + noise(p);
    let n = noise(p ^ (beat.floor() as u32).wrapping_mul(997));
    gain(c, if n > 0.78 { 1. - beat.fract() } else { 0.035 })
}
const EFFECTS: [Pixel; 13] = [
    solid, breath, rainbow, wave, cycle, gradient, meteor, comet, ripple, chase, scanner, fire,
    sparkle,
];
#[no_mangle]
pub unsafe extern "C" fn render(
    out: *mut u32,
    count: u32,
    offset: u32,
    total: u32,
    id: u32,
    rgb: u32,
    level: f64,
    t: f64,
    reverse: i32,
) {
    if out.is_null() || total == 0 || id > 16 {
        return;
    }
    let color = [(rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255].map(|v| v as f64);
    let opt = options::read();
    let layers = if id == 16 {
        Some(compositor::read())
    } else {
        None
    };
    let bins = if (13..=15).contains(&id) {
        Some(inputs::snapshot())
    } else {
        None
    };
    for (i, pixel) in std::slice::from_raw_parts_mut(out, count as usize)
        .iter_mut()
        .enumerate()
    {
        let mut x = (offset as f64 + i as f64) / (total.saturating_sub(1).max(1) as f64);
        if reverse != 0 {
            x = 1. - x;
        }
        if opt.mirror != 0 {
            x = (2. * x - 1.).abs();
        }
        let value = if let Some(stack) = &layers {
            compositor::sample(stack, x, t)
        } else if let Some(source) = &bins {
            let sample = source[(x.clamp(0., 1.) * 31.).round() as usize];
            if id == 13 {
                gain(color, sample as f64 / 255.)
            } else {
                [(sample >> 16) & 255, (sample >> 8) & 255, sample & 255].map(|c| c as f64)
            }
        } else {
            let second = [
                (opt.secondary >> 16) & 255,
                (opt.secondary >> 8) & 255,
                opt.secondary & 255,
            ]
            .map(|v| v as f64);
            match id {
                3 => wave(x * 100. / opt.wavelength.max(1) as f64, t, color),
                4 | 5 if opt.palette != 0 => {
                    let a = if id == 5 {
                        x
                    } else {
                        0.5 - 0.5 * (TAU * t).cos()
                    };
                    std::array::from_fn(|j| color[j] + (second[j] - color[j]) * a)
                }
                6 | 7 => {
                    let tail = opt.trail.max(1) as f64 / 100.;
                    let d = (t - x).rem_euclid(1.) / tail;
                    let k = if id == 6 {
                        (-16. * d).exp()
                    } else {
                        (1. - 2.8 * d).max(0.).powi(2)
                    };
                    gain(color, k.powf(opt.fade.max(1) as f64 / 100.))
                }
                8 => ripple(0.5 + (x - 0.5) * opt.spread as f64 / 100., t, color),
                9 => gain(
                    color,
                    if (x * 4. - t).rem_euclid(1.) < opt.width as f64 / 100. {
                        1.
                    } else {
                        0.04
                    },
                ),
                10 => {
                    let head = 1. - (2. * t.rem_euclid(1.) - 1.).abs();
                    gain(
                        color,
                        (-(x - head).abs() * 512. / opt.width.max(1) as f64).exp(),
                    )
                }
                11 => gain(
                    fire(x, t * opt.frequency as f64 / 100. + opt.seed as f64, color),
                    opt.intensity as f64 / 100.,
                ),
                12 => {
                    let p = (x * 511.) as u32 ^ opt.seed as u32;
                    let beat = t * 6. * opt.frequency as f64 / 100. + noise(p);
                    let k = if noise(p ^ (beat.floor() as u32).wrapping_mul(997))
                        > 1. - opt.density as f64 / 100.
                    {
                        (1. - beat.fract()).powf(opt.fade.max(1) as f64 / 100.)
                    } else {
                        0.035
                    };
                    gain(color, k)
                }
                _ => EFFECTS[id as usize](x, t, color),
            }
        };
        let [r, g, b] = gain(value, level).map(|v| v.round() as u32);
        *pixel = (r << 16) | (g << 8) | b;
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn mapped_slices_match_canvas() {
        for mode in 0..13 {
            let mut all = [0; 24];
            let mut part = [0; 12];
            unsafe {
                render(all.as_mut_ptr(), 24, 0, 24, mode, 0xf2aa44, 0.8, 1.3, 1);
                render(part.as_mut_ptr(), 12, 12, 24, mode, 0xf2aa44, 0.8, 1.3, 1);
            }
            assert_eq!(all[12..], part);
        }
    }
    #[test]
    fn static_and_black() {
        let mut p = [0; 4];
        for (l, expected) in [(1., 0x123456), (0., 0)] {
            unsafe { render(p.as_mut_ptr(), 4, 0, 4, 0, 0x123456, l, 0., 0) };
            assert_eq!(p, [expected; 4]);
        }
    }
}

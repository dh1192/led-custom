#[cfg(not(test))]
use std::ffi::c_void;
use std::sync::RwLock;
static BINS: RwLock<[u32; 32]> = RwLock::new([0; 32]);

#[cfg(not(test))]
extern "C" {
    fn open_loopback() -> *mut c_void;
    fn close_loopback(ctx: *mut c_void);
    fn read_loopback(ctx: *mut c_void, out: *mut f32, count: i32) -> i32;
}
#[cfg(not(test))]
#[no_mangle]
pub unsafe extern "C" fn audio_start() -> *mut c_void {
    open_loopback()
}
#[cfg(not(test))]
#[no_mangle]
pub unsafe extern "C" fn audio_stop(ctx: *mut c_void) {
    close_loopback(ctx)
}
#[cfg(not(test))]
#[no_mangle]
pub unsafe extern "C" fn audio_sample(ctx: *mut c_void) -> i32 {
    let mut samples = [0f32; 512];
    let n = read_loopback(ctx, samples.as_mut_ptr(), 512);
    if n < 0 {
        return n;
    }
    let amplitudes = spectrum(&samples);
    let mut bins = BINS.write().unwrap();
    for (out, v) in bins.iter_mut().zip(amplitudes) {
        *out = ((*out as f32) * 0.65 + v * 255. * 0.35) as u32;
    }
    n
}
fn spectrum(samples: &[f32; 512]) -> [f32; 32] {
    let mut re = [0f32; 512];
    let mut im = [0f32; 512];
    for i in 0..512usize {
        re[i.reverse_bits() >> (usize::BITS - 9)] =
            samples[i] * (0.5 - 0.5 * (std::f32::consts::TAU * i as f32 / 511.).cos());
    }
    for stage in 1..=9 {
        let len = 1usize << stage;
        let half = len / 2;
        for j in 0..half {
            let (s, c) = (-std::f32::consts::TAU * j as f32 / len as f32).sin_cos();
            for i in (j..512).step_by(len) {
                let k = i + half;
                let a = c * re[k] - s * im[k];
                let b = s * re[k] + c * im[k];
                re[k] = re[i] - a;
                im[k] = im[i] - b;
                re[i] += a;
                im[i] += b;
            }
        }
    }
    std::array::from_fn(|i| {
        let lo = 1 + i * i / 4;
        let hi = (1 + (i + 1) * (i + 1) / 4).max(lo + 1).min(256);
        (lo..hi)
            .map(|k| re[k].hypot(im[k]) / 64.)
            .fold(0., f32::max)
            .clamp(0., 1.)
    })
}
#[no_mangle]
pub unsafe extern "C" fn input_colors(values: *const u32) {
    if !values.is_null() {
        BINS.write()
            .unwrap()
            .copy_from_slice(std::slice::from_raw_parts(values, 32));
    }
}
pub fn snapshot() -> [u32; 32] {
    *BINS.read().unwrap()
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn fft_finds_signal() {
        let tone = std::array::from_fn(|i| (std::f32::consts::TAU * 32. * i as f32 / 512.).sin());
        let bins = spectrum(&tone);
        assert!(bins[11] > 0.9);
        assert!(bins[25] < 0.01);
    }
}

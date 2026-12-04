use std::sync::RwLock;
#[repr(C)]
#[derive(Clone, Copy)]
pub struct Options {
    pub wavelength: i32,
    pub width: i32,
    pub trail: i32,
    pub fade: i32,
    pub spread: i32,
    pub density: i32,
    pub intensity: i32,
    pub frequency: i32,
    pub mirror: i32,
    pub seed: i32,
    pub secondary: u32,
    pub palette: i32,
}
static OPTIONS: RwLock<Options> = RwLock::new(Options {
    wavelength: 100,
    width: 32,
    trail: 100,
    fade: 100,
    spread: 100,
    density: 22,
    intensity: 100,
    frequency: 100,
    mirror: 0,
    seed: 0,
    secondary: 0,
    palette: 0,
});
#[no_mangle]
pub extern "C" fn options(value: Options) {
    *OPTIONS.write().unwrap() = value;
}
pub fn read() -> Options {
    *OPTIONS.read().unwrap()
}

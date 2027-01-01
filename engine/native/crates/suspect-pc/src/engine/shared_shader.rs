//! A shared shader the engine frees immediately while in-flight frames still draw with it.
//!
//! Ported from Darner / Visix Hustler (GPL-3.0-or-later). Changing display/AA
//! settings in F10 recreates the shader at +0x84dca20 and frees the old 64-byte
//! object while recording threads still hold its pointer (+0x7b50da), causing a
//! crash at +0x5387667. Skipping the immediate free keeps the old 64-byte block
//! alive safely across in-flight frames.

/// Where the engine frees it: destructor call (+0x4fb0030) and 64-byte free (+0x4d9c130).
const AT: usize = 0x0328_F9A1;
const FREES: [u8; 21] = [
    0x48, 0x89, 0xF1, // mov rcx, rsi
    0xE8, 0x87, 0x06, 0xD2, 0x01, // call +0x4fb0030
    0xBA, 0x40, 0, 0, 0, // mov edx, 40h
    0x48, 0x89, 0xF1, // mov rcx, rsi
    0xE8, 0x7A, 0xC7, 0xB0, 0x01, // call +0x4d9c130
];
/// Jump cleanly past both free calls.
const KEEPS: [u8; 21] = {
    let mut to = FREES;
    (to[0], to[1], to[2]) = (0xEB, FREES.len() as u8 - 2, 0x90);
    to
};

/// # Safety
/// The program of this build is mapped at `base` and nothing of it runs yet.
pub(super) unsafe fn install(base: usize) -> Result<(), String> {
    // SAFETY: by contract; the bytes are compared before patching.
    unsafe { super::change(base, AT, &FREES, &KEEPS, "a shader that is drawn with") }
}

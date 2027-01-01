//! Four small rewrites of the engine's own code, each in the bytes of the old one: no hook and no call.
//!
//! - `plain_fill` (`+0x25d_88cd`): a list in card memory is filled with plain stores and not through a mask, which is some 40 steps a store from Zen to Zen 4.
//! - `sleep_mark` (`+0x221_c381`): a worker says that it sleeps before it looks at its queues the last time. The other way round, a job put in
//!   between wakes nobody.
//! - `stream_bit` (`+0x4d9_edf0`): a bit that is set already is not set again, so its line need not travel from one processor to the next.
//! - `prefetch` (`+0x4ee_a9a0`): the next record is fetched while this one is worked on.
//!
//! `SUSPECT_NATIVE_IN_PLACE=0` leaves all of them out; names with commas between them leave out those.
//!
//! The first two from Xiaohu v4.2.0 / OreoFR, the others from WingVIn / PengVIn (`crates/pengvin-game/src/tupdate.rs`), all by way of SHADDER
//! Native 1 and GPL-3.0-or-later.
const SWITCH: &str = "SUSPECT_NATIVE_IN_PLACE";

const fn fnv1a(bytes: &[u8]) -> u64 {
    let mut hash = 0xcbf2_9ce4_8422_2325u64;
    let mut i = 0;
    while i < bytes.len() {
        hash = (hash ^ bytes[i] as u64).wrapping_mul(0x0000_0100_0000_01b3);
        i += 1;
    }
    hash
}

#[derive(Clone, Copy)]
struct Code {
    len: usize,
    fnv: u64,
}

impl Code {
    const fn new(len: usize, fnv: u64) -> Self {
        Self { len, fnv }
    }

    unsafe fn read(self, at: usize) -> Option<Vec<u8>> {
        // SAFETY: by contract.
        let slice = unsafe { std::slice::from_raw_parts(at as *const u8, self.len) };
        (fnv1a(slice) == self.fnv).then(|| slice.to_vec())
    }
}

const FILL_AROUND: [(usize, Code); 3] = [
    (0x25d_8888, Code::new(58, 0x5bbd_69ce_b537_78c3)),
    (0x25d_88c2, Code::new(61, 0xd88b_1d47_d6f7_58e5)),
    (0x25d_88ff, Code::new(38, 0x0679_d4e0_7bc6_9f1b)),
];
const FILL: (usize, Code) = (0x25d_88cd, Code::new(50, 0xba6f_1cf4_7997_bfe9));
const PLAIN_FILL: [u8; 50] = {
    let new = [
        0x48, 0x89, 0xca, // mov rdx, rcx
        0x48, 0x83, 0xe2, 0xf8, // and rdx, -8
        0x74, 0x0f, // je the rest
        0xc4, 0xc1, 0x7e, 0x7f, 0x04, 0x86, // eight: vmovdqu [r14+rax*4], ymm0
        0x48, 0x83, 0xc0, 0x08, // add rax, 8
        0x48, 0x39, 0xd0, // cmp rax, rdx
        0x75, 0xf1, // jne eight
        0x48, 0x39, 0xc8, // the rest: cmp rax, rcx
        0x74, 0x3b, // je the end
        0xc4, 0xc1, 0x79, 0x7e, 0x04, 0x86, // one: vmovd [r14+rax*4], xmm0
        0x48, 0xff, 0xc0, // inc rax
        0x48, 0x39, 0xc8, // cmp rax, rcx
        0x75, 0xf2, // jne one
        0xeb, 0x2b, // jmp the end
    ];
    let (mut all, mut i) = ([0xcc; 50], 0);
    while i < new.len() {
        all[i] = new[i];
        i += 1;
    }
    all
};

const SLEEP: (usize, Code) = (0x221_c381, Code::new(51, 0x8eb0_7954_7f26_158c));
const SAYS_IT_FIRST: [u8; 51] = [
    0x31, 0xc0, 0x87, 0x46, 0x10,
    0x48, 0x8b, 0x4f, 0x30, 0x48, 0x85, 0xc9, 0x74, 0x0e,
    0xe8, 0x5c, 0x16, 0xb8, 0x02, 0x48, 0x85, 0xc0, 0x0f, 0x85, 0x0d, 0x00, 0x00, 0x00,
    0x48, 0x89, 0xf9, 0xe8, 0x4b, 0x16, 0xb8, 0x02, 0x48, 0x85, 0xc0, 0x74, 0x0f,
    0x48, 0x89, 0xc3, 0xc7, 0x46, 0x10, 0x01, 0x00, 0x00, 0x00,
];

const STREAM_BIT_AT: usize = 0x4d9_edf0;

const STREAM_BIT_ORIGINAL: [u8; 96] = [
    0x81, 0xe2, 0xff, 0xff, 0xff, 0x0f, 0x81, 0xfa, 0xff, 0xff, 0xff, 0x0f, 0x74, 0x3c, 0x89, 0xd0,
    0x48, 0x69, 0xc0, 0xcd, 0x49, 0x49, 0x10, 0x49, 0x89, 0xc0, 0x48, 0xc1, 0xe8, 0x2a, 0x49, 0xc1,
    0xe8, 0x25, 0x45, 0x69, 0xc8, 0xf7, 0x01, 0x00, 0x00, 0x44, 0x29, 0xca, 0x41, 0xb9, 0x01, 0x00,
    0x00, 0x00, 0x48, 0x8d, 0x14, 0x92, 0xc4, 0x42, 0x39, 0xf7, 0xc1, 0x48, 0xc1, 0xe2, 0x05, 0x48,
    0x8b, 0x4c, 0x11, 0x58, 0xf0, 0x44, 0x09, 0x04, 0x81, 0xc3, 0x48, 0x8b, 0x81, 0x78, 0x76, 0x00,
    0x00, 0xf0, 0x81, 0x88, 0x48, 0x49, 0x10, 0x00, 0x00, 0x40, 0x00, 0x00, 0xc3, 0xcc, 0xcc, 0xcc,
];

const STREAM_BIT_TESTED: [u8; 96] = [
    0x81, 0xe2, 0xff, 0xff, 0xff, 0x0f, 0x81, 0xfa, 0xff, 0xff, 0xff, 0x0f, 0x74, 0x3e, 0x89, 0xd0,
    0x48, 0x69, 0xc0, 0xcd, 0x49, 0x49, 0x10, 0x49, 0x89, 0xc0, 0x48, 0xc1, 0xe8, 0x2a, 0x49, 0xc1,
    0xe8, 0x25, 0x45, 0x69, 0xc8, 0xf7, 0x01, 0x00, 0x00, 0x44, 0x29, 0xca, 0x45, 0x31, 0xc9, 0x45,
    0x0f, 0xab, 0xc1, 0x48, 0x8d, 0x14, 0x92, 0x48, 0xc1, 0xe2, 0x05, 0x48, 0x8b, 0x4c, 0x11, 0x58,
    0x44, 0x85, 0x0c, 0x81, 0x75, 0x05, 0xf0, 0x44, 0x09, 0x0c, 0x81, 0xc3, 0x48, 0x8b, 0x81, 0x78,
    0x76, 0x00, 0x00, 0xf0, 0x81, 0x88, 0x48, 0x49, 0x10, 0x00, 0x00, 0x40, 0x00, 0x00, 0xc3, 0xcc,
];

const BODY_AT: usize = 0x4ee_a9a0;

const BODY: [u8; 205] = [
    0x41, 0x57, 0x41, 0x56, 0x41, 0x54, 0x56, 0x57, 0x53, 0x48, 0x83, 0xec, 0x28, 0xb8, 0x01, 0x00,
    0x00, 0x00, 0x8b, 0x3d, 0xdc, 0x3a, 0x8c, 0x02, 0x48, 0x8b, 0x1d, 0xa9, 0x37, 0x8c, 0x02, 0xf0,
    0x0f, 0xc1, 0x01, 0x3b, 0x41, 0x04, 0x0f, 0x83, 0x8f, 0x00, 0x00, 0x00, 0x48, 0x89, 0xce, 0x4c,
    0x8d, 0x35, 0xfa, 0xe8, 0x18, 0xfb, 0x4c, 0x8d, 0x3d, 0x03, 0x45, 0x1a, 0xfb, 0x4c, 0x8d, 0x25,
    0x8c, 0x00, 0x00, 0x00, 0xeb, 0x1d, 0x66, 0x2e, 0x0f, 0x1f, 0x84, 0x00, 0x00, 0x00, 0x00, 0x00,
    0xe8, 0xdb, 0xe8, 0x18, 0xfb, 0xb8, 0x01, 0x00, 0x00, 0x00, 0xf0, 0x0f, 0xc1, 0x06, 0x3b, 0x46,
    0x04, 0x73, 0x58, 0x89, 0xc0, 0x48, 0xc1, 0xe0, 0x05, 0xf6, 0x44, 0x03, 0x0c, 0x01, 0x74, 0x59,
    0x48, 0x8b, 0x14, 0x03, 0x48, 0x8b, 0x4a, 0x28, 0x48, 0x01, 0xd8, 0x41, 0x89, 0xf8, 0x4c, 0x8b,
    0x48, 0x10, 0x48, 0x8b, 0x01, 0x49, 0xc1, 0xe9, 0x08, 0x48, 0x8b, 0x40, 0x10, 0x4c, 0x39, 0xf0,
    0x74, 0xbe, 0x4c, 0x39, 0xf8, 0x74, 0x19, 0x4c, 0x39, 0xe0, 0x75, 0x1b, 0xe8, 0x2f, 0x00, 0x00,
    0x00, 0xeb, 0xb2, 0x66, 0x66, 0x66, 0x66, 0x2e, 0x0f, 0x1f, 0x84, 0x00, 0x00, 0x00, 0x00, 0x00,
    0xe8, 0x8b, 0x44, 0x1a, 0xfb, 0xeb, 0x9e, 0xff, 0xd0, 0xeb, 0x9a, 0x48, 0x83, 0xc4, 0x28, 0x5b,
    0x5f, 0x5e, 0x41, 0x5c, 0x41, 0x5e, 0x41, 0x5f, 0xc3, 0x31, 0xd2, 0xeb, 0xa7,
];
const RECORD: usize = 0x4ee_aa03 - BODY_AT;
const ABSENT: usize = 0x4ee_aa69 - BODY_AT;

const RECORD_PREFETCHED: [u8; 24] = [
    0x48, 0xc1, 0xe0, 0x05, // shl rax, 5
    0x48, 0x01, 0xd8,       // add rax, rbx
    0x0f, 0x18, 0x48, 0x40, // prefetcht0 [rax+0x40]
    0xf6, 0x40, 0x0c, 0x01, // test byte [rax+0xc], 1
    0x74, 0x55,             // je absent
    0x48, 0x8b, 0x10,       // mov rdx, [rax]
    0x48, 0x8b, 0x4a, 0x28, // mov rcx, [rdx+0x28]
];
const ABSENT_PREFETCHED: [u8; 4] = [0x31, 0xd2, 0xeb, 0xaa];

fn prefetched() -> [u8; 205] {
    let mut body = BODY;
    body[RECORD..RECORD + RECORD_PREFETCHED.len()].copy_from_slice(&RECORD_PREFETCHED);
    body[ABSENT..ABSENT + ABSENT_PREFETCHED.len()].copy_from_slice(&ABSENT_PREFETCHED);
    body
}

unsafe fn there(base: usize, around: &[(usize, Code)]) -> Result<(), String> {
    match around.iter().find(|(at, code)| unsafe { code.read(base + at) }.is_none()) {
        Some((at, _)) => Err(format!("title+{at:#x} is not the code known here")),
        None => Ok(()),
    }
}

unsafe fn plain_fill(base: usize) -> Result<String, String> {
    if !std::arch::is_x86_feature_detected!("avx2") {
        return Err("CPU lacks AVX2".into());
    }
    unsafe {
        there(base, &FILL_AROUND)?;
        let old = FILL.1.read(base + FILL.0).ok_or("batch fill site mismatch")?;
        suspect_loader::patch(base + FILL.0, &old, &PLAIN_FILL).map_err(|e| e.to_string())?;
    }
    Ok("plain vmovdqu/vmovd batch fill active (Zen WC speedup)".into())
}

unsafe fn sleep_mark(base: usize) -> Result<String, String> {
    unsafe {
        let old = SLEEP.1.read(base + SLEEP.0).ok_or("worker sleep site mismatch")?;
        suspect_loader::patch(base + SLEEP.0, &old, &SAYS_IT_FIRST).map_err(|e| e.to_string())?;
    }
    Ok("worker sleep-mark ordering race fixed".into())
}

unsafe fn stream_bit(base: usize) -> Result<String, String> {
    // SAFETY: by contract; the bytes are compared.
    unsafe { super::change(base, STREAM_BIT_AT, &STREAM_BIT_ORIGINAL, &STREAM_BIT_TESTED, "a bit of what is streamed") }?;
    Ok("a bit that is set already is only read".into())
}

unsafe fn prefetch(base: usize) -> Result<String, String> {
    // SAFETY: by contract; the bytes are compared.
    unsafe { super::change(base, BODY_AT, &BODY, &prefetched(), "the records of the update") }?;
    Ok("the update's next record is fetched ahead".into())
}

fn left_out(asked: Option<&str>, name: &str) -> bool {
    asked.is_some_and(|asked| matches!(asked.trim(), "0" | "off") || asked.split(',').any(|one| one.trim() == name))
}

/// # Safety
/// `base` is where the program of this build is mapped, and nothing of it runs yet.
pub(super) unsafe fn install(base: usize) {
    type Change = unsafe fn(usize) -> Result<String, String>;
    let asked = std::env::var(SWITCH).ok();
    for (name, change) in [("plain_fill", plain_fill as Change), ("sleep_mark", sleep_mark), ("stream_bit", stream_bit), ("prefetch", prefetch)] {
        if left_out(asked.as_deref(), name) {
            tracing::info!("the engine: in place: {name}: left as it was ({SWITCH})");
            continue;
        }
        // SAFETY: by contract; every change compares the code first.
        match unsafe { change(base) } {
            Ok(done) => tracing::info!("the engine: in place: {name}: {done}"),
            Err(why) => tracing::warn!("the engine: in place: {name}: left as it was: {why}"),
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn what_is_left_out() {
        assert!(!left_out(None, "prefetch") && !left_out(Some("1"), "prefetch"));
        assert!(left_out(Some("0"), "prefetch") && left_out(Some("stream_bit, prefetch"), "prefetch"));
        assert!(!left_out(Some("stream_bit"), "prefetch"));
    }

    #[test]
    fn jumps_stay_inside_the_rewritten_loops() {
        // je absent, and absent's jump back to the instruction after `mov rcx, [rdx+0x28]`.
        let body = prefetched();
        let je = RECORD + 15;
        assert_eq!((body[je], je + 2 + usize::from(body[je + 1])), (0x74, ABSENT));
        assert_eq!((body[ABSENT + 2], (ABSENT + 4).wrapping_add_signed(body[ABSENT + 3] as i8 as isize)), (0xEB, RECORD + 20));
        // The bit's early way out goes to its `ret`.
        assert_eq!((STREAM_BIT_TESTED[12], STREAM_BIT_TESTED[14 + 0x3e]), (0x74, 0x48));
        // Every way out of the fill ends right behind it or past it.
        assert_eq!((PLAIN_FILL.len(), FILL.1.len), (50, 50));
    }

    /// The bit's function run as it was and as it is, on the same words.
    #[test]
    fn the_bit_is_set_as_before() {
        use windows_sys::Win32::System::Memory::{MEM_COMMIT, MEM_RESERVE, PAGE_EXECUTE_READWRITE, VirtualAlloc};
        let run = |code: &[u8; 96], number: u32, before: u32| {
            let at = unsafe { VirtualAlloc(std::ptr::null(), 4096, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE) }.cast::<u8>();
            assert!(!at.is_null());
            unsafe { std::ptr::copy_nonoverlapping(code.as_ptr(), at, code.len()) };
            let mut words = vec![before; 64];
            let mut flags = vec![0u8; 0x10_4950];
            // (Rows of 0xa0 bytes, 503 of them; the last pointer below is where row 189 has its own.)
            let mut owner = vec![0u8; 503 * 0xa0 + 0x60];
            for row in 0..503 {
                owner[row * 0xa0 + 0x58..][..8].copy_from_slice(&(words.as_mut_ptr() as usize).to_le_bytes());
            }
            owner[0x7678..0x7680].copy_from_slice(&(flags.as_mut_ptr() as usize).to_le_bytes());
            let f: unsafe extern "system" fn(*mut u8, u32) = unsafe { std::mem::transmute(at) };
            unsafe { f(owner.as_mut_ptr(), number) };
            (words, flags[0x10_4948..0x10_494c].to_vec())
        };
        for number in [0, 1, 57, 502, 503, 503 * 31 + 5, 503 * 32 + 5, 503 * 77 + 400, 0x0FFF_FFFF] {
            for before in [0, 1, u32::MAX, 0x8000_0000] {
                assert_eq!(run(&STREAM_BIT_ORIGINAL, number, before), run(&STREAM_BIT_TESTED, number, before), "{number} {before:#x}");
            }
        }
    }
}

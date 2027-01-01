//! Single-line F9 readout with the F10 tab treatment.
use std::sync::Arc;

use super::super::Pane;
use super::super::f1::overlay::dfont::signature_width;
use super::draw::{COVERS, Face, Sheet, layout_scale, s, scale_for, text_px, theme};
use super::look::{self, End};
use crate::settings;

/// As it was painted last: from which text, for which picture, in which corner.
#[derive(Default)]
pub(in super::super) struct Line {
    before: Option<(String, [u32; 2], [End; 2], Option<u32>, Arc<Pane>)>,
}

/// What it says, each number with its name before it. `frame`: milliseconds; `shown`: pictures a second, if some are generated.
fn words(frame: f32, shown: Option<u32>) -> Vec<(String, String)> {
    let text = darner_core::i18n::text;
    let mut words = vec![(text("hud.fps").to_string(), format!("{:.0}", 1000.0 / frame.max(0.001)))];
    words.extend(shown.map(|n| (text("hud.frame_generation").to_string(), n.to_string())));
    words
}

/// ... as one line.
fn said(frame: f32, shown: Option<u32>) -> String {
    words(frame, shown).iter().map(|(name, number)| format!("{name} {number}")).collect::<Vec<_>>().join("  ")
}

pub(super) fn paint(words: &[(String, String)], pct: u32) -> Result<([u32; 2], Vec<u32>), String> {
    let of = |base| s(base, layout_scale(pct));
    let (room, high, pad, gap, sign) = (of(420), of(28), of(13), of(5), of(13) as f32);
    let (name, number) = (Face::strong(text_px(14, pct)), Face::strong(text_px(19, pct)).figures());
    let begins = pad + signature_width(sign).ceil() as u32 + of(7);
    // (It is drawn on a sheet with all the room, of which as much is taken as it needs. A number has the room of its longest, in cells as
    // wide as each other: the tab is as wide for 59 as for 144.)
    let mut c = Sheet::new([room, high], 0)?;
    let rooms: Vec<i32> = words.iter().map(|(_, value)| c.width(value, number).max(c.width("000", number))).collect();
    let wide: i32 = words.iter().zip(&rooms).map(|((label, _), room)| c.width(label, name) + gap as i32 + room).sum();
    let wide = (begins + wide.max(0) as u32 + words.len().saturating_sub(1) as u32 * 3 * gap + pad + of(2)).min(room);
    c.signature([pad as f32, (high as f32 - sign) / 2.0], sign);
    let (mut x, line) = (begins as i32, (high / 2) as i32 + number.middle());
    for (i, ((label, value), room)) in words.iter().zip(rooms).enumerate() {
        // What the engine draws is white; what is generated on top of that is rose.
        let (quiet, loud) = if i == 0 { (theme::TEXT_SECOND, theme::TEXT_MAIN) } else { (theme::ACCENT, theme::ACCENT) };
        x += c.text([x, (high / 2) as i32 + name.middle()], label, name, quiet, false) + gap as i32 + room;
        c.text([x, line], value, number, loud, true);
        x += 3 * gap as i32;
    }
    let mut pixels = c.texels_of(wide, COVERS, 0.0);
    for (y, row) in pixels.chunks_exact_mut(wide as usize).enumerate() {
        let margin = high.div_ceil(6) as usize + 4;
        for i in 0..margin.min(row.len() / 2) {
            for x in [i, row.len() - 1 - i] {
                let edge = super::draw::tab_edge(x as f32 + 0.5, y as f32 + 0.5, wide as f32, high as f32);
                if edge < 1.5 {
                    let a = ((edge + 0.5).clamp(0., 1.) * 255.).round() as u32;
                    let ink = 0xffb1cfu32;
                    let channel = |shift: u32| ((ink >> shift & 255) * a + 127) / 255 << shift;
                    row[x] = a << 24 | channel(16) | channel(8) | channel(0);
                }
            }
        }
    }
    Ok(([wide, high], pixels))
}

impl Line {
    /// The box for a picture of this size. None: there is no frame yet, or it cannot be painted.
    pub(in super::super) fn pane(&mut self, frame: Option<f32>, shown: Option<u32>, picture: [u32; 2]) -> Option<Arc<Pane>> {
        let (frame, look) = (frame?, look::now());
        let text = said(frame, shown);
        let corner = look.corner.unwrap_or([if settings::panel_left() { End::Near } else { End::Far }, End::Near]);
        if let Some((said, over, at, large, pane)) = &self.before
            && (said, over, at, large) == (&text, &picture, &corner, &look.percent)
        {
            return Some(pane.clone());
        }
        let pct = look.percent.unwrap_or_else(|| scale_for(picture[1]));
        let (size, texels) = match paint(&words(frame, shown), pct) {
            Ok(painted) => painted,
            Err(why) => {
                tracing::debug!("panels: the frame rate: {why}");
                return None;
            }
        };
        let margin = s(10, layout_scale(pct));
        let at = std::array::from_fn(|i| {
            let free = picture[i].saturating_sub(size[i]);
            corner[i].begins(free, margin)
        });
        let pane = Arc::new(Pane { at, size, texels });
        self.before = Some((text, picture, corner, look.percent, pane.clone()));
        Some(pane)
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn it_says_the_shown_pictures_with_frame_generation() {
        let plain = said(16.9, None);
        assert!(plain.ends_with(" 59"), "{plain}");
        let more = said(16.9, Some(118));
        assert!(more.starts_with(&plain) && more.ends_with(" 118"), "{more}");
    }

    #[test]
    fn it_is_a_tab_of_glass_that_a_changing_number_does_not_move() {
        let (size, texels) = paint(&words(16.9, Some(118)), 117).unwrap();
        let at = |x: u32, y: u32| texels[(y * size[0] + x) as usize];
        assert_eq!([at(0, 0), at(size[0] - 1, size[1] - 1)], [0; 2], "nothing in its corners");
        let glass = (COVERS * 255.0).round() as u32;
        assert!(at(size[0] / 2, 0) >> 24 >= glass && at(8, size[1] / 2) >> 24 == glass, "{:08x} {:08x}", at(size[0] / 2, 0), at(8, size[1] / 2));
        // What the engine draws is white, what is generated rose.
        let part = |t: u32| [t >> 16 & 255, t >> 8 & 255, t & 255].map(|c| c as u8);
        assert!([theme::TEXT_MAIN, theme::ACCENT].iter().all(|colour| texels.iter().any(|&t| part(t) == *colour)));
        assert!(!paint(&words(16.9, None), 117).unwrap().1.iter().any(|&t| part(t) == theme::ACCENT));
        // (59 a second and 111: other figures, and more of them.)
        assert_eq!(paint(&words(16.9, None), 117).unwrap().0, paint(&words(9.0, None), 117).unwrap().0);
    }
}

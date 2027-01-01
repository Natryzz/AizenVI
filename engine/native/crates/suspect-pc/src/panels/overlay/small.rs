//! Compact Aizen metrics with cached raster masks and a column for each measurement.
use windows_sys::Win32::Graphics::Gdi::*;

use super::super::f1::overlay::dfont::{self, Shapes, Texels};
use super::super::page::Colour;
use super::super::paint::Canvas;
use super::draw::{theme, wide};
use crate::panels::theme as look;

/// It is laid out for a screen so many lines high.
const LINES: f32 = 941.0;
/// How high it is there, and the room at its two ends.
const HIGH: f32 = 51.0;
const PAD: [f32; 2] = [15.0, 15.0];
/// How high the S is, the engine's name, the figures, and what they are counted in.
const SIGN: f32 = 25.0;
const NAME: f32 = 13.5;
const FIGURE: f32 = 24.0;
const LABEL: f32 = 12.5;
/// The room between a figure and its label, and between two of such pairs.
/// How strong the shade is if the player says nothing (`panel_opacity`, as [`super::Overlay`] hands it on), and how much of the game the
/// border covers then and above that: the look's 60 %. A weaker shade has a weaker border.
const USUAL: f32 = 0.72;
const BORDER: f32 = 0.45;

/// What it says.
#[derive(Clone, Debug, PartialEq)]
pub(super) struct Said {
    words: Vec<(String, Kind)>,
}

#[derive(Clone, Copy, Debug, PartialEq)]
enum Kind {
    Figure,
    /// ... of the pictures a second with generated ones.
    Shown,
    /// What the figure before it is counted in.
    Label,
    /// A label its figure follows.
    Before,
    /// ... that of the generated pictures.
    BeforeShown,
}

impl Said {
    /// `frame`, `slow`: milliseconds; `shown`: pictures a second, if some are generated; `detail`: more than how fast it is.
    pub(super) fn of(frame: Option<f32>, slow: Option<f32>, shown: Option<u32>, detail: bool) -> Said {
        let rate = |ms: f32| format!("{:.0}", 1000.0 / ms.max(0.001));
        let mut words = vec![(frame.map_or("-".into(), rate), Kind::Figure), (if shown.is_some() { "BASE" } else { "FPS" }.to_owned(), Kind::Label)];
        if let Some(n) = shown {
            words.extend([("OUTPUT".into(), Kind::BeforeShown), (n.to_string(), Kind::Shown)]);
        }
        if let Some(ms) = frame.filter(|_| detail) {
            words.extend([(format!("{ms:.1}"), Kind::Figure), ("ms".into(), Kind::Label)]);
        }
        if let Some(ms) = slow.filter(|_| detail) {
            words.extend([("1% LOW".into(), Kind::Before), (rate(ms), Kind::Figure)]);
        }
        Said { words }
    }

    /// Its size and texels for a picture so many lines high, `scale` times as large as usual. The shade: how strong it is, and its colours at the
    /// corners (top left, top right, bottom left, bottom right).
    pub(super) fn paint(&self, pen: &mut Pen, height: u32, scale: f32, strength: f32, colours: &[Colour; 4]) -> ([u32; 2], Vec<u32>) {
        let (k, strength) = ((height as f32 / LINES).max(0.5) * scale, strength.clamp(0.0, 1.0));
        let high = (HIGH * k).ceil() as u32;
        // Every text stands on one line, the figures' middle on the pill's.
        let mut drawn = Vec::with_capacity(self.words.len()+1);
        let sign = pen.write("",SIGN*k,false,"logo");
        drawn.push(([(PAD[0]*k).round() as i32, ((high as f32-SIGN*k)/2.).round() as i32], sign, theme::TEXT_MAIN, NAME));
        let rule=((PAD[0]+dfont::signature_width(SIGN)+11.)*k).round() as u32;
        let mut x=rule as f32+6.*k;
        for pair in self.words.chunks_exact(2) {
            let (number,label)=if matches!(pair[0].1, Kind::Figure|Kind::Shown){(&pair[0],&pair[1])}else{(&pair[1],&pair[0])};
            let caption=pen.write(&label.0,LABEL*k,false,"");
            let digits=pen.write(&number.0,FIGURE*k,true,if number.0.contains('.'){"00.0"}else{"000"});
            let width=(58.*k).max(caption.wide+12.*k).max(digits.wide+12.*k);
            let centre=x+width/2.;
            drawn.push(([(centre-caption.wide/2.).round() as i32-caption.left,(16.*k).round() as i32-caption.line], caption,theme::TEXT_SECOND,LABEL));
            drawn.push(([(centre-digits.wide/2.).round() as i32-digits.left,(40.*k).round() as i32-digits.line],digits,if number.1==Kind::Shown {theme::ACCENT} else {theme::TEXT_MAIN},FIGURE));
            x+=width;
        }
        let size = [(x + PAD[1] * k).ceil() as u32, high];
        let mut laid = Laid { size, texels: vec![[0; 4]; (size[0] * size[1]) as usize] };
        laid.fill([rule, (high as f32 * 0.31).round() as u32], [rule + 1, (high as f32 * 0.69).round() as u32], theme::TEXT_MAIN, 0.24);
        // (A dark halo, so that it can be read over a bright picture too; the stronger the shade, the less of it.)
        let halo = 1.0 - 0.6 * strength;
        for (at, mask, colour, size) in &drawn {
            const DARK: Colour = look::rgb(look::TEXT_SHADOW);
            let off = ((size * k) / 14.0).round().max(1.0) as i32;
            for (by, colour, covers) in [
                ([off, off], DARK, 0.7 * halo),
                ([off, 0], DARK, 0.45 * halo),
                ([0, off], DARK, 0.5 * halo),
                ([-off, 0], DARK, 0.3 * halo),
                ([0, -off], DARK, 0.25 * halo),
                ([0, 0], *colour, 1.0),
            ] {
                laid.put([at[0] + by[0], at[1] + by[1]], mask, colour, covers);
            }
        }
        laid.glass(strength, colours);
        (size, laid.texels.iter().map(|&[r, g, b, a]| u32::from_be_bytes([a, r, g, b])).collect())
    }
}

/// Texels: red, green, blue, all multiplied by the fourth, how much they cover.
struct Laid {
    size: [u32; 2],
    texels: Vec<[u8; 4]>,
}

impl Laid {
    fn put(&mut self, at: [i32; 2], mask: &Mask, [r, g, b]: Colour, covers: f32) {
        for (i, &m) in mask.covers.iter().enumerate().filter(|(_, m)| **m > 0) {
            let [x, y] = [at[0] + (i as u32 % mask.size[0]) as i32, at[1] + (i as u32 / mask.size[0]) as i32];
            if x < 0 || y < 0 || x >= self.size[0] as i32 || y >= self.size[1] as i32 {
                continue;
            }
            let a = covers * f32::from(m) / 255.0;
            let texel = &mut self.texels[y as usize * self.size[0] as usize + x as usize];
            for (old, new) in texel.iter_mut().zip([r, g, b, 255]) {
                *old = (f32::from(new) * a + f32::from(*old) * (1.0 - a)).round() as u8;
            }
        }
    }

    /// A box from one corner to before the other, in a colour that covers so much.
    fn fill(&mut self, [x0, y0]: [u32; 2], [x1, y1]: [u32; 2], [r, g, b]: Colour, covers: f32) {
        let [w, h] = self.size;
        for y in y0.min(h)..y1.min(h) {
            for x in x0.min(w)..x1.min(w) {
                self.texels[(y * w + x) as usize] = [r, g, b, 255].map(|part| (f32::from(part) * covers).round() as u8);
            }
        }
    }

    /// Lays the glass under it all: a pill, filled with the shade in the colours of its corners, the border of ice blue along its edge and a
    /// little light inside its top. Outside of the pill there is nothing.
    fn glass(&mut self, strength: f32, colours: &[Colour; 4]) {
        let [w, h] = self.size;
        let across = w as f32;
        let edge = (strength / USUAL).min(1.0);
        // What lies under a texel, by so much: it shows where the texel does not cover yet.
        let under = |texel: &mut [u8; 4], colour: [f32; 3], covers: f32| {
            let add = covers * (1.0 - f32::from(texel[3]) / 255.0);
            for (part, colour) in texel.iter_mut().zip(colour) {
                *part = (f32::from(*part) + add * colour).round().min(255.0) as u8;
            }
            texel[3] = (f32::from(texel[3]) + add * 255.0).round().min(255.0) as u8;
        };
        let line = [255., 230., 246.];
        for (i, texel) in self.texels.iter_mut().enumerate() {
            let [x, y] = [(i as u32 % w) as f32 + 0.5, (i as u32 / w) as f32 + 0.5];
            let side = super::draw::tab_edge(x, y, across, h as f32);
            let outside = -side.min(y).min(h as f32 - y);
            let inside = (0.5 - outside).clamp(0.0, 1.0);
            if inside <= 0.0 {
                *texel = [0; 4];
                continue;
            }
            let stripe = (h as f32 * 0.055 - side + 0.5).clamp(0., 1.);
            if stripe > 0. {
                under(texel, [255., 177., 207.], stripe * inside * edge);
            }
            under(texel, line, inside * (1.5 + outside).clamp(0.0, 1.0) * BORDER * edge);
            let [fx, fy] = [x / across, y / h as f32];
            let shade = [0, 1, 2].map(|c| {
                let [a, b, d, e] = colours.map(|colour| f32::from(colour[c]));
                let (top, bottom) = (a + (b - a) * fx, d + (e - d) * fx);
                top + (bottom - top) * fy
            });
            under(texel, shade, strength * inside);
        }
    }
}

/// How much a text covers of each texel (0 to 255).
struct Mask {
    size: [u32; 2],
    covers: Vec<u8>,
    /// How far from its left edge the text begins, and how far below its top edge the line is that it stands on.
    left: i32,
    line: i32,
    /// How much room it takes.
    wide: f32,
}

/// Draws words larger than they are wanted and makes them smaller: Windows fits small letters to the texels, which leaves holes in words.
pub(super) struct Pen {
    masks: std::collections::HashMap<(String,u32,bool,String),std::sync::Arc<Mask>>,
    canvas: Canvas,
    /// The letters made so far: how high, and whether they are the figures'.
    fonts: Vec<(u32, bool, HFONT)>,
}

impl Pen {
    const ROOM: [u32; 2] = [4096, 512];

    pub(super) fn new() -> Result<Pen, String> {
        Ok(Pen { masks: Default::default(), canvas: Canvas::new(Self::ROOM.map(|n| n as usize))?, fonts: Vec::new() })
    }

    /// The signature, so high: the small S of two pieces.
    fn sign(&mut self, high: f32) -> Mask {
        let size = [dfont::signature_width(high).ceil() as u32 + 1, high.ceil() as u32 + 1];
        let mut texels = vec![0u32; (size[0] * size[1]) as usize];
        if let Some(mut shapes) = Texels::of(&mut texels, size.map(|n| n as usize)) {
            shapes.signature((0.0, 0.0), high, Some((255, 255, 255)));
        }
        Mask { size, covers: texels.iter().map(|t| (t & 255) as u8).collect(), left: 0, line: 0, wide: dfont::signature_width(high) }
    }

    /// The letters so high, in the same condensed face as the F10 headings.
    fn letters(&mut self, high: u32, figure: bool) -> HFONT {
        if let Some(found) = self.fonts.iter().find(|f| (f.0, f.1) == (high, figure)) {
            return found.2;
        }
        let (name, weight) = (dfont::title_family(), FW_BOLD as i32);
        // SAFETY: a plain creation; the name ends with a nought.
        let font = unsafe {
            let (set, precision, clip) = (DEFAULT_CHARSET as u32, OUT_TT_PRECIS as u32, CLIP_DEFAULT_PRECIS as u32);
            let family = u32::from(VARIABLE_PITCH | FF_SWISS);
            CreateFontW(-(high as i32), 0, 0, 0, weight, 0, 0, 0, set, precision, clip, ANTIALIASED_QUALITY as u32, family, name.as_ptr())
        };
        // (A panel has a handful of sizes; one that is made larger and smaller all the time does not keep them all.)
        if self.fonts.len() >= 12 {
            // SAFETY: made here, once each, and not chosen now.
            self.fonts.drain(..).for_each(|(.., font)| _ = unsafe { DeleteObject(font) });
        }
        self.fonts.push((high, figure, font));
        font
    }

    /// A text so high. `figure`: a number, every figure of it in a cell as wide as the widest, at the right end of the room that `room` would
    /// take (if that is more than its own).
    fn write(&mut self, text: &str, size: f32, figure: bool, room: &str) -> std::sync::Arc<Mask> {
        let key=(text.to_owned(),size.to_bits(),figure,room.to_owned());
        if let Some(found)=self.masks.get(&key) {return found.clone();}
        let mask=std::sync::Arc::new(if room=="logo" {self.sign(size)}else{self.raster(text,size,figure,room)});
        if self.masks.len()>=192 {self.masks.clear();}
        self.masks.insert(key,mask.clone());
        mask
    }
    fn raster(&mut self, text: &str, size: f32, figure: bool, room: &str) -> Mask {
        let size = size.round().max(1.0) as u32;
        let times = (Self::ROOM[1] / (size * 2)).clamp(1, 4);
        let font = self.letters(size * times, figure);
        let (text, room, dc) = (wide(text), wide(room), self.canvas.dc());
        // SAFETY: the canvas's own; the letters live as long as the pen, and are not chosen any more after this.
        let (own, all, rise, down) = unsafe {
            let before = SelectObject(dc, font);
            let mut said = TEXTMETRICW::default();
            GetTextMetricsW(dc, &mut said);
            let own = if figure { dfont::figures_width(dc, &text) } else { super::draw::width_of(dc, &text) };
            let all = if figure { own.max(dfont::figures_width(dc, &room)) } else { own };
            SelectObject(dc, before);
            (own.max(1) as u32, all.max(1) as u32, said.tmAscent.max(0) as u32, said.tmHeight.max(1) as u32)
        };
        // (The line the text stands on falls between two of the smaller texels, so that all words stand on the same.)
        let lead = (times - rise % times) % times;
        // A texel of room on the left and three on the right, for what reaches beyond the text's own.
        let [w, h] = [(all.div_ceil(times) + 4).min(Self::ROOM[0] / times), (lead + down).div_ceil(times).min(Self::ROOM[1] / times)];
        // (Only what is drawn on is wiped: the canvas is large.)
        self.canvas.texels().chunks_exact_mut(Self::ROOM[0] as usize).take((h * times) as usize).for_each(|row| row[..(w * times) as usize].fill(0));
        // SAFETY: as above; texts are as long as is said.
        unsafe {
            let before = SelectObject(dc, font);
            SetTextColor(dc, 0xff_ffff);
            let x = (times + all - own) as i32;
            if figure {
                dfont::figures_out(dc, x, lead as i32, &text);
            } else {
                TextOutW(dc, x, lead as i32, text.as_ptr(), text.len() as i32);
            }
            SelectObject(dc, before);
        }
        let mut sums = vec![0u32; (w * h) as usize];
        for (y, row) in self.canvas.texels().chunks_exact(Self::ROOM[0] as usize).take((h * times) as usize).enumerate() {
            for (x, &t) in row[..(w * times) as usize].iter().enumerate() {
                let covers = (t & 255).max(t >> 8 & 255).max(t >> 16 & 255);
                sums[y / times as usize * w as usize + x / times as usize] += covers;
            }
        }
        // (Thin strokes made smaller look faint: they are lifted a little.)
        let lifted = |sum: u32| ((sum as f32 / (times * times * 255) as f32).powf(0.8) * 255.0).round() as u8;
        Mask { size: [w, h], covers: sums.into_iter().map(lifted).collect(), left: 1, line: ((lead + rise) / times) as i32, wide: all as f32 / times as f32 }
    }
}

impl Drop for Pen {
    fn drop(&mut self) {
        // SAFETY: made here, once each, and not chosen any more.
        self.fonts.iter().for_each(|&(.., font)| _ = unsafe { DeleteObject(font) });
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn it_says_what_is_known() {
        let words = |said: Said| said.words.into_iter().map(|w| w.0).collect::<Vec<_>>().join(" ");
        assert_eq!(words(Said::of(Some(16.7), Some(20.0), None, true)), "60 FPS 16.7 ms 1% LOW 50");
        assert_eq!(words(Said::of(Some(16.7), None, Some(118), true)), "60 BASE OUTPUT 118 16.7 ms");
        assert_eq!(words(Said::of(Some(16.7), Some(20.0), None, false)), "60 FPS");
        assert_eq!(words(Said::of(None, None, None, true)), "- FPS");
    }

    #[test]
    fn its_shade_is_light_and_its_words_are_not() {
        let said = Said::of(Some(16.7), Some(20.0), None, true);
        let mut pen = Pen::new().unwrap();
        let ([w, h], texels) = said.paint(&mut pen, 1080, 1.0, 0.45, &[[0; 3]; 4]);
        assert_eq!((h, texels.len()), (59, (w * h) as usize));
        let at = |x: u32, y: u32| texels[(y * w + x) as usize];
        // It is a tab: nothing in its corners, the shade inside of it, and a border along its edge that covers more than the shade.
        assert_eq!([at(0, 0), at(w - 1, 0), at(0, h - 1), at(w - 1, h - 1)], [0; 4]);
        assert_eq!(at(10, h / 2), 115 << 24, "black, multiplied by how much it covers");
        assert!(at(w / 2, 0) >> 24 > 150 && at(w / 2, h - 1) >> 24 > 150, "{:08x}", at(w / 2, 0));
        let white = 0xff00_0000 | u32::from_be_bytes([0, theme::TEXT_MAIN[0], theme::TEXT_MAIN[1], theme::TEXT_MAIN[2]]);
        assert!(texels.iter().filter(|&&t| t == white).count() > 50, "the figures are white");
        // Every colour is multiplied by how much its texel covers.
        assert!(texels.iter().all(|t| [16, 8, 0].iter().all(|shift| t >> shift & 255 <= t >> 24)));
        let (large, _) = said.paint(&mut pen, 1080, 2.0, 0.45, &[[0; 3]; 4]);
        assert!(large[1] == 118, "{large:?}");
        // Without a shade there is no border either: the words alone.
        let (_, bare) = said.paint(&mut pen, 1080, 1.0, 0.0, &[[0; 3]; 4]);
        assert_eq!((bare[(w / 2) as usize], bare[(h / 2 * w + 6) as usize]), (0, 0));
    }

    #[test]
    fn a_number_that_changes_moves_nothing() {
        let mut pen = Pen::new().unwrap();
        let mut size = |frame: f32, slow: f32, shown| Said::of(Some(frame), Some(slow), shown, true).paint(&mut pen, 1080, 1.0, 0.45, &[[0; 3]; 4]).0;
        // (111 a second and 9.0 ms each, 71 and 14.1: other figures, and as many or fewer of them.)
        assert_eq!(size(9.0, 9.9, None), size(14.1, 25.0, None));
        assert_eq!(size(9.0, 9.9, Some(222)), size(14.1, 25.0, Some(71)));
        assert!(size(9.0, 9.9, Some(222))[0] > size(9.0, 9.9, None)[0]);
        // What is generated is told from what the engine draws by its colour.
        let accent = 0xff00_0000 | u32::from_be_bytes([0, theme::ACCENT[0], theme::ACCENT[1], theme::ACCENT[2]]);
        let mut count = |shown| Said::of(Some(16.7), None, shown, true).paint(&mut pen, 1080, 1.0, 0.45, &[[0; 3]; 4]).1.iter().filter(|&&t| t == accent).count();
        assert!(count(Some(118)) > 50 && count(None) == 0, "{} {}", count(Some(118)), count(None));
    }
}

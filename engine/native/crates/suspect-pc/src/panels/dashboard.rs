use std::{
    fs, io,
    path::{Path, PathBuf},
};

pub fn next(panel: u8, line: bool) -> (u8, bool) {
    match (panel, line) {
        (0, false) => (0, true),
        (0, true) => (1, true),
        (1, _) => (2, line),
        _ => (0, false),
    }
}

pub fn marker() -> io::Result<PathBuf> {
    std::env::var_os("SUSPECT_NATIVE_HOME")
        .map(PathBuf::from)
        .filter(|home| home.is_absolute())
        .map(|home| home.join("dashboard.enabled"))
        .ok_or_else(|| io::Error::other("AizenVI home unavailable"))
}

pub fn save(path: &Path, enabled: bool) -> io::Result<()> {
    if enabled {
        if path.is_file() {
            return Ok(());
        }
        return fs::write(path, b"1");
    }
    match fs::remove_file(path) {
        Err(e) if e.kind() == io::ErrorKind::NotFound => Ok(()),
        other => other,
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn cycle() {
        let mut state = (0, true);
        for expected in [(1, true), (2, true), (0, false), (0, true)] {
            state = next(state.0, state.1);
            assert_eq!(state, expected);
        }
        assert_eq!(next(2, false), (0, false));
    }
    #[test]
    fn preference() {
        let p = std::env::temp_dir().join(format!("aizen-test-{}", std::process::id()));
        save(&p, true).unwrap();
        assert_eq!(fs::read(&p).unwrap(), b"1");
        save(&p, false).unwrap();
        assert!(!p.exists());
        save(&p, false).unwrap();
    }
}

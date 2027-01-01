# plain: as before. record: counts what runs while somebody plays (slower; home\profile\play-*.profraw). guided: built by those counts (profile\play.profdata).
param([ValidateSet('plain','record','guided')][string]$Mode='plain')
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$target='x86_64-pc-windows-msvc'
$flags="--remap-path-prefix=$env:USERPROFILE=/build -C link-arg=/PDBALTPATH:%_PDB%"
$env:CARGO_PROFILE_RELEASE_DEBUG="0"
$env:CARGO_PROFILE_RELEASE_STRIP="debuginfo"
$env:SUSPECT_NATIVE_PROFILE_TRAIN=if($Mode -eq 'record'){'1'}else{'0'}
$env:RUSTFLAGS=$flags
if($Mode -eq 'record'){$env:RUSTFLAGS+=' -Cprofile-generate'}
if($Mode -eq 'guided'){
  $counts="$root\profile\play.profdata"
  if(!(Test-Path $counts)){throw 'No recorded play: profile\play.profdata'}
  $env:RUSTFLAGS+=" -Cprofile-use=$counts"
}
$env:CARGO_TARGET_DIR="$root\build\native"
Set-Location "$root\engine\native"
# With a target the flags do not reach build scripts.
cargo build --release --locked --target $target -p suspect-native-maker
if($LASTEXITCODE){throw "Native build failed"}
$env:SUSPECT_NATIVE_NATIVE_LIST="$root\aizen-pipelines.bin"
$env:SUSPECT_NATIVE_NATIVE_DIR="$env:CARGO_TARGET_DIR\$target\release"
$env:SUSPECT_NATIVE_D3D12_DIR="$root\D3D12"
$env:RUSTFLAGS=$flags
$env:SUSPECT_NATIVE_PROFILE_TRAIN='0'
$env:CARGO_TARGET_DIR="$root\build\host"
Set-Location "$root\engine"
cargo build --release --locked -p suspect-native
if($LASTEXITCODE){throw "Host build failed"}

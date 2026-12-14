from pathlib import Path
import urllib.request

PKG = Path("app/src/main/java/com/chiyuri/player")
splash = PKG / "ChiyuriStartupSplash.kt"
font_dir = Path("app/src/main/res/font")
font_dir.mkdir(parents=True, exist_ok=True)
license_dir = Path("app/src/main/assets/licenses")
license_dir.mkdir(parents=True, exist_ok=True)

font_url = "https://raw.githubusercontent.com/google/fonts/main/ofl/cinzeldecorative/CinzelDecorative-Regular.ttf"
license_url = "https://raw.githubusercontent.com/google/fonts/main/ofl/cinzeldecorative/OFL.txt"
font_path = font_dir / "cinzel_decorative.ttf"
license_path = license_dir / "CinzelDecorative-OFL.txt"

if not font_path.exists() or font_path.stat().st_size < 1000:
    urllib.request.urlretrieve(font_url, font_path)
if not license_path.exists() or license_path.stat().st_size < 100:
    urllib.request.urlretrieve(license_url, license_path)
if font_path.stat().st_size < 1000 or license_path.stat().st_size < 100:
    raise SystemExit("patch_0480: Cinzel Decorative font or OFL license download is incomplete")

source = splash.read_text(encoding="utf-8")
old_decl = "    val creditGothic = remember { FontFamily(Font(R.font.unifraktur_maguntia)) }"
new_decl = "    val creditGothic = remember { FontFamily(Font(R.font.cinzel_decorative)) }"
if source.count(old_decl) == 1:
    source = source.replace(old_decl, new_decl, 1)
elif source.count(new_decl) == 1:
    print("patch_0480: Cinzel Decorative declaration already present")
else:
    raise SystemExit("patch_0480: artist credit font declaration does not match expected Unifraktur Maguntia baseline")

credit = '                    text = "Art by DemoNeSSa",'
if source.count(credit) != 1:
    raise SystemExit("patch_0480: artist credit text not found exactly once")
credit_start = source.index(credit)
credit_end = source.index("\n                )", credit_start)
credit_block = source[credit_start:credit_end]
if "fontFamily = creditGothic" not in credit_block:
    raise SystemExit("patch_0480: artist credit is not bound to its dedicated font family")
splash.write_text(source, encoding="utf-8")

gradle = Path("app/build.gradle.kts")
g = gradle.read_text(encoding="utf-8")
if g.count('versionName = "0.6.8"') == 1 and g.count('orElse("452")') == 1:
    g = g.replace('versionName = "0.6.8"', 'versionName = "0.6.9"', 1)
    g = g.replace('orElse("452")', 'orElse("453")', 1)
elif g.count('versionName = "0.6.9"') == 1 and g.count('orElse("453")') == 1:
    print("patch_0480: version already 0.6.9/453")
else:
    raise SystemExit("patch_0480: version baseline mismatch; expected 0.6.8/452 or 0.6.9/453")

gradle.write_text(g, encoding="utf-8")
assert "R.font.cinzel_decorative" in splash.read_text(encoding="utf-8")
assert 'versionName = "0.6.9"' in gradle.read_text(encoding="utf-8")
print("patch_0480: Art by DemoNeSSa uses Cinzel Decorative (OFL); version 0.6.9/453")

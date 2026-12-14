from pathlib import Path
import urllib.request

PKG = Path("app/src/main/java/com/chiyuri/player")
main = PKG / "MainActivity.kt"
splash = PKG / "ChiyuriStartupSplash.kt"

# Keep the splash title in Unifraktur Cook, but give the artist credit its
# own, visibly different blackletter face: Unifraktur Maguntia (OFL).
font_dir = Path("app/src/main/res/font")
font_dir.mkdir(parents=True, exist_ok=True)
license_dir = Path("app/src/main/assets/licenses")
license_dir.mkdir(parents=True, exist_ok=True)

font_url = "https://raw.githubusercontent.com/google/fonts/main/ofl/unifrakturmaguntia/UnifrakturMaguntia-Book.ttf"
license_url = "https://raw.githubusercontent.com/google/fonts/main/ofl/unifrakturmaguntia/OFL.txt"
font_path = font_dir / "unifraktur_maguntia.ttf"
license_path = license_dir / "UnifrakturMaguntia-OFL.txt"

if not font_path.exists() or font_path.stat().st_size < 1000:
    urllib.request.urlretrieve(font_url, font_path)
if not license_path.exists() or license_path.stat().st_size < 100:
    urllib.request.urlretrieve(license_url, license_path)
if font_path.stat().st_size < 1000 or license_path.stat().st_size < 100:
    raise SystemExit("patch_0479: Unifraktur Maguntia font or OFL license download is incomplete")

source = splash.read_text(encoding="utf-8")
font_decl = "    val creditGothic = remember { FontFamily(Font(R.font.unifraktur_maguntia)) }"
if font_decl not in source:
    anchor = "        val gothic = remember { FontFamily(Font(R.font.unifraktur_cook)) }"
    if source.count(anchor) != 1:
        raise SystemExit("patch_0479: splash Unifraktur Cook declaration not found exactly once")
    source = source.replace(anchor, anchor + "\n" + font_decl, 1)

credit = '                    text = "Art by DemoNeSSa",'
if source.count(credit) != 1:
    raise SystemExit("patch_0479: artist credit text not found exactly once")
credit_start = source.index(credit)
credit_end = source.index("\n                )", credit_start)
credit_block = source[credit_start:credit_end]
if "fontFamily = creditGothic" not in credit_block:
    if credit_block.count("fontFamily = gothic") != 1:
        raise SystemExit("patch_0479: artist credit font anchor not found exactly once")
    credit_block = credit_block.replace("fontFamily = gothic", "fontFamily = creditGothic", 1)
    source = source[:credit_start] + credit_block + source[credit_end:]
splash.write_text(source, encoding="utf-8")

# Replace only the branded top-bar wordmark, not unrelated occurrences of the name.
source = main.read_text(encoding="utf-8")
old = 'Text("Chiyuri", color = MaterialTheme.colorScheme.primary, fontSize = 25.sp, fontFamily = androidx.compose.ui.text.font.FontFamily(androidx.compose.ui.text.font.Font(com.chiyuri.player.R.font.unifraktur_cook)), fontWeight = androidx.compose.ui.text.font.FontWeight.Bold, style = androidx.compose.ui.text.TextStyle(shadow = androidx.compose.ui.graphics.Shadow(Color(0xFFFF2038), offset = androidx.compose.ui.geometry.Offset(0f, 2f), blurRadius = 9f)))'
new = 'Text("ChiyuriPlayer", color = Color.White, fontSize = 25.sp, fontFamily = androidx.compose.ui.text.font.FontFamily(androidx.compose.ui.text.font.Font(com.chiyuri.player.R.font.unifraktur_cook)), fontWeight = androidx.compose.ui.text.font.FontWeight.Bold)'
if source.count(old) == 1:
    source = source.replace(old, new, 1)
elif source.count(new) == 1:
    print("patch_0479: top wordmark already updated")
else:
    raise SystemExit(f"patch_0479: expected one branded top wordmark, found old={source.count(old)}, new={source.count(new)}")
main.write_text(source, encoding="utf-8")

# The previous 0.6.7 build is already published; this visual correction is a new release.
gradle = Path("app/build.gradle.kts")
g = gradle.read_text(encoding="utf-8")
if g.count('versionName = "0.6.7"') == 1 and g.count('orElse("451")') == 1:
    g = g.replace('versionName = "0.6.7"', 'versionName = "0.6.8"', 1)
    g = g.replace('orElse("451")', 'orElse("452")', 1)
elif g.count('versionName = "0.6.8"') == 1 and g.count('orElse("452")') == 1:
    print("patch_0479: version already 0.6.8/452")
else:
    raise SystemExit("patch_0479: version baseline mismatch; expected 0.6.7/451 or 0.6.8/452")
gradle.write_text(g, encoding="utf-8")

assert 'R.font.unifraktur_maguntia' in splash.read_text(encoding="utf-8")
assert 'Text("ChiyuriPlayer", color = Color.White' in main.read_text(encoding="utf-8")
print("patch_0479: separate Unifraktur Maguntia artist credit, matching ChiyuriPlayer top wordmark, version 0.6.8/452")

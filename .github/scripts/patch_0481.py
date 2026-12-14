from pathlib import Path
p = Path("app/src/main/res/font/unifraktur_maguntia.ttf")
if p.exists():
    p.unlink()
    print("patch_0481: removed obsolete unused Unifraktur Maguntia resource; artist credit now uses Cinzel Decorative")
else:
    print("patch_0481: obsolete Unifraktur Maguntia resource already absent")
splash = Path("app/src/main/java/com/chiyuri/player/ChiyuriStartupSplash.kt").read_text(encoding="utf-8")
if "R.font.cinzel_decorative" not in splash:
    raise SystemExit("patch_0481: Cinzel Decorative is not referenced by splash")
if "R.font.unifraktur_maguntia" in splash:
    raise SystemExit("patch_0481: stale Unifraktur Maguntia reference remains")
print("patch_0481: artist credit font reference verified")

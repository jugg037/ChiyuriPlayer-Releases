from pathlib import Path

# Spatial audio is outside the 0.6.3 regression scope. The historical patch
# targets a UI row that no longer exists in the source archive, so do not
# mutate audio settings or fail the release pipeline for this unrelated item.
pkg = Path("app/src/main/java/com/chiyuri/player")
main = (pkg / "MainActivity.kt").read_text(encoding="utf-8")
if "Пространственное звучание" in main:
    print("patch_0457: spatial audio UI already exists; preserved")
else:
    print("patch_0457: skipped obsolete spatial audio UI patch; no unrelated audio changes")

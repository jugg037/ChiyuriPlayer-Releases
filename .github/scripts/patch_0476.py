from pathlib import Path

PKG = Path("app/src/main/java/com/chiyuri/player")

def replace_once(path: Path, old: str, new: str, label: str):
    source = path.read_text(encoding="utf-8")
    count = source.count(old)
    if count != 1:
        raise SystemExit(f"patch_0476 {label}: expected exactly one anchor, found {count}")
    path.write_text(source.replace(old, new, 1), encoding="utf-8")

main = PKG / "MainActivity.kt"

# Do not use weight for the video list: this screen is hosted in a parent
# layout whose vertical constraints can be unbounded. Give LazyColumn a
# finite, non-zero viewport instead.
replace_once(
    main,
    "Column(Modifier.fillMaxWidth().then(if (onPlayQueue != null || isVideo) Modifier.fillMaxHeight() else Modifier)) {",
    "Column(Modifier.fillMaxWidth().then(if (onPlayQueue != null) Modifier.fillMaxHeight() else Modifier)) {",
    "remove video fillMaxHeight"
)
replace_once(
    main,
    "modifier = Modifier.fillMaxWidth().then(if (onPlayQueue != null || isVideo) Modifier.weight(1f) else Modifier.heightIn(max = 280.dp)),",
    "modifier = Modifier.fillMaxWidth().then(\n                if (onPlayQueue != null) Modifier.weight(1f)\n                else if (isVideo) Modifier.heightIn(min = 180.dp, max = 520.dp)\n                else Modifier.heightIn(max = 280.dp)\n            ),",
    "bounded video gallery viewport"
)

# Add a regression assertion to the existing media-library test suite.
test = Path("app/src/test/java/com/chiyuri/player/MediaLibrarySortingTest.kt")
source = test.read_text(encoding="utf-8")
if "videoGalleryUsesBoundedViewport" not in source:
    pos = source.rfind("\n}")
    if pos < 0:
        raise SystemExit("patch_0476: MediaLibrarySortingTest class close missing")
    source = source[:pos] + '''
    @Test fun videoGalleryUsesBoundedViewport() {
        val main = java.io.File("src/main/java/com/chiyuri/player/MainActivity.kt")
        if (main.exists()) {
            val text = main.readText()
            assertTrue(text.contains("Modifier.heightIn(min = 180.dp, max = 520.dp)"))
            assertFalse(text.contains("onPlayQueue != null || isVideo) Modifier.weight(1f)"))
        }
    }
''' + source[pos:]
    # Unit tests run from module root, so use source path relative to app/.
    source = source.replace(
        'java.io.File("src/main/java/com/chiyuri/player/MainActivity.kt")',
        'java.io.File("src/main/java/com/chiyuri/player/MainActivity.kt")'
    )
    if "import org.junit.Assert.assertTrue" not in source:
        source = source.replace("import org.junit.Assert.assertEquals", "import org.junit.Assert.assertEquals\nimport org.junit.Assert.assertTrue\nimport org.junit.Assert.assertFalse", 1)
    test.write_text(source, encoding="utf-8")

print("patch_0476: video LazyColumn now has a finite 180–520dp viewport instead of a potentially unbounded weighted height")

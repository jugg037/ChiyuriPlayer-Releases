from pathlib import Path
import hashlib

ROOT = Path("app/src/main/java/com/chiyuri/player")

def replace_once(path: Path, old: str, new: str, label: str) -> None:
    source = path.read_text(encoding="utf-8")
    if old in source:
        source = source.replace(old, new)
        path.write_text(source, encoding="utf-8")
    elif new not in source:
        raise SystemExit(f"patch_0482: expected source pattern missing: {label}")

def remove_redundant_media3_optin(path: Path) -> int:
    source = path.read_text(encoding="utf-8")
    removable = {
        "@OptIn(UnstableApi::class)",
        "@OptIn(androidx.media3.common.util.UnstableApi::class)",
    }
    lines = source.splitlines(keepends=True)
    kept = []
    count = 0
    for line in lines:
        if line.strip() in removable:
            count += 1
        else:
            kept.append(line)
    if count:
        path.write_text("".join(kept), encoding="utf-8")
    return count

# Remove Kotlin opt-in annotations that are ineffective for Media3's Java @UnstableApi.
expected_optins = {
    "AudioEffectsController.kt": 1,
    "AudioVisualizer.kt": 1,
    "MainActivity.kt": 1,
    "PlaybackService.kt": 1,
    "SmbDataSource.kt": 4,
}
for name, expected in expected_optins.items():
    count = remove_redundant_media3_optin(ROOT / name)
    if count not in (0, expected):
        raise SystemExit(f"patch_0482: unexpected @OptIn count in {name}: {count}, expected {expected}")
    source = (ROOT / name).read_text(encoding="utf-8")
    if "@OptIn(UnstableApi::class)" in source or "@OptIn(androidx.media3.common.util.UnstableApi::class)" in source:
        raise SystemExit(f"patch_0482: redundant Kotlin @OptIn remains in {name}")

updates = ROOT / "AppUpdates.kt"
replace_once(
    updates,
    r'''    const val CURRENT_VERSION = BuildConfig.VERSION_NAME
    const val CURRENT_VERSION_CODE = BuildConfig.VERSION_CODE

    fun autoEnabled(context: Context)''',
    r'''    const val CURRENT_VERSION = BuildConfig.VERSION_NAME
    const val CURRENT_VERSION_CODE = BuildConfig.VERSION_CODE

    internal fun parseReleaseVersionCode(body: String): Int? {
        val explicit = Regex("""(?im)^\s*versionCode\s*[:=]\s*(\d+)\s*$""").find(body)
            ?.groupValues?.getOrNull(1)?.toIntOrNull()
        if (explicit != null) return explicit
        return Regex("""(?im)^\s*Версия приложения:\s*\d+(?:\.\d+){2}\s*[-–]\s*(\d+)\.?\s*$""").find(body)
            ?.groupValues?.getOrNull(1)?.toIntOrNull()
    }

    fun autoEnabled(context: Context)''',
    "release versionCode parser"
)
replace_once(
    updates,
    r'''            val declaredVersionCode = Regex("""(?im)^\s*versionCode\s*[:=]\s*(\d+)\s*$""")
                .find(json.optString("body"))
                ?.groupValues
                ?.getOrNull(1)
                ?.toIntOrNull()''',
    r'''            val declaredVersionCode = parseReleaseVersionCode(json.optString("body"))''',
    "use release versionCode parser"
)
replace_once(updates, "apk!!.getString(", "apk.getString(", "APK asset non-null access")
replace_once(updates, "checksum!!.getString(", "checksum.getString(", "checksum asset non-null access")
replace_once(updates, "apk!!.optLong(", "apk.optLong(", "APK size non-null access")
replace_once(updates, "(currentWorkInfo?.tags ?: emptySet())", "currentWorkInfo.tags", "WorkInfo tags non-null access")

lyrics = ROOT / "LyricsScreen.kt"
replace_once(lyrics, "embedded?.plainLyrics?.let", "embedded.plainLyrics?.let", "embedded plain lyrics")
replace_once(
    lyrics,
    """                                embedded.plainLyrics?.let(LyricsTextFormatter::format),
                                embedded?.syncedLyrics""",
    """                                embedded.plainLyrics?.let(LyricsTextFormatter::format),
                                embedded.syncedLyrics""",
    "embedded synced lyrics in validated branch"
)

capture = ROOT / "VideoFrameCapture.kt"
replace_once(capture, "bitmap!!.compress(", "bitmap.compress(", "video frame bitmap")
replace_once(
    ROOT / "WebDavDataSource.kt",
    """            val body = opened.body ?: run {
                opened.close()
                throw IOException("WebDAV вернул пустой файл")
            }""",
    "            val body = opened.body",
    "WebDAV non-null response body"
)
replace_once(
    ROOT / "WebDavNetworkClient.kt",
    '            val xml = response.body?.string() ?: throw IOException("WebDAV не вернул список файлов")',
    "            val xml = response.body.string()",
    "WebDAV non-null response body string"
)

test_file = Path("app/src/test/java/com/chiyuri/player/AppUpdatesVersionParserTest.kt")
test_content = '''package com.chiyuri.player

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class AppUpdatesVersionParserTest {
    @Test
    fun parsesVersionCodeFromCurrentReleaseNotes() {
        assertEquals(454, AppUpdates.parseReleaseVersionCode("Изменения\\nВерсия приложения: 0.6.10 - 454."))
    }

    @Test
    fun parsesExplicitVersionCodeField() {
        assertEquals(455, AppUpdates.parseReleaseVersionCode("versionCode: 455"))
    }

    @Test
    fun returnsNullWhenReleaseNotesDoNotDeclareVersionCode() {
        assertNull(AppUpdates.parseReleaseVersionCode("Исправления и улучшения."))
    }
}
'''
if test_file.exists():
    if test_file.read_text(encoding="utf-8") != test_content:
        raise SystemExit("patch_0482: AppUpdatesVersionParserTest already exists with different content")
else:
    test_file.parent.mkdir(parents=True, exist_ok=True)
    test_file.write_text(test_content, encoding="utf-8")

# Replace remaining force unwraps with stable local snapshots or validated children.
replace_once(
    ROOT / "AudioVisualizer.kt",
    """        appContext = context.applicationContext
        player = exoPlayer
        val prefs = appContext!!.getSharedPreferences("visualizer_settings", Context.MODE_PRIVATE)""",
    """        val app = context.applicationContext
        appContext = app
        player = exoPlayer
        val prefs = app.getSharedPreferences("visualizer_settings", Context.MODE_PRIVATE)""",
    "visualizer application context"
)
replace_once(
    ROOT / "TrackDetailsComponents.kt",
    """        if (bitmap != null) {
            Image(
                bitmap = bitmap!!.asImageBitmap(),""",
    """        val currentBitmap = bitmap
        if (currentBitmap != null) {
            Image(
                bitmap = currentBitmap.asImageBitmap(),""",
    "artwork bitmap snapshot"
)
replace_once(
    ROOT / "MediaFileInfo.kt",
    """    androidx.compose.material3.AlertDialog(
        onDismissRequest = onDismiss,""",
    """    val currentInfo = info
    androidx.compose.material3.AlertDialog(
        onDismissRequest = onDismiss,""",
    "file info state snapshot"
)
replace_once(
    ROOT / "MediaFileInfo.kt",
    """                } else if (info == null) {
                    androidx.compose.material3.Text("Нет выбранного файла.")
                } else {
                    val value = info!!""",
    """                } else if (currentInfo == null) {
                    androidx.compose.material3.Text("Нет выбранного файла.")
                } else {
                    val value = currentInfo""",
    "file info non-null access"
)
replace_once(
    ROOT / "MainActivity.kt",
    """                controller = future.get()
                setContent {
                    ChiyuriTheme {
                        PlayerHome(
                            player = controller!!,""",
    """                val mediaController = future.get()
                controller = mediaController
                setContent {
                    ChiyuriTheme {
                        PlayerHome(
                            player = mediaController,""",
    "media controller future result"
)
replace_once(
    ROOT / "MainActivity.kt",
    """    Column(modifier = modifier.fillMaxWidth()) {
        if (selectedPlaylist == null) {""",
    """    val currentPlaylist = selectedPlaylist
    Column(modifier = modifier.fillMaxWidth()) {
        if (currentPlaylist == null) {""",
    "playlist state snapshot"
)
replace_once(
    ROOT / "MainActivity.kt",
    "            val activePlaylist = selectedPlaylist!!",
    "            val activePlaylist = currentPlaylist",
    "playlist non-null access"
)
replace_once(
    ROOT / "Mp4MetadataWriter.kt",
    """            val root = parseSingleBox(originalMoov)
            require(root.type == "moov" && root.children != null) { "Повреждена структура moov atom." }
            require(root.children!!.none { it.type == "cmov" || it.type == "mvex" }) {""",
    """            val root = parseSingleBox(originalMoov)
            require(root.type == "moov") { "Повреждена структура moov atom." }
            val rootChildren = root.children ?: error("Повреждена структура moov atom.")
            require(rootChildren.none { it.type == "cmov" || it.type == "mvex" }) {""",
    "MP4 root children validation"
)
replace_once(
    ROOT / "Mp4MetadataWriter.kt",
    """    private fun serializeBox(box: Box): ByteArray {
        val body = if (box.children != null) {
            val output = java.io.ByteArrayOutputStream()
            output.write(box.prefix)
            box.children!!.forEach { output.write(serializeBox(it)) }""",
    """    private fun serializeBox(box: Box): ByteArray {
        val children = box.children
        val body = if (children != null) {
            val output = java.io.ByteArrayOutputStream()
            output.write(box.prefix)
            children.forEach { output.write(serializeBox(it)) }""",
    "MP4 child serialization"
)
replace_once(
    ROOT / "VideoGalleryTile.kt",
    """                if (thumbnail != null) {
                    Image(thumbnail!!.asImageBitmap(),""",
    """                val currentThumbnail = thumbnail
                if (currentThumbnail != null) {
                    Image(currentThumbnail.asImageBitmap(),""",
    "video thumbnail snapshot"
)

gradle = Path("app/build.gradle.kts")
g = gradle.read_text(encoding="utf-8")
if 'versionName = "0.6.9"' in g and 'orElse("453")' in g:
    g = g.replace('versionName = "0.6.9"', 'versionName = "0.6.10"', 1)
    g = g.replace('orElse("453")', 'orElse("454")', 1)
elif 'versionName = "0.6.10"' in g and 'orElse("454")' in g:
    pass
else:
    raise SystemExit("patch_0482: expected version baseline 0.6.9/453 or already-updated 0.6.10/454")
gradle.write_text(g, encoding="utf-8")

# Verify the font payload and its license before it can enter a release APK.
font = Path("app/src/main/res/font/cinzel_decorative.ttf")
license_file = Path("app/src/main/assets/licenses/CinzelDecorative-OFL.txt")
if not font.is_file() or hashlib.sha256(font.read_bytes()).hexdigest() != "5b862be329103ad287a10f0a53e27a40e8cc519999253f1a0223e2dc330b10b8":
    raise SystemExit("patch_0482: Cinzel Decorative font checksum mismatch")
if not license_file.is_file():
    raise SystemExit("patch_0482: required SIL Open Font License file is missing")
license_text = license_file.read_text(encoding="utf-8")
if "SIL OPEN FONT LICENSE Version 1.1" not in license_text or "Copyright (c) 2012 Natanael Gama" not in license_text:
    raise SystemExit("patch_0482: Cinzel Decorative OFL license content is incomplete")

splash = (ROOT / "ChiyuriStartupSplash.kt").read_text(encoding="utf-8")
if "R.font.cinzel_decorative" not in splash:
    raise SystemExit("patch_0482: startup artist credit is not using Cinzel Decorative")
# Repair the malformed widget root child emitted by the legacy widget patch.
widget = Path("app/src/main/res/layout/widget_player.xml")
if widget.exists():
    xml = widget.read_text(encoding="utf-8")
    if "<LinearLayou\\n" in xml:
        xml = xml.replace("<LinearLayou\\n", "<LinearLayout\\n", 1)
        widget.write_text(xml, encoding="utf-8")
    if "<LinearLayou " in xml:
        raise SystemExit("patch_0482: truncated LinearLayout tag remains in widget_player.xml")

# Normalize whitespace in all delivered text sources and parse every Android XML resource.
text_roots = [Path("app/src"), Path(".github/scripts"), Path(".github/workflows"), Path("gradle")]
text_files = [
    Path("app/build.gradle.kts"),
    Path("build.gradle.kts"),
    Path("settings.gradle.kts"),
    Path("gradle/wrapper/gradle-wrapper.properties"),
    Path("README.md"),
]
extensions = {".kt", ".py", ".xml", ".kts", ".yml", ".properties", ".md", ".txt"}
for root in text_roots:
    if root.exists():
        text_files.extend(path for path in root.rglob("*") if path.is_file() and path.suffix in extensions)
for path in dict.fromkeys(text_files):
    if not path.is_file():
        continue
    original = path.read_text(encoding="utf-8")
    lines = original.splitlines()
    normalized = "\n".join(line.rstrip(" " + chr(9)) for line in lines)
    if normalized and not normalized.endswith(chr(10)):
        normalized += "\n"
    if normalized != original:
        path.write_text(normalized, encoding="utf-8")
for path in Path("app/src").rglob("*.xml"):
    import xml.etree.ElementTree as ET
    try:
        ET.parse(path)
    except ET.ParseError as error:
        xml_lines = path.read_text(encoding="utf-8").splitlines()
        context = chr(10).join(f"{index + 1}: {line}" for index, line in enumerate(xml_lines))
        raise SystemExit(f"patch_0482: malformed Android XML at {path}: {error}\\n{context}")
for path in Path(".github/scripts").glob("patch_*.py"):
    compile(path.read_text(encoding="utf-8"), str(path), "exec")
for root in text_roots:
    if root.exists():
        for path in root.rglob("*"):
            if path.is_file() and path.suffix in extensions:
                for number, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
                    if line.rstrip(" " + chr(9)) != line:
                        raise SystemExit(f"patch_0482: trailing whitespace remains at {path}:{number}")
for path in ROOT.glob("*.kt"):
    if "!!" in path.read_text(encoding="utf-8"):
        raise SystemExit(f"patch_0482: force unwrap remains in production source: {path}")
print("patch_0482: whitespace, XML parsing and all patch-script syntax checks passed.")

print("patch_0482: Kotlin compiler warning fixes applied; version 0.6.10/454; font checksum and OFL license verified.")

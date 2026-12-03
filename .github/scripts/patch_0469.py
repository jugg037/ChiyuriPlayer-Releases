from pathlib import Path
import re

tests = Path("app/src/test/java/com/chiyuri/player")
for filename in ("Mp3Id3TagWriterTest.kt", "FlacAndMp4MetadataWriterTest.kt"):
    path = tests / filename
    source = path.read_text(encoding="utf-8")
    updated = re.sub(
        r'createTempDir\\(prefix = "([^"]+)"\\)',
        lambda match: f'Files.createTempDirectory("{match.group(1)}").toFile()',
        source
    )
    if "Files.createTempDirectory(" in updated and "import java.nio.file.Files" not in updated:
        marker = "import java.io.File\\n"
        if marker in updated:
            updated = updated.replace(marker, marker + "import java.nio.file.Files\\n", 1)
    if "createTempDir(" in updated:
        raise SystemExit(f"patch_0469: unsupported deprecated temp directory expression remains in {filename}")
    path.write_text(updated, encoding="utf-8")

controller = Path("app/src/main/java/com/chiyuri/player/AudioEffectsController.kt")
source = controller.read_text(encoding="utf-8")
prop = "    private var virtualizer: Virtualizer? = null"
if prop in source and "@Suppress(\\"DEPRECATION\\")\\n" + prop not in source:
    source = source.replace(prop, '    @Suppress("DEPRECATION")\\n' + prop, 1)
method = "    private fun attachToSession(audioSessionId: Int) {"
if method in source and '@Suppress("DEPRECATION") // Legacy session effect remains the supported best-effort virtualizer control.\\n' + method not in source:
    source = source.replace(
        method,
        '@Suppress("DEPRECATION") // Legacy session effect remains the supported best-effort virtualizer control.\\n' + method,
        1
    )
controller.write_text(source, encoding="utf-8")
print("patch_0469: deprecated temp directory fixtures and legacy Virtualizer warnings handled idempotently")

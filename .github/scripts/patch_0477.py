from pathlib import Path
import re

PKG = Path("app/src/main/java/com/chiyuri/player")

def replace_regex_once(path: Path, pattern: str, replacement: str, label: str):
    source = path.read_text(encoding="utf-8")
    updated, count = re.subn(pattern, replacement, source, count=1, flags=re.MULTILINE)
    if count != 1:
        raise SystemExit(f"patch_0477 {label}: expected one match, found {count}")
    path.write_text(updated, encoding="utf-8")

main = PKG / "MainActivity.kt"

# A vertically scrollable parent around a LazyColumn gives the child an
# unbounded height. The video tab must not nest these two vertical scrollers.
replace_regex_once(
    main,
    r'Column\(\s*Modifier\.weight\(1f\)\.fillMaxWidth\(\)\.verticalScroll\(rememberScrollState\(\)\)\s*\)\s*\{',
    'Column(Modifier.weight(1f).fillMaxWidth()) {',
    "remove outer video verticalScroll"
)

# Remove the redundant inline PlayerView from the tab. The video mini-player
# and fullscreen player remain the playback surfaces; the gallery gets room.
source = main.read_text(encoding="utf-8")
marker = "Box(Modifier.fillMaxWidth().padding(top = 12.dp)) {"
if marker in source:
    start = source.index(marker)
    brace = source.index("{", start)
    depth = 0
    end = None
    for i in range(brace, len(source)):
        if source[i] == "{":
            depth += 1
        elif source[i] == "}":
            depth -= 1
            if depth == 0:
                end = i + 1
                break
    if end is None:
        raise SystemExit("patch_0477: inline video preview block is unbalanced")
    source = source[:start] + source[end:]
    main.write_text(source, encoding="utf-8")
elif "AndroidView(" in source and "height(230.dp)" in source:
    raise SystemExit("patch_0477: found inline video preview but could not locate its block")
else:
    print("patch_0477: duplicate inline video preview already absent")

replace_regex_once(
    main,
    r'Column\(Modifier\.fillMaxWidth\(\)\.then\(if \(onPlayQueue != null\) Modifier\.fillMaxHeight\(\) else Modifier\)\) \{',
    'Column(Modifier.fillMaxWidth().then(if (onPlayQueue != null || isVideo) Modifier.fillMaxHeight() else Modifier)) {',
    "bound video browser column"
)

replace_regex_once(
    main,
    r'modifier = Modifier\.fillMaxWidth\(\)\.then\(\s*if \(onPlayQueue != null\) Modifier\.weight\(1f\)\s*else if \(isVideo\) Modifier\.heightIn\(min = 180\.dp, max = 520\.dp\)\s*else Modifier\.heightIn\(max = 280\.dp\)\s*\),',
    'modifier = Modifier.fillMaxWidth().then(\n                if (onPlayQueue != null || isVideo) Modifier.weight(1f)\n                else Modifier.heightIn(max = 280.dp)\n            ),',
    "make video LazyColumn consume bounded remaining height"
)

gradle = Path("app/build.gradle.kts")
gs = gradle.read_text(encoding="utf-8")
if gs.count('versionName = "0.6.5"') != 1 or gs.count('orElse("449")') != 1:
    raise SystemExit("patch_0477: expected version baseline 0.6.5/449")
gs = gs.replace('versionName = "0.6.5"', 'versionName = "0.6.6"', 1)
gs = gs.replace('orElse("449")', 'orElse("450")', 1)
gradle.write_text(gs, encoding="utf-8")

print("patch_0477: removed nested vertical scrolling from video tab; video gallery now owns a bounded weighted LazyColumn viewport; removed duplicate inline preview; version 0.6.6/450")

from pathlib import Path
import re

PKG = Path("app/src/main/java/com/chiyuri/player")

def replace_old_or_new(path: Path, pattern: str, replacement: str, already: str, label: str):
    source = path.read_text(encoding="utf-8")
    updated, count = re.subn(pattern, replacement, source, count=1, flags=re.MULTILINE)
    if count == 1:
        path.write_text(updated, encoding="utf-8")
        print(f"patch_0477 {label}: updated")
    elif re.search(already, source, flags=re.MULTILINE):
        print(f"patch_0477 {label}: already updated")
    else:
        excerpt = "\\n".join(line for line in source.splitlines() if "verticalScroll" in line or "onPlayQueue != null" in line or "heightIn(min = 180" in line)
        raise SystemExit(f"patch_0477 {label}: source anchor not found; relevant lines:\\n{excerpt[:2500]}")

main = PKG / "MainActivity.kt"

# A vertically scrollable parent around a LazyColumn gives the child an
# unbounded height. The video tab must not nest these two vertical scrollers.
replace_old_or_new(
    main,
    r'Column\\(\\s*Modifier\\.weight\\(1f\\)\\.fillMaxWidth\\(\\)\\.verticalScroll\\(rememberScrollState\\(\\)\\)\\s*\\)\\s*\\{',
    'Column(Modifier.weight(1f).fillMaxWidth()) {',
    r'Column\\(Modifier\\.weight\\(1f\\)\\.fillMaxWidth\\(\\)\\) \\{',
    "remove outer video verticalScroll"
)

# Remove the redundant inline PlayerView from the tab; video playback remains
# in the mini-player and fullscreen view. Use balanced braces, not a brittle
# multiline text replacement.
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
    print("patch_0477 duplicate inline video preview: removed")
else:
    print("patch_0477 duplicate inline video preview: already absent")

replace_old_or_new(
    main,
    r'Column\\(Modifier\\.fillMaxWidth\\(\\)\\.then\\(if \\(onPlayQueue != null\\) Modifier\\.fillMaxHeight\\(\\) else Modifier\\)\\) \\{',
    'Column(Modifier.fillMaxWidth().then(if (onPlayQueue != null || isVideo) Modifier.fillMaxHeight() else Modifier)) {',
    r'onPlayQueue != null \\|\\| isVideo',
    "bound video browser column"
)

replace_old_or_new(
    main,
    r'modifier = Modifier\\.fillMaxWidth\\(\\)\\.then\\(\\s*if \\(onPlayQueue != null\\) Modifier\\.weight\\(1f\\)\\s*else if \\(isVideo\\) Modifier\\.heightIn\\(min = 180\\.dp, max = 520\\.dp\\)\\s*else Modifier\\.heightIn\\(max = 280\\.dp\\)\\s*\\),',
    'modifier = Modifier.fillMaxWidth().then(\\n                if (onPlayQueue != null || isVideo) Modifier.weight(1f)\\n                else Modifier.heightIn(max = 280.dp)\\n            ),',
    r'if \\(onPlayQueue != null \\|\\| isVideo\\) Modifier\\.weight\\(1f\\)',
    "make video LazyColumn consume bounded remaining height"
)

gradle = Path("app/build.gradle.kts")
gs = gradle.read_text(encoding="utf-8")
old_version = gs.count('versionName = "0.6.5"')
old_code = gs.count('orElse("449")')
new_version = gs.count('versionName = "0.6.6"')
new_code = gs.count('orElse("450")')
if old_version == 1 and old_code == 1:
    gs = gs.replace('versionName = "0.6.5"', 'versionName = "0.6.6"', 1)
    gs = gs.replace('orElse("449")', 'orElse("450")', 1)
    gradle.write_text(gs, encoding="utf-8")
elif new_version == 1 and new_code == 1:
    print("patch_0477 version: already 0.6.6/450")
else:
    raise SystemExit(f"patch_0477 version baseline mismatch: old={old_version}/{old_code}, new={new_version}/{new_code}")

print("patch_0477: bounded video gallery scroll container and freed tab viewport; version 0.6.6/450")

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

gradle = Path("app/build.gradle.kts")
gradle_source = gradle.read_text(encoding="utf-8")
if gradle_source.count('versionName = "0.6.4"') != 1 or gradle_source.count('orElse("448")') != 1:
    raise SystemExit("patch_0476: expected version baseline 0.6.4/448")
gradle_source = gradle_source.replace('versionName = "0.6.4"', 'versionName = "0.6.5"', 1)
gradle_source = gradle_source.replace('orElse("448")', 'orElse("449")', 1)
gradle.write_text(gradle_source, encoding="utf-8")

print("patch_0476: video LazyColumn now has a finite 180–520dp viewport instead of a potentially unbounded weighted height")

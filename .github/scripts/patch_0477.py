from pathlib import Path

PKG = Path("app/src/main/java/com/chiyuri/player")

def replace_once(path: Path, old: str, new: str, label: str):
    source = path.read_text(encoding="utf-8")
    count = source.count(old)
    if count != 1:
        raise SystemExit(f"patch_0477 {label}: expected exactly one anchor, found {count}")
    path.write_text(source.replace(old, new, 1), encoding="utf-8")

main = PKG / "MainActivity.kt"

# The video tab wrapped LocalMediaBrowser (which owns a LazyColumn) in a
# vertically-scrollable Column. That gives the nested LazyColumn unbounded
# vertical constraints, so it can report scan counts while rendering no rows.
# Make the tab a bounded layout and let the gallery own vertical scrolling.
replace_once(
    main,
    "Column(\n                        Modifier.weight(1f).fillMaxWidth().verticalScroll(rememberScrollState())\n                    ) {",
    "Column(Modifier.weight(1f).fillMaxWidth()) {",
    "remove outer video verticalScroll"
)

# The old inline PlayerView consumed the same constrained viewport as the
# gallery. Video playback is already available through the video mini-player
# and fullscreen surface, so remove this duplicate preview from the tab.
replace_once(
    main,
    """                        Box(Modifier.fillMaxWidth().padding(top = 12.dp)) {
                            AndroidView(
                                factory = { videoPlayerView },
                                update = { it.player = player },
                                modifier = Modifier.fillMaxWidth().height(230.dp)
                            )
                            IconButton(
                                onClick = { isVideoFullscreen = true },
                                modifier = Modifier.align(Alignment.BottomEnd).padding(8.dp)
                                    .background(Color.Black.copy(alpha = 0.55f), RoundedCornerShape(50))
                            ) {
                                Icon(Icons.Default.Fullscreen, contentDescription = "Полноэкранный режим", tint = Color.White)
                            }
                        }
""",
    "",
    "remove duplicate inline video preview"
)

# Give the browser and its LazyColumn a finite height inside the tab. This
# makes the LazyColumn the only vertical scroller for the video gallery.
replace_once(
    main,
    "Column(Modifier.fillMaxWidth().then(if (onPlayQueue != null) Modifier.fillMaxHeight() else Modifier)) {",
    "Column(Modifier.fillMaxWidth().then(if (onPlayQueue != null || isVideo) Modifier.fillMaxHeight() else Modifier)) {",
    "bound video browser column"
)

replace_once(
    main,
    """modifier = Modifier.fillMaxWidth().then(
                if (onPlayQueue != null) Modifier.weight(1f)
                else if (isVideo) Modifier.heightIn(min = 180.dp, max = 520.dp)
                else Modifier.heightIn(max = 280.dp)
            ),""",
    """modifier = Modifier.fillMaxWidth().then(
                if (onPlayQueue != null || isVideo) Modifier.weight(1f)
                else Modifier.heightIn(max = 280.dp)
            ),""",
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

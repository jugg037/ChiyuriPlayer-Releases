from pathlib import Path

PKG = Path("app/src/main/java/com/chiyuri/player")

def dump(path, start=None, end=None, needles=(), radius=12):
    lines = path.read_text(encoding="utf-8").splitlines()
    print(f"===== SOURCE {path} ({len(lines)} lines) =====")
    if start is not None:
        for i in range(max(0, start-1), min(len(lines), end)):
            print(f"{i+1:04d}: {lines[i]}")
        return
    selected = set()
    for i, line in enumerate(lines):
        if any(n in line for n in needles):
            selected.update(range(max(0, i-radius), min(len(lines), i+radius+1)))
    last = -2
    for i in sorted(selected):
        if i > last + 1: print("...")
        print(f"{i+1:04d}: {lines[i]}")
        last = i

main = PKG / "MainActivity.kt"
dump(main, 360, 435)
dump(main, 530, 585)
dump(main, 2440, 2660)
dump(main, 2660, 2785)
dump(main, 1830, 1870)
dump(main, needles=("if (isVideoFullscreen)", "TrackSelectionDialogBuilder", "subtitlePicker.launch", "fullscreenVideoPortrait", "videoResizeMode"), radius=35)
service = PKG / "PlaybackService.kt"
dump(service, needles=("config.playerVolume +", "config.playerVolume -", "playerVolume ="), radius=8)
for path in PKG.glob("*.kt"):
    content = path.read_text(encoding="utf-8")
    if "fun LocalMediaBrowser" in content:
        dump(path, needles=("fun LocalMediaBrowser", "fun scanMedia", "mediaItems", "LazyColumn", "items(mediaItems"), radius=16)
    if "fun AudioEffectsScreen" in content:
        dump(path, needles=("fun AudioEffectsScreen", "playerVolume", "Slider("), radius=12)
    if path.name == "VolumeIndicator.kt":
        dump(path, 1, len(content.splitlines()))
raise SystemExit(0)

from pathlib import Path

PKG = Path("app/src/main/java/com/chiyuri/player")
TEST = Path("app/src/test/java/com/chiyuri/player")

def once(path: Path, old: str, new: str, label: str):
    source = path.read_text(encoding="utf-8")
    count = source.count(old)
    if count != 1:
        raise SystemExit(f"patch_0474 {label}: expected exactly one anchor, found {count}")
    path.write_text(source.replace(old, new, 1), encoding="utf-8")

main = PKG / "MainActivity.kt"
source = main.read_text(encoding="utf-8")
imports = [
    "import androidx.compose.animation.AnimatedVisibility",
    "import androidx.compose.animation.fadeIn",
    "import androidx.compose.animation.fadeOut",
    "import android.view.View"
]
for line in imports:
    if line not in source:
        marker = "package com.chiyuri.player\n"
        if source.count(marker) != 1:
            raise SystemExit("patch_0474 import insertion anchor mismatch")
        source = source.replace(marker, marker + "\n" + line + "\n", 1)
main.write_text(source, encoding="utf-8")

once(main,
'''    var fullscreenVideoPortrait by rememberSaveable { mutableStateOf(false) }
    var videoResizeMode by rememberSaveable { mutableIntStateOf(AspectRatioFrameLayout.RESIZE_MODE_FIT) }
    val hostActivity''',
'''    var fullscreenVideoPortrait by rememberSaveable { mutableStateOf(false) }
    var videoResizeMode by rememberSaveable { mutableIntStateOf(AspectRatioFrameLayout.RESIZE_MODE_FIT) }
    var fullscreenControlsVisible by rememberSaveable { mutableStateOf(true) }
    val hostActivity''',
"fullscreen controls visibility state")

once(main,
'''    LaunchedEffect(videoPlayerView, videoResizeMode) {
        videoPlayerView.resizeMode = videoResizeMode
    }
''',
'''    LaunchedEffect(videoPlayerView, videoResizeMode) {
        videoPlayerView.resizeMode = videoResizeMode
    }

    DisposableEffect(videoPlayerView, isVideoFullscreen) {
        val listener = androidx.media3.ui.PlayerView.ControllerVisibilityListener { visibility ->
            fullscreenControlsVisible = visibility == View.VISIBLE
        }
        videoPlayerView.setControllerVisibilityListener(listener)
        if (isVideoFullscreen) {
            fullscreenControlsVisible = true
            videoPlayerView.showController()
        } else {
            fullscreenControlsVisible = false
        }
        onDispose {
            videoPlayerView.setControllerVisibilityListener(null)
        }
    }
''',
"native controller visibility synchronization")

rotation = '''            GothicIconButton(
                onClick = { fullscreenVideoPortrait = !fullscreenVideoPortrait },
                modifier = Modifier.align(Alignment.TopStart).padding(16.dp)
            ) {
                GothicIcon(
                    Icons.Default.ScreenRotation,
                    contentDescription = if (fullscreenVideoPortrait) "Включить автоматическую ориентацию" else "Зафиксировать портретную ориентацию",
                    tint = Color.White
                )
            }
'''
once(main, rotation,
'''            AnimatedVisibility(
                visible = fullscreenControlsVisible,
                enter = fadeIn(),
                exit = fadeOut()
            ) {
                Box(Modifier.fillMaxSize()) {
''' + rotation,
"fullscreen controls fade container start")

bottom = '''            Row(
                modifier = Modifier.align(Alignment.BottomCenter).padding(bottom = 22.dp)
                    .background(Color.Black.copy(alpha = 0.55f), RoundedCornerShape(24.dp)),
                verticalAlignment = Alignment.CenterVertically
            ) {
                TextButton(onClick = { player.seekTo((player.currentPosition - 1_000L).coerceAtLeast(0L)) }) {
                    Text("−1 с", color = Color.White)
                }
                TextButton(onClick = { player.seekTo((player.currentPosition + 1_000L).coerceAtMost(player.duration.takeIf { it > 0L } ?: Long.MAX_VALUE)) }) {
                    Text("+1 с", color = Color.White)
                }
            }
'''
once(main, bottom, bottom + '''                }
            }
''', "fullscreen controls fade container end")

once(main,
'''valueRange = 0f..2f,
                    steps = 39''',
'''valueRange = 0f..2f,
                    steps = 19''',
"volume slider ten-percent increments")

tests = TEST / "VolumeBoostIndicatorTest.kt"
source = tests.read_text(encoding="utf-8")
anchor = '''    @Test fun indicatorClampsInvalidAndOutOfRangeValues() {'''
once(tests, anchor,
'''    @Test fun indicatorMatchesTenPercentSliderIncrements() {
        assertEquals(10, volumeBoostPercent(1.1f))
        assertEquals(20, volumeBoostPercent(1.2f))
        assertEquals(30, volumeBoostPercent(1.3f))
        assertEquals(190, volumeBoostPercent(2.9f))
        assertEquals(200, volumeBoostPercent(3f))
    }

''' + anchor,
"ten-percent indicator tests")

gradle = Path("app/build.gradle.kts")
source = gradle.read_text(encoding="utf-8")
if source.count('versionName = "0.6.2"') != 1 or source.count('orElse("446")') != 1:
    raise SystemExit("patch_0474: expected version baseline 0.6.2/446")
source = source.replace('versionName = "0.6.2"', 'versionName = "0.6.3"', 1)
source = source.replace('orElse("446")', 'orElse("447")', 1)
gradle.write_text(source, encoding="utf-8")

print("patch_0474: 10% volume slider increments, indicator regression coverage, and fullscreen controls fade in/out with native PlayerView controller visibility")

print('patch_0474: source patch completed; diagnostic run')

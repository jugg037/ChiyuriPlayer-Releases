from pathlib import Path
import textwrap

PKG = Path("app/src/main/java/com/chiyuri/player")
TEST = Path("app/src/test/java/com/chiyuri/player")

def replace_once(path: Path, old: str, new: str, label: str):
    source = path.read_text(encoding="utf-8")
    count = source.count(old)
    if count != 1:
        raise SystemExit(f"patch_0474 {label}: expected exactly one anchor, found {count}")
    path.write_text(source.replace(old, new, 1), encoding="utf-8")

def replace_if_old_or_new(path: Path, old: str, new: str, label: str):
    source = path.read_text(encoding="utf-8")
    if old in source:
        if source.count(old) != 1:
            raise SystemExit(f"patch_0474 {label}: duplicate old anchor")
        path.write_text(source.replace(old, new, 1), encoding="utf-8")
    elif new in source:
        print(f"patch_0474 {label}: already updated")
    else:
        print(f"patch_0474 {label}: no legacy assertion in this source archive; will audit implementation separately")

main = PKG / "MainActivity.kt"
source = main.read_text(encoding="utf-8")
for line in (
    "import androidx.compose.animation.AnimatedVisibility",
    "import androidx.compose.animation.fadeIn",
    "import androidx.compose.animation.fadeOut",
    "import android.view.View"
):
    if line not in source:
        marker = "package com.chiyuri.player\n"
        if source.count(marker) != 1:
            raise SystemExit("patch_0474 import insertion anchor mismatch")
        source = source.replace(marker, marker + "\n" + line + "\n", 1)
main.write_text(source, encoding="utf-8")

replace_once(
    main,
    '''    var fullscreenVideoPortrait by rememberSaveable { mutableStateOf(false) }
    var videoResizeMode by rememberSaveable { mutableIntStateOf(AspectRatioFrameLayout.RESIZE_MODE_FIT) }
    val hostActivity''',
    '''    var fullscreenVideoPortrait by rememberSaveable { mutableStateOf(false) }
    var videoResizeMode by rememberSaveable { mutableIntStateOf(AspectRatioFrameLayout.RESIZE_MODE_FIT) }
    var fullscreenControlsVisible by rememberSaveable { mutableStateOf(true) }
    val hostActivity''',
    "fullscreen controls visibility state"
)

replace_once(
    main,
    '''    LaunchedEffect(videoPlayerView, videoResizeMode) {
        videoPlayerView.resizeMode = videoResizeMode
    }
''',
    '''    LaunchedEffect(videoPlayerView, videoResizeMode) {
        videoPlayerView.resizeMode = videoResizeMode
    }

    DisposableEffect(videoPlayerView, isVideoFullscreen) {
        val listener = PlayerView.ControllerVisibilityListener { visibility ->
            fullscreenControlsVisible = visibility == android.view.View.VISIBLE
        }
        videoPlayerView.setControllerVisibilityListener(listener)
        if (isVideoFullscreen) {
            fullscreenControlsVisible = true
            videoPlayerView.showController()
        } else {
            fullscreenControlsVisible = false
        }
        onDispose {
            videoPlayerView.setControllerVisibilityListener(null as PlayerView.ControllerVisibilityListener?)
        }
    }
''',
    "native controller visibility synchronization"
)

source = main.read_text(encoding="utf-8")
rotation_marker = '''            GothicIconButton(
                onClick = { fullscreenVideoPortrait = !fullscreenVideoPortrait },'''
start = source.find(rotation_marker)
if start < 0:
    raise SystemExit("patch_0474: fullscreen overlay start anchor missing")
exit_marker = "GothicIcon(Icons.Default.FullscreenExit"
exit_pos = source.find(exit_marker, start)
if exit_pos < 0:
    raise SystemExit("patch_0474: fullscreen exit control missing")
end_marker = '''            }
        }
    } else {'''
end = source.find(end_marker, exit_pos)
if end < 0:
    raise SystemExit("patch_0474: fullscreen overlay end anchor missing")
controls_end = end + len("            }")
controls = source[start:controls_end]
wrapped = '''            AnimatedVisibility(
                visible = fullscreenControlsVisible,
                enter = fadeIn(),
                exit = fadeOut()
            ) {
                Box(Modifier.fillMaxSize()) {
''' + textwrap.indent(controls, "    ") + '''
                }
            }'''
source = source[:start] + wrapped + source[controls_end:]
main.write_text(source, encoding="utf-8")

replace_once(
    main,
    '''                    value = (config.playerVolume - 1f).coerceIn(0f, 1f),
                    onValueChange = { boost -> updateConfig(config.copy(playerVolume = 1f + boost)) },
                    valueRange = 0f..1f,
                    steps = 19''',
    '''                    value = (config.playerVolume - 1f).coerceIn(0f, 2f),
                    onValueChange = { boost -> updateConfig(config.copy(playerVolume = 1f + boost)) },
                    valueRange = 0f..2f,
                    steps = 19''',
    "volume slider range and ten-percent step"
)
replace_once(
    main,
    '''"Системная громкость телефона — до 100%; дополнительное усиление плеера — до +100% (до 200% общей громкости, 2x). Кнопки громкости телефона управляют обоими уровнями.",''',
    '''"Системная громкость телефона — до 100%; дополнительное усиление плеера — до +200% (до 300% общей громкости, 3x). Шаг регулировки — 10%. Кнопки громкости телефона управляют обоими уровнями.",''',
    "volume range description"
)
replace_once(
    main,
    '''val boost = (config.playerVolume + 0.05f).coerceAtMost(2f)''',
    '''val boost = (config.playerVolume + 0.1f).coerceAtMost(3f)''',
    "hardware volume-up boost step and ceiling"
)
replace_once(
    main,
    '''(config.playerVolume - 0.05f).coerceAtLeast(1f)''',
    '''(config.playerVolume - 0.1f).coerceAtLeast(1f)''',
    "hardware volume-down boost step"
)

settings = PKG / "AudioEffectsSettings.kt"
replace_once(
    settings,
    "playerVolume = bounded(config.playerVolume, 1f, 2f, 1f)",
    "playerVolume = bounded(config.playerVolume, 1f, 3f, 1f)",
    "normalized player volume ceiling"
)
replace_once(
    settings,
    "playerVolume.coerceIn(1f, 2f)",
    "playerVolume.coerceIn(1f, 3f)",
    "LoudnessEnhancer multiplier ceiling"
)
replace_once(
    settings,
    ".roundToInt().coerceIn(0, 602)",
    ".roundToInt().coerceIn(0, 954)",
    "LoudnessEnhancer millibel ceiling"
)

controller = PKG / "AudioEffectsController.kt"
replace_once(
    controller,
    "val extraGainMb = (userBoostMb + replayGainMb).coerceIn(0, 602)",
    "val extraGainMb = (userBoostMb + replayGainMb).coerceIn(0, 954)",
    "combined ReplayGain and user boost ceiling"
)

audio_settings_tests = TEST / "AudioEffectsSettingsTest.kt"
replace_once(
    audio_settings_tests,
    '''    @Test fun playerBoostIsCappedAtTwoTimesTotalOutput() {
        val normalized = normalizeAudioEffectsConfig(AudioEffectsConfig(playerVolume = 3f))
        assertEquals(2f, normalized.playerVolume, 0.001f)
        assertEquals(602, volumeBoostToMillibels(2f))
        assertEquals(0, volumeBoostToMillibels(1f))
    }''',
    '''    @Test fun playerBoostSupportsTwoHundredPercentAboveBase() {
        val normalized = normalizeAudioEffectsConfig(AudioEffectsConfig(playerVolume = 3f))
        assertEquals(3f, normalized.playerVolume, 0.001f)
        assertEquals(602, volumeBoostToMillibels(2f))
        assertEquals(954, volumeBoostToMillibels(3f))
        assertEquals(0, volumeBoostToMillibels(1f))
    }''',
    "full +200 percent audio gain regression"
)

backup_tests = TEST / "LibraryBackupManagerTest.kt"
replace_if_old_or_new(
    backup_tests,
    'assertEquals(2f, safe?.second?.playerVolume ?: 0f, 0f)',
    'assertEquals(3f, safe?.second?.playerVolume ?: 0f, 0f)',
    "backup sanitizer supports +200 percent boost"
)

legacy_tests = TEST / "PlaceholderTest.kt"
legacy_debug = legacy_tests.read_text(encoding="utf-8").splitlines()
for label in ("clampsEqualizerAndVolumeValues", "boostIsClampedToTwoHundredPercentAboveBaseVolume"):
    found = next((i for i, line in enumerate(legacy_debug) if label in line), None)
    if found is not None:
        print(f"PLACEHOLDER_TEST {label}:")
        for index in range(found, min(len(legacy_debug), found + 24)):
            print(f"  {index + 1}: {legacy_debug[index]}")
legacy_source = legacy_tests.read_text(encoding="utf-8")

def update_volume_assertion(test_name: str, expected: str):
    global legacy_source
    marker = "fun " + test_name
    start = legacy_source.find(marker)
    if start < 0:
        raise SystemExit(f"patch_0474: missing test {test_name}")
    next_test = legacy_source.find("\\n    @Test", start + len(marker))
    end = next_test if next_test >= 0 else len(legacy_source)
    block = legacy_source[start:end]
    old = "assertEquals(2f, normalized.playerVolume, 0f)"
    new = f"assertEquals({expected}, normalized.playerVolume, 0f)"
    if old in block:
        block = block.replace(old, new, 1)
        legacy_source = legacy_source[:start] + block + legacy_source[end:]
    elif new in block:
        print(f"patch_0474: {test_name} already updated")
    else:
        raise SystemExit(f"patch_0474: volume assertion anchor missing in {test_name}")

update_volume_assertion("clampsEqualizerAndVolumeValues", "2.5f")
update_volume_assertion("boostIsClampedToTwoHundredPercentAboveBaseVolume", "3f")
legacy_tests.write_text(legacy_source, encoding="utf-8")

if "boostIsClampedToTwoHundredPercentAboveBaseVolume" not in legacy_source:
    marker = "mapsVolumeBoostToLoudnessEnhancerGain"
    position = legacy_source.find(marker)
    if position < 0:
        raise SystemExit("patch_0474: existing LoudnessEnhancer regression test anchor missing")
    line_start = legacy_source.rfind("\n", 0, position) + 1
    test = '''    @Test fun boostIsClampedToTwoHundredPercentAboveBaseVolume() {
        assertEquals(954, volumeBoostToMillibels(3f))
        assertEquals(954, volumeBoostToMillibels(4f))
    }

'''
    legacy_source = legacy_source[:line_start] + test + legacy_source[line_start:]
    legacy_tests.write_text(legacy_source, encoding="utf-8")

# Video browsing has a dedicated tab but no queue callback. Give it a bounded,
# weighted viewport just like the audio queue screen so LazyColumn can render.
replace_once(
    main,
    '''    Column(Modifier.fillMaxWidth().then(if (onPlayQueue != null) Modifier.fillMaxHeight() else Modifier)) {''',
    '''    Column(Modifier.fillMaxWidth().then(if (onPlayQueue != null || isVideo) Modifier.fillMaxHeight() else Modifier)) {''',
    "video browser full-height container"
)
replace_once(
    main,
    '''            modifier = Modifier.fillMaxWidth().then(if (onPlayQueue != null) Modifier.weight(1f) else Modifier.heightIn(max = 280.dp)),''',
    '''            modifier = Modifier.fillMaxWidth().then(if (onPlayQueue != null || isVideo) Modifier.weight(1f) else Modifier.heightIn(max = 280.dp)),''',
    "video browser weighted list viewport"
)
replace_once(
    main,
    '''                if (isVideo) "Видео на устройстве" else "Музыкальная библиотека",''',
    '''                if (isVideo) "Видео на устройстве · ${mediaItems.size}" else "Музыкальная библиотека",''',
    "video library result count"
)

tests = TEST / "VolumeBoostIndicatorTest.kt"
replace_once(
    tests,
    '''    @Test fun indicatorClampsInvalidAndOutOfRangeValues() {''',
    '''    @Test fun indicatorMatchesTenPercentSliderIncrementsAcrossFullRange() {
        assertEquals(10, volumeBoostPercent(1.1f))
        assertEquals(20, volumeBoostPercent(1.2f))
        assertEquals(100, volumeBoostPercent(2f))
        assertEquals(190, volumeBoostPercent(2.9f))
        assertEquals(200, volumeBoostPercent(3f))
    }

    @Test fun indicatorClampsInvalidAndOutOfRangeValues() {''',
    "ten-percent indicator regression test"
)

gradle = Path("app/build.gradle.kts")
gradle_source = gradle.read_text(encoding="utf-8")
if gradle_source.count('versionName = "0.6.2"') != 1 or gradle_source.count('orElse("446")') != 1:
    raise SystemExit("patch_0474: expected version baseline 0.6.2/446 after prior patches")
gradle_source = gradle_source.replace('versionName = "0.6.2"', 'versionName = "0.6.3"', 1)
gradle_source = gradle_source.replace('orElse("446")', 'orElse("447")', 1)
gradle.write_text(gradle_source, encoding="utf-8")

if 'orElse("447")' not in gradle_source:
    if gradle_source.count('orElse("446")') != 1:
        raise SystemExit("patch_0474: expected versionCode fallback 446 before updating to 447")
    gradle.write_text(gradle_source.replace('orElse("446")', 'orElse("447")', 1), encoding="utf-8")

backup_tests = TEST / "LibraryBackupManagerTest.kt"
for path in PKG.glob("*.kt"):
    for number, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        if "playerVolume" in line and any(token in line for token in ("coerce", "bounded", "clamp")):
            print(f"BOOST_SOURCE {path}:{number}: {line.strip()}")
for number, line in enumerate(backup_tests.read_text(encoding="utf-8").splitlines(), 1):
    if "playerVolume" in line or "profile" in line.lower():
        print(f"BOOST_BACKUP_TEST {number}: {line.strip()}")

final_main = main.read_text(encoding="utf-8")
final_test = tests.read_text(encoding="utf-8")
print("patch_0474 markers:", {
    "fullscreenControlsVisible": "fullscreenControlsVisible" in final_main,
    "AnimatedVisibility": "AnimatedVisibility" in final_main,
    "ten_percent_slider": "valueRange = 0f..2f,\\n                    steps = 19" in final_main,
    "video_weighted_list": "onPlayQueue != null || isVideo" in final_main,
    "volume_key_200": "coerceAtMost(3f)" in final_main,
    "indicator_test": "indicatorMatchesTenPercentSliderIncrementsAcrossFullRange" in final_test
})
print("patch_0474: video list receives a weighted viewport; boost slider and hardware keys use 10% steps through +200%; fullscreen controls fade with native PlayerView controller visibility")

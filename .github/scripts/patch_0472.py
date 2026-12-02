from pathlib import Path

PKG = Path("app/src/main/java/com/chiyuri/player")
TEST = Path("app/src/test/java/com/chiyuri/player")

def replace_once(path: Path, old: str, new: str, label: str):
    source = path.read_text(encoding="utf-8")
    count = source.count(old)
    if count != 1:
        raise SystemExit(f"patch_0472 {label}: expected exactly one match, found {count}")
    path.write_text(source.replace(old, new, 1), encoding="utf-8")

main = PKG / "MainActivity.kt"
replace_once(main,
'''                if (tab == "Видео" && isCurrentVideoMedia && !isCurrentNetworkMedia && !isVideoFullscreen) {
                    VideoMiniPlayerSurface(player, videoPlayerView, expandedVideoMiniPlayer,
                        { expandedVideoMiniPlayer = !expandedVideoMiniPlayer }, { isVideoFullscreen = true })
                }''',
'''                if (shouldShowVideoMiniPlayer(tab, isVideoFullscreen)) {
                    val hasVideo = canControlVideoMiniPlayer(isCurrentVideoMedia, isCurrentNetworkMedia)
                    VideoMiniPlayerSurface(player, videoPlayerView, expandedVideoMiniPlayer, hasVideo,
                        { expandedVideoMiniPlayer = !expandedVideoMiniPlayer }, { isVideoFullscreen = true })
                }''',
"video mini-player tab visibility")
replace_once(main,
'''private fun VideoMiniPlayerSurface(player: Player, videoPlayerView: PlayerView, expanded: Boolean, onExpand: () -> Unit, onFullscreen: () -> Unit) {''',
'''private fun VideoMiniPlayerSurface(player: Player, videoPlayerView: PlayerView, expanded: Boolean, hasVideo: Boolean, onExpand: () -> Unit, onFullscreen: () -> Unit) {''',
"video mini-player active media parameter")
replace_once(main,
'''                Text(player.currentMediaItem?.mediaMetadata?.title?.toString() ?: "Видеоплеер", color = Color.White, modifier = Modifier.weight(1f), maxLines = 1)''',
'''                Text(if (hasVideo) player.currentMediaItem?.mediaMetadata?.title?.toString() ?: "Видеоплеер" else "Выбери видео из списка", color = Color.White, modifier = Modifier.weight(1f), maxLines = 1)''',
"video mini-player idle title")
replace_once(main,
'''                GothicIconButton(onClick = onFullscreen) { GothicIcon(Icons.Default.Fullscreen, "Полноэкранный режим") }''',
'''                GothicIconButton(onClick = onFullscreen, enabled = hasVideo) { GothicIcon(Icons.Default.Fullscreen, "Полноэкранный режим") }''',
"video mini-player fullscreen guard")
replace_once(main,
'''            if (expanded) AndroidView(factory = { videoPlayerView }, update = { it.player = player }, modifier = Modifier.fillMaxWidth().aspectRatio(16f / 9f).heightIn(max = 220.dp))
            else Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Text("Видео", color = Color.White, modifier = Modifier.weight(1f))
                GothicIconButton(onClick = { if (player.isPlaying) player.pause() else player.play() }) {''',
'''            if (expanded && hasVideo) AndroidView(factory = { videoPlayerView }, update = { it.player = player }, modifier = Modifier.fillMaxWidth().aspectRatio(16f / 9f).heightIn(max = 220.dp))
            else if (expanded) Text("Выбери видео в списке выше, чтобы начать воспроизведение.", color = Color.White, modifier = Modifier.padding(vertical = 10.dp))
            else Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                Text(if (hasVideo) "Видео" else "Видеотека", color = Color.White, modifier = Modifier.weight(1f))
                GothicIconButton(onClick = { if (player.isPlaying) player.pause() else player.play() }, enabled = hasVideo) {''',
"video mini-player idle playback guard")
replace_once(main,
'''    LaunchedEffect(isVideo, permissionKey) {
        if (LocalMediaRepository.shouldAutoScan(context, isVideo)) {
            if (hasMediaPermission()) {
                scanMedia()
            } else if (mediaItems.isEmpty()) {
                permissionLauncher.launch(permissions)
            }
        }
    }''',
'''    LaunchedEffect(isVideo, permissionKey) {
        if (hasMediaPermission()) {
            scanMedia()
        } else if (mediaItems.isEmpty()) {
            permissionLauncher.launch(permissions)
        }
    }''',
"video library permission-aware scan")

subtitle_actions = '''                        TextButton(
                            onClick = {
                                TrackSelectionDialogBuilder(context, "Выбор субтитров", player, C.TRACK_TYPE_TEXT)
                                    .setShowDisableOption(true)
                                    .build()
                                    .show()
                            },
                            modifier = Modifier.fillMaxWidth()
                        ) {
                            GothicIcon(Icons.Default.Subtitles, contentDescription = null)
                            Spacer(Modifier.width(8.dp))
                            Text("Выбрать дорожку субтитров")
                        }
                        OutlinedButton(
                            onClick = {
                                subtitlePicker.launch(
                                    arrayOf(
                                        "application/x-subrip",
                                        "text/vtt",
                                        "text/x-ssa",
                                        "application/ttml+xml",
                                        "text/plain"
                                    )
                                )
                            },
                            modifier = Modifier.fillMaxWidth(),
                            enabled = player.currentMediaItem != null
                        ) {
                            GothicIcon(Icons.Default.Subtitles, contentDescription = null)
                            Spacer(Modifier.width(8.dp))
                            Text("Загрузить внешний файл субтитров")
                        }
'''
replace_once(main, subtitle_actions, "", "remove subtitle controls from tab content")
fullscreen_anchor = '''            Row(
                modifier = Modifier.align(Alignment.BottomCenter).padding(bottom = 22.dp)
                    .background(Color.Black.copy(alpha = 0.55f), RoundedCornerShape(24.dp)),
                verticalAlignment = Alignment.CenterVertically
            ) {'''
fullscreen_subtitles = '''            Row(
                modifier = Modifier.align(Alignment.BottomCenter).padding(bottom = 70.dp)
                    .background(Color.Black.copy(alpha = 0.72f), RoundedCornerShape(24.dp)),
                verticalAlignment = Alignment.CenterVertically
            ) {
                TextButton(
                    onClick = {
                        TrackSelectionDialogBuilder(context, "Выбор субтитров", player, C.TRACK_TYPE_TEXT)
                            .setShowDisableOption(true)
                            .build()
                            .show()
                    },
                    enabled = player.currentMediaItem != null
                ) {
                    GothicIcon(Icons.Default.Subtitles, contentDescription = "Выбрать дорожку субтитров", tint = Color.White)
                    Text("Дорожка", color = Color.White)
                }
                TextButton(
                    onClick = {
                        subtitlePicker.launch(arrayOf("application/x-subrip", "text/vtt", "text/x-ssa", "application/ttml+xml", "text/plain"))
                    },
                    enabled = player.currentMediaItem != null
                ) {
                    GothicIcon(Icons.Default.Subtitles, contentDescription = "Загрузить внешний файл субтитров", tint = Color.White)
                    Text("Файл", color = Color.White)
                }
            }
'''
replace_once(main, fullscreen_anchor, fullscreen_subtitles + fullscreen_anchor, "fullscreen subtitle controls")

volume = PKG / "VolumeIndicator.kt"
vs = volume.read_text(encoding="utf-8")
formula = "AudioEffectsSettings.load(context).playerVolume"
if vs.count(formula) != 2:
    raise SystemExit(f"patch_0472 volume indicator: expected 2 static preference reads, found {vs.count(formula)}")
vs = vs.replace(formula, "livePlayerVolume")
context_anchor = "    val context = LocalContext.current"
if vs.count(context_anchor) < 1:
    raise SystemExit("patch_0472 volume indicator: LocalContext composable anchor missing")
vs = vs.replace(context_anchor, context_anchor + "\\n    val livePlayerVolume = rememberReactivePlayerVolume(context)")
vs += '''

@Composable
private fun rememberReactivePlayerVolume(context: android.content.Context): Float {
    val state = androidx.compose.runtime.remember(context) {
        androidx.compose.runtime.mutableFloatStateOf(AudioEffectsSettings.load(context).playerVolume)
    }
    androidx.compose.runtime.DisposableEffect(context) {
        val listener = android.content.SharedPreferences.OnSharedPreferenceChangeListener { _, _ ->
            state.floatValue = AudioEffectsSettings.load(context).playerVolume
        }
        val settings = context.getSharedPreferences(AudioEffectsSettings.PREFERENCES_NAME, android.content.Context.MODE_PRIVATE)
        val profiles = context.getSharedPreferences(AudioOutputProfiles.PREFERENCES_NAME, android.content.Context.MODE_PRIVATE)
        settings.registerOnSharedPreferenceChangeListener(listener)
        profiles.registerOnSharedPreferenceChangeListener(listener)
        state.floatValue = AudioEffectsSettings.load(context).playerVolume
        onDispose {
            settings.unregisterOnSharedPreferenceChangeListener(listener)
            profiles.unregisterOnSharedPreferenceChangeListener(listener)
        }
    }
    return state.floatValue
}
'''
volume.write_text(vs, encoding="utf-8")

(PKG / "VideoMiniPlayerState.kt").write_text('''package com.chiyuri.player

internal fun shouldShowVideoMiniPlayer(tab: String, isFullscreen: Boolean): Boolean =
    tab == "Видео" && !isFullscreen

internal fun canControlVideoMiniPlayer(isVideoMedia: Boolean, isNetworkMedia: Boolean): Boolean =
    isVideoMedia && !isNetworkMedia
''', encoding="utf-8")
(TEST / "VideoMiniPlayerStateTest.kt").write_text('''package com.chiyuri.player

import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class VideoMiniPlayerStateTest {
    @Test fun videoMiniPlayerIsVisibleOnlyOnVideoTabOutsideFullscreen() {
        assertTrue(shouldShowVideoMiniPlayer("Видео", false))
        assertFalse(shouldShowVideoMiniPlayer("Видео", true))
        assertFalse(shouldShowVideoMiniPlayer("Музыка", false))
        assertFalse(shouldShowVideoMiniPlayer("Сеть", false))
    }

    @Test fun videoControlsNeverTakeOverAudioOrNetworkPlayback() {
        assertTrue(canControlVideoMiniPlayer(true, false))
        assertFalse(canControlVideoMiniPlayer(false, false))
        assertFalse(canControlVideoMiniPlayer(true, true))
    }
}
''', encoding="utf-8")

gradle = Path("app/build.gradle.kts")
gs = gradle.read_text(encoding="utf-8")
if gs.count('versionName = "0.6.0"') != 1 or gs.count('orElse("444")') != 1:
    raise SystemExit("patch_0472 version baseline mismatch")
gs = gs.replace('versionName = "0.6.0"', 'versionName = "0.6.1"', 1)
gs = gs.replace('orElse("444")', 'orElse("445")', 1)
gradle.write_text(gs, encoding="utf-8")

print("patch_0472: video mini-player visible while browsing; video library refreshes after permission checks; subtitle controls moved into fullscreen; volume meter observes global and active-profile changes; version 0.6.1/445")

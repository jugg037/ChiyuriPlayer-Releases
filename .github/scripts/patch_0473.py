from pathlib import Path

PKG = Path("app/src/main/java/com/chiyuri/player")
TEST = Path("app/src/test/java/com/chiyuri/player")

def rep(path, old, new, label):
    p = Path(path)
    s = p.read_text(encoding="utf-8")
    n = s.count(old)
    if n != 1:
        raise SystemExit(f"patch_0473 {label}: expected one anchor, found {n}")
    p.write_text(s.replace(old, new, 1), encoding="utf-8")

rep(PKG / "LocalMediaRepository.kt", '''    fun loadVideos(context: Context): List<LocalMedia> =
        query(
            context = context,
            collection = MediaStore.Video.Media.EXTERNAL_CONTENT_URI,
            projection = arrayOf(
                MediaStore.Video.Media._ID,
                MediaStore.Video.Media.TITLE,
                MediaStore.Video.Media.DURATION,
                MediaStore.Video.Media.MIME_TYPE,
                MediaStore.MediaColumns.RELATIVE_PATH,
                MediaStore.MediaColumns.DATE_ADDED
            ),
            isVideo = true
        )
''', '''    fun loadVideos(context: Context): List<LocalMedia> {
        val projection = arrayOf(
            MediaStore.Video.Media._ID,
            MediaStore.Video.Media.TITLE,
            MediaStore.Video.Media.DURATION,
            MediaStore.Video.Media.MIME_TYPE,
            MediaStore.MediaColumns.RELATIVE_PATH,
            MediaStore.MediaColumns.DATE_ADDED
        )
        val volumes = MediaStore.getExternalVolumeNames(context).ifEmpty {
            setOf(MediaStore.VOLUME_EXTERNAL)
        }
        val scanned = mutableListOf<List<LocalMedia>>()
        var permissionError: SecurityException? = null
        volumes.sorted().forEach { volume ->
            try {
                scanned += query(
                    context = context,
                    collection = MediaStore.Video.Media.getContentUri(volume),
                    projection = projection,
                    isVideo = true
                )
            } catch (error: SecurityException) {
                permissionError = error
            }
        }
        if (scanned.isEmpty() && permissionError != null) throw permissionError
        return mergeVideoVolumeResults(scanned)
    }

    internal fun mergeVideoVolumeResults(volumes: List<List<LocalMedia>>): List<LocalMedia> =
        volumes.flatten().distinctBy { it.uri.toString() }
            .sortedWith(compareBy(String.CASE_INSENSITIVE_ORDER) { it.title })
''', "video volume discovery")

rep(PKG / "LocalMediaRepository.kt", '''        return try {
            context.contentResolver.query(
                collection,
                projection,
                null,
                null,
                sortOrder
            )?.use { cursor ->
''', '''        return context.contentResolver.query(
            collection,
            projection,
            null,
            null,
            sortOrder
        )?.use { cursor ->
''', "query error propagation")
rep(PKG / "LocalMediaRepository.kt", '''                result
            } ?: emptyList()
        } catch (_: SecurityException) {
            emptyList()
        } catch (_: IllegalArgumentException) {
            emptyList()
        }
''', '''            result
        } ?: emptyList()
''', "remove silent scan failure")

rep(PKG / "MainActivity.kt", '''    var isLoading by remember { mutableStateOf(false) }
    var permissionDenied by remember { mutableStateOf(false) }
''', '''    var isLoading by remember { mutableStateOf(false) }
    var permissionDenied by remember { mutableStateOf(false) }
    var scanError by remember(isVideo) { mutableStateOf<String?>(null) }
''', "scan error state")
rep(PKG / "MainActivity.kt", '''    fun scanMedia() {
        scope.launch {
            isLoading = true
            permissionDenied = false
            try {
                val scannedItems = withContext(Dispatchers.IO) {
                    if (isVideo) LocalMediaRepository.loadVideos(context)
                    else LocalMediaRepository.loadAudio(context)
                }
                mediaItems = scannedItems
                withContext(Dispatchers.IO) {
                    LocalMediaRepository.saveScan(context, isVideo, scannedItems)
                }
            } finally {
                isLoading = false
            }
        }
    }
''', '''    fun scanMedia() {
        if (isLoading) return
        scope.launch {
            isLoading = true
            permissionDenied = false
            scanError = null
            try {
                val scannedItems = withContext(Dispatchers.IO) {
                    if (isVideo) LocalMediaRepository.loadVideos(context)
                    else LocalMediaRepository.loadAudio(context)
                }
                mediaItems = scannedItems.toList()
                withContext(Dispatchers.IO) {
                    LocalMediaRepository.saveScan(context, isVideo, scannedItems)
                }
            } catch (error: SecurityException) {
                permissionDenied = true
                scanError = "Android не предоставил доступ к видеофайлам. Проверь разрешение «Видео» в настройках приложения."
            } catch (error: Exception) {
                scanError = "Не удалось обновить медиатеку: " + (error.localizedMessage ?: error.javaClass.simpleName)
            } finally {
                isLoading = false
            }
        }
    }
''', "safe refresh scan")
rep(PKG / "MainActivity.kt", '''    ) { grants ->
        if (grants.values.any { it } || hasMediaPermission()) {
            scanMedia()
        } else {
            permissionDenied = true
        }
    }
''', '''    ) { _ ->
        if (hasMediaPermission()) {
            scanMedia()
        } else {
            permissionDenied = true
            scanError = "Доступ к видео не предоставлен. Выбери разрешение на доступ к видео в системном окне Android."
        }
    }
''', "permission callback validation")
rep(PKG / "MainActivity.kt", '''        if (permissionDenied) {
            Text(
                "Нет доступа к этой категории файлов. Разреши доступ в системном окне Android.",
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                style = MaterialTheme.typography.bodySmall
            )
        } else if (!isLoading && mediaItems.isEmpty()) {
''', '''        scanError?.let { message ->
            Text(message, color = MaterialTheme.colorScheme.error, style = MaterialTheme.typography.bodySmall)
        }
        if (permissionDenied && scanError == null) {
            Text(
                "Нет доступа к этой категории файлов. Разреши доступ в системном окне Android.",
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                style = MaterialTheme.typography.bodySmall
            )
        } else if (!isLoading && mediaItems.isEmpty() && scanError == null) {
''', "display scan errors")

rep(PKG / "VolumeIndicator.kt", '''    var boostPercent by remember(context) {
        mutableIntStateOf(
            ((livePlayerVolume - 1f) * 100f)
                .roundToInt().coerceIn(0, 200)
        )
    }

    DisposableEffect(context) {
        val preferences = context.getSharedPreferences(
            AudioEffectsSettings.PREFERENCES_NAME,
            Context.MODE_PRIVATE
        )
        val listener = android.content.SharedPreferences.OnSharedPreferenceChangeListener { _, _ ->
            boostPercent = ((livePlayerVolume - 1f) * 100f)
                .roundToInt().coerceIn(0, 200)
        }
        preferences.registerOnSharedPreferenceChangeListener(listener)
        onDispose { preferences.unregisterOnSharedPreferenceChangeListener(listener) }
    }
''', '''    val boostPercent = volumeBoostPercent(livePlayerVolume)
''', "remove stale boost state")
rep(PKG / "VolumeIndicator.kt", "fillMaxWidth(boostPercent / 200f)", "fillMaxWidth(boostPercent / 100f)", "correct boost meter range")
rep(PKG / "VolumeIndicator.kt", '''    androidx.compose.runtime.DisposableEffect(context) {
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
''', '''    androidx.compose.runtime.DisposableEffect(context) {
        val refresh = { state.floatValue = AudioEffectsSettings.load(context).playerVolume }
        val listener = android.content.SharedPreferences.OnSharedPreferenceChangeListener { _, _ -> refresh() }
        val settings = context.getSharedPreferences(AudioEffectsSettings.PREFERENCES_NAME, android.content.Context.MODE_PRIVATE)
        val profiles = context.getSharedPreferences(AudioOutputProfiles.PREFERENCES_NAME, android.content.Context.MODE_PRIVATE)
        val audioManager = context.getSystemService(Context.AUDIO_SERVICE) as AudioManager
        val deviceCallback = object : android.media.AudioDeviceCallback() {
            override fun onAudioDevicesAdded(addedDevices: Array<out android.media.AudioDeviceInfo>) = refresh()
            override fun onAudioDevicesRemoved(removedDevices: Array<out android.media.AudioDeviceInfo>) = refresh()
        }
        settings.registerOnSharedPreferenceChangeListener(listener)
        profiles.registerOnSharedPreferenceChangeListener(listener)
        audioManager.registerAudioDeviceCallback(deviceCallback, android.os.Handler(android.os.Looper.getMainLooper()))
        refresh()
        onDispose {
            settings.unregisterOnSharedPreferenceChangeListener(listener)
            profiles.unregisterOnSharedPreferenceChangeListener(listener)
            audioManager.unregisterAudioDeviceCallback(deviceCallback)
        }
    }
    return state.floatValue
}

internal fun volumeBoostPercent(playerVolume: Float): Int =
    (((playerVolume.takeIf { it.isFinite() } ?: 1f).coerceIn(1f, 2f) - 1f) * 100f)
        .roundToInt().coerceIn(0, 100)
''', "reactive active output profile listener")

(TEST / "LocalMediaVideoDiscoveryTest.kt").write_text('''package com.chiyuri.player

import android.net.Uri
import org.junit.Assert.assertEquals
import org.junit.Test

class LocalMediaVideoDiscoveryTest {
    private fun item(id: Long, uri: String, title: String) = LocalMedia(
        id = id, title = title, artist = null, album = null, durationMs = 1000L,
        uri = Uri.parse(uri), mimeType = "video/mp4", isVideo = true
    )

    @Test fun mergesExternalVolumesAndDeduplicatesOnlyIdenticalUris() {
        val primary = item(1L, "content://media/external_primary/video/media/1", "Alpha")
        val sd = item(1L, "content://media/ABCD-1234/video/media/1", "Beta")
        val duplicate = item(1L, "content://media/external_primary/video/media/1", "Alpha")
        val result = LocalMediaRepository.mergeVideoVolumeResults(listOf(listOf(primary), listOf(sd, duplicate)))
        assertEquals(2, result.size)
        assertEquals(listOf("Alpha", "Beta"), result.map { it.title })
    }
}
''', encoding="utf-8")
(TEST / "VolumeBoostIndicatorTest.kt").write_text('''package com.chiyuri.player

import org.junit.Assert.assertEquals
import org.junit.Test

class VolumeBoostIndicatorTest {
    @Test fun indicatorTracksLiveBoostAcrossSupportedRange() {
        assertEquals(0, volumeBoostPercent(1f))
        assertEquals(25, volumeBoostPercent(1.25f))
        assertEquals(50, volumeBoostPercent(1.5f))
        assertEquals(100, volumeBoostPercent(2f))
    }

    @Test fun indicatorClampsInvalidAndOutOfRangeValues() {
        assertEquals(0, volumeBoostPercent(Float.NaN))
        assertEquals(0, volumeBoostPercent(0.5f))
        assertEquals(100, volumeBoostPercent(3f))
    }
}
''', encoding="utf-8")

gradle = Path("app/build.gradle.kts")
gs = gradle.read_text(encoding="utf-8")
if gs.count('versionName = "0.6.1"') != 1 or gs.count('orElse("445")') != 1:
    raise SystemExit("patch_0473 version baseline mismatch")
gradle.write_text(gs.replace('versionName = "0.6.1"', 'versionName = "0.6.2"', 1)
                    .replace('orElse("445")', 'orElse("446")', 1), encoding="utf-8")

print("patch_0473: multi-volume video discovery, visible scan errors, permission validation, reactive live boost meter and route updates; version 0.6.2/446")

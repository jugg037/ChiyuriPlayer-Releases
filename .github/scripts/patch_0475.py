from pathlib import Path

PKG = Path("app/src/main/java/com/chiyuri/player")
TEST = Path("app/src/test/java/com/chiyuri/player")

def replace_once(path: Path, old: str, new: str, label: str) -> None:
    source = path.read_text(encoding="utf-8")
    count = source.count(old)
    if count != 1:
        raise SystemExit(f"patch_0475 {label}: expected exactly one anchor, found {count}")
    path.write_text(source.replace(old, new, 1), encoding="utf-8")

# MediaStore _ID is only unique inside one volume. Preserve full URI identity.
p = PKG / "MediaLibrarySorting.kt"
replace_once(p, """    val dateAddedSeconds: Long = 0L
)""", """    val dateAddedSeconds: Long = 0L,
    val identity: String = ""
)""", "sort identity")
s = p.read_text(encoding="utf-8").replace(".thenBy { it.id }", ".thenBy { it.id }\n            .thenBy { it.identity }")
if s.count(".thenBy { it.identity }") != 5:
    raise SystemExit("patch_0475: expected five URI tie-breakers")
p.write_text(s, encoding="utf-8")
replace_once(p, """    val byId = items.associateBy { it.id }
    return sortMediaKeys(
        items.map { MediaSortKey(it.id, it.title, it.artist, it.durationMs, it.album, it.dateAddedSeconds) },
        order,
        descending
    ).mapNotNull { byId[it.id] }
""", """    val byIdentity = items.associateBy { it.uri.toString() }
    return sortMediaKeys(
        items.map { MediaSortKey(it.id, it.title, it.artist, it.durationMs, it.album, it.dateAddedSeconds, it.uri.toString()) },
        order,
        descending
    ).mapNotNull { byIdentity[it.identity] }
""", "sort using URI")

p = PKG / "MainActivity.kt"
replace_once(
    p,
    '            items(sortedItems, key = { "${if (isVideo) "video" else "audio"}-${it.id}" }) { item ->\n',
    '            if (isVideo) {\n'
    '                items(\n'
    '                    sortedItems.chunked(2),\n'
    '                    key = { row -> row.joinToString("|") { it.uri.toString() } }\n'
    '                ) { rowItems ->\n'
    '                    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {\n'
    '                        rowItems.forEach { video ->\n'
    '                            VideoGalleryTile(video, Modifier.weight(1f)) { onPlay(video.uri) }\n'
    '                        }\n'
    '                        if (rowItems.size == 1) Spacer(Modifier.weight(1f))\n'
    '                    }\n'
    '                }\n'
    '            } else {\n'
    '                items(sortedItems, key = { "audio-${it.uri}" }) { item ->\n',
    "video gallery grid"
)
replace_once(
    p,
    """                }
            }
        }
    }
}

private fun formatMediaDuration""",
    """                }
            }
            }
        }
    }
}

private fun formatMediaDuration""",
    "close gallery branches"
)
replace_once(
    p,
    '                if (isVideo) "Видео на устройстве · ${mediaItems.size}" else "Музыкальная библиотека",',
    '                if (isVideo) "Видео · ${visibleItems.size} из ${mediaItems.size}" else "Музыкальная библиотека",',
    "video count"
)

gradle = Path("app/build.gradle.kts")
g = gradle.read_text(encoding="utf-8")
if g.count('versionName = "0.6.3"') != 1 or g.count('orElse("447")') != 1:
    raise SystemExit("patch_0475: expected 0.6.3/447 baseline after patch_0474")
g = g.replace('versionName = "0.6.3"', 'versionName = "0.6.4"', 1)
g = g.replace('orElse("447")', 'orElse("448")', 1)
gradle.write_text(g, encoding="utf-8")

test = TEST / "MediaLibrarySortingTest.kt"
t = test.read_text(encoding="utf-8")
if "sortingPreservesDifferentVolumeEntriesWithTheSameMediaStoreId" not in t:
    pos = t.rfind("\n}")
    if pos < 0:
        raise SystemExit("patch_0475: test class close missing")
    t = t[:pos] + '''
    @Test fun sortingPreservesDifferentVolumeEntriesWithTheSameMediaStoreId() {
        val items = listOf(
            MediaSortKey(7, "Camera clip", null, 12_000L, identity = "content://media/primary/video/7"),
            MediaSortKey(7, "SD card clip", null, 18_000L, identity = "content://media/ABCD-1234/video/7")
        )
        val sorted = sortMediaKeys(items, MediaSortOrder.TITLE)
        assertEquals(2, sorted.size)
        assertEquals(setOf("content://media/primary/video/7", "content://media/ABCD-1234/video/7"), sorted.map { it.identity }.toSet())
    }
''' + t[pos:]
    test.write_text(t, encoding="utf-8")

(PKG / "VideoGalleryTile.kt").write_text('''package com.chiyuri.player

import android.content.Context
import android.graphics.Bitmap
import android.media.MediaMetadataRetriever
import android.net.Uri
import android.util.LruCache
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Movie
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

private object VideoThumbnailCache {
    private val cache = object : LruCache<String, Bitmap>(32) {}
    fun get(key: String): Bitmap? = synchronized(cache) { cache.get(key) }
    fun put(key: String, bitmap: Bitmap) = synchronized(cache) { cache.put(key, bitmap) }
}

@Composable
internal fun VideoGalleryTile(item: LocalMedia, modifier: Modifier = Modifier, onClick: () -> Unit) {
    val context = LocalContext.current
    val uri = item.uri
    val thumbnail by produceState<Bitmap?>(VideoThumbnailCache.get(uri.toString()), key1 = uri) {
        if (value == null) {
            value = withContext(Dispatchers.IO) {
                VideoThumbnailCache.get(uri.toString()) ?: createVideoThumbnail(context, uri)?.also {
                    VideoThumbnailCache.put(uri.toString(), it)
                }
            }
        }
    }
    Surface(modifier = modifier.clickable(onClick = onClick), color = MaterialTheme.colorScheme.surface, shape = RoundedCornerShape(12.dp)) {
        Column(Modifier.padding(7.dp), verticalArrangement = Arrangement.spacedBy(5.dp)) {
            Box(
                Modifier.fillMaxWidth().aspectRatio(16f / 9f).clip(RoundedCornerShape(8.dp))
                    .background(MaterialTheme.colorScheme.surfaceVariant),
                contentAlignment = Alignment.Center
            ) {
                if (thumbnail != null) {
                    Image(thumbnail!!.asImageBitmap(), "Предпросмотр видео: ${item.title}", Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
                } else {
                    Icon(Icons.Default.Movie, contentDescription = null, tint = MaterialTheme.colorScheme.primary)
                }
                Box(
                    Modifier.align(Alignment.BottomEnd).padding(5.dp).clip(RoundedCornerShape(4.dp))
                        .background(androidx.compose.ui.graphics.Color.Black.copy(alpha = 0.78f))
                        .padding(horizontal = 5.dp, vertical = 2.dp)
                ) {
                    Text(formatVideoTileDuration(item.durationMs), color = androidx.compose.ui.graphics.Color.White, style = MaterialTheme.typography.labelSmall)
                }
            }
            Text(item.title, color = MaterialTheme.colorScheme.onSurface, style = MaterialTheme.typography.bodyMedium, maxLines = 2, overflow = TextOverflow.Ellipsis)
            item.relativePath?.trim('/')?.takeIf { it.isNotBlank() }?.let { path ->
                Text(path.substringAfterLast('/'), color = MaterialTheme.colorScheme.onSurfaceVariant, style = MaterialTheme.typography.labelSmall, maxLines = 1, overflow = TextOverflow.Ellipsis)
            }
        }
    }
}

private fun createVideoThumbnail(context: Context, uri: Uri): Bitmap? {
    val retriever = MediaMetadataRetriever()
    return try {
        retriever.setDataSource(context, uri)
        retriever.getScaledFrameAtTime(1_000_000L, MediaMetadataRetriever.OPTION_CLOSEST_SYNC, 480, 270)
    } catch (_: Exception) {
        null
    } finally {
        runCatching { retriever.release() }
    }
}

private fun formatVideoTileDuration(durationMs: Long): String {
    val seconds = durationMs.coerceAtLeast(0L) / 1000L
    val hours = seconds / 3600L
    val minutes = (seconds % 3600L) / 60L
    val remainder = seconds % 60L
    return if (hours > 0L) String.format(java.util.Locale.ROOT, "%d:%02d:%02d", hours, minutes, remainder)
    else String.format(java.util.Locale.ROOT, "%d:%02d", minutes, remainder)
}
''', encoding="utf-8")

print("patch_0475: URI-safe sorting and Compose keys, two-column video gallery with cached frame previews, regression test; version 0.6.4/448")

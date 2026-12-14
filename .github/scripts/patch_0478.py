from pathlib import Path

PKG = Path("app/src/main/java/com/chiyuri/player")
main = PKG / "MainActivity.kt"

# Remove the old one-frame setContent splash. The real app content is rendered
# below; the new overlay is attached to its root so it remains visible for the
# full five seconds instead of being immediately replaced by the app UI.
old_splash = '''        setContent {
            ChiyuriTheme {
                Surface(color = Color(0xFF080000), modifier = Modifier.fillMaxSize()) {
                    Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
                        Column(horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(14.dp)) {
                            BloodLoader(progress = null, modifier = Modifier.size(156.dp))
                            Text("Chiyuri", color = Color.White, style = MaterialTheme.typography.titleLarge)
                        }
                    }
                }
            }
        }
'''
source = main.read_text(encoding="utf-8")
if source.count(old_splash) == 1:
    source = source.replace(old_splash, "", 1)
elif "BloodLoader(progress = null, modifier = Modifier.size(156.dp))" in source:
    raise SystemExit("patch_0478: legacy splash exists but its exact block differs")
else:
    print("patch_0478: legacy one-frame splash already absent")

anchor = '''    Box(Modifier.fillMaxSize()) {
    if (isBuffering && player.playWhenReady'''
replacement = '''    Box(Modifier.fillMaxSize()) {
    ChiyuriStartupSplash(Modifier.fillMaxSize().zIndex(100f))
    if (isBuffering && player.playWhenReady'''
if source.count(anchor) == 1:
    source = source.replace(anchor, replacement, 1)
elif source.count("ChiyuriStartupSplash(Modifier.fillMaxSize().zIndex(100f))") == 1:
    print("patch_0478: startup overlay already integrated")
else:
    raise SystemExit("patch_0478: MainActivity root overlay anchor not found exactly once")
main.write_text(source, encoding="utf-8")

splash = PKG / "ChiyuriStartupSplash.kt"
splash.write_text(r'''package com.chiyuri.player

import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.tween
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.height
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

@Composable
internal fun ChiyuriStartupSplash(modifier: Modifier = Modifier) {
    val progress = remember { Animatable(0f) }
    var visible by remember { mutableStateOf(true) }

    LaunchedEffect(Unit) {
        progress.animateTo(
            targetValue = 1f,
            animationSpec = tween(durationMillis = 5_000, easing = LinearEasing)
        )
        visible = false
    }

    if (visible) {
        val gothic = remember { FontFamily(Font(R.font.unifraktur_cook)) }
        Box(
            modifier = modifier.background(Color(0xFF080000)),
            contentAlignment = Alignment.Center
        ) {
            BloodLoader(
                modifier = Modifier.size(164.dp),
                progress = progress.value
            )

            Column(
                modifier = Modifier
                    .align(Alignment.BottomCenter)
                    .fillMaxWidth()
                    .padding(horizontal = 18.dp, vertical = 34.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = Arrangement.spacedBy(3.dp)
            ) {
                Text(
                    text = "ChiyuriPlayer",
                    color = Color.White,
                    fontFamily = gothic,
                    fontWeight = FontWeight.Bold,
                    fontSize = 34.sp,
                    lineHeight = 40.sp
                )
                Text(
                    text = "Art by DemoNeSSa",
                    color = Color(0xFFFFA7B7),
                    fontFamily = gothic,
                    fontWeight = FontWeight.Normal,
                    fontSize = 17.sp,
                    lineHeight = 22.sp
                )
            }
        }
    }
}
''', encoding="utf-8")

gradle = Path("app/build.gradle.kts")
g = gradle.read_text(encoding="utf-8")
if g.count('versionName = "0.6.6"') == 1:
    g = g.replace('versionName = "0.6.6"', 'versionName = "0.6.7"', 1)
elif g.count('versionName = "0.6.7"') == 1:
    print("patch_0478: versionName already 0.6.7")
else:
    raise SystemExit("patch_0478: versionName baseline mismatch")
if g.count('orElse("450")') == 1:
    g = g.replace('orElse("450")', 'orElse("451")', 1)
elif g.count('orElse("451")') == 1:
    print("patch_0478: versionCode already 451")
else:
    raise SystemExit("patch_0478: versionCode baseline mismatch")
gradle.write_text(g, encoding="utf-8")

print("patch_0478: five-second 0-100% splash, gothic ChiyuriPlayer wordmark and DemoNeSSa credit; versionCode 451")

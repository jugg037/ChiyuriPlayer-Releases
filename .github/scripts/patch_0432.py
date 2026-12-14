from pathlib import Path

wrapper = Path("gradle/wrapper/gradle-wrapper.properties")
if not wrapper.exists():
    raise SystemExit("Gradle wrapper properties not found")
w = wrapper.read_text(encoding="utf-8")
old_urls = ("gradle-9.9.2-bin.zip", "gradle-9.9.3-bin.zip")
new_url = "gradle-9.9.4-bin.zip"
if any(url in w for url in old_urls):
    for old_url in old_urls:
        w = w.replace(old_url, new_url)
elif new_url not in w:
    raise SystemExit("Unexpected Gradle distribution version; refusing blind upgrade")
wrapper.write_text(w, encoding="utf-8")

workflow_path = Path(".github/workflows/android.yml")
if not workflow_path.exists():
    raise SystemExit("Android workflow not found")
ci = workflow_path.read_text(encoding="utf-8")
old_ci = 'gradle-version: "9.9.3"'
new_ci = 'gradle-version: "9.9.4"'
if old_ci in ci:
    ci = ci.replace(old_ci, new_ci, 1)
elif new_ci not in ci:
    raise SystemExit("Unexpected CI Gradle version; refusing blind upgrade")
workflow_path.write_text(ci, encoding="utf-8")

gradle = Path("app/build.gradle.kts")
if not gradle.exists():
    raise SystemExit("app/build.gradle.kts not found")
g = gradle.read_text(encoding="utf-8")
old_dep = 'implementation("androidx.lifecycle:lifecycle-runtime-ktx:2.11.0")'
new_dep = 'implementation("androidx.lifecycle:lifecycle-runtime-ktx:2.11.1")'
if old_dep in g:
    g = g.replace(old_dep, new_dep, 1)
elif new_dep not in g:
    raise SystemExit("Unexpected lifecycle-runtime-ktx version; refusing blind upgrade")
gradle.write_text(g, encoding="utf-8")

if new_url not in w or new_dep not in g:
    raise SystemExit("Dependency update verification failed")
print("PATCH_0432_OK: Gradle 9.9.4 and lifecycle-runtime-ktx 2.11.1")

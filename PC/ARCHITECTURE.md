# ChiyuriPlayer PC — architecture and parity map

## Runtime
- Windows desktop shell: WPF on .NET 10.
- Playback engine: LibVLCSharp + VideoLAN native runtime and plugins.
- Metadata: TagLibSharp; lyrics in supported embedded tag types and LRC sidecar fallback; front-cover artwork read/write with backup.
- Local library: recursive filesystem scan with cancellation and reparse-point protection; search through a filtered collection view.
- Network: direct supported stream URLs, Windows UNC shares and WebDAV PROPFIND browsing; URL credentials are never persisted.
- Playlists: JSON persistence, favorites playlist and isolated M3U/M3U8/PLS import service.
- Settings: JSON under AppData/ChiyuriPlayer, including equalizer bands and preamp.
- Delivery: self-contained Windows x64 application folder, portable ZIP and Inno Setup installer.

## Feature streams
| Stream | Current implementation | Further work |
|---|---|---|
| Playback | Audio/video, queue, next/previous, repeat off/all/one, shuffle, hotkeys | Crossfade, gapless transitions |
| Library | Recursive local and UNC scan; duplicate and reparse-point protection; filtered search, drag-and-drop, favorites | Artwork tiles, grouping |
| Playlist import | M3U/M3U8/PLS; relative paths, network stream URLs, dedupe, PLS numeric order | More playlist formats |
| Metadata | Tag read/write; safe backup before changes; lyric tags and LRC fallback; Front Cover editing | Embedded artwork display across all formats, advanced tag formats |
| Playlists | Create/save/load/delete playlists | Drag/drop reorder and smart playlists |
| Video | Embedded VLC surface, external subtitles, fullscreen controls with auto-hide and seek slider | Aspect presets, subtitle track selector |
| Audio | Volume 0–200%, native VLC equalizer, presets, persistent preamp/bands, artwork view | Spectrum visualizer, output-device selector |
| Network | HTTP(S), RTSP, RTMP, UDP, TCP, MMS, SMB and FTP source URLs; Windows UNC folder scan; WebDAV PROPFIND browser | Credential vault and server bookmarks |
| Desktop | Dark burgundy UI, settings persistence, shortcuts | System tray, system media keys, update UI |
| Delivery | CI tests, Windows publish, VLC payload verification, app startup, silent install/uninstall tests, ZIP and installer | Release signing |

## Data integrity
- Scan skips inaccessible paths and reparse-point directories.
- Playlist/settings writes go through temporary files before atomic replacement.
- Metadata edits create a backup before writing; failed metadata writes attempt automatic restore.
- Artwork files are size- and extension-checked before embedding; artwork read is limited to 20 MiB.
- WebDAV credentials are kept in the browser window only; supplying credentials requires HTTPS.
- WebDAV responses are parsed with DTD processing prohibited and cross-origin hrefs rejected.
- Network URL user-info credentials are rejected; Windows shares use the current OS security context.
- Do not overwrite Android main from this branch.

## Release gate
A valid release requires passing tests, restore/build/publish, native VLC verification, startup smoke test, portable ZIP contents, silent installer install/start/uninstall checks, SHA-256 files, and a GitHub Release containing verified assets. Compilation alone is not proof of playback quality.

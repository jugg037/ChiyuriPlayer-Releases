# ChiyuriPlayer PC — architecture and parity map

## Runtime
- Windows desktop shell: WPF on .NET 10.
- Playback engine: LibVLCSharp + VideoLAN native runtime and plugins.
- Metadata: TagLibSharp; lyrics in supported embedded tag types and LRC sidecar fallback.
- Local library: recursive filesystem scan with cancellation and reparse-point protection.
- Playlists and settings: JSON under AppData/ChiyuriPlayer.
- Delivery: self-contained Windows x64 application folder, portable ZIP and Inno Setup installer.

## Feature streams
| Stream | Current implementation | Further work |
|---|---|---|
| Playback | Audio/video, queue, next/previous, repeat off/all/one, shuffle, hotkeys | Crossfade, gapless transitions |
| Library | Recursive scan of selected roots; duplicate and symlink protection | Artwork tiles, search, grouping |
| Metadata | Tag read/write; safe backup before changes; lyric tags and LRC fallback | Embedded artwork editing, advanced tag formats |
| Playlists | Create/save/load/delete playlists | Drag/drop reorder and smart playlists |
| Video | Embedded VLC surface, external subtitles, app fullscreen | Aspect presets, subtitle track selector |
| Audio | Volume 0–200%, native VLC equalizer and preamp | Spectrum visualizer, output-device selector |
| Network | Direct HTTP(S), RTSP, RTMP, UDP, TCP, MMS, SMB and FTP source URLs | SMB/WebDAV folder browser and credential vault |
| Desktop | Dark burgundy UI, settings persistence, shortcuts | System tray, system media keys, update UI |
| Delivery | CI tests, Windows publish, VLC payload verification, startup smoke test, ZIP and installer | Release signing and release gate |

## Data integrity
- Scan skips inaccessible paths and reparse-point directories.
- Playlist/settings writes go through temporary files before atomic replacement.
- Metadata edits create a backup before writing; failed metadata writes attempt automatic restore.
- Network credentials are not persisted by the application.
- Do not overwrite Android main from this branch.

## Release gate
A valid release requires passing tests, restore/build/publish, native VLC verification, startup smoke test, ZIP/installer checks, SHA-256 files, and a GitHub Release containing verified assets. Compilation alone is not proof of playback quality.

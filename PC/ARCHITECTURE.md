# ChiyuriPlayer PC — architecture and parity map

## Runtime
- Windows desktop shell: WPF on .NET 10.
- Playback engine: LibVLCSharp + VideoLAN native runtime.
- Metadata: TagLibSharp.
- Local library: filesystem scan with cancellation support.
- Playlist persistence: JSON under %AppData%/ChiyuriPlayer/Playlists.
- Delivery: self-contained Windows x64 single-file executable.

## Feature streams
| Stream | Foundation | Integration still required |
|---|---|---|
| Playback | LibVLC audio/video and transport controls | Queue model, repeat/shuffle, track transitions |
| Library | Recursive scan of selected roots | Album/artist grouping, artwork, filters, thumbnails |
| Metadata | Tag read/write service | Editor UI, artwork and lyrics editing |
| Playlists | Atomic JSON persistence | Playlist UI, reorder, drag/drop |
| Video | VLC embedded surface | Subtitle picker, fullscreen controls, aspect options |
| Audio | 0–200% player volume | Equalizer UI, preamp/clipping protection, spectrum |
| Network | VLC can open stream URIs | SMB/WebDAV browser, credential storage, discovery |
| Desktop | WPF window | Tray, global shortcuts, startup, settings |
| Delivery | CI self-contained EXE | Installer, update channel, signing and release audit |

## Safety and data integrity
- Library scanning skips inaccessible folders/files instead of terminating the scan.
- Playlist writes go to a temporary file before replacement.
- Metadata writes are explicit and only occur after a user action.
- Do not store network passwords in plaintext.
- Do not overwrite Android main from this branch.

## Release gate
A PC release is valid only when restore/build/tests/publish succeed on Windows, the EXE exists and has a SHA-256 digest, a clean Windows runner can launch it in a smoke test, and the GitHub Release contains the verified EXE asset and checksum. CI compilation alone is not proof of playback quality.

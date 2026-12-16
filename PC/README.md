# ChiyuriPlayer PC

Настольная версия ChiyuriPlayer для Windows 10/11 x64. Разработка ведётся независимо в ветке `PC`; Android-ветки не затрагиваются.

## Текущая основа
- WPF / .NET 10, self-contained single-file publish.
- LibVLCSharp для аудио и видео.
- Сканирование выбранных папок и базовая медиатека.
- Воспроизведение файлов, переходы по списку, громкость 0–200%.
- Фирменная тёмная палитра с кроваво-красными акцентами.

Это стартовая реализация, а не заявление о полном паритете с Android. Функции добавляются поэтапно, затем проходят интеграционные проверки.

## Локальная сборка
```powershell
dotnet restore .\PC\ChiyuriPlayer.PC.csproj
dotnet build .\PC\ChiyuriPlayer.PC.csproj -c Release
dotnet publish .\PC\ChiyuriPlayer.PC.csproj -c Release -r win-x64 --self-contained true
```

Результат single-file publish: `PC/bin/Release/net10.0-windows/win-x64/publish/ChiyuriPlayer.exe` (точный путь зависит от версии SDK).

## План
Медиатека и воспроизведение являются базовым вертикальным срезом. Следующие блоки: плейлисты и очередь, метаданные/обложки, субтитры, настройки аудио, системный трей, сетевые протоколы, обновления, установщик и автоматизированный аудит.

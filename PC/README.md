# ChiyuriPlayer PC

Настольная версия ChiyuriPlayer для Windows 10/11 x64. Разработка ведётся независимо в ветке `PC`; Android-ветки не затрагиваются.

## Текущая основа

- WPF / .NET 10, self-contained Windows x64 deployment.
- LibVLCSharp и нативный VideoLAN LibVLC с плагинами.
- Сканирование выбранных папок и базовая медиатека.
- Воспроизведение файлов, переходы по списку, громкость 0–200%.
- Редактор метаданных и загрузка внешних субтитров.
- Хранение плейлистов в JSON.
- Тёмная палитра с кроваво-красными акцентами.

## Сборка

```powershell
dotnet restore .\PC\ChiyuriPlayer.PC.csproj
dotnet build .\PC\ChiyuriPlayer.PC.csproj -c Release
dotnet publish .\PC\ChiyuriPlayer.PC.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o .\PC\artifacts\win-x64
```

Публикация намеренно сохраняет структуру `libvlc\win-x64` рядом с приложением: LibVLCSharp загружает нативные библиотеки и VLC plugins по файловому пути. Нельзя распространять только `ChiyuriPlayer.exe`; portable-версия представляет собой всю папку публикации.

## Установщик

Сценарий Inno Setup находится в `PC/installer/ChiyuriPlayer.iss`. CI собирает установщик Windows x64 и portable ZIP после прохождения сборки и smoke test.

## Автоматические проверки

`PC.Tests` — беззависимый консольный набор проверок сканера медиатеки: поддерживаемые расширения, типы медиа, дубликаты каталогов, сортировка и отмена сканирования.

Это всё ещё развивающаяся версия, а не заявление о полном паритете с Android. Функции интегрируются поэтапно и проходят общий аудит перед релизом.

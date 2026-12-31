# Supported DAWs

[Русская версия](#ru)

The project maintainer tested [Guitar-Toolkit 2.0.0](https://github.com/SaLiePi/Guitar-Toolkit/releases/tag/v2.0.0) in FL Studio and REAPER on Windows, including live input from a physical audio interface.

## Current Status

| DAW | Status | Notes |
| --- | --- | --- |
| [FL Studio](FL_STUDIO.md) | Tested with 2.0.0 | Rescan plugins in FL Studio after installation. |
| [REAPER](REAPER.md) | 2.1.0 smoke test | REAPER 7.73 x64 loaded the packaged VST3 as Guitar-Toolkit (SaLiePi). The editor opened and the track input changed. Live input was verified on 2.0.0. |
| Cubase | Untested | Should be compatible with VST3, but needs manual validation. |
| Ableton Live | Untested | Should be compatible with VST3, but needs manual validation. |
| Other VST3 hosts | Unknown | Reports are welcome through the DAW compatibility issue template. |

## Manual Compatibility Checklist

1. Close the DAW before replacing plugin files.
2. Install the full `GuitarToolkit` VST3 folder, not only the bridge `.vst3`.
3. Re-scan plugins.
4. Add Guitar-Toolkit to an audio track.
5. Assign or change the recording input after the plugin is loaded.
6. Check tuner input, metronome output, and chord/scale playback.
7. Open the Tabs page and verify editor stability if the DAW can host the UI.

Logs are written to:

```text
%AppData%\GuitarToolkit\logs
```

---

<a id="ru"></a>

# Поддерживаемые DAW

[English version](#supported-daws)

Автор проекта проверил [Guitar-Toolkit 2.0.0](https://github.com/SaLiePi/Guitar-Toolkit/releases/tag/v2.0.0) в FL Studio и REAPER под Windows, в том числе с инструментом, подключённым к аудиоинтерфейсу.

## Текущий статус

| DAW | Статус | Заметки |
| --- | --- | --- |
| [FL Studio](FL_STUDIO.md#ru) | Проверено в 2.0.0 | После установки обновите список плагинов в FL Studio. |
| [REAPER](REAPER.md#ru) | Базовая проверка 2.1.0 | REAPER 7.73 x64 загрузил плагин из пакета под именем Guitar-Toolkit (SaLiePi). Проверены открытие редактора и смена входа. Живой сигнал проверяли в 2.0.0. |
| Cubase | Не проверено | Должен быть совместим с VST3, но нужна ручная проверка. |
| Ableton Live | Не проверено | Должен быть совместим с VST3, но нужна ручная проверка. |
| Другие VST3-хосты | Неизвестно | Отчёты приветствуются через DAW compatibility issue template. |

## Ручной чеклист совместимости

1. Закрыть DAW перед заменой файлов плагина.
2. Установить полный каталог VST3 `GuitarToolkit`, а не только bridge `.vst3`.
3. Пересканировать плагины.
4. Добавить Guitar-Toolkit на audio track.
5. Назначить или изменить вход записи после загрузки плагина.
6. Проверить вход тюнера, звук метронома и воспроизведение аккордов/гамм.
7. Открыть вкладку Tabs и проверить стабильность editor, если DAW корректно хостит UI.

Логи пишутся сюда:

```text
%AppData%\GuitarToolkit\logs
```

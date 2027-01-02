<a id="ru"></a>

# Guitar-Toolkit после 2.0

[English version](#english) · [Что вошло в 2.0.0](../../CHANGELOG.md) · [Проверенные DAW](../user/SUPPORTED_DAWS.md#ru)

**Первые пять пакетов вошли в [2.0.1](https://github.com/SaLiePi/Guitar-Toolkit/releases/tag/v2.0.1).** Дальше оцениваем, как перенести эскиз в DAW и продолжить занятие после перезапуска. Остаются проверки на чистой Windows без .NET 10 и в FL Studio с физическим аудиоинтерфейсом.

## Отправная точка

- Стабильная [2.0.0](https://github.com/SaLiePi/Guitar-Toolkit/releases/tag/v2.0.0) вышла для Windows x64. Автономный установщик ставит Desktop, VST3 или оба компонента. Автор проверил плагин в FL Studio и REAPER с физическим аудиоинтерфейсом.
- Desktop и VST3 используют общий интерфейс WPF. В программе уже есть тюнер, метроном, аккорды, гаммы, интервалы, круг квинт и табы с тренером.
- С версии 2.2.0 «Аккорды», «Прогрессии», «Идеи» и «Мелодии» используют один редактор с отдельными черновиками. Эскизы можно копировать между вкладками. Локальные модели ONNX получают одну ступень на такт. Уже есть выбор моделей, закрепление тактов в «Идеях», отмена и повтор правок. В 2.0.0 исправлены преждевременное окончание фразы и расхождение курсора с нотами. Сохраняем эти сценарии в тестах.

## Очередь работ

Каждый пакет объединяет связанные изменения и их проверку. Порядок задаёт приоритет, номера версий и даты пока открыты. Риски аудита выявлены при чтении кода. Перед исправлением воспроизводим их на тестовых данных и фиксируем результат. Закрываем пакет после проверки обоих вариантов приложения там, где изменение затрагивает оба.

### 1 · Сохранность эскизов и фрагментов

Эскизы, фрагменты и черновик перенесены в отдельную библиотеку. При первом запуске создаётся [резервная копия профиля](../user/QUICK_START.md#storage-ru). Окна применяют отдельные изменения к свежей версии файла. При конфликте черновиков сохраняются оба варианта. Закладки определяются по постоянному идентификатору.

**Проверено локально.** Тесты охватывают миграцию, восстановление, конфликты, повторную запись и работу с устаревшей закладкой. Отдельно проверены три процесса с общим профилем, три редактора WPF и 20 ускорений с открытым меню.

**Проверка в хосте.** Desktop работал одновременно с двумя экземплярами нового VST3 в REAPER 7.73 x64 на отдельном профиле. Оба редактора открылись, входы переключались. Сохранение и ускорение проверены отдельно в тестах WPF.

### 2 · Поддерживаемая платформа и обновление с 2.0

Все проекты перешли на .NET 10 LTS. Версия берётся из `Directory.Build.props`. Пакеты собираются в отдельном каталоге. Установщик сохраняет AppId и включает проверенный Desktop Runtime 10.0.16 x64. Снятая галочка оставляет установленный компонент в прежней версии. При наличии более новой версии установщик прерывает обновление.

**Проверено локально.** Все три варианта установки в изолированных каталогах, повторная установка, переход с файлов 2.0, смена компонентов, блокировка отката и удаление. Проверены WPF, живая загрузка VST3 в REAPER, рендер табов, обе модели ONNX и неподвижный гриф на 24 и 27 ладов.

**Дополнительные проверки.** Проверить установку без интернета на чистой Windows, ярлыки и обновление зарегистрированной 2.0 с правами администратора. Пересканировать VST3 в FL Studio. Проверить [CI и сборку релиза](../releases/RELEASE_PROCESS.md#5-build-release-packages) на GitHub.

### 3 · Звук и музыкальное время

Desktop открывается без выхода и каждые две секунды проверяет системный выход и доступные входы. При потере устройства старый счётчик воспроизведения сбрасывается. Вход ищем по сохранённому имени WinMM, при совпадении имён учитываем индекс. Идентичные имена остаются ограничением.

VST3 отслеживает частоту хоста на границе блока. Метроном сохраняет долю периода, тюнер набирает новое окно, уже начатая фраза пересчитывается с линейной интерполяцией. Новый звук синтезируется сразу для текущей частоты. [PlaybackTransport](../../GuitarToolkit.Core/Services/PlaybackTransport.cs) связывает позицию звука, скорость, паузу, повторы и отсчёт. Щелчки идут из аудиобуфера. Запуск alphaTab после последнего интервала всё ещё проходит через WPF. Блокировка интерфейса в этот момент может задержать вступление партии. Минусовке нужен темп партитуры, сдвиг исправляет только начальную позицию.

<a id="audio-probe"></a>

**Воспроизводимая проверка.** Из корня репозитория в отдельной PowerShell на Windows x64 выполнить

```powershell
$env:DOTNET_TieredCompilation = '0'
dotnet build tools/AudioProbe -c Release -p:Platform=x64
$probe = 'tools/AudioProbe/bin/x64/Release/net10.0-windows/AudioProbe.dll'
dotnet $probe
dotnet $probe --pressure
```

[Стенд](../../tools/AudioProbe/Program.cs) вызывает настоящий `Process()` с тестовым хостом. Один экземпляр проходит 44,1 → 48 → 96 → 44,1 кГц. Для каждой частоты и буферов 32, 64, 128, 256 и 512 кадров замеряем по 20 000 блоков после прогрева с работающими тюнером, метрономом и зацикленным сигналом. Режим `--pressure` выделяет память в соседнем потоке. Смотрим p50, p99 и максимум времени обработки, выделения текущего потока, паузы GC всего процесса и число вызовов дольше длительности блока. Код возврата проверяет сигнал, темп, высоту и выделения. Время вызова зависит от машины. Пропуски в самой DAW и сквозную задержку нужно измерять отдельно.

**Результат локального сравнения.** До правки на 48 и 96 кГц вместо 120 BPM получалось 130,61 и 261,22. Сигнал 440 Гц давал 479 и 958 положительных переходов за секунду. После правки на всех шагах 120 BPM и 440 переходов. В обычном прогоне до и после по 300 000 блоков, 0 байт на потоке обработки и 0 превышений. Для 32 кадров при 96 кГц p99 вырос с 0,30 до 0,50 мкс при бюджете 333 мкс. Дополнительная работа приходится на пересчёт уже запущенной фразы. Оснований переносить DSP на другой язык по этому тесту нет.

**Проверка хоста.** В отдельной REAPER 7.73 x64 загружен VST3 из локального пакета. Вход менялся после открытия редактора. После каждой смены частоты проекта перезапускали виртуальный аудиодрайвер, оставляя тот же экземпляр плагина. Измеритель JSFX за плагином подтвердил фактическую частоту 44,1 → 48 → 96 → 44,1 кГц. При 120 BPM в установившемся режиме между щелчками прошло 22 050, 24 000, 48 000 и снова 22 050 сэмплов с разбросом порогового детектора в один сэмпл. Непрерывность при перезапуске драйвера этот сценарий не проверяет.

**Дополнительные проверки.** Проверить физический USB-интерфейс и [оба хоста](../releases/RELEASE_CHECKLIST.md) на малом буфере, включая переключение входа, частоты и воспроизведение при нагрузке на интерфейс. FL Studio пока проверена только на стабильной версии 2.0.0.

### 4 · Логика инструментов и отзывчивость интерфейса

В Core перешли общая сессия эскиза, управление моделями ONNX, расчёт позиции в мелодии и правила тренировки. Если во время генерации музыкант меняет эскиз, программа оставляет его правки. [Тесты без WPF](../../GuitarToolkit.Tests/SessionTests.cs) охватывают в том числе паузы, границы тактов и совпадение подсветки с аудио.

Табы читаются и разбираются в фоне. Отмена, смена инструмента или новый выбор исключают применение устаревшего результата. Уже начатый разбор внутри alphaTab может завершиться позже. Если импорт не удался, открытая партия продолжает играть. В разделе **О проекте → Диагностика** можно проверить состояние звука и последнее предупреждение. [Ограничения импорта](../user/KNOWN_TAB_IMPORT_ISSUES.md) сохраняются.

**Изменение размера окна.** При воспроизведении масштабируется готовая страница. Перенос тактов по строкам откладывается до паузы. В локальном прогоне на MusicXML из 16 тактов при восьми изменениях размера до правки зарегистрированы 32 перехода по позиции, 3 скачка назад и 24 запуска отрисовки. После правки все три счётчика остались нулевыми. За 3 239 мс позиция проигрывателя продвинулась на 3 233 мс. Это измерение позиции alphaTab, без записи сигнала с устройства.

Для повторной проверки на Windows с доступным аудиовыходом соберите [стенд](#audio-probe) и выполните `dotnet $probe --tabs`. [Проверка](../../tools/AudioProbe/TabResizeProbe.cs) запускает встроенный пример при нулевой громкости. Допустимое расхождение с секундомером меньше 150 мс. Отдельно в WPF проверены тестовые GP3, GP4, GP5, GPX и MusicXML, повреждённый GP4, отмена, смена инструмента, петля и «Практика» на 1 200 тактах.

### 5 · Очистка после стабилизации

Старые снимки доступны в [архиве 1.8.1](https://github.com/SaLiePi/Guitar-Toolkit/tree/v1.8.1/docs/images). Историю 1.6.0 хранит [журнал изменений](../../CHANGELOG.md). У поддержки одна [памятка](../SUPPORT.md). В пакетах руководства пользователя открываются локально, а ссылки на материалы для разработчиков ведут в репозиторий.

При очистке удаляем только проверенные копии и результаты сборки. Сохраняем модели, обучающие данные, локальные макеты, мост VST3 и его зависимости в `GuitarToolkit.Plugin/Bridge/`. В `artifacts` находятся и воспроизводимые файлы, и инструменты для автономной установки. Перед удалением проверяем каждую папку.

**Проверка.** Из чистой копии восстановить зависимости, собрать и протестировать решение, собрать Setup и архивы, сверить содержимое и загрузить VST3. Проверить ссылки в исходниках и распакованных пакетах.

### 6 · От эскиза к DAW и следующему занятию

- Первым добавить MIDI-экспорт аккордов, мелодии или двух отдельных дорожек вместе. Сохранить темп, размер, позиции, длительности и паузы. Затем оценить перетаскивание в DAW.
- Добавить «Продолжить занятие» с файлом, партией, петлёй A–B, скоростью, целью и режимом тренера.
- Дать сравнивать результаты генерации отдельно от истории редактирования. Изучить закрепление тактов мелодии с учётом возможностей модели. Сохранить локальную работу ONNX, проверку музыкальных ограничений и воспроизводимость по заданному seed там, где он поддерживается.
- Предложить ненавязчивую проверку стабильных версий в настройках с переходом к описанию релиза и загрузке по выбору пользователя. Сохранить работу без сети.

**Проверка.** Импортировать MIDI в обе DAW и сравнить с эскизом, вернуться к предыдущему варианту фразы, возобновить занятие после перезапуска, проверить поведение без интернета.

## Архитектурные решения

Оставляем C# и WPF. Ядро музыкальной теории и DSP сохраняем независимым от WPF, NAudio и AudioPlugSharp. В аудиопотоке избегаем блокировок, файловых операций, журналирования и выделений памяти на каждый блок. Сохраняем кольцевой буфер тюнера и расчёт метронома по сэмплам.

Возвращаемся к C++ или Rust при измеренном ограничении либо появлении тяжёлой обработки сигнала в реальном времени. Отдельная нативная функция сама по себе не устраняет паузы управляемого аудиовызова. Переход от рендера эскиза целиком к обработке блоками рассматриваем при росте длительности и расхода памяти. Возможность другого интерфейса, включая Android, учитываем в границах ядра. Портирование пока вне очереди.

---

<a id="english"></a>

# Guitar-Toolkit roadmap

[Русская версия](#ru) · [2.0.0 changes](../../CHANGELOG.md) · [DAW verification](../user/SUPPORTED_DAWS.md)

**Packages 1–5 shipped in [2.0.1](https://github.com/SaLiePi/Guitar-Toolkit/releases/tag/v2.0.1).** Next up is a review of songwriting and practice workflows. The new installer still needs an offline test on clean Windows and another FL Studio check.

## Shipped in 2.0.0

The stable [Windows x64 release](https://github.com/SaLiePi/Guitar-Toolkit/releases/tag/v2.0.0) includes an offline installer for Desktop, VST3 or both. The maintainer verified live input in FL Studio and REAPER. Both editions share the WPF tools for tuning, metronome practice, theory, ear training, tabs and writing.

Progressions, Ideas and Melodies share a sketch. Local ONNX model selection, bar locks in Ideas, undo and redo already exist. Preserve the fixes for early phrase endings and audio-synced note display.

## Work in priority order

1. **Protect saved work.** [Migration and recovery](../user/QUICK_START.md#storage), concurrent drafts, failed writes and ID-based bookmarks have local regression coverage. Three processes and three WPF editors were exercised separately. Desktop and two VST3 editors ran together in REAPER 7.73 x64 with a temporary profile.
2. **Update the platform and installer.** All projects target .NET 10. Verified Setup in isolated directories with all three selections, a component change over 2.0 files, downgrade rejection and uninstall. Verify actual offline runtime installation, a registered upgrade, FL Studio and GitHub CI before release.
3. **Align audio and playback timing.** Desktop retries its output and matches the preferred input by name. VST3 follows live rate changes. Audio frames drive the tab count-in and scale cursor. The handoff to alphaTab still depends on WPF. See the [repeatable probe](#audio-probe) and [host checks](../releases/RELEASE_CHECKLIST.md).
4. **Separate tool logic from WPF.** Core now owns the sketch session, model lifecycle, melody timing and practice rules. Tabs imports scores in the background and ignores cancelled or superseded results. About shows audio diagnostics. During playback the score scales with the window and reflows on pause. Run `dotnet $probe --tabs` after building the [probe](#audio-probe) on Windows with an audio output. Local checks covered GP3–5, GPX, MusicXML, a damaged file and a 1,200-bar score. [Import limits](../user/KNOWN_TAB_IMPORT_ISSUES.md) still apply.
5. **Clean up after stabilization.** Old screenshots remain available in the 1.8.1 tag. The packages include offline user help and link to contributor material on GitHub. Keep models, training data, installer tools and VST3 bridge files. Verify a clean build, tests, Setup, ZIP contents, documentation links and plugin loading.
6. **Connect writing and practice to daily use.** Start with MIDI export for chords, melody or both on separate tracks. Verify tempo, meter, note timing and rests in both hosts. Consider drag and drop. Restore the track, A–B range, speed, target and trainer mode on restart. Compare generated takes independently of undo and explore melody bar locks. Preserve offline ONNX generation and musical validation. Offer an optional stable release check with a user-initiated download. Test offline use.

## Architecture

Keep C# and WPF. Music theory and DSP stay independent of WPF, NAudio and AudioPlugSharp. Keep the tuner ring buffer and sample-based metronome. Avoid locks, file access, logging and per-block allocations in the audio callback. Consider native DSP only for measured bottlenecks or heavy real-time processing. A native helper alone cannot remove managed callback pauses. Consider block rendering if longer sketches justify it. Keep the core reusable for other interfaces. An Android port is outside the current plan.

# Guitar-Toolkit Quick Start

[Русская версия](#ru)

This guide helps you install and launch Guitar-Toolkit quickly. Guitar-Toolkit is available as a standalone Windows desktop app and as a VST3 plugin for DAW hosts.

## 1. Choose the package

For Windows 10 or 11 x64, [download Setup](https://github.com/SaLiePi/Guitar-Toolkit/releases/download/v2.2.0/Guitar-Toolkit-Setup-2.2.0-x64.exe). Close your DAW. Select Desktop, VST3 or both. Setup includes the .NET 10 Desktop Runtime x64 and works offline. Launch Guitar-Toolkit from Start or rescan VST3 plugins in your DAW. Use Windows Settings → Apps to uninstall. Settings and saved sketches stay in your profile.

To update both Desktop and VST3, leave both selected. Setup keeps the current version of any installed component you deselect.

For manual installation of 2.2.0, install [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) and choose a ZIP from [Releases](https://github.com/SaLiePi/Guitar-Toolkit/releases/tag/v2.2.0).

| Package | Use for |
| --- | --- |
| `Guitar-Toolkit_DESKTOP_v.2.2.0.zip` | Standalone Windows desktop app |
| `Guitar-Toolkit_VST3_v.2.2.0.zip` | VST3 plugin for DAW hosts |
| `Guitar-Toolkit_ML_TRAINER_v.2.2.0.zip` | Optional training tools. Desktop and VST3 already include the models. |

## 2. Desktop app

1. Download `Guitar-Toolkit_DESKTOP_v.2.2.0.zip`.
2. Extract the ZIP file to a folder you control, for example `C:\Apps\GuitarToolkit\`.
3. Run `Guitar-Toolkit.exe` from that folder.
4. On **Тюнер**, open **Вход** at the top right and select your recording device. In VST3, choose the track input in your DAW.
5. Choose a tuning and play one open string at a time. Mute the others. Tighten the string if the needle points left of the highlighted zone and loosen it if the needle points right.

**Авто** detects the closest open string. Click a string or press **1–6** to lock the target. **Хроматика** follows the nearest semitone. **A4** changes the reference frequency. The controls next to the input switch between ±5 and ±2 cents. Press **F** to enlarge the dial.

Desktop checks for audio devices every two seconds. If **Нет аудиовыхода** appears, connect or select a Windows default output. Start the interrupted phrase again. **Нет входа** means the selected input is missing. Reconnect it or choose another input. Devices with identical Windows names may need manual selection.

Use the instrument menu next to the Guitar-Toolkit logo to switch tools. **Настройки** lets you choose a color and a light or dark appearance.

### Jam

**Writing a backing track in 2.2** · Click the pencil (**Структура джема**) and enter chords in a section. Use **Конструктор** to pick the root on the circle, choose a chord type, set a bass note and audition the chord. **Разделить** splits the selected block. **Готово** returns to the draft. **Применить** or **Ctrl+Enter** applies the whole arrangement.

- `Am F C G` gives four bars. With bar lines, `| Am | F | C G | % |` divides bar three equally and repeats it in bar four.
- In 4/4, `| Dm:3 E7:1 | Am/C | — |` plays three beats of Dm and one of E7, then Am with C in the bass, then a bar without pitched parts. Drums keep time. Durations use whole beats. For uneven divisions, specify lengths explicitly.
- **Повторять переход** loops the bar or pair of bars containing the change, including the last and first bars. The Tabs mixer can send the selected range and speed to Jam. Tempo is rounded to a whole BPM within 30–260.
- **Гаммы → Разбор** shows characteristic degrees in amber and compares scales from one tonic. Drop D is shared by the Jam and Scales fretboards. The tuner can open with that tuning.

**Updating to 2.2.0** · Back up `%APPDATA%\GuitarToolkit` and update Desktop and VST3 together. Your previous shared draft opens in **Прогрессии**. Older versions can drop page drafts and chord changes within a bar when saving.

**Updating to 2.1.1** · Close Desktop and your DAWs, back up `%APPDATA%\GuitarToolkit` and update both components together. The first successful import copies 2.1.0 presets into `jams.json` and keeps the original library as `library.json.v2.1.0.bak` if it contained presets. Later changes in 2.1.0 do not sync. Keep `jams.json` and `jams.json.bak` with your profile.

The coach resumes on the same lap after a pause. Select a transition to see the landing note on the next downbeat on each pass. Press **Esc** to clear the selection.

Open **Джем** and choose a preset or **Удиви меня**. Use **Микшер** to leave space for your instrument. Press **Space** to play, **←** and **→** to move between bars, **1–4** to switch views and **H** to explore the current chord. Amber marks characteristic scale degrees. Toggle **Пейзаж по жанру** under **Оформление** to hide the landscape.

For a score, Jam plays a simplified arrangement and reads the first chord symbol per bar. For a recording, set the original tempo and meter and enter the chords manually. Speed changes also change pitch. Keep the original file in place when saving a preset.

### Metronome

Open **Метроном**. Press **Space** to start or stop, **T** to tap the tempo, **M** to mute and **F** to enlarge the readout. Click the BPM number to set the tempo and change the default ±5 step. Drag the scale or use the arrow keys for fine adjustments.

Choose a time signature or enter 1–32 beats per bar. BPM counts the selected note value, so 6/8 has six eighth-note pulses. Split each pulse into 1–16 equal parts. Click a waveform to cycle between a normal beat, an accent and a rest. **Тренировка** adds a count-in, gradual acceleration or silent bars. Stopping an acceleration exercise restores the starting tempo.

### Chords and scales

In **Аккорды**, choose a root and a chord type. Compare fingerings in **Лента**, or use **Гриф** to see where they sit on the neck. Click **Подходящие гаммы** to find scales with the same root that contain every chord tone.

In **Гаммы**, click a note to highlight it across the neck. **Позиция** isolates five frets. **Октава** traces one ascending octave. For seven-note scales, **Аккорды** lets you select a triad and open its fingerings.

Use **← / →** to change the fingering, position or octave step, **P** to play or stop and **F** to enlarge the diagram. The star saves a chord or scale. The sliders in the header let you mirror the neck for left-handed playing and select 12, 17 or 24 frets.

### Intervals and the circle of fifths

In **Интервалы**, select **Вместе** to hear both notes at once on different strings. **На слух** hides the notes until you answer. Use **Ошибки** to revisit missed intervals or **Экзамен** for ten questions.

In **Круг квинт**, choose a major key on the outer ring or a minor key on the inner ring. Select a chord in the center to hear it and highlight its notes. **Переход** helps connect keys and **Подбор** finds keys that fit your chords. On both pages, **P** plays or stops audio and **F** enlarges the diagram.

### Progressions, ideas and melodies

**Аккорды**, **Прогрессии**, **Идеи** and **Мелодии** each keep their own draft and undo history. Use **Ввод аккордов** (in Chords, **Прогрессия**), the pencil on the circle of fifths or **Структура джема** in Jam. **Справочник** has clickable examples. Type `| Am | Dm:3 E7:1 | % | Am/C |` in 4/4 or switch to **Конструктор**. Errors identify the bar. **Применить** updates only the current page. **Копию в…** replaces the destination draft with an independent copy. Undo there to restore it. A sketch holds up to 16 bars. Playback follows every change. The generators still use one representative degree per bar.

In **Прогрессии**, pick a bar and a chord, or drag a chord onto a bar. In **Идеи**, the center row is your progression. Select a chord above for a close substitution or below for more contrast. Lock a bar to keep it during generation. In **Мелодии**, drag a note vertically to change its pitch, or edit it with the keyboard. Use **P** to play, **Ctrl+Z** to undo and the star to save the complete sketch.

The indicator beside the generation button opens the model menu. A green dot means the model passed a test prediction. Use trusted Guitar-Toolkit-compatible ONNX files. Melodies also require the matching vocabulary JSON. The app remembers the paths, so keep both files in place. Select **Топ 1** for the most likely token that fits the bar without extra melody weighting. **Без модели** uses the demo generator.

### Tabs and practice

Open **Табы** in the instrument menu. Open or drop a Guitar Pro or MusicXML file, or choose **Попробовать на примере**. The top right library includes folder search, recent files and favorites. A failed import keeps your current score open.

Press **Esc** or click **Отмена** to cancel a pending import. Opening another file or leaving Tabs also cancels it. During playback the score scales with the window. Pause to fit the bars to the new width.

For troubleshooting, open **О проекте → Диагностика**. The panel shows the sample rate, the Desktop output status or VST3 processing error count, and the most recent warning or error.

Click a beat to seek or drag across measures to loop. The arrow beside the loop sets precise bounds and saves a bookmark. **Тренер** can raise the tempo after a number of repeats or alternate between playing the selected part and muting it. **Практика** shows the current fingering and outlines the next one. The neck stays fixed at 24 frets or the highest fret in the selected track, whichever is greater. Use the mixer for track levels, solo and mute. The view menu controls notation and a second part.

Use **Space** for play/pause, **L** for the loop, **C** for count-in, **N** for the click and **R** for measure actions. Right-click a measure for harmonic suggestions. Sending the suggested chords to progressions replaces the active sketch and supports **Ctrl+Z**. The tuning line opens transposition, tuner and local MP3/WAV accompaniment. Use the offset to align the start. In VST3 keep host processing enabled during count-in. Playback follows the score clock and cannot automatically correct a different performance tempo.

## 3. VST3 plugin

1. Download `Guitar-Toolkit_VST3_v.2.2.0.zip`.
2. Close your DAW.
3. Create the following folder and extract the entire ZIP into it. Keep the DLLs, `models` and `runtimes` alongside the plugin.

```text
C:\Program Files\Common Files\VST3\GuitarToolkit\
```

Do not copy only `GuitarToolkit.PluginBridge.vst3`. The plugin needs its DLL dependencies and the `runtimes` folder.

4. Open your DAW.
5. Rescan VST3 plugins.
6. Add Guitar-Toolkit to a track.
7. Open the plugin editor.
8. Assign an input device or track input if your DAW requires it.
9. Test the tuner input, metronome playback, chord/scale playback, and Tabs page.

## 4. Troubleshooting

<a id="storage"></a>

### Sketches and bookmarks after 2.0

Close Desktop and all DAWs before switching versions. The first launch of the new build moves the draft, saved sketches and practice bookmarks from `%APPDATA%\GuitarToolkit\settings.json` into `library.json`. The original profile is preserved as `settings.json.v2.bak`. If two sessions change the same draft, look for the other take under **Копия черновика** in the sketch library.

The app tries the matching `.bak` file if a file is missing or damaged. A damaged original is kept with a `.damaged-…` suffix. If recovery fails, close all instances and copy the whole folder somewhere safe before restoring a known good copy. Version 2.0.0 cannot read the new library. If you use it again, its separate changes may be archived in `settings.json.v2-*.bak` and will not be merged automatically.

### Startup and plugin checks

If Guitar-Toolkit does not start or the VST3 plugin does not load:

- make sure you downloaded the latest release;
- make sure the full VST3 folder was copied;
- rescan plugins in your DAW;
- restart the DAW after installation;
- check that your DAW supports VST3 plugins;
- check the logs folder.

Logs are stored here:

```text
%AppData%\GuitarToolkit\logs
```

## 5. Asking for help

For installation and setup questions, use GitHub Discussions -> Q&A.

For VST3 behavior in a specific DAW, use GitHub Discussions -> DAW Compatibility.

For reproducible bugs, use GitHub Issues -> Bug report.

When asking about VST3, include:

- Guitar-Toolkit version;
- DAW name and version;
- Windows version;
- audio interface or input device;
- steps you tested;
- logs or screenshots, if available.

---

<a id="ru"></a>

# Быстрый старт Guitar-Toolkit

[English version](#guitartoolkit-quick-start)

Это руководство помогает быстро установить и запустить Guitar-Toolkit. Проект доступен как standalone desktop-приложение для Windows и как VST3-плагин для DAW.

## 1. Выберите пакет

Для Windows 10 или 11 x64 [скачайте установщик](https://github.com/SaLiePi/Guitar-Toolkit/releases/download/v2.2.0/Guitar-Toolkit-Setup-2.2.0-x64.exe). Закройте DAW и выберите программу, плагин VST3 или оба компонента. Мастер работает без интернета и при необходимости устанавливает .NET 10 Desktop Runtime x64. После установки запустите программу из меню «Пуск» или обновите список плагинов в DAW. Удалить Guitar-Toolkit можно в разделе «Приложения» параметров Windows. Настройки и эскизы сохранятся в вашем профиле.

Чтобы обновить программу и плагин, оставьте обе галочки. Если снять галочку с уже установленного компонента, он останется в прежней версии.

Для ZIP версии 2.2.0 установите [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) и выберите архив на [странице релиза](https://github.com/SaLiePi/Guitar-Toolkit/releases/tag/v2.2.0).

| Пакет | Для чего |
| --- | --- |
| `Guitar-Toolkit_DESKTOP_v.2.2.0.zip` | Отдельная программа для Windows |
| `Guitar-Toolkit_VST3_v.2.2.0.zip` | VST3-плагин для DAW |
| `Guitar-Toolkit_ML_TRAINER_v.2.2.0.zip` | Для обучения собственных моделей. В Desktop и VST3 уже есть готовые модели. |

## 2. Desktop-приложение

1. Скачайте `Guitar-Toolkit_DESKTOP_v.2.2.0.zip`.
2. Распакуйте ZIP в удобную папку, например `C:\Apps\GuitarToolkit\`.
3. Запустите `Guitar-Toolkit.exe` из распакованной папки.
4. На экране «Тюнер» нажмите «Вход» справа вверху и выберите устройство записи. В VST3 выберите вход дорожки в DAW.
5. Выберите строй и сыграйте одну открытую струну, заглушив остальные. Если стрелка левее выделенной зоны, подтяните струну. Если правее, ослабьте её.

В режиме «Авто» тюнер ищет ближайшую открытую струну. Чтобы закрепить струну, нажмите на её ноту или клавишу от **1** до **6**. В режиме «Хроматика» тюнер определяет ближайший полутон. Кнопка **A4** меняет эталонную частоту. В настройках тюнера справа вверху можно сузить зону с ±5 до ±2 центов. Клавиша **F** увеличивает шкалу.

Desktop проверяет устройства каждые две секунды. Если появилось «Нет аудиовыхода», подключите устройство или выберите выход по умолчанию в Windows. Прерванную фразу запустите заново. Если видите «Нет входа», верните выбранное устройство или выберите другое. При одинаковых названиях в Windows может понадобиться повторный выбор.

Чтобы сменить инструмент, нажмите на его название рядом с логотипом Guitar-Toolkit. В пункте «Настройки» выберите цвет и светлую или тёмную тему.

### Джем

**Своя гармония в 2.2** · Нажмите карандаш «Структура джема». У каждой части есть название, поле ввода и **Конструктор**. Выберите такт и доли, затем основной тон на круге квинт и вид аккорда. Первая вкладка показывает семь аккордов тональности вместе со ступенями. Для обращения нажмите **Бас** и выберите ноту на круге. Кнопка **Послушать** проиграет аккорд.

- `Am F C G` даёт четыре такта. В записи `| Am | F | C G | % |` третий такт делят C и G, а четвёртый повторяет третий.
- В 4/4 запись `| Dm:3 E7:1 | Am/C | — |` задаёт три доли Dm и одну E7, затем Am с басом до и такт с одними ударными. Длительности задаются целыми долями. Для 7/8 подойдёт `| Am:3 E7:4 |`.
- В конструкторе нажмите **Разделить** и настройте длину блоков кнопками ±1 доля. **Готово** возвращает результат в черновик. **Применить** или **Ctrl+Enter** сохраняет изменения в текущем джеме. Для повторного открытия запишите свой пресет.
- **Повторять переход** зацикливает такт или два такта со сменой аккорда, включая последний и первый. Команда **В джем без моей партии** в микшере табов переносит выделение и скорость. Темп округляется до целого BPM в пределах 30–260.
- **Гаммы → Разбор** показывает характерные ступени янтарным цветом и позволяет сравнить лады от одной тоники. Строй Drop D общий для грифов «Гамм» и «Джема». Из этих вкладок можно открыть тюнер в выбранном строе.

**Переход на 2.2.0** · Скопируйте `%APPDATA%\GuitarToolkit` в безопасное место и обновите Desktop и VST3 вместе. Прежний общий черновик откроется в «Прогрессиях». При сохранении в старой версии можно потерять отдельные черновики и смены аккордов внутри такта.

**Переход на 2.1.1** · Закройте программу и все DAW, сделайте копию папки `%APPDATA%\GuitarToolkit` и обновите оба компонента вместе. При первом успешном переносе программа скопирует пресеты из 2.1.0 в `jams.json`. Если в библиотеке были пресеты, её исходная копия останется в `library.json.v2.1.0.bak`. Дальнейшие изменения в 2.1.0 не синхронизируются. При переносе профиля сохраните и `jams.json`, и `jams.json.bak`.

После паузы тренер продолжит тот же круг. Выберите переход, чтобы на каждом повторе видеть ноту разрешения на первой доле следующего такта. Нажмите **Esc**, чтобы снять выделение.

Выберите пресет или нажмите **Удиви меня**. В **Микшере** отключите партию, которую хотите сыграть. **Пробел** запускает и останавливает воспроизведение, **←** и **→** переключают такты, **1–4** меняют вид. В меню **Оформление** можно отключить **Пейзаж по жанру**.

Выберите такт и нажмите **H**. В разборе можно сравнить лады и выбрать переход к следующему аккорду. Янтарным отмечены характерные ступени. Нажмите на ступень, чтобы найти её на грифе.

В партитуре «Джем» читает первый подписанный аккорд каждого такта и играет упрощённые партии. Для записи укажите исходный темп, размер и впишите аккорды вручную. При смене скорости меняется и высота звука. Пресет хранит путь к файлу, поэтому оставьте его на месте.

### Метроном

Откройте **Метроном**. Пробел запускает и останавливает отсчёт, **T** задаёт темп по нажатиям, **M** выключает звук, **F** увеличивает цифры. Нажмите на число BPM, чтобы ввести темп и изменить шаг кнопок ±5. Для точной настройки тяните шкалу или используйте стрелки.

Выберите размер или введите от 1 до 32 долей в такте. BPM отсчитывает выбранную длительность, поэтому в размере 6/8 прозвучат шесть восьмых. Каждую долю можно разделить на 1–16 равных частей. Нажимайте на импульс, чтобы переключаться между обычным ударом, акцентом и паузой. В меню **Тренировка** доступны отсчёт перед стартом, плавное увеличение темпа по тактам и такты тишины. После остановки упражнения с ускорением вернётся исходный темп.

### Аккорды и гаммы

В **Аккордах** выберите тонику и тип аккорда. Сравните аппликатуры в режиме **Лента** или посмотрите их расположение на **Грифе**. Кнопка **Подходящие гаммы** покажет гаммы с той же тоникой, в которые входят все ноты аккорда.

В **Гаммах** нажмите на ноту, чтобы выделить её на всём грифе. **Позиция** выделяет пять ладов, а **Октава** показывает путь от тоники до следующей тоники. В семиступенных гаммах откройте **Аккорды**, выберите трезвучие и нажмите **Аппликатуры**.

Клавиши **← / →** меняют аппликатуру, позицию или шаг октавы. **P** включает и останавливает звук, **F** увеличивает схему. Звёздочка сохраняет аккорд или гамму в избранном. Кнопка с ползунками вверху открывает настройки для левшей и выбор длины грифа на 12, 17 или 24 лада.

### Интервалы и круг квинт

В **Интервалах** выберите **Вместе**, чтобы услышать обе ноты одновременно на разных струнах. Режим **На слух** скрывает ноты до ответа. В **Ошибках** можно повторить сложные интервалы, а в **Экзамене** пройти десять заданий.

В **Круге квинт** выберите мажорную тональность на внешнем кольце или минорную на внутреннем. Нажмите на аккорд в центре, чтобы услышать его и подсветить ноты. **Переход** помогает связать две тональности, **Подбор** ищет тональности по аккордам. На обеих вкладках **P** включает и останавливает звук, **F** увеличивает схему.

### Прогрессии, идеи и мелодии

<a id="chord-input-ru"></a>

**Ввод аккордов** есть в «Прогрессиях», «Идеях» и «Мелодиях». В «Аккордах» нажмите **Прогрессия**, на круге квинт — карандаш рядом с каподастром, в «Джеме» — **Структура джема**.

1. В размере 4/4 введите `| Am | Dm:3 E7:1 | % | Am/C |`. Второй такт делится на три доли Dm и одну E7, третий повторяет второй, а в четвёртом у Am в басу звучит до. В **Справочнике** нажмите пример для вставки. При ошибке появится номер такта.
2. Чтобы подбирать на слух, откройте **Конструктор**. Нажмите **Готово**, чтобы вернуться к тексту. **Применить** меняет только текущую вкладку. Эскиз вмещает до 16 тактов. Воспроизведение учитывает каждую смену аккорда. Генераторы получают одну опорную ступень на такт.
3. «Аккорды», «Прогрессии», «Идеи» и «Мелодии» сохраняют отдельные черновики. **Копию в…** заменяет черновик выбранной вкладки. Там же можно отменить замену. При копировании эскиза сохраняются ноты и замки. Из виртуальной группы можно перенести до 16 тактов гармонии в размере 4/4, 3/4 или 6/8 без деления на части.

В **Прогрессиях** выберите такт и аккорд или перетащите аккорд в такт. В **Идеях** по центру идёт текущая прогрессия. Сверху расположены близкие замены, снизу — контрастные. Нажмите на замену, чтобы применить её. Замок защищает такт при генерации. В **Мелодиях** меняйте высоту ноты перетаскиванием или стрелками. **P** включает воспроизведение, **Ctrl+Z** отменяет правку, звёздочка сохраняет эскиз целиком.

Индикатор рядом с кнопкой генерации открывает меню модели. Зелёная точка означает, что модель прошла пробный запуск. Используйте совместимые ONNX из доверенных источников. Для мелодий выберите также соответствующий словарь JSON. Программа запоминает пути к файлам. **Топ 1** выбирает самую вероятную ноту или паузу, которая помещается в такт. Генератор не оставляет такт целиком пустым. **Без модели** включает демонстрационный генератор.

### Табы и практика

Выберите **Табы** в меню инструментов. Откройте или перетащите файл Guitar Pro или MusicXML либо нажмите **Попробовать на примере**. В библиотеке доступны поиск по папке, недавние файлы и избранное. При ошибке импорта текущая партия остаётся открытой.

Загрузку можно прервать кнопкой **Отмена** или клавишей **Esc**. Выбор другого файла и переход к другому инструменту тоже отменяют загрузку. Во время игры страница меняет масштаб вместе с окном. Поставьте воспроизведение на паузу, чтобы заново распределить такты по строкам.

Если возникла проблема, откройте **О проекте → Диагностика**. Здесь видны частота дискретизации, состояние аудиовыхода Desktop или счётчик ошибок обработки VST3, а также последнее предупреждение или ошибка.

Нажмите на ноту для перехода или протяните мышью по тактам для повтора. Стрелка у петли открывает точные границы и сохранение закладки. **Тренер** повышает скорость через заданное число повторов или поочерёдно включает и заглушает выбранную дорожку. В **Практике** гриф показывает текущую позицию и следующую пунктиром. Видны минимум 24 лада. Если в партии есть ноты выше, гриф сразу расширяется до самого высокого лада и при игре остаётся неподвижным. Микшер управляет громкостью, соло и заглушением отдельных дорожек. В настройках вида можно выбрать нотную запись и вторую партию.

**Пробел** запускает воспроизведение или ставит его на паузу. **L** управляет петлёй, **C** отсчётом, **N** метрономом, **R** открывает действия с тактом. В меню правой кнопки мыши есть разбор гармонии. Предложенные аккорды можно перенести в прогрессии с заменой текущего эскиза. Для отмены используйте **Ctrl+Z**.

Нажмите на строй под названием композиции для транспонирования, перехода в тюнер или подключения MP3/WAV. Совместите начало записи с партией с помощью сдвига в миллисекундах. В VST3 на время отсчёта оставьте обработку дорожки включённой. Если темп исполнения расходится с табулатурой, автоматического выравнивания нет.

## 3. VST3-плагин

1. Скачайте `Guitar-Toolkit_VST3_v.2.2.0.zip`.
2. Закройте DAW.
3. Создайте папку по указанному ниже пути и распакуйте в неё весь архив. Сохраните расположение DLL и папок `models` и `runtimes`.

```text
C:\Program Files\Common Files\VST3\GuitarToolkit\
```

Не копируйте только `GuitarToolkit.PluginBridge.vst3`. Плагину нужны DLL-зависимости и папка `runtimes`.

4. Откройте DAW.
5. Пересканируйте VST3-плагины.
6. Добавьте Guitar-Toolkit на дорожку.
7. Откройте окно плагина.
8. Назначьте входное устройство или вход дорожки, если этого требует DAW.
9. Проверьте вход тюнера, звук метронома, воспроизведение аккордов/гамм и вкладку Tabs.

## 4. Если что-то не работает

<a id="storage-ru"></a>

### Эскизы и фрагменты после 2.0

Перед сменой версии закройте программу и все DAW. При первом запуске новой сборки черновик, эскизы и фрагменты переедут из `%APPDATA%\GuitarToolkit\settings.json` в `library.json`. Исходный профиль останется в `settings.json.v2.bak`. Если один черновик изменили в двух окнах, второй вариант ищите в «Моих эскизах» под названием «Копия черновика».

Если файл пропал или повреждён, программа попробует восстановить его из соседнего файла `.bak`. Повреждённый оригинал сохранится с суффиксом `.damaged-…`. Если восстановление не удалось, закройте все экземпляры и скопируйте всю папку в безопасное место перед возвратом к исправной копии. Версия 2.0.0 не видит новую библиотеку. При возврате к ней отдельные правки могут попасть в архив `settings.json.v2-*.bak`. Автоматического объединения таких правок нет.

### Запуск программы и плагина

Если Guitar-Toolkit не запускается или VST3-плагин не загружается:

- убедитесь, что скачан последний релиз;
- убедитесь, что скопирована вся папка VST3;
- пересканируйте плагины в DAW;
- перезапустите DAW после установки;
- проверьте, что DAW поддерживает VST3;
- проверьте папку логов.

Логи находятся здесь:

```text
%AppData%\GuitarToolkit\logs
```

## 5. Где просить помощь

Вопросы по установке и настройке: GitHub Discussions -> Q&A.

Отчёты о поведении VST3 в конкретной DAW: GitHub Discussions -> DAW Compatibility.

Воспроизводимые баги: GitHub Issues -> Bug report.

Если вопрос связан с VST3, укажите:

- версию Guitar-Toolkit;
- название и версию DAW;
- версию Windows;
- аудиоинтерфейс или входное устройство;
- проверенные шаги;
- логи или скриншоты, если есть.

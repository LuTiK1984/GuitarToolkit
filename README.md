<a id="guitartoolkit"></a>
<a id="guitartoolkit-ru"></a>

![Guitar-Toolkit · Windows x64 · Desktop + VST3](docs/images/v2/cover.svg)

<p align="center">
  <strong><a href="https://github.com/SaLiePi/Guitar-Toolkit/releases/download/v2.2.0/Guitar-Toolkit-Setup-2.2.0-x64.exe">Скачать 2.2.0 для Windows x64</a></strong>　·　
  <a href="https://github.com/SaLiePi/Guitar-Toolkit/releases/tag/v2.2.0">Что нового</a>　·　
  <a href="docs/user/QUICK_START.md#ru">Быстрый старт</a>　·　
  <a href="#english">English</a>
</p>

**Guitar-Toolkit** помогает разучить сложный пассаж и сочинить свой. Откройте партию Guitar Pro или MusicXML, зациклите пару тактов и следите за нотами на грифе. Если понравилась гармония, перенесите её из разбора табов в «Прогрессии» и подберите свою мелодию.

Программа работает отдельно и как VST3 в DAW. Интерфейс на русском языке. Обе модели ONNX работают на вашем компьютере без подключения к сети.

**В 2.1 появился «Джем».** Выберите тональность, жанр и темп. Аккомпанемент сыграет гармонию, а на грифе будет видно, к какой ноте можно прийти со сменой аккорда.

**В 2.2.0** можно набрать `| Am | Dm:3 E7:1 | % | Am/C |` или собрать те же такты на круге квинт. «Справочник» подскажет обозначения, а перед применением можно послушать результат.

Для первой пробы откройте «После заката» и выберите восьмой такт. На E7 сыграйте соль-диез и дождитесь Am7, чтобы сдвинуть палец на один лад вверх, к ля. Нажмите **H**, чтобы посмотреть другие варианты перехода.

<details>
<summary><strong>Установка и обновление</strong> · Windows 10 и 11, x64</summary>

Закройте Guitar-Toolkit и DAW. [Скачайте установщик](https://github.com/SaLiePi/Guitar-Toolkit/releases/download/v2.2.0/Guitar-Toolkit-Setup-2.2.0-x64.exe) и выберите **Только программа**, **Только плагин VST3** или **Программа и плагин VST3**. Если используете оба компонента, обновите их вместе. После установки обновите список плагинов в DAW.

Установщик включает .NET 10 Desktop Runtime x64 и работает без интернета. При первом запуске после 2.0.0 программа сохранит резервную копию профиля и перенесёт эскизы и фрагменты в отдельную библиотеку. [Где хранятся данные](docs/user/QUICK_START.md#storage-ru)

</details>

<details>
<summary><strong>Скачать ZIP</strong> · Desktop, VST3 и ML Trainer</summary>

Для ручной установки понадобится [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).

| Пакет | Как запустить |
| --- | --- |
| [Desktop](https://github.com/SaLiePi/Guitar-Toolkit/releases/download/v2.2.0/Guitar-Toolkit_DESKTOP_v.2.2.0.zip) | Распакуйте архив в отдельную папку и запустите `Guitar-Toolkit.exe`. |
| [VST3](https://github.com/SaLiePi/Guitar-Toolkit/releases/download/v2.2.0/Guitar-Toolkit_VST3_v.2.2.0.zip) | Распакуйте весь архив в `C:\Program Files\Common Files\VST3\GuitarToolkit\` и обновите список плагинов. |
| [ML Trainer](https://github.com/SaLiePi/Guitar-Toolkit/releases/download/v2.2.0/Guitar-Toolkit_ML_TRAINER_v.2.2.0.zip) | Для обучения своих моделей понадобится Python. Готовые модели уже входят в Desktop и VST3. |

[Контрольные суммы SHA-256](https://github.com/SaLiePi/Guitar-Toolkit/releases/download/v2.2.0/SHA256SUMS.txt)

</details>

## Играйте под свою гармонию

![Восьмой такт «После заката». Перед Am7 подсвечены F и G♯ фригийского доминантового лада от E.](docs/images/v2/jam.png)

Выберите «Удиви меня» или перенесите свои аккорды из «Прогрессий». Если хочется поиграть под знакомую песню, откройте свою запись или партитуру в меню «Виртуальная группа». [Как настроить джем](docs/user/QUICK_START.md#джем)

## Разучите два такта

Откройте **Табы → Библиотека → Открыть пример · После полуночи**. Выделите мышью второй и третий такты. В режиме **Практика** цветная точка показывает текущую ноту, а пунктирный кружок подсказывает, куда двигаться дальше.

![Второй и третий такты в петле A–B. На грифе звучит до, следующая нота — ми.](docs/images/v2/practice.png)

В **Тренере** задайте старт 70 %, цель 100 % и шаг 5 %. После каждых двух повторов темп будет расти. Когда пальцы запомнят переход, выберите **Сыграй сам** и поставьте **Повторов до смены → 1**. На одном повторе вы услышите соло, на следующем останется аккомпанемент.

Сохраните фрагмент с текущим темпом, чтобы вернуться к нему на следующем занятии. [Ограничения импорта](docs/user/KNOWN_TAB_IMPORT_ISSUES.md#ru)

## От настройки до собственной мелодии

| Тюнер | Метроном |
| :--- | :--- |
| [![Тюнер показывает открытую струну ля в пределах допуска](docs/images/v2/tuner.png)](docs/images/v2/tuner.png) | [![Размер 11/8 с секстолями и акцентами](docs/images/v2/metronome.png)](docs/images/v2/metronome.png) |
| Выберите строй или передайте его из табов. В центре шкалы видна зона точной настройки. | Расставьте акценты, разделите долю на секстоли или оставьте несколько тактов тишины, чтобы проверить себя. |

| Круг квинт | Прогрессии |
| :--- | :--- |
| [![Ступени и аккорды ля минора](docs/images/v2/circle.png)](docs/images/v2/circle.png) | [![Движение голосов в Am, F, C и G](docs/images/v2/voices.png)](docs/images/v2/voices.png) |
| Подберите тональность по аккордам. В ля миноре Dm стоит на IV ступени, Em — на V. | В Am и F две общие ноты, ля и до. В режиме «Голоса» видно, как ми переходит в фа. В «Аппликатурах» можно сравнить позиции пальцев. |

В **Аккордах** найдите удобную аппликатуру и откройте подходящую гамму. Для тренировки слуха в **Интервалах** скройте ноты до ответа и отдельно повторите ошибки.

У **Аккордов**, **Прогрессий**, **Идей** и **Мелодий** свои черновики. Чтобы попробовать мелодию и сохранить исходную прогрессию, выберите **Ввод аккордов → Копию в… → Копировать в «Мелодии»**. [Как вводить аккорды](docs/user/QUICK_START.md#chord-input-ru)

[Настройка FL Studio](docs/user/FL_STUDIO.md) · [REAPER](docs/user/REAPER.md) · [Совместимость с DAW](docs/user/SUPPORTED_DAWS.md) · [Документация](docs/README.md#ru)

<a id="english"></a>

## English

**Guitar-Toolkit** is a Windows app and VST3 plugin for guitar practice and songwriting. Both use the same Russian-language interface. The [English guide](docs/user/QUICK_START.md) follows the labels on screen.

**New in 2.1 · Jam.** Open «Джем», choose a backing band and mute the part you want to play. Select a bar and press **H** to explore scales, characteristic notes and ways to land on the next chord.

**2.2.0** brings the same chord editor to six tools. Type a progression or build it on the circle of fifths, check each bar and listen before applying. Each writing page keeps its own draft.

[Download the Windows installer](https://github.com/SaLiePi/Guitar-Toolkit/releases/download/v2.2.0/Guitar-Toolkit-Setup-2.2.0-x64.exe) · [Latest stable release](https://github.com/SaLiePi/Guitar-Toolkit/releases/latest) · [Known import issues](docs/user/KNOWN_TAB_IMPORT_ISSUES.md)

On Windows 10 or 11 x64, choose Desktop, VST3 or both in the offline installer. Close your DAW before installing VST3 and rescan afterwards. Setup includes .NET 10 Desktop Runtime x64. Keep both components selected to update both. [Upgrading from 2.0.0](docs/user/QUICK_START.md#storage)

For manual ZIP installation, install the [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Extract the **Desktop** ZIP and run `Guitar-Toolkit.exe`. For **VST3**, extract the entire plugin ZIP into `C:\Program Files\Common Files\VST3\GuitarToolkit\` and rescan your plugins. **ML Trainer** is optional. Both builds include the two local ONNX models.

Try **Табы → Библиотека → Открыть пример**. Drag across two bars, open **Практика** to see the next note on the fretboard, then use **Тренер → Сыграй сам** to trade solos with the player. You can also load Guitar Pro or MusicXML scores, tune to a track, explore chords and scales, train your ear, or sketch a melody over a progression.

<details>
<summary><strong>Сборка из исходников · Build from source</strong></summary>

Windows x64 · .NET 10 SDK · Visual Studio 2026

```powershell
dotnet restore GuitarToolkit.sln
dotnet build GuitarToolkit.sln -c Debug -p:Platform=x64 --no-restore
dotnet test GuitarToolkit.sln -c Debug -p:Platform=x64 --no-build
```

[CI](https://github.com/SaLiePi/Guitar-Toolkit/actions/workflows/ci.yml) · [Contributing](.github/CONTRIBUTING.md) · [Release process](docs/releases/RELEASE_PROCESS.md) · [Model training](tools/ml/GuitarToolkit.MLTrainer/README.md)

</details>

## Обратная связь · Feedback

[Помощь](docs/SUPPORT.md#ru) · [Вопросы и идеи / Discussions](https://github.com/SaLiePi/Guitar-Toolkit/discussions) · [Сообщить об ошибке / Issues](https://github.com/SaLiePi/Guitar-Toolkit/issues/new/choose) · [Security](docs/SECURITY.md) · [Changelog](CHANGELOG.md)

[MIT License](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md)

VST is a trademark of Steinberg Media Technologies GmbH.

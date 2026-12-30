<a id="guitartoolkit"></a>
<a id="guitartoolkit-ru"></a>

![GuitarToolkit — Windows x64, Desktop + VST3](docs/images/v2/cover.svg)

<p align="center">
  <strong><a href="https://github.com/LuTiK1984/GuitarToolkit/releases/download/v2.0.0/GuitarToolkit-Setup-2.0.0-x64.exe">Скачать 2.0</a></strong>　·　
  <a href="https://github.com/LuTiK1984/GuitarToolkit/releases/latest">Все файлы релиза</a>　·　
  <a href="docs/user/QUICK_START.md#ru">Быстрый старт</a>　·　
  <a href="#english">English</a>
</p>

**GuitarToolkit** помогает разучивать музыку на гитаре и сочинять свою. Можно замедлить соло, посмотреть на грифе, куда поставить пальцы, а затем сыграть партию под аккомпанемент. Программа работает отдельно или как VST3-плагин в DAW. В обоих случаях интерфейс один и тот же, на русском языке.

## С чего начать

[**Скачать установщик GuitarToolkit 2.0 для Windows 10/11 x64**](https://github.com/LuTiK1984/GuitarToolkit/releases/download/v2.0.0/GuitarToolkit-Setup-2.0.0-x64.exe)

Для занятий без DAW выберите **Только программа**. Если хотите использовать GuitarToolkit как плагин, закройте DAW и выберите **Программа и плагин VST3** или **Только плагин VST3**. Мастер установит нужные компоненты и при необходимости .NET 8 Desktop Runtime x64. После установки обновите список плагинов в DAW.

<details>
<summary>Отдельные архивы и ML Trainer</summary>

Для ручной установки понадобится [.NET 8 Desktop Runtime x64](https://dotnet.microsoft.com/en-us/download/dotnet/8.0).

| Скачать 2.0 | Как запустить |
| --- | --- |
| [Desktop · ZIP](https://github.com/LuTiK1984/GuitarToolkit/releases/download/v2.0.0/GuitarToolkit_DESKTOP_v.2.0.0.zip) | Распакуйте архив в отдельную папку и запустите `GuitarToolkit.Desktop.exe`. |
| [VST3 · ZIP](https://github.com/LuTiK1984/GuitarToolkit/releases/download/v2.0.0/GuitarToolkit_VST3_v.2.0.0.zip) | Закройте DAW. Распакуйте весь архив в `C:\Program Files\Common Files\VST3\GuitarToolkit\` и обновите список плагинов. |
| [ML Trainer · ZIP](https://github.com/LuTiK1984/GuitarToolkit/releases/download/v2.0.0/GuitarToolkit_ML_TRAINER_v.2.0.0.zip) | Для обучения своих моделей понадобится Python. Готовые модели уже входят в Desktop и VST3. |

</details>

## Разучите два такта

Откройте **Табы → Библиотека → Открыть пример · После полуночи**. Выделите мышью второй и третий такты. В режиме **Практика** цветная точка показывает текущую ноту, а пунктирный кружок подсказывает, куда двигаться дальше.

![Второй и третий такты в петле A–B. На грифе звучит до, следующая нота — ми.](docs/images/v2/practice.png)

В **Тренере** задайте старт 70 %, цель 100 % и шаг 5 %. После каждых двух повторов темп будет расти. Когда пальцы запомнят переход, выберите **Сыграй сам** и поставьте **Повторов до смены → 1**. На одном повторе вы услышите соло, на следующем останется аккомпанемент.

Можно открыть свои табулатуры Guitar Pro или MusicXML, сохранить фрагмент вместе с темпом и вернуться к нему позже. [Ограничения импорта](docs/user/KNOWN_TAB_IMPORT_ISSUES.md#ru)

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

**Прогрессии**, **Идеи** и **Мелодии** работают с одним наброском. Закрепите удачный такт, замените соседний аккорд в «Созвездии» и подберите мелодию поверх тех же аккордов. Обе модели ONNX работают локально.

[Настройка FL Studio](docs/user/FL_STUDIO.md) · [REAPER](docs/user/REAPER.md) · [Совместимость с DAW](docs/user/SUPPORTED_DAWS.md) · [Документация](docs/README.md#ru)

<a id="english"></a>

## English

**GuitarToolkit** is a Windows app and VST3 plugin for guitar practice and songwriting. Both use the same Russian-language interface. The [English guide](docs/user/QUICK_START.md) follows the labels on screen.

[Download the Windows installer](https://github.com/LuTiK1984/GuitarToolkit/releases/download/v2.0.0/GuitarToolkit-Setup-2.0.0-x64.exe) · [Latest stable release](https://github.com/LuTiK1984/GuitarToolkit/releases/latest) · [Known import issues](docs/user/KNOWN_TAB_IMPORT_ISSUES.md)

On Windows 10 or 11 x64, choose Desktop, VST3 or both in the offline installer. Close your DAW before installing VST3 and rescan afterwards. Setup includes the runtime.

For manual ZIP installation, install the [.NET 8 Desktop Runtime x64](https://dotnet.microsoft.com/en-us/download/dotnet/8.0). Extract the **Desktop** ZIP and run `GuitarToolkit.Desktop.exe`. For **VST3**, extract the entire plugin ZIP into `C:\Program Files\Common Files\VST3\GuitarToolkit\` and rescan your plugins. **ML Trainer** is optional. Both builds include the two local ONNX models.

Try **Табы → Библиотека → Открыть пример**. Drag across two bars, open **Практика** to see the next note on the fretboard, then use **Тренер → Сыграй сам** to trade solos with the player. You can also load Guitar Pro or MusicXML scores, tune to a track, explore chords and scales, train your ear, or sketch a melody over a progression.

<details>
<summary><strong>Сборка из исходников · Build from source</strong></summary>

Windows x64 · .NET 8 SDK · Visual Studio 2022

```powershell
dotnet restore GuitarToolkit.sln
dotnet build GuitarToolkit.sln -c Debug -p:Platform=x64 --no-restore
dotnet test GuitarToolkit.sln -c Debug -p:Platform=x64 --no-build
```

[CI](https://github.com/LuTiK1984/GuitarToolkit/actions/workflows/ci.yml) · [Contributing](CONTRIBUTING.md) · [Release process](docs/releases/RELEASE_PROCESS.md) · [Model training](tools/ml/GuitarToolkit.MLTrainer/README.md)

</details>

## Обратная связь · Feedback

[Вопросы и идеи / Discussions](https://github.com/LuTiK1984/GuitarToolkit/discussions) · [Сообщить об ошибке / Issues](https://github.com/LuTiK1984/GuitarToolkit/issues/new/choose) · [Security](SECURITY.md) · [Changelog](CHANGELOG.md) · [Roadmap](docs/maintainer/ROADMAP.md)

[MIT License](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md)

VST is a trademark of Steinberg Media Technologies GmbH.

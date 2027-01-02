# Release Checklist

[Русская версия](#ru)

Use this checklist before publishing a Guitar-Toolkit release. For the full step-by-step flow, see [Release Process](RELEASE_PROCESS.md).

## 1. Version

- Set the version once in `Directory.Build.props` and verify About, VST3 and Setup.
- Update `CHANGELOG.md`.
- Update README release archive names if needed.
- Check `THIRD_PARTY_NOTICES.md` when dependencies change.
- Check community files if contributor workflow changed:
  - `.github/CONTRIBUTING.md`
  - `docs/SECURITY.md`
  - `.github/PULL_REQUEST_TEMPLATE.md`
- Check DAW docs if VST behavior changed:
  - `docs/user/FL_STUDIO.md`
  - `docs/user/REAPER.md`
  - `docs/user/SUPPORTED_DAWS.md`
- Check dependency update notes if dependencies changed:
  - `docs/maintainer/DEPENDENCY_POLICY.md`

## 2. Build

Run:

```powershell
dotnet restore GuitarToolkit.sln
dotnet build GuitarToolkit.sln --no-restore --configuration Debug
dotnet test GuitarToolkit.sln --no-restore --configuration Debug
powershell -ExecutionPolicy Bypass -File .\build-release.ps1 -Configuration Release -InnoCompiler 'C:\Tools\Inno\ISCC.exe'
```

Expected:

- Build has 0 errors and 0 warnings.
- All tests pass.
- Open the packaged documentation offline. The user guides, license and support links must resolve locally. Contributor links may open GitHub.
- Release ZIP files are created in `artifacts/release/`.
- `SHA256SUMS.txt` and per-asset `.sha256` files are created in `artifacts/release/`.
- If a certificate is available, release binaries are signed with `-CertificateThumbprint <thumbprint>`.

## 3. Manual Desktop Check

- Launch `Guitar-Toolkit.exe`.
- Verify independent drafts after reopening Desktop, copy a sketch to Melodies and undo there. Try a split bar, a rest, a slash chord and invalid input in the editor.
- Run `dotnet run --project tools/AudioProbe -p:Platform=x64 -- --jam`. In the DAW, check the new name, an existing project, the Jam mixer, a loop and silence after leaving Jam.
- Check solo pause/resume and the last-to-first resolution on repeat. In a disposable profile, import 2.1.0 presets, save a sketch with 2.0.1 and reopen the new build. Check simultaneous edits in two sessions.
- Confirm the application icon appears in the window and taskbar.
- Start without an output. Reconnect the default output and check playback. Disconnect the selected USB input and reconnect it at a different index. Verify that an unrelated microphone is never selected automatically.
- Check tuner input.
- Check metronome playback.
- Check chord/scale playback.
- Check the Tabs page: open a Guitar Pro file, switch tracks, play/pause/stop, solo/mute, resize maximize/restore, and verify auto-follow. Practice must keep 24 frets on a low part and the entire higher range on a track reaching fret 27. Test open strings, jumps and track changes.
- Check Tabs recent files, favorites, library folder loading, and library refresh.

## 4. Manual VST3 Check

- Use a clean x64 build. Verify the four files against `GuitarToolkit.Plugin/Bridge/` before signing. Confirm the host loads the packaged bridge and finds the runtime configuration next to it.

- Close the DAW.
- Deploy the plugin or copy release files to the VST3 folder.
- Open the DAW and rescan plugins.
- Add Guitar-Toolkit to an audio track.
- Assign or change the recording input after the plugin is loaded.
- Run the [audio probe](../maintainer/ROADMAP.md#audio-probe) and compare the results with the last build.
- On Windows with an audio output, run `dotnet $probe --tabs` after building the probe above. Expect zero seeks, rewinds, stops and renders during resize. Repeat in Practice with a loop, pause and check the cursor after reflow.
- While a score plays, cancel a large import, select another file and try a damaged file. Check the last selection, playback and recent files. Check **О проекте → Диагностика** after the failed import.
- In both FL Studio and REAPER, keep the same instance and switch 44.1 → 48 → 96 → 44.1 kHz. Verify a known tuner tone, 120 BPM clicks, a held note, chords and scales. Watch the host dropout counter.
- Repeat a one-bar loop with a two-bar count-in and backing audio at the score tempo. Test acceleration, pause, seek and a busy UI.
- Check Tabs page loading, playback, recent files, favorites, and library folder if the DAW can open the editor reliably.

For a stable release, also test the [offline installer](RELEASE_PROCESS.md#5-build-release-packages) with Desktop only, VST3 only, and both selected. Check an in-place reinstall, model files, shortcuts and uninstall. Verify the SHA-256 digest of the setup EXE and include it and its checksum with the release.

## 5. GitHub Release

- Create a draft release.
- Upload:
  - `Guitar-Toolkit_VST3_v.<version>.zip`
  - `Guitar-Toolkit_DESKTOP_v.<version>.zip`
  - `Guitar-Toolkit_ML_TRAINER_v.<version>.zip`
  - `SHA256SUMS.txt`
  - per-asset `.sha256` files
- Paste release notes from `CHANGELOG.md` or the template in `docs/releases/RELEASE_PROCESS.md`.
- Review asset names and description.
- Publish the release.

## 6. Post-release Repository Check

- Confirm GitHub Community Standards still pass.
- Confirm repository description and topics are up to date.
- Confirm the latest release assets download correctly.
- Open a fresh issue form preview if issue templates changed.
- Confirm Discussions routes still point users to Q&A, Ideas, and DAW Compatibility.

---

<a id="ru"></a>

# Чеклист релиза

[English version](#release-checklist)

Используйте этот чеклист перед публикацией релиза Guitar-Toolkit. Полный пошаговый процесс описан в [Release Process](RELEASE_PROCESS.md).

## 1. Версия

- Задать версию в `Directory.Build.props` и сверить «О проекте», VST3 и установщик.
- Обновить `CHANGELOG.md`.
- Обновить имена релизных архивов в README, если нужно.
- Проверить `THIRD_PARTY_NOTICES.md`, если менялись зависимости.
- Проверить community-файлы, если менялся workflow контрибьюторов.
- Проверить DAW-документацию, если менялось поведение VST:
  - `docs/user/FL_STUDIO.md`;
  - `docs/user/REAPER.md`;
  - `docs/user/SUPPORTED_DAWS.md`.
- Проверить заметки по зависимостям, если менялись dependencies:
  - `docs/maintainer/DEPENDENCY_POLICY.md`.

## 2. Сборка

Запустить:

```powershell
dotnet restore GuitarToolkit.sln
dotnet build GuitarToolkit.sln --no-restore --configuration Debug
dotnet test GuitarToolkit.sln --no-restore --configuration Debug
powershell -ExecutionPolicy Bypass -File .\build-release.ps1 -Configuration Release -InnoCompiler 'C:\Tools\Inno\ISCC.exe'
```

Ожидаемый результат:

- Build без ошибок и предупреждений.
- Все тесты проходят.
- Без сети открыть документацию в архиве. Руководства пользователя, лицензия и поддержка должны открываться локально. Ссылки для разработчиков могут вести на GitHub.
- Релизные ZIP-файлы созданы в `artifacts/release/`.

## 3. Ручная проверка Desktop

- Запустить `Guitar-Toolkit.exe`.
- Проверить отдельные черновики после перезапуска, копирование эскиза в «Мелодии» и отмену там. Ввести несколько аккордов в такте, паузу, аккорд с басом и ошибочное обозначение.
- Выполнить `dotnet run --project tools/AudioProbe -p:Platform=x64 -- --jam`. В DAW проверить новое имя, старый проект, микшер джема, петлю и тишину после ухода с вкладки.
- Проверить паузу на сольном круге и подсветку перехода с последнего такта на первый. На тестовом профиле перенести пресеты из 2.1.0, сохранить эскиз из 2.0.1 и заново открыть новую версию. Проверить правку пресета в двух окнах.
- Проверить иконку приложения в окне и на taskbar.
- Запустить без выхода. Вернуть системный выход и проверить звук. Отключить выбранный USB-вход, вернуть его с другим индексом. Проверить, что чужой микрофон не включился.
- Проверить вход тюнера.
- Проверить воспроизведение метронома.
- Проверить воспроизведение аккордов/гамм.
- Проверить Tabs: открыть Guitar Pro файл, переключить дорожки, play/pause/stop, solo/mute, resize maximize/restore и auto-follow.

## 4. Ручная проверка VST3

- Собрать x64 без старых выходных файлов. До подписи сверить четыре файла с `GuitarToolkit.Plugin/Bridge/`. Убедиться, что DAW загружает мост из проверяемого пакета и находит конфигурацию среды рядом с ним.

- Закрыть DAW.
- Задеплоить плагин или скопировать релизные файлы в VST3-каталог.
- Открыть DAW и пересканировать плагины.
- Добавить Guitar-Toolkit на audio track.
- Назначить или изменить вход записи после загрузки плагина.
- Сравнить результаты [аудиотеста](../maintainer/ROADMAP.md#audio-probe) с предыдущей сборкой.
- На Windows с аудиовыходом после сборки стенда выполнить `dotnet $probe --tabs`. При изменении размера окна ожидаем нули в seeks, rewinds, stops и renders. Повторить в «Практике» с петлёй. На паузе проверить курсор после переразметки.
- Во время игры отменить загрузку большой партии, выбрать другой файл и попробовать открыть повреждённый. Проверить последний выбор, воспроизведение, недавние файлы и **О проекте → Диагностика**.
- В FL Studio и REAPER на одном экземпляре сменить частоту 44,1 → 48 → 96 → 44,1 кГц. Проверить тюнер на известном сигнале, 120 BPM, длинную ноту, аккорды и гаммы. Сверить пропуски в самой DAW.
- Повторить один такт с двухтактовым вступлением и минусовкой в темпе партитуры. Проверить ускорение, паузу, переход к такту и нагрузку на интерфейс.
- Проверить Tabs: загрузку, playback, recent files, favorites и library folder, если DAW стабильно открывает editor.

Для стабильного выпуска проверьте автономный установщик с каждым компонентом отдельно и с обоими вместе. Проверьте повторную установку, файлы моделей, ярлыки и удаление. Опубликуйте EXE и его контрольную сумму.

## 5. GitHub Release

- Создать draft release.
- Загрузить:
  - `Guitar-Toolkit_VST3_v.<version>.zip`;
  - `Guitar-Toolkit_DESKTOP_v.<version>.zip`.
- Вставить release notes из `CHANGELOG.md` или шаблон из `docs/releases/RELEASE_PROCESS.md`.
- Проверить имена assets и описание.
- Опубликовать release.

## 6. Проверка репозитория после релиза

- Убедиться, что GitHub Community Standards всё ещё проходят.
- Проверить описание репозитория и topics.
- Проверить, что assets последнего релиза скачиваются.
- Открыть preview issue forms, если менялись issue templates.
- Убедиться, что Discussions routes всё ещё ведут пользователей в Q&A, Ideas и DAW Compatibility.

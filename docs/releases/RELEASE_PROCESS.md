# Release Process

[Русская версия](#ru)

This document describes the preferred release flow for Guitar-Toolkit. Use it together with [Release Checklist](RELEASE_CHECKLIST.md).

Guitar-Toolkit ships as both a standalone Windows desktop app and a VST3 plugin, so every release should verify build output, documentation, and basic audio/DAW behavior.

## Release goals

A good release should be:

- reproducible;
- clearly versioned;
- tested in CI;
- manually smoke-tested where CI cannot help;
- documented in `CHANGELOG.md`;
- published with clear GitHub Release notes and assets.

## 1. Prepare the release branch

Recommended branch name:

```text
release/v<version>
```

## 2. Update version references

Check and update:

- Set the numeric major.minor.patch version once in `Directory.Build.props`. The SDK, plugin, About page, ZIPs and Setup use that value.
- README download asset names if they mention a specific version;
- `CHANGELOG.md`.

## 3. Update changelog

Move relevant items from `Unreleased` into a version section:

```md
## [1.6.0] - YYYY-MM-DD
```

Suggested sections:

- Added;
- Changed;
- Fixed;
- Known issues;
- Verified.

## 4. Build and test

Run:

```powershell
dotnet restore GuitarToolkit.sln
dotnet build GuitarToolkit.sln --configuration Debug
dotnet test GuitarToolkit.sln --configuration Debug
```

## 5. Build release packages

The plugin project copies the runtime configuration from `GuitarToolkit.Plugin/Bridge/`. The release script compares the built bridge, host DLL, WPF adapter and runtime configuration with this directory before signing. Keep the four files together at the top of the VST3 package. After a bridge update, check the loaded path and switch track inputs in the host.

Run in Windows PowerShell with Inno Setup 6.7.3. The script downloads the [Microsoft .NET Desktop Runtime 10.0.16 x64 installer](https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/10.0.16/windowsdesktop-runtime-10.0.16-win-x64.exe) and checks its SHA-512 and Microsoft signature. Use `-DesktopRuntime <path>` to supply the pinned EXE locally.

```powershell
.\build-release.ps1 -Configuration Release -InnoCompiler 'C:\Tools\Inno\ISCC.exe'
```

The build uses a fresh directory, runs tests, verifies each ZIP entry and checks an isolated installer with all component selections. A deselected component stays installed at its existing version. Reinstall, downgrade refusal and uninstall are tested without modifying Program Files. Verify the bundled runtime on a clean Windows machine offline before publishing.

The verified set replaces `artifacts/release` and `artifacts/package`. Without a compiler, ZIPs go to `artifacts/zip-only/release`. The `-Version ci` check writes to `artifacts/check/release` and never changes the product version. Other explicit versions must match the props file. CI builds the full set on master pushes and manual dispatch, without publishing a GitHub Release.

The completed build contains the following files.

```text
Guitar-Toolkit-Setup-<version>-x64.exe
Guitar-Toolkit_DESKTOP_v.<version>.zip
Guitar-Toolkit_VST3_v.<version>.zip
Guitar-Toolkit_ML_TRAINER_v.<version>.zip
SHA256SUMS.txt
```

If a Windows code-signing certificate is available, pass its thumbprint so release binaries are Authenticode-signed before packaging:

```powershell
powershell -ExecutionPolicy Bypass -File .\build-release.ps1 -Configuration Release -InnoCompiler 'C:\Tools\Inno\ISCC.exe' -CertificateThumbprint <thumbprint>
```

The script also writes per-asset `.sha256` files. Upload Setup, all three ZIPs and their checksums to GitHub Releases.

## 6. Manual Desktop smoke test

For isolated profile migration checks, set `GUITARTOOLKIT_PROFILE_DIR` to an absolute temporary directory for the test process and launch Desktop and the test DAW from that process. Use a disposable 2.0 settings fixture. A regular launch uses the existing roaming profile.

Check:

- app launches;
- About/version is correct;
- Tuner opens and input selection works;
- tuner receives input;
- metronome starts and stops;
- chord or scale playback works;
- Tabs page opens;
- logs folder is accessible if relevant.

## 7. Manual VST3 smoke test

Check in at least one DAW when possible:

- DAW rescans VST3 plugins;
- Guitar-Toolkit appears in plugin list;
- plugin loads on a track;
- editor opens;
- tuner input works;
- metronome/chord/scale playback works;
- Tabs page opens if supported;
- logs do not show new startup errors.

## 8. Create GitHub Release

Create a tag:

```text
v<version>
```

Upload:

- `Guitar-Toolkit_DESKTOP_v.<version>.zip`;
- `Guitar-Toolkit_VST3_v.<version>.zip`.
- `Guitar-Toolkit_ML_TRAINER_v.<version>.zip`;
- `SHA256SUMS.txt`;
- per-asset `.sha256` files.

Release description should include summary, highlights, installation notes, known issues, verification status, and links to Quick Start and Discussions.

## 9. Post-release checks

After publishing:

- download both ZIP files from GitHub Release;
- confirm archive names are correct;
- confirm README links point to the current repository;
- check CI on `master`;
- open or update follow-up issues for known problems.

---

<a id="ru"></a>

# Процесс релиза

[English version](#release-process)

Этот документ описывает рекомендуемый процесс релиза Guitar-Toolkit. Используйте его вместе с [Release Checklist](RELEASE_CHECKLIST.md).

Guitar-Toolkit поставляется как standalone Windows desktop app и VST3 plugin, поэтому каждый релиз должен проверять сборку, документацию и базовое audio/DAW-поведение.

## Цели релиза

Хороший релиз должен быть воспроизводимым, с понятной версией, проверенным через CI, вручную проверенным там, где CI не помогает, описанным в `CHANGELOG.md` и опубликованным с понятными GitHub Release notes/assets.

## Шаги

1. Создать ветку `release/v<version>`.
2. Задать версию один раз в `Directory.Build.props` в формате X.Y.Z и обновить `CHANGELOG.md`.
3. Собрать и протестировать:

```powershell
dotnet restore GuitarToolkit.sln
dotnet build GuitarToolkit.sln --configuration Debug
dotnet test GuitarToolkit.sln --configuration Debug
```

4. Собрать пакеты. Проект плагина берёт конфигурацию среды из `GuitarToolkit.Plugin/Bridge/`. До подписи скрипт сверяет с этой папкой мост, две DLL и конфигурацию. Все четыре файла должны лежать рядом в корне пакета VST3. После обновления моста проверить в DAW путь к загруженному плагину и смену входа.

```powershell
powershell -ExecutionPolicy Bypass -File .\build-release.ps1 -Configuration Release -InnoCompiler 'C:\Tools\Inno\ISCC.exe'
```

Скрипт проверяет SHA-512 и подпись Microsoft у среды .NET 10.0.16 x64. Для локального файла добавьте `-DesktopRuntime <путь>`. После тестов и сверки ZIP готовый комплект заменяет `artifacts/release`. Без компилятора ZIP попадут в `artifacts/zip-only/release`. Проверка `-Version ci` использует `artifacts/check/release`.

5. Проверить Desktop вручную. На чистой Windows без сети проверить установку среды и обновление с 2.0. Компонент без галочки останется в прежней версии.
6. Проверить VST3 в DAW вручную, если возможно.
7. Создать GitHub Release с тегом `v<version>`.
8. Загрузить Setup, три ZIP и контрольные суммы.
9. После релиза скачать оба архива и проверить ссылки.

# Disk Activity Monitor Installer

Compiled installers are **not** committed to this repository. They are published as
assets on the GitHub Releases page:

- **Latest release:** https://github.com/andrewtheart/DiskActivityMonitor/releases/latest
- **All releases:** https://github.com/andrewtheart/DiskActivityMonitor/releases

## What each release contains

Self-contained installers (no .NET runtime required on the target machine):

| Asset | Description |
| --- | --- |
| `DiskActivityMonitor-Setup-<version>-x64.exe` | 64-bit installer |
| `DiskActivityMonitor-Setup-<version>-x86.exe` | 32-bit installer |

The installer registers the collector as a Windows service (LocalSystem, auto-start) and
installs the tray dashboard per user.
It pins service code to the expected Program Files directory and applies protected ownership
and ACLs through no-follow directory handles that reject reparse points.

When existing machine settings or current-account preferences are found, setup asks whether to
reuse them. Retained values are combined with defaults for settings introduced by the new
version. Choosing fresh settings removes machine `config.json` and the current account's
`user-settings.json` and DPAPI-protected `ai-secrets.json`; monitoring history remains. The
packaged uninstaller offers the same settings choice.

## Languages

Setup and the uninstaller are prepared for 10 languages. With `ShowLanguageDialog=auto` and the
default `LanguageDetectionMethod` (`uilanguage`), setup uses the language that matches the Windows
display language and shows the language dialog only when none matches (English, listed first, is
preselected there). The uninstaller uses the language that was chosen during installation.

Each `[Languages]` entry in `DiskActivityMonitor.iss` combines two message files: Inno Setup's
wizard texts, then this app's own texts.

| Language | `[Languages]` Name | Wizard messages | App messages (`Languages\`) |
| --- | --- | --- | --- |
| English | `english` | `compiler:Default.isl` | `DiskActivityMonitor.en.isl` |
| Chinese (Simplified) | `chinesesimplified` | `Languages\ChineseSimplified.isl` * | `DiskActivityMonitor.zh-Hans.isl` |
| Hindi | `hindi` | `Languages\Hindi.isl` * | `DiskActivityMonitor.hi.isl` |
| Spanish | `spanish` | `compiler:Languages\Spanish.isl` | `DiskActivityMonitor.es.isl` |
| Arabic (right-to-left) | `arabic` | `compiler:Languages\Arabic.isl` | `DiskActivityMonitor.ar.isl` |
| French | `french` | `compiler:Languages\French.isl` | `DiskActivityMonitor.fr.isl` |
| Bengali | `bengali` | `Languages\Bengali.isl` * | `DiskActivityMonitor.bn.isl` |
| Portuguese (Brazil) | `portuguese` | `compiler:Languages\BrazilianPortuguese.isl` | `DiskActivityMonitor.pt.isl` |
| Russian | `russian` | `compiler:Languages\Russian.isl` | `DiskActivityMonitor.ru.isl` |
| Indonesian | `indonesian` | `Languages\Indonesian.isl` * | `DiskActivityMonitor.id.isl` |

\* Inno Setup does not ship these languages. Each file is our own translation of Inno Setup 6.5's
`Default.isl` (every `[Messages]` and `[CustomMessages]` entry) with its own `[LangOptions]`
(`LanguageName`, `LanguageID`, `LanguageCodePage`). `ChineseSimplified.isl` also names its fonts:
Segoe UI has no Chinese characters, and on a Windows that is not Chinese they would come from its
Japanese and Traditional Chinese fonts. When upgrading Inno Setup, compare the files with the new
`Default.isl` and translate any messages it added.

**App messages.** Every user-visible text of the script (tasks, shortcut names, status lines,
prompts, buttons, errors and the service description) is a key in the `[CustomMessages]` section
of `Languages\DiskActivityMonitor.<code>.isl`. Sections reference it as `{cm:Key}` and `[Code]` as
`CustomMessage('Key')` or `FmtMessage(CustomMessage('Key'), [...])`. Shortcuts such as
"Uninstall Disk Activity Monitor" reuse Inno's built-in, already translated `UninstallProgram`
message, and the Cancel button uses `SetupMessage(msgButtonCancel)`.
`DiskActivityMonitor.en.isl` is the source of truth: a comment above each key says where the text
appears and what `%1`, `%2` contain. The other nine files are its translations.

**Adding or changing text.** Add the key with a translator comment to `DiskActivityMonitor.en.isl`
and the same key, translated, to every other `DiskActivityMonitor.<code>.isl` (the tests fail until every file has it).
`InstallerScriptTests` checks that every key the script uses is defined, that every language file
has exactly the English keys with the same `%1`..`%9` placeholders, and that every referenced
language file exists and is saved as UTF-8 with a BOM.

**Translating.** Replace only the text after `=`; keep key names, every `%1`..`%9`, `%n` line
breaks, a single `&` in button captions, and the product name. Save as UTF-8 **with BOM** (Inno
Setup garbles non-ASCII text without it). Dates in the
existing-database prompt keep their fixed `yyyy-mm-dd h:mm AM/PM` format and sizes keep `.` and
`KB`/`MB`/`GB`; paths and the `sc create` command stay literal.

## Building locally

Run from the repository root:

```powershell
.\scripts\build-all-installers.ps1 -Version 1.5.0                  # x64 + x86 with a summary
.\scripts\build-all-installers.ps1 -Variant x64 -Version 1.5.0     # selected architecture
.\scripts\build-all-installers.ps1 -Version 1.5.0 -WhatIf          # print the plan only
.\scripts\build-all-installers.ps1 -Version 1.5.0 -Commit          # build, stage, and commit
.\scripts\build-all-installers.ps1 -Push                           # increment patch, build, commit, push, prompt
.\scripts\build-all-installers.ps1 -Push -ReleaseMode Draft        # increment patch, unattended override
.\scripts\build-all-installers.ps1 -Version 2.0.0 -Push            # explicitly override the next version

# Lower-level installer builder:
.\installer\build-installer.ps1 -Version 1.2.0             # x64 only (default)
.\installer\build-installer.ps1 -All -Version 1.2.0        # both architectures
.\installer\build-installer.ps1 -All -Version 1.2.0 -Push  # build, commit + push, publish a GitHub release as latest
```

Every non-`WhatIf` canonical run builds the full solution first and runs the full test suite
second. A failure stops the workflow before commits, publishing, or installer compilation.

Build output lands in `installer/Output/`, which is git-ignored. Requires
[Inno Setup 6](https://jrsoftware.org/isinfo.php) and the .NET SDK; `-Push` also requires the
authenticated GitHub CLI (`gh`). After pushing, the root build-all script asks whether the release
should remain a **draft** for review or be **published officially** as the latest release. When
`-Version` is omitted, `-Push` increments the patch number of the newest stable local tag, origin
tag, or GitHub release, including drafts. `-Commit` and `-Push` preserve already-staged changes as
the first commit, then attempt focused whole-file commits by functional area. The script does not
split file hunks automatically and keeps possible renames or other ambiguous changes together.

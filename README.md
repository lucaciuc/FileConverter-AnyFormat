<p align="center"><img src="Resources/Icons/ApplicationIcon.svg" width="96" alt=""></p>

<h1 align="center">File Converter – Any Format</h1>

<p align="center"><b>Right-click any file in Windows Explorer and convert it to any format.</b><br>
An extended edition of <a href="https://github.com/Tichau/FileConverter">File Converter</a>, by <a href="https://github.com/lucaciuc">lucaciuc</a>.</p>

![The presets, in the light theme](Resources/Screenshots/presets-light.png)

[File Converter](https://github.com/Tichau/FileConverter) by Adrien Allard converts files from the Explorer menu, within categories: audio to audio, pictures to pictures. This edition removes that limit. An mp3 can become a Word document, a PDF can become an audiobook, a photo can become a 3D relief, and any file can become a `.dat`.

## Download

**[Download the latest version](https://github.com/lucaciuc/FileConverter-AnyFormat/releases/latest)**: save both files in the same folder, then open `FileConverter-AnyFormat-setup.exe`.

## What I added

| | Original 2.2 | Any Format 3.0 |
|---|---|---|
| Input formats | 62 | 552, and any unknown file |
| Output formats | 17 | 254, and any extension you type |
| Possible conversions | 453 | 139,972 |
| Conversion programs | FFmpeg, ImageMagick, Ghostscript, Microsoft Office | 19 bundled tools, Microsoft Office is optional |
| Interface | Classic Windows | Material Design, light and dark |

* **A conversion engine that finds its own way.** [Recipes](Application/FileConverter/ConversionEngine/Recipes.xml) describe what each program can do, and a shortest path search chains them: `mp3 → txt (Whisper) → docx (LibreOffice)`. Adding a conversion takes a few lines of XML.
* **Conversions across categories.** Speech is transcribed, documents are read aloud, scans go through text recognition, 3D models are drawn and measured, pictures become 3D reliefs, text becomes tables and subtitles.
* **It looks further when a file has no text.** A scanned PDF is recognized, and a photo converted to Word is put in the document.
* **A last resort for everything else.** When no program understands a file, its raw data becomes sound, pixels or text. The result is a valid file without much meaning, and the menu says so: "(raw data)".
* **A new interface.** Every window was redesigned with Material Design. The settings have a search over all the formats and show the steps of each conversion.
* **19 bundled tools**, downloaded from a [manifest](Middleware/Tools.xml) and checked against their SHA-256.
* **A build without Visual Studio.** One script and an extracted .NET SDK are enough.
* **A new setup program** that starts at once, updates without restarting Windows, and can install without administrator rights.
* **Fixes in the original code**: settings lost after reopening their window, GIF to MP4 with Nvidia acceleration, and more in the [change log](CHANGELOG.md).

## Screenshots

| Conversions | Settings |
|---|---|
| ![Conversions in progress](Resources/Screenshots/queue-dark.png) | ![Settings of a preset, in the dark theme](Resources/Screenshots/preset-dark.png) |

## Use it

1. Select one or several files in Explorer and right-click them. On Windows 11, choose **Show more options**.
2. Open **File Converter (any format)** and pick a format.
3. The converted file appears next to the original one.

To add a format to the menu, open **Configure presets...**, add a preset and search for the format.

It also works from the command line:

```
FileConverter.exe --output-format docx "C:\path\to\song.mp3"
FileConverter.exe --show-route mp3 docx
```

### Good to know

* It runs on 64-bit Windows (made and tested on Windows 11), with .NET Framework 4.8 and the [Visual C++ Redistributable (x64)](https://aka.ms/vs/17/release/vc_redist.x64.exe). It takes about 3.8 GB once installed.
* Everything runs on your computer: no file is uploaded.
* It can be installed next to the original File Converter, with its own settings and its own menu.
* A conversion that changes the nature of a file loses something. Speech recognition makes mistakes, and a picture of a sound is only a picture.
* The voice that reads text aloud only speaks English.

## Build it yourself

You need either Visual Studio 2022 or any .NET SDK folder. `Build.ps1` downloads the rest, [Inno Setup 6](https://jrsoftware.org/isinfo.php) included.

### Third-party programs

File Converter bundles third-party programs (FFmpeg, Ghostscript, LibreOffice, Pandoc...) listed in `Middleware/Tools.xml`. They are not stored in git: download them once before building.

```
powershell -ExecutionPolicy Bypass -File Middleware\Fetch-Tools.ps1
```

The script checks each download against the SHA-256 recorded in `Tools.xml`, unpacks it into `Middleware\Tools` without running any installer, and writes the list of licenses in `Middleware\Tools\THIRD-PARTY-NOTICES.md`. It downloads about 1.3 GB the first time; later runs only fetch what changed.

Clone the repository in a short path (for example `C:\dev\FileConverter`): some programs have folder trees deep enough to exceed the Windows path length limit.

To add or update a program, edit `Tools.xml` with an empty `Sha256` and run the script with `-Pin` to record it.

### Conversion routes

When File Converter has no dedicated job for a conversion, it chains the bundled programs. `Application/FileConverter/ConversionEngine/Recipes.xml` describes what each program can convert and its command line; the route finder looks for the cheapest chain between two formats. Adding a conversion only takes a new recipe in that file.

When no program understands the input file, its raw data is converted as a last resort: the bytes become sound (10 minutes at most), pixels (2048 x 2048 at most) or text (the file's own text if it contains some, otherwise the value of the first 256 KB). The result is a valid file, but it has no meaning; the Explorer menu marks these presets with "(raw data)". An output extension that is not a known format (`.dat` for example) makes a renamed copy of the file.

The settings are in `%LOCALAPPDATA%\FileConverter.AnyFormat`. The first time, they are copied from the ones of the original File Converter, which keeps its own.

```
FileConverter.exe --show-route mp3 docx
FileConverter.exe --output-format docx "C:\path\to\song.mp3"
```

### Building without Visual Studio

`Build.ps1` builds File Converter with any .NET SDK folder (an extracted SDK zip is enough, nothing to install):

```
powershell -ExecutionPolicy Bypass -File Build.ps1 -DotnetPath C:\path\to\dotnet\dotnet.exe
```

Add `-Configuration Release` for a release build and `-Installer` to also build the setup program. The script downloads the .NET Framework 4.8 reference assemblies from nuget.org and keeps NuGet packages and SDK caches in `%TEMP%\fc-tools\build-env`. `Build.Portable.targets` supplies what Visual Studio's MSBuild adds for these projects (NuGet references, XAML compilation, satellite assemblies); Visual Studio builds do not use it.

Each push on `main` that changes the application is built by [GitHub](.github/workflows/release.yml). The setup program is installed and tested there, then published as a new release. To start a new series (3.1 for example), change the version in `Application/FileConverter/Properties/AssemblyInfo.cs`.

The setup program is a product of its own, "File Converter (any format)": it can be installed next to the original File Converter, and replaces the former MSI. It is made of two files that must stay together: `FileConverter-AnyFormat-setup.exe`, and a `.bin` file with the content. Windows checks the whole setup program before it asks for administrator rights, so a small one starts faster. It requires the [Microsoft Visual C++ Redistributable (x64)](https://aka.ms/vs/17/release/vc_redist.x64.exe), and is not signed. `/CURRENTUSER` installs without administrator rights, for the current user only. There is no automatic update: the update service only knows the releases of the original.

## Credits and license

**This edition** is developed by [lucaciuc](https://github.com/lucaciuc).

**The original [File Converter](https://github.com/Tichau/FileConverter)** was created in 2014 by [Adrien Allard (Tichau)](https://github.com/Tichau), with many contributors. Its history is kept in this repository. If the application is useful to you, please consider [a donation to its author](https://www.paypal.com/donate/?cmd=_donations&business=3BDWQTYTTA3D8&item_name=File+Converter+Donations&currency_code=EUR). Please report the issues of this edition [here](https://github.com/lucaciuc/FileConverter-AnyFormat/issues), not to him.

**Conversion tools**: 7-Zip, Assimp, calibre, Dasel, DjVuLibre, FFmpeg, Ghostscript, Inkscape, LibreOffice, libjxl, Miller, Pandoc, Poppler, Potrace, resvg, Tesseract OCR, Typst, VTracer and the Whisper model. [Tools.xml](Middleware/Tools.xml) has their versions, websites and licenses.

**Libraries**: [Material Design In XAML](https://github.com/MaterialDesignInXAML/MaterialDesignInXamlToolkit) (interface), [Magick.NET](https://github.com/dlemstra/Magick.NET) and ImageMagick (pictures), [SharpShell](https://github.com/dwmkerr/sharpshell) (Explorer menu), [NetOffice](https://github.com/NetOfficeFw/NetOffice) (Microsoft Office), [Markdown.XAML](https://github.com/theunrepentantgeek/Markdown.XAML) (change log), [Ripper and yeti.mmedia](https://www.codeproject.com/Articles/5458/C-Sharp-Ripper) (audio CDs).

**[ConvertX](https://github.com/C4illin/ConvertX)**: its format lists and command lines are the base of `Recipes.xml`.

<details>
<summary>Localization of the original application</summary>

* Thanks to **Khidreal** and **hugok79** for the Portuguese localization.
* Thanks to **Marhc** for the Brazilian localization.
* Thanks to **Chachak** for the Spanish localization.
* Thanks to **Davide** for the Italian localization.
* Thanks to **nikotschierske** for the German localization.
* Thanks to **Snoopy1866** for the Simplified Chinese localization.
* Thanks to **MayaC0re** for the Turkish localization.
* Thanks to **vishveshjain** for the Hindi localization.
* Thanks to **Mahmoud0Sultan** for the Arabic localization.
* Thanks to **Sedimentary-Rock**, **NeKoOuO** and **PeterDaveHello** for the Traditional Chinese localization.
* Thanks to **CrisBalGreece** for the Greek localization.
* Thanks to **AshiVered** for the Hebrew localization.
* Thanks to **MrHero118** and **Mehrdad32** for the Persian localization.
* Thanks to **crnobog69** for the Serbian localizations.
* Thanks to **oogamiyuta** for the Japanese localization.
* Thanks to **AidyTheWeird** for the Czech localization.
* Thanks to **Alanimdeo** for the Korean localization.
* Thanks to **vrykolakas166** and **thaovd** for the Vietnamese localization.
* Thanks to **iliamak** for the Russian localization.
* Thanks to **itsmefdil** for the Indonesian localization.
* Thanks to **hamzaharoon1314** for the Urdu localization.
* Thanks to **Zyvrec7** and **stohlferenc** for the Hungarian localization.
* Thanks to **Maerek** and **MrPrince419** for the Polish localization.
* Thanks to **rkalitta** for the Swedish localization.

</details>

**License**: the application is under the [GNU General Public License version 3](LICENSE.md), like the original. `Recipes.xml` is under the [GNU Affero General Public License version 3](Application/FileConverter/ConversionEngine/Recipes.LICENSE.txt), like ConvertX. Each bundled tool keeps its own license.

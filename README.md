# File Converter

## Description

**File Converter** is a very simple tool which allows you to convert and compress one or several file(s) using the context menu of windows explorer.

![File Converter Usage](Resources/FileConverterUsage.gif)

You can download it here: [file-converter.io](https://file-converter.io/?from=readme.md).

You can find more information about what's in File converter and how to use it on the [wiki](https://github.com/Tichau/FileConverter/wiki).

## Donate

File Converter is a personal open source project started in 2014. I have put hundreds of hours adding, refining and tuning File Converter with the goal of making the conversion and compression of files an easy task for everyone.

You can help me by [contributing to the project](https://github.com/Tichau/FileConverter/wiki#contribute), by [making a donation](https://www.paypal.com/donate/?cmd=_donations&business=3BDWQTYTTA3D8&item_name=File+Converter+Donations&currency_code=EUR&Z3JncnB0=) or just by [saying thanks](https://saythanks.io/to/Tichau) :).

## Troubleshooting

If you encounter any problem with File Converter, you can:

* See the already known problems in the [troubleshooting section of the documentation](https://github.com/Tichau/FileConverter/wiki/Troubleshooting).
* Or report an issue on the [bug tracker](https://github.com/Tichau/FileConverter/issues).

## Setup development environment

### Requirements

For File Converter and its explorer extension:

* Visual Studio 2022

For the installer:

* [Wix 5](http://wixtoolset.org/) (will be installed by nuget)
  * [Community Visual Studio Extension](https://marketplace.visualstudio.com/items?itemName=FireGiant.FireGiantHeatWaveDev17)
* [Windows SDK Signing Tools for Desktop Apps](https://developer.microsoft.com/fr-fr/windows/downloads/windows-10-sdk)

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

Add `-Configuration Release` for a release build and `-Installer` to also build the MSI. The script downloads the .NET Framework 4.8 reference assemblies from nuget.org and keeps NuGet packages and SDK caches in `%TEMP%\fc-tools\build-env`. `Build.Portable.targets` supplies what Visual Studio's MSBuild adds for these projects (NuGet references, XAML compilation, satellite assemblies); Visual Studio builds do not use it.

The MSI (about 1.3 GB, 3.8 GB once installed) is a product of its own, "File Converter (any format)": it can be installed next to the original File Converter. It requires the [Microsoft Visual C++ Redistributable (x64)](https://aka.ms/vs/17/release/vc_redist.x64.exe), and is only signed when `Installer\Installer.sign` exists. Run `Register-ExplorerMenu.ps1 -Remove` before installing it on a computer where that script added the menu. There is no automatic update: the update service only knows the releases of the original.

## Thanks

Thanks to all the contributors of File Converter project.

### Localization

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

## Middlewares

File converter uses the following middlewares. The bundled programs, with their versions and licenses, are listed in `Middleware/Tools.xml`.

**ffmpeg** (v8.0.1, gyan.dev full build) as file conversion software.
Thanks to ffmpeg devs for this awesome open source file conversion tool. [Web site link](https://ffmpeg.org)

**ImageMagick** (v14.10) as image edition and conversion software.
Thanks to image magick devs for this awesome open source image edition software suite.  [Web site link](http://imagemagick.net)
And thanks to dlemstra for the C# wrapper of this software. [Github link](https://github.com/ImageMagick/ImageMagick)

**Ghostscript** (10.08.0) as pdf edition software.
Thanks to ghostscript devs. [Download link](https://www.ghostscript.com/download/gsdnld.html)

**[ConvertX](https://github.com/C4illin/ConvertX)**, whose format lists and command lines are the base of `Recipes.xml`. That file is licensed under the AGPL version 3.

**SharpShell** to easily create windows context menu extensions.
Thanks to Dave Kerr for his work on SharpShell. [GitHub link](https://github.com/dwmkerr/sharpshell)

**Ripper** and **yeti.mmedia** for CD Audio extraction.
Thanks to Idael Cardoso for his work on CD Audio ripper. [Code project link](https://www.codeproject.com/Articles/5458/C-Sharp-Ripper)

**Markdown.XAML** for markdown rendering in the wpf application.
Thanks to Bevan Arps for his work on Markdown.XAML. [GitHub link](https://github.com/theunrepentantgeek/Markdown.XAML)

**WpfAnimatedGif** for animated gif rendering in the wpf application.
Thanks to Thomas Levesque for his work on WpfAnimatedGif. [GitHub link](https://github.com/XamlAnimatedGif/WpfAnimatedGif)

## License

File Converter is licensed under the GPL version 3 License.
For more information check the LICENSE.md file in your installation folder or the [gnu website](https://www.gnu.org/licenses/gpl.html).

// <copyright file="FileConverterExtension.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverterExtension
{
    using System.IO;
    using System;

    public static class PathHelpers
    {
        // The original File Converter keeps its settings in "FileConverter", and can't read presets for the additional formats.
        private const string UserDataFolderName = "FileConverter.AnyFormat";
        private const string OriginalUserDataFolderName = "FileConverter";

        public static string UserSettingsFilePath => Path.Combine(PathHelpers.GetUserDataFolderPath, "Settings.user.xml");

        /// <summary>
        /// Gets the path of the settings of the original File Converter.
        /// </summary>
        public static string OriginalUserSettingsFilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            PathHelpers.OriginalUserDataFolderName,
            "Settings.user.xml");

        public static string DefaultSettingsFilePath => Path.Combine(PathHelpers.ApplicationDirectory, "Settings.default.xml");

        public static string FileConverterPath => Path.Combine(PathHelpers.ApplicationDirectory, "FileConverter.exe");

        public static string GetUserDataFolderPath
        {
            get
            {
                string path = System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData);
                path = Path.Combine(path, PathHelpers.UserDataFolderName);

                if (!Directory.Exists(path))
                {
                    Directory.CreateDirectory(path);
                }

                return path;
            }
        }

        // The extension is installed in the folder of the application.
        private static string ApplicationDirectory => Path.GetDirectoryName(new Uri(typeof(PathHelpers).Assembly.CodeBase).LocalPath);
    }
}

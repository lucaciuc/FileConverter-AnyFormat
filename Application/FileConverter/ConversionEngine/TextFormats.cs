// <copyright file="TextFormats.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionEngine
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Converts text to the formats made of text that have a structure.
    /// </summary>
    public static class TextFormats
    {
        private const double CharactersPerSecond = 15;
        private const double MinimumSubtitleDuration = 1.5;
        private const double MaximumSubtitleDuration = 7;

        private static readonly Regex ColumnSeparatorRegex = new Regex(@"\t| {2,}");

        /// <summary>
        /// Convert each line to a row. Tabulations and successive spaces separate the columns, like in the text of a pdf.
        /// </summary>
        /// <param name="inputFilePath">The text file.</param>
        /// <param name="outputFilePath">The csv file.</param>
        public static void ConvertToTable(string inputFilePath, string outputFilePath)
        {
            string[][] rows = File.ReadLines(inputFilePath)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => TextFormats.ColumnSeparatorRegex.Split(line.Trim()))
                .ToArray();
            int columnsCount = rows.Length == 0 ? 1 : rows.Max(row => row.Length);

            // The other data formats need a name for each column, and as many values in each row.
            using (StreamWriter writer = new StreamWriter(outputFilePath, false, new UTF8Encoding(true)))
            {
                writer.WriteLine(string.Join(",", Enumerable.Range(1, columnsCount).Select(index => $"Column {index}")));
                foreach (string[] row in rows)
                {
                    writer.WriteLine(string.Join(",", row.Concat(Enumerable.Repeat(string.Empty, columnsCount - row.Length)).Select(TextFormats.QuoteIfNecessary)));
                }
            }
        }

        /// <summary>
        /// Show the lines one after the other, for the time it takes to read them.
        /// </summary>
        /// <param name="inputFilePath">The text file.</param>
        /// <param name="outputFilePath">The srt file.</param>
        public static void ConvertToSubtitles(string inputFilePath, string outputFilePath)
        {
            using (StreamWriter writer = new StreamWriter(outputFilePath))
            {
                int number = 0;
                TimeSpan time = TimeSpan.Zero;
                foreach (string line in File.ReadLines(inputFilePath).Select(line => line.Trim()).Where(line => line.Length > 0))
                {
                    double duration = Math.Min(Math.Max(line.Length / TextFormats.CharactersPerSecond, TextFormats.MinimumSubtitleDuration), TextFormats.MaximumSubtitleDuration);
                    TimeSpan end = time + TimeSpan.FromSeconds(duration);
                    number++;
                    writer.WriteLine($"{number}\n{TextFormats.FormatTime(time)} --> {TextFormats.FormatTime(end)}\n{line}\n");
                    time = end;
                }
            }
        }

        /// <summary>
        /// Put a picture in a web page, from which it can go in a document.
        /// </summary>
        /// <param name="inputFilePath">The png file.</param>
        /// <param name="outputFilePath">The html file.</param>
        public static void ConvertPictureToPage(string inputFilePath, string outputFilePath)
        {
            string title = System.Net.WebUtility.HtmlEncode(Path.GetFileNameWithoutExtension(inputFilePath));
            string picture = Convert.ToBase64String(File.ReadAllBytes(inputFilePath));
            File.WriteAllText(outputFilePath, $"<!DOCTYPE html>\n<html>\n<head><meta charset=\"utf-8\"><title>{title}</title></head>\n<body><p><img src=\"data:image/png;base64,{picture}\" alt=\"{title}\" style=\"max-width:100%\"></p></body>\n</html>\n");
        }

        private static string FormatTime(TimeSpan time) => $"{(int)time.TotalHours:00}:{time:mm\\:ss\\,fff}";

        private static string QuoteIfNecessary(string value)
        {
            return value.IndexOfAny(new[] { ',', '"' }) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
        }
    }
}

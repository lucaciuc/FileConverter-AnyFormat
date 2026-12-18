// <copyright file="RecipeRunner.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionEngine
{
    using System;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    using System.Threading.Tasks;

    /// <summary>
    /// Runs the commands of a recipe.
    /// </summary>
    public class RecipeRunner
    {
        private static readonly Regex DurationRegex = new Regex(@"Duration:\s*(\d+:\d\d:\d\d\.\d+)");
        private static readonly Regex TimeRegex = new Regex(@"time=\s*(\d+:\d\d:\d\d\.\d+)");
        private static readonly Regex UnsafeCharactersRegex = new Regex(@"[^A-Za-z0-9 _.-]");

        private readonly Func<bool> isCancelRequested;
        private readonly Action<float> reportProgress;

        private TimeSpan duration;
        private string lastErrorLine;

        public RecipeRunner(Func<bool> isCancelRequested, Action<float> reportProgress)
        {
            this.isCancelRequested = isCancelRequested;
            this.reportProgress = reportProgress;
        }

        /// <summary>
        /// Run the commands of the recipe of a step.
        /// </summary>
        /// <param name="step">The step.</param>
        /// <param name="inputFilePath">The file to convert.</param>
        /// <param name="workDirectory">The directory in which the converted files must be created.</param>
        public void Run(ConversionRouteStep step, string inputFilePath, string workDirectory)
        {
            // Many of these programs can't open a file whose path contains characters that are not in the system code page.
            string name = RecipeRunner.GetSafeName(inputFilePath);
            if (step.Recipe.CopyInput || (!step.Recipe.UnicodePaths && inputFilePath.Any(character => character > 127)))
            {
                string copyPath = Path.Combine(workDirectory, name + Path.GetExtension(inputFilePath));
                File.Copy(inputFilePath, copyPath);
                inputFilePath = copyPath;
            }

            string outputFilePath = Path.Combine(workDirectory, $"{name}.{step.OutputExtension}");
            string Expand(string text) => text
                .Replace("{input}", inputFilePath)
                .Replace("{inputname}", Path.GetFileName(inputFilePath))
                .Replace("{inputdirectory}", Path.GetDirectoryName(inputFilePath).TrimEnd('\\'))
                .Replace("{output}", outputFilePath)
                .Replace("{outputname}", Path.GetFileName(outputFilePath))
                .Replace("{name}", name)
                .Replace("{work}", workDirectory)
                .Replace("{workurl}", new Uri(workDirectory).AbsoluteUri)
                .Replace("{from}", step.InputFormatName)
                .Replace("{to}", step.OutputFormatName)
                .Replace("{tools}", RecipeBook.ToolsDirectory)
                .Replace("{toolsfilter}", RecipeBook.ToolsDirectory.Replace('\\', '/').Replace(":", @"\\:").Replace("'", @"\\\'"));

            foreach (RecipeCommand command in step.Recipe.Commands)
            {
                string[] items = string.IsNullOrEmpty(command.ForEach) ? new[] { string.Empty } : Directory.GetFiles(workDirectory, Expand(command.ForEach));
                foreach (string item in items)
                {
                    string ExpandItem(string text) => Expand(text).Replace("{item}", item).Replace("{itemname}", Path.GetFileNameWithoutExtension(item));

                    this.Execute(step.Recipe.Name, RecipeRunner.CreateStartInfo(command, ExpandItem, workDirectory), command.WritesToStandardOutput ? outputFilePath : null);
                    if (this.isCancelRequested())
                    {
                        return;
                    }
                }
            }
        }

        private static ProcessStartInfo CreateStartInfo(RecipeCommand command, Func<string, string> expand, string workDirectory)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo(Path.Combine(RecipeBook.ToolsDirectory, command.Program))
            {
                Arguments = expand(command.Arguments.Trim()),
                WorkingDirectory = workDirectory,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardErrorEncoding = Encoding.UTF8,
            };

            // The scripts of LibreOffice and Inkscape would write their compiled version in the installation folder.
            startInfo.EnvironmentVariables["PYTHONDONTWRITEBYTECODE"] = "1";

            if (!string.IsNullOrEmpty(command.Environment))
            {
                string[] nameAndValue = command.Environment.Split(new[] { '=' }, 2);
                startInfo.EnvironmentVariables[nameAndValue[0]] = expand(nameAndValue[1]);
            }

            return startInfo;
        }

        private static string GetSafeName(string path)
        {
            string name = RecipeRunner.UnsafeCharactersRegex.Replace(Path.GetFileNameWithoutExtension(path), "_").Trim(' ', '.', '-');
            return name.Length > 0 ? name : "file";
        }

        private static void ReadStandardOutput(Process process, string filePath, StringBuilder log)
        {
            if (filePath != null)
            {
                using (FileStream file = File.Create(filePath))
                {
                    process.StandardOutput.BaseStream.CopyTo(file);
                }

                return;
            }

            string output = process.StandardOutput.ReadToEnd();
            lock (log)
            {
                log.AppendLine(output);
            }
        }

        private static void KillProcessTree(Process process)
        {
            // Some programs (LibreOffice, calibre) do the work in a child process.
            ProcessStartInfo startInfo = new ProcessStartInfo("taskkill.exe", $"/PID {process.Id} /T /F")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
            };

            using (Process taskkill = Process.Start(startInfo))
            {
                taskkill.WaitForExit();
            }

            process.WaitForExit();
        }

        private void Execute(string recipeName, ProcessStartInfo startInfo, string standardOutputFilePath)
        {
            Diagnostics.Debug.Log($"Execute command: {startInfo.FileName} {startInfo.Arguments}");

            this.duration = TimeSpan.Zero;
            this.lastErrorLine = null;

            StringBuilder log = new StringBuilder();
            using (Process process = new Process { StartInfo = startInfo })
            {
                process.ErrorDataReceived += (sender, args) => this.ReadErrorLine(args.Data, log);
                process.Start();
                process.StandardInput.Close();
                process.BeginErrorReadLine();
                Task readOutput = Task.Run(() => RecipeRunner.ReadStandardOutput(process, standardOutputFilePath, log));

                while (!process.WaitForExit(200))
                {
                    if (this.isCancelRequested())
                    {
                        RecipeRunner.KillProcessTree(process);
                        break;
                    }
                }

                // Wait for the end of the redirected streams.
                readOutput.Wait();
                process.WaitForExit();

                Diagnostics.Debug.Log($"{log}\nExit code: {process.ExitCode}");
                if (process.ExitCode != 0 && !this.isCancelRequested())
                {
                    throw new Exception($"{recipeName}: {this.lastErrorLine ?? $"exit code {process.ExitCode}"}");
                }
            }
        }

        private void ReadErrorLine(string line, StringBuilder log)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return;
            }

            // Progress of ffmpeg.
            Match match = RecipeRunner.TimeRegex.Match(line);
            if (match.Success)
            {
                if (this.duration > TimeSpan.Zero && TimeSpan.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out TimeSpan time))
                {
                    this.reportProgress((float)Math.Min(1.0, time.TotalSeconds / this.duration.TotalSeconds));
                }

                return;
            }

            match = RecipeRunner.DurationRegex.Match(line);
            if (match.Success)
            {
                TimeSpan.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out this.duration);
            }

            this.lastErrorLine = line.Trim();
            lock (log)
            {
                log.AppendLine(line);
            }
        }
    }
}

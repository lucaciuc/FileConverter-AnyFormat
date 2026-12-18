// <copyright file="ConversionJob_Route.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionJobs
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.IO;
    using System.Linq;

    using FileConverter.ConversionEngine;
    using FileConverter.Diagnostics;

    /// <summary>
    /// Converts a file by following a route: each step converts the result of the previous one.
    /// </summary>
    public class ConversionJob_Route : ConversionJob
    {
        private ConversionRoute route;

        private ConversionJob currentStepJob;
        private int currentStepIndex;

        public ConversionJob_Route(ConversionPreset conversionPreset, string inputFilePath, ConversionRoute route) : base(conversionPreset, inputFilePath)
        {
            this.route = route;
        }

        public override void Cancel()
        {
            base.Cancel();

            this.currentStepJob?.Cancel();
        }

        protected override bool IsInputExtensionSupported(string extension) => this.route != null;

        protected override void Convert()
        {
            while (true)
            {
                try
                {
                    this.FollowRoute();
                    return;
                }
                catch (NoTextException exception)
                {
                    Debug.Log($"{exception.Message} Look for another route.");
                    string inputExtension = Path.GetExtension(this.InputFilePath).TrimStart('.');
                    this.route = RoutePlanner.Instance.FindRoute(inputExtension, this.ConversionPreset.OutputExtension, textSource: exception.TextSource + 1);
                }
            }
        }

        private static bool IsBlank(FileInfo file)
        {
            // An empty page is a few spaces and line breaks.
            return file.Length == 0 || (file.Length < 1024 && string.IsNullOrWhiteSpace(File.ReadAllText(file.FullName)));
        }

        private void FollowRoute()
        {
            Debug.Log($"Route: {this.route}");

            string temporaryDirectory = Path.Combine(Path.GetTempPath(), "FileConverter", Guid.NewGuid().ToString("N"));
            try
            {
                // A step can produce several files (the pages of a document for example): the next steps convert each of them.
                List<string> files = new List<string> { this.InputFilePath };
                for (this.currentStepIndex = 0; this.currentStepIndex < this.route.Steps.Count; this.currentStepIndex++)
                {
                    ConversionRouteStep step = this.route.Steps[this.currentStepIndex];
                    this.UserState = $"{step.InputExtension} \u2192 {step.OutputExtension} ({step.Recipe.Name})";
                    this.SetStepProgress(0f);

                    if (step.Recipe.Merge)
                    {
                        this.MergeFiles(files, Path.Combine(temporaryDirectory, $"{this.currentStepIndex}-0", "content"));
                        files.RemoveRange(1, files.Count - 1);
                    }

                    List<string> convertedFiles = new List<string>();
                    for (int index = 0; index < files.Count; index++)
                    {
                        string workDirectory = Path.Combine(temporaryDirectory, $"{this.currentStepIndex}-{index}");
                        Directory.CreateDirectory(workDirectory);

                        this.ExecuteStep(step, files[index], workDirectory);
                        if (this.CancelIsRequested)
                        {
                            return;
                        }

                        convertedFiles.AddRange(this.GetConvertedFiles(step, workDirectory));
                    }

                    files = convertedFiles;
                }

                this.MoveToOutput(files);
            }
            finally
            {
                this.DeleteTemporaryDirectory(temporaryDirectory);
            }
        }

        private void ExecuteStep(ConversionRouteStep step, string inputFilePath, string workDirectory)
        {
            string outputFilePath = Path.Combine(workDirectory, $"{Path.GetFileNameWithoutExtension(inputFilePath)}.{step.OutputExtension}");
            switch (step.Recipe.Engine)
            {
                case RecipeEngine.Command:
                    new RecipeRunner(() => this.CancelIsRequested, this.SetStepProgress).Run(step, inputFilePath, workDirectory);
                    break;

                case RecipeEngine.Dedicated:
                    this.ExecuteDedicatedJob(step, inputFilePath, workDirectory);
                    break;

                case RecipeEngine.ImageMagick:
                    ConversionJob_ImageMagick.ConvertFile(inputFilePath, outputFilePath);
                    break;

                case RecipeEngine.Assimp:
                    AssimpLibrary.ConvertFile(inputFilePath, outputFilePath, step.OutputFormatName);
                    break;

                case RecipeEngine.Copy:
                    File.Copy(inputFilePath, outputFilePath);
                    break;

                case RecipeEngine.Table:
                    TextFormats.ConvertToTable(inputFilePath, outputFilePath);
                    break;

                case RecipeEngine.Subtitles:
                    TextFormats.ConvertToSubtitles(inputFilePath, outputFilePath);
                    break;

                case RecipeEngine.ModelPicture:
                    Model3D.ConvertToPicture(inputFilePath, outputFilePath, workDirectory);
                    break;

                case RecipeEngine.ModelText:
                    Model3D.ConvertToText(inputFilePath, outputFilePath, workDirectory);
                    break;

                case RecipeEngine.Relief:
                    Model3D.ConvertPictureToRelief(inputFilePath, outputFilePath);
                    break;

                case RecipeEngine.PicturePage:
                    TextFormats.ConvertPictureToPage(inputFilePath, outputFilePath);
                    break;

                case RecipeEngine.RawSound:
                    RawData.ConvertToSound(inputFilePath, outputFilePath);
                    break;

                case RecipeEngine.RawPicture:
                    RawData.ConvertToPicture(inputFilePath, outputFilePath);
                    break;

                case RecipeEngine.RawText:
                    RawData.ConvertToText(inputFilePath, outputFilePath);
                    break;

                default:
                    throw new NotImplementedException($"Unknown recipe engine {step.Recipe.Engine}.");
            }
        }

        private void MergeFiles(List<string> files, string directory)
        {
            // Number the files to keep their order.
            Directory.CreateDirectory(directory);
            for (int index = 0; index < files.Count; index++)
            {
                File.Copy(files[index], Path.Combine(directory, $"{index + 1:0000}{Path.GetExtension(files[index])}"));
            }
        }

        private void ExecuteDedicatedJob(ConversionRouteStep step, string inputFilePath, string workDirectory)
        {
            // The settings of the preset are for its output format: the intermediate files use the default settings.
            ConversionPreset preset = ConversionPreset.CreateForExtension(step.OutputFormatName);
            if (preset.OutputType == this.ConversionPreset.OutputType)
            {
                preset = new ConversionPreset(preset.ShortName, this.ConversionPreset);
            }

            preset.OutputFileNameTemplate = workDirectory + "\\(f)";

            ConversionJob job = ConversionJobFactory.CreateDedicatedJob(preset, inputFilePath);
            job.PropertyChanged += this.StepJob_PropertyChanged;
            job.PrepareConversion();
            if (job.State == ConversionState.Ready)
            {
                this.currentStepJob = job;
                job.StartConversion();
                this.currentStepJob = null;
            }

            job.PropertyChanged -= this.StepJob_PropertyChanged;
            if (job.State != ConversionState.Done && !this.CancelIsRequested)
            {
                throw new Exception(job.ErrorMessage);
            }
        }

        private IEnumerable<string> GetConvertedFiles(ConversionRouteStep step, string workDirectory)
        {
            // The dedicated jobs only know the main extension of a format (jpg, not jpeg).
            string extension = step.Recipe.Engine == RecipeEngine.Dedicated ? step.OutputFormatName : step.OutputExtension;
            List<string> files = new DirectoryInfo(workDirectory).GetFiles()
                .Where(file => (step.Recipe.TextSource != TextSource.Any ? !ConversionJob_Route.IsBlank(file) : file.Length > 0) && string.Equals(file.Extension, "." + extension, StringComparison.OrdinalIgnoreCase))
                .Select(file => file.FullName)
                .ToList();

            if (files.Count == 0 && step.Recipe.TextSource != TextSource.Any)
            {
                throw new NoTextException(step.Recipe);
            }

            if (files.Count == 0)
            {
                throw new Exception($"{step.Recipe.Name}: {Properties.Resources.ErrorCantFindOutputFiles}");
            }

            // The pages are numbered without padding (name.png, name (2).png, ... name (10).png): the shortest names come first.
            return files.OrderBy(file => file.Length).ThenBy(file => file, StringComparer.OrdinalIgnoreCase);
        }

        private void MoveToOutput(List<string> files)
        {
            if (files.Count != this.OutputFilePaths.Length)
            {
                this.RegenerateOutputFilePaths(files.Count);
            }

            for (int index = 0; index < files.Count; index++)
            {
                File.Move(files[index], this.OutputFilePaths[index]);
            }
        }

        private void DeleteTemporaryDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
            }
            catch (Exception exception)
            {
                Debug.Log($"Can't delete temporary directory '{path}': {exception.Message}");
            }
        }

        private void SetStepProgress(float progress)
        {
            this.Progress = (this.currentStepIndex + progress) / this.route.Steps.Count;
        }

        private void StepJob_PropertyChanged(object sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(this.Progress))
            {
                this.SetStepProgress(((ConversionJob)sender).Progress);
            }
        }

        private class NoTextException : Exception
        {
            public NoTextException(Recipe recipe) : base($"{recipe.Name} found no text.")
            {
                this.TextSource = recipe.TextSource;
            }

            public TextSource TextSource
            {
                get;
            }
        }
    }
}

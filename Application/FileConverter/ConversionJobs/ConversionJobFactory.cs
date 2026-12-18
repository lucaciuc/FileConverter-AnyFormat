// <copyright file="ConversionJobFactory.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionJobs
{
    using FileConverter.ConversionEngine;

    public static class ConversionJobFactory
    {
        /// <summary>
        /// Create the job that converts a file: one of the dedicated jobs when they support the conversion, otherwise a job that
        /// follows a route through the bundled programs.
        /// </summary>
        /// <param name="conversionPreset">The conversion preset.</param>
        /// <param name="inputFilePath">The file to convert.</param>
        /// <returns>The conversion job.</returns>
        public static ConversionJob Create(ConversionPreset conversionPreset, string inputFilePath)
        {
            string inputFileExtension = System.IO.Path.GetExtension(inputFilePath).TrimStart('.').ToLowerInvariant();
            if (ConversionJobFactory.HasDedicatedJob(conversionPreset.OutputType, inputFileExtension))
            {
                return ConversionJobFactory.CreateDedicatedJob(conversionPreset, inputFilePath);
            }

            ConversionRoute route = RoutePlanner.Instance.FindRoute(inputFileExtension, conversionPreset.OutputExtension);
            bool isDedicatedJobEnough = route != null && route.Steps.Count == 1 && route.Steps[0].Recipe.Engine == RecipeEngine.Dedicated;
            if (route != null && route.IsRaw && RawData.IsText(inputFilePath))
            {
                route = RoutePlanner.Instance.FindRoute(inputFileExtension, conversionPreset.OutputExtension, isText: true);
            }

            // The dedicated jobs can't guess what is in a file with an unknown extension: its raw data is a better choice.
            string category = Helpers.GetExtensionCategory(inputFileExtension);
            bool isWorthATry = (route == null || route.IsRaw) && category != Helpers.InputCategoryNames.Misc && Helpers.IsOutputTypeCompatibleWithCategory(conversionPreset.OutputType, category);
            if (conversionPreset.OutputType != OutputType.Other && (isDedicatedJobEnough || isWorthATry))
            {
                return ConversionJobFactory.CreateDedicatedJob(conversionPreset, inputFilePath);
            }

            return new ConversionJob_Route(conversionPreset, inputFilePath, route);
        }

        /// <summary>
        /// Create one of the jobs that have their own conversion settings (ffmpeg, ImageMagick, Microsoft Office...).
        /// </summary>
        /// <param name="conversionPreset">The conversion preset.</param>
        /// <param name="inputFilePath">The file to convert.</param>
        /// <returns>The conversion job.</returns>
        public static ConversionJob CreateDedicatedJob(ConversionPreset conversionPreset, string inputFilePath)
        {
            string inputFileExtension = System.IO.Path.GetExtension(inputFilePath).TrimStart('.').ToLowerInvariant();
            if (inputFileExtension == "cda")
            {
                return new ConversionJob_ExtractCDA(conversionPreset, inputFilePath);    
            }

            if (inputFileExtension == "docx" || inputFileExtension == "odt" || inputFileExtension == "doc")
            {
                return new ConversionJob_Word(conversionPreset, inputFilePath);
            }

            if (inputFileExtension == "xlsx" || inputFileExtension == "ods" || inputFileExtension == "xls")
            {
                return new ConversionJob_Excel(conversionPreset, inputFilePath);
            }

            if (inputFileExtension == "pptx" || inputFileExtension == "odp" || inputFileExtension == "ppt")
            {
                return new ConversionJob_PowerPoint(conversionPreset, inputFilePath);
            }

            if (conversionPreset.OutputType == OutputType.Ico)
            {
                return new ConversionJob_Ico(conversionPreset, inputFilePath);
            }

            if (conversionPreset.OutputType == OutputType.Gif)
            {
                return new ConversionJob_Gif(conversionPreset, inputFilePath);
            }

            if (conversionPreset.OutputType == OutputType.Pdf)
            {
                return new ConversionJob_ImageMagick(conversionPreset, inputFilePath);
            }

            if (conversionPreset.OutputType == OutputType.Avif ||
                conversionPreset.OutputType == OutputType.Jpg ||
                conversionPreset.OutputType == OutputType.Png ||
                conversionPreset.OutputType == OutputType.Webp)
            {
                return new ConversionJob_ImageMagick(conversionPreset, inputFilePath);
            }
            
            return new ConversionJob_FFMPEG(conversionPreset, inputFilePath);
        }

        public static bool HasDedicatedJob(OutputType outputType, string inputFileExtension)
        {
            string category = Helpers.GetExtensionCategory(inputFileExtension);
            if (category == Helpers.InputCategoryNames.Misc || !Helpers.IsOutputTypeCompatibleWithCategory(outputType, category))
            {
                return false;
            }

            ConversionJob_Office.ApplicationName officeApplication = Helpers.GetOfficeApplicationCompatibleWithExtension(inputFileExtension);
            return officeApplication == ConversionJob_Office.ApplicationName.None || Helpers.IsMicrosoftOfficeApplicationAvailable(officeApplication);
        }
    }
}

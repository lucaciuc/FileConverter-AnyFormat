// <copyright file="ConversionRoute.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionEngine
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// The successive conversions that lead from a format to another.
    /// </summary>
    public class ConversionRoute
    {
        public ConversionRoute(IReadOnlyList<ConversionRouteStep> steps)
        {
            this.Steps = steps;
        }

        public IReadOnlyList<ConversionRouteStep> Steps
        {
            get;
        }

        /// <summary>
        /// Gets a value indicating whether the route uses the raw data of the file, because there is no real conversion.
        /// </summary>
        public bool IsRaw => this.Steps.Any(step => step.Recipe.IsRaw);

        public override string ToString()
        {
            StringBuilder stringBuilder = new StringBuilder(this.Steps[0].InputExtension);
            foreach (ConversionRouteStep step in this.Steps)
            {
                stringBuilder.Append($" -> {step.OutputExtension} ({step.Recipe.Name})");
            }

            return stringBuilder.ToString();
        }
    }

    public class ConversionRouteStep
    {
        public ConversionRouteStep(Recipe recipe, string inputExtension, string inputFormatName, string outputExtension, string outputFormatName)
        {
            this.Recipe = recipe;
            this.InputExtension = inputExtension;
            this.InputFormatName = inputFormatName;
            this.OutputExtension = outputExtension;
            this.OutputFormatName = outputFormatName;
        }

        public Recipe Recipe
        {
            get;
        }

        public string InputExtension
        {
            get;
        }

        /// <summary>
        /// Gets the name of the input format for the program.
        /// </summary>
        public string InputFormatName
        {
            get;
        }

        public string OutputExtension
        {
            get;
        }

        /// <summary>
        /// Gets the name of the output format for the program.
        /// </summary>
        public string OutputFormatName
        {
            get;
        }
    }
}

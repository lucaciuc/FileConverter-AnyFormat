// <copyright file="RoutePlanner.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionEngine
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Finds how to convert a format to another by chaining the recipes.
    /// </summary>
    public class RoutePlanner
    {
        private const int RawTextCost = 500;

        private static readonly Recipe SameFormatRecipe = new Recipe { Name = "Same format", Engine = RecipeEngine.Copy };
        private static readonly Recipe RenamedCopyRecipe = new Recipe { Name = "Renamed copy", Engine = RecipeEngine.Copy };

        private static readonly Lazy<RoutePlanner> LazyInstance = new Lazy<RoutePlanner>(() => new RoutePlanner(RecipeBook.Load()));

        public RoutePlanner(RecipeBook recipeBook)
        {
            this.RecipeBook = recipeBook;
        }

        public static RoutePlanner Instance => RoutePlanner.LazyInstance.Value;

        public RecipeBook RecipeBook
        {
            get;
        }

        /// <summary>
        /// Find the cheapest route between two formats.
        /// </summary>
        /// <param name="inputExtension">The extension of the file to convert.</param>
        /// <param name="outputExtension">The extension of the converted file.</param>
        /// <param name="isText">Whether the file contains text: if its extension is unknown, its raw data is taken for text.</param>
        /// <param name="textSource">Where the text must come from, when the more reliable sources found nothing.</param>
        /// <returns>The route, or null if the file already has the output format.</returns>
        public ConversionRoute FindRoute(string inputExtension, string outputExtension, bool isText = false, TextSource textSource = TextSource.Any)
        {
            inputExtension = inputExtension.TrimStart('.').ToLowerInvariant();
            outputExtension = outputExtension.TrimStart('.').ToLowerInvariant();
            string source = this.RecipeBook.GetCanonicalExtension(inputExtension);
            string target = this.RecipeBook.GetCanonicalExtension(outputExtension);

            if (inputExtension == outputExtension)
            {
                return null;
            }

            if (source == target || !this.RecipeBook.IsOutputFormatKnown(target))
            {
                Recipe recipe = source == target ? RoutePlanner.SameFormatRecipe : RoutePlanner.RenamedCopyRecipe;
                return new ConversionRoute(new[] { new ConversionRouteStep(recipe, inputExtension, inputExtension, outputExtension, outputExtension) });
            }

            // Dijkstra's algorithm: each format is a node, and each recipe links its input formats to its output formats.
            Dictionary<string, int> costs = new Dictionary<string, int> { { source, 0 } };
            Dictionary<string, ConversionRouteStep> lastSteps = new Dictionary<string, ConversionRouteStep>();
            HashSet<string> visitedFormats = new HashSet<string>();
            while (true)
            {
                string format = null;
                foreach (KeyValuePair<string, int> candidate in costs)
                {
                    if (!visitedFormats.Contains(candidate.Key) && (format == null || candidate.Value < costs[format]))
                    {
                        format = candidate.Key;
                    }
                }

                if (format == null)
                {
                    return null;
                }

                if (format == target && format != source)
                {
                    break;
                }

                visitedFormats.Add(format);
                if (format != source && !this.RecipeBook.Intermediates.Contains(format))
                {
                    continue;
                }

                foreach (Recipe recipe in this.RecipeBook.Recipes)
                {
                    if (recipe.TextSource == TextSource.Recognition && textSource == TextSource.RawData)
                    {
                        continue;
                    }

                    if (!recipe.TryGetInputFormatName(format, out string inputFormatName) || !this.RecipeBook.IsAvailable(recipe, format))
                    {
                        continue;
                    }

                    int cost = costs[format] + (isText && recipe.Engine == RecipeEngine.RawText ? RoutePlanner.RawTextCost : recipe.Cost);
                    foreach (KeyValuePair<string, string> output in recipe.To)
                    {
                        // A program that converts a document without text would only make an empty file.
                        bool isTextSourceValid = textSource <= TextSource.Content || output.Key != "txt" || recipe.IsRaw || recipe.TextSource == TextSource.Recognition;
                        if (!isTextSourceValid || output.Key == format || (recipe.Final && output.Key != target) || (costs.TryGetValue(output.Key, out int knownCost) && knownCost <= cost))
                        {
                            continue;
                        }

                        costs[output.Key] = cost;
                        lastSteps[output.Key] = new ConversionRouteStep(
                            recipe,
                            format,
                            inputFormatName,
                            output.Key == target ? outputExtension : output.Key,
                            output.Value);
                    }
                }
            }

            List<ConversionRouteStep> steps = new List<ConversionRouteStep>();
            for (string format = target; format != source; format = lastSteps[format].InputExtension)
            {
                steps.Insert(0, lastSteps[format]);
            }

            return new ConversionRoute(steps);
        }
    }
}

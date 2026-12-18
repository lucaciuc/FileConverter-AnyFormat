// <copyright file="FormatCatalog.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionEngine
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;

    using FileConverter.ConversionJobs;

    /// <summary>
    /// Lists the formats that File Converter supports, with its dedicated jobs or with the recipes.
    /// </summary>
    public static class FormatCatalog
    {
        /// <summary>
        /// The category of the output formats that the recipes can't create: the files are only renamed.
        /// </summary>
        public const string RenamedCopyCategory = "Renamed copy";

        private const int MaximumNumberOfExtensionsInDescription = 6;

        private static readonly Dictionary<string, OutputType> DedicatedOutputTypes = Enum.GetValues(typeof(OutputType)).Cast<OutputType>()
            .Where(outputType => outputType != OutputType.None && outputType != OutputType.Other)
            .ToDictionary(outputType => outputType.ToString().ToLowerInvariant());

        // The categories in the order of the settings window. The other ones follow.
        private static readonly string[] MainCategories =
        {
            Helpers.InputCategoryNames.Audio,
            Helpers.InputCategoryNames.Video,
            Helpers.InputCategoryNames.Image,
            Helpers.InputCategoryNames.AnimatedImage,
            Helpers.InputCategoryNames.Document,
        };

        private static readonly Regex ValidExtensionRegex = new Regex("^[a-z0-9][a-z0-9_+~-]{0,19}$");

        private static readonly Lazy<Dictionary<string, string>> LazyCategories = new Lazy<Dictionary<string, string>>(FormatCatalog.ComputeCategories);

        private static readonly ConcurrentDictionary<string, SortedSet<string>> InputExtensionsByOutputExtension = new ConcurrentDictionary<string, SortedSet<string>>();

        public static OutputType GetOutputType(string extension)
        {
            return FormatCatalog.DedicatedOutputTypes.TryGetValue(extension, out OutputType outputType) ? outputType : OutputType.Other;
        }

        public static string GetCategory(string extension)
        {
            string category = Helpers.GetExtensionCategory(extension);
            if (category != Helpers.InputCategoryNames.Misc)
            {
                return category;
            }

            return FormatCatalog.LazyCategories.Value.TryGetValue(extension, out category) ? category : Helpers.InputCategoryNames.Misc;
        }

        /// <summary>
        /// Get every output format, sorted by category. The ones that have their own settings come first.
        /// </summary>
        /// <returns>The extensions.</returns>
        public static IEnumerable<string> GetOutputExtensions()
        {
            return FormatCatalog.DedicatedOutputTypes.Keys
                .Union(RoutePlanner.Instance.RecipeBook.Recipes.SelectMany(recipe => recipe.To.Keys))
                .OrderBy(FormatCatalog.GetCategoryOrder)
                .ThenBy(extension => FormatCatalog.GetCategory(extension), StringComparer.Ordinal)
                .ThenBy(extension => FormatCatalog.DedicatedOutputTypes.ContainsKey(extension) ? 0 : 1)
                .ThenBy(extension => extension, StringComparer.Ordinal);
        }

        /// <summary>
        /// Get every format that can be converted to an output format, sorted by category.
        /// </summary>
        /// <param name="outputExtension">The extension of the converted files.</param>
        /// <returns>The extensions.</returns>
        public static IEnumerable<string> GetInputExtensions(string outputExtension)
        {
            return FormatCatalog.GetInputExtensionSet(outputExtension)
                .OrderBy(FormatCatalog.GetCategoryOrder)
                .ThenBy(extension => FormatCatalog.GetCategory(extension), StringComparer.Ordinal);
        }

        /// <summary>
        /// Check whether a text can be the extension of the output files, even if it is not a known format.
        /// </summary>
        /// <param name="extension">The text.</param>
        /// <returns>Returns true if it is a valid extension.</returns>
        public static bool IsValidExtension(string extension) => FormatCatalog.ValidExtensionRegex.IsMatch(extension);

        public static bool IsOutputFormatKnown(string extension)
        {
            return FormatCatalog.DedicatedOutputTypes.ContainsKey(extension) || RoutePlanner.Instance.RecipeBook.IsOutputFormatKnown(extension);
        }

        /// <summary>
        /// Describe the files that can be converted to an output format, for the explorer extension.
        /// </summary>
        /// <param name="outputExtension">The extension of the converted files.</param>
        /// <returns>The extensions, * if the other files can be converted too, and -extension if it must not be converted.</returns>
        public static string GetReachableInputTypes(string outputExtension)
        {
            SortedSet<string> extensions = FormatCatalog.GetInputExtensionSet(outputExtension);
            IEnumerable<string> result = FormatCatalog.GetInputExtensions(outputExtension);
            if (RoutePlanner.Instance.RecipeBook.CanConvertAnyFile(outputExtension))
            {
                result = result.Concat(new[] { ConversionPreset.AllInputTypes });
            }

            if (!extensions.Contains(outputExtension))
            {
                result = result.Concat(new[] { "-" + outputExtension });
            }

            return string.Join(" ", result);
        }

        public static bool CanConvert(string inputExtension, string outputExtension)
        {
            return FormatCatalog.GetInputExtensionSet(outputExtension).Contains(inputExtension);
        }

        /// <summary>
        /// Describe the routes that the files of a preset follow.
        /// </summary>
        /// <param name="preset">The preset.</param>
        /// <returns>A line for each route, or an empty string if the files are all converted directly by a dedicated job.</returns>
        public static string DescribeRoutes(ConversionPreset preset)
        {
            if (preset.InputTypes == null)
            {
                return string.Empty;
            }

            // Gather the input formats that go through the same steps.
            IEnumerable<string> inputExtensions = preset.IsForAllInputTypes ? FormatCatalog.GetInputExtensions(preset.OutputExtension) : preset.InputTypes;
            var routes = inputExtensions
                .Where(extension => !ConversionJobFactory.HasDedicatedJob(preset.OutputType, extension))
                .Select(extension => new { Extension = extension, Steps = FormatCatalog.DescribeSteps(extension, preset.OutputExtension) })
                .Where(route => route.Steps != null)
                .GroupBy(route => route.Steps, route => route.Extension);

            IEnumerable<string> descriptions = routes.Select(route =>
            {
                string extensions = string.Join(", ", route.Take(FormatCatalog.MaximumNumberOfExtensionsInDescription));
                int hiddenExtensionsCount = route.Count() - FormatCatalog.MaximumNumberOfExtensionsInDescription;
                return extensions + (hiddenExtensionsCount > 0 ? $"... (+{hiddenExtensionsCount})" : string.Empty) + route.Key;
            });

            if (preset.IsForAllInputTypes)
            {
                descriptions = descriptions.Concat(new[] { Properties.Resources.OtherFiles + FormatCatalog.DescribeSteps(string.Empty, preset.OutputExtension) });
            }

            return string.Join("\n", descriptions);
        }

        private static string DescribeSteps(string inputExtension, string outputExtension)
        {
            ConversionRoute route = RoutePlanner.Instance.FindRoute(inputExtension, outputExtension);
            return route == null ? null : string.Concat(route.Steps.Select(step => $" \u2192 {step.OutputExtension} ({step.Recipe.Name})"));
        }

        private static SortedSet<string> GetInputExtensionSet(string outputExtension)
        {
            return FormatCatalog.InputExtensionsByOutputExtension.GetOrAdd(outputExtension ?? string.Empty, extension =>
            {
                SortedSet<string> extensions = new SortedSet<string>(RoutePlanner.Instance.RecipeBook.GetInputExtensions(extension), StringComparer.Ordinal);
                OutputType outputType = FormatCatalog.GetOutputType(extension);
                extensions.UnionWith(Helpers.CompatibleInputExtensions.Where(inputExtension => Helpers.IsOutputTypeCompatibleWithCategory(outputType, Helpers.GetExtensionCategory(inputExtension))));
                return extensions;
            });
        }

        private static int GetCategoryOrder(string extension)
        {
            int index = Array.IndexOf(FormatCatalog.MainCategories, FormatCatalog.GetCategory(extension));
            return index >= 0 ? index : FormatCatalog.MainCategories.Length;
        }

        private static Dictionary<string, string> ComputeCategories()
        {
            RecipeBook recipeBook = RoutePlanner.Instance.RecipeBook;
            Dictionary<string, string> categories = new Dictionary<string, string>();
            foreach (Recipe recipe in recipeBook.Recipes.Where(recipe => recipe.Category != null))
            {
                foreach (string extension in recipe.From.Keys.Concat(recipe.To.Keys))
                {
                    if (!categories.ContainsKey(extension))
                    {
                        categories.Add(extension, recipe.Category);
                    }
                }
            }

            foreach (KeyValuePair<string, string> alias in recipeBook.Aliases)
            {
                if (!categories.ContainsKey(alias.Key) && categories.TryGetValue(alias.Value, out string category))
                {
                    categories.Add(alias.Key, category);
                }
            }

            return categories;
        }
    }
}

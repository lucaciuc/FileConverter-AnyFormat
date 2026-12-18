// <copyright file="RecipeBook.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionEngine
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Xml.Serialization;

    using FileConverter.ConversionJobs;

    /// <summary>
    /// The conversions that the bundled programs can do, loaded from Recipes.xml.
    /// </summary>
    [XmlRoot("Recipes")]
    public class RecipeBook : FileConverter.IXmlSerializable
    {
        private static readonly char[] Separators = { ' ', '\r', '\n', '\t' };

        private readonly Dictionary<string, string> canonicalExtensions = new Dictionary<string, string>();
        private readonly ConcurrentDictionary<Recipe, bool> recipeAvailability = new ConcurrentDictionary<Recipe, bool>();
        private readonly ConcurrentDictionary<ConversionJob_Office.ApplicationName, bool> officeAvailability = new ConcurrentDictionary<ConversionJob_Office.ApplicationName, bool>();

        public static string ToolsDirectory => Path.Combine(RecipeBook.ApplicationDirectory, "Tools");

        /// <summary>
        /// Gets or sets the extensions that are another name of the same format (alias=extension).
        /// </summary>
        [XmlElement("Aliases")]
        public string SerializableAliases
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the formats a route can go through.
        /// </summary>
        [XmlElement("Intermediates")]
        public string SerializableIntermediates
        {
            get;
            set;
        }

        [XmlElement("Recipe")]
        public Recipe[] Recipes
        {
            get;
            set;
        }

        /// <summary>
        /// Gets the extensions of the files that the recipes can create, without the aliases.
        /// </summary>
        [XmlIgnore]
        public HashSet<string> OutputExtensions
        {
            get;
            private set;
        }

        [XmlIgnore]
        public HashSet<string> Intermediates
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets the extensions that are another name of the same format, and the main extension of this format.
        /// </summary>
        [XmlIgnore]
        public IReadOnlyDictionary<string, string> Aliases => this.canonicalExtensions;

        private static string ApplicationDirectory => Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);

        public static RecipeBook Load()
        {
            XmlHelpers.LoadFromFile("Recipes", Path.Combine(RecipeBook.ApplicationDirectory, "Recipes.xml"), out RecipeBook book);
            return book;
        }

        public void OnDeserializationComplete()
        {
            foreach (string alias in this.SerializableAliases.Split(RecipeBook.Separators, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] aliasAndExtension = alias.Split('=');
                this.canonicalExtensions.Add(aliasAndExtension[0], aliasAndExtension[1]);
            }

            this.Intermediates = new HashSet<string>(this.SerializableIntermediates.Split(RecipeBook.Separators, StringSplitOptions.RemoveEmptyEntries));

            foreach (Recipe recipe in this.Recipes)
            {
                recipe.Initialize(this.GetCanonicalExtension);
            }

            this.OutputExtensions = new HashSet<string>(this.Recipes.SelectMany(recipe => recipe.To.Keys));
        }

        public string GetCanonicalExtension(string extension)
        {
            return this.canonicalExtensions.TryGetValue(extension, out string canonicalExtension) ? canonicalExtension : extension;
        }

        /// <summary>
        /// Check whether the recipes can create a format. Otherwise the files are only renamed.
        /// </summary>
        /// <param name="extension">The extension of the format.</param>
        /// <returns>Returns true if the recipes know the format.</returns>
        public bool IsOutputFormatKnown(string extension) => this.OutputExtensions.Contains(this.GetCanonicalExtension(extension));

        /// <summary>
        /// Check whether any file can be converted to an output format without using its raw data.
        /// </summary>
        /// <param name="outputExtension">The extension of the converted files.</param>
        /// <returns>Returns true if any file can be converted.</returns>
        public bool CanConvertAnyFile(string outputExtension)
        {
            string target = this.GetCanonicalExtension(outputExtension);
            return !this.IsOutputFormatKnown(target) || this.Recipes.Any(recipe => recipe.AcceptsAnyFile && !recipe.IsRaw && recipe.To.ContainsKey(target));
        }

        /// <summary>
        /// Find every known extension from which there is a route to an output format, whether the programs are available or not.
        /// The routes that use the raw data of the files don't count.
        /// </summary>
        /// <param name="outputExtension">The extension of the converted files.</param>
        /// <returns>The extensions, including the aliases.</returns>
        public HashSet<string> GetInputExtensions(string outputExtension)
        {
            string target = this.GetCanonicalExtension(outputExtension);
            bool canConvertAnyFile = this.CanConvertAnyFile(target);
            HashSet<string> result = new HashSet<string>(this.Recipes
                .Where(recipe => canConvertAnyFile || recipe.To.ContainsKey(target))
                .SelectMany(recipe => recipe.From.Keys));

            // Walk the routes backward from the output format.
            Queue<string> formatsToVisit = new Queue<string>(result.Where(this.Intermediates.Contains));
            while (formatsToVisit.Count > 0)
            {
                string format = formatsToVisit.Dequeue();
                foreach (string extension in this.Recipes.Where(recipe => !recipe.Final && recipe.To.ContainsKey(format)).SelectMany(recipe => recipe.From.Keys))
                {
                    if (result.Add(extension) && this.Intermediates.Contains(extension))
                    {
                        formatsToVisit.Enqueue(extension);
                    }
                }
            }

            result.Add(target);
            result.UnionWith(this.canonicalExtensions.Where(alias => result.Contains(alias.Value)).Select(alias => alias.Key).ToList());
            result.Remove(outputExtension);
            return result;
        }

        /// <summary>
        /// Check whether the programs that a recipe needs are available on this computer.
        /// </summary>
        /// <param name="recipe">The recipe.</param>
        /// <param name="inputExtension">The extension of the file to convert.</param>
        /// <returns>Returns true if the recipe can be used.</returns>
        public bool IsAvailable(Recipe recipe, string inputExtension)
        {
            if (recipe.Engine == RecipeEngine.Dedicated)
            {
                ConversionJob_Office.ApplicationName application = Helpers.GetOfficeApplicationCompatibleWithExtension(inputExtension);
                return application == ConversionJob_Office.ApplicationName.None ||
                    this.officeAvailability.GetOrAdd(application, Helpers.IsMicrosoftOfficeApplicationAvailable);
            }

            return this.recipeAvailability.GetOrAdd(
                recipe,
                key => key.Commands == null || key.Commands.All(command => File.Exists(Path.Combine(RecipeBook.ToolsDirectory, command.Program))));
        }
    }
}

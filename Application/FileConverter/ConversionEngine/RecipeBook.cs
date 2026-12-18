// <copyright file="RecipeBook.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionEngine
{
    using System;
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

        [XmlIgnore]
        public HashSet<string> Intermediates
        {
            get;
            private set;
        }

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
        }

        public string GetCanonicalExtension(string extension)
        {
            return this.canonicalExtensions.TryGetValue(extension, out string canonicalExtension) ? canonicalExtension : extension;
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
                return application == ConversionJob_Office.ApplicationName.None || Helpers.IsMicrosoftOfficeApplicationAvailable(application);
            }

            return recipe.Commands == null || recipe.Commands.All(command => File.Exists(Path.Combine(RecipeBook.ToolsDirectory, command.Program)));
        }
    }
}

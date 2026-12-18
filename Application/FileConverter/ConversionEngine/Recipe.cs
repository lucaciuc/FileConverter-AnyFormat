// <copyright file="Recipe.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ConversionEngine
{
    using System;
    using System.Collections.Generic;
    using System.Xml.Serialization;

    public enum RecipeEngine
    {
        /// <summary>
        /// Run the commands of the recipe.
        /// </summary>
        Command,

        /// <summary>
        /// Use the conversion jobs that have their own settings (see <see cref="ConversionJobs.ConversionJobFactory.CreateDedicatedJob"/>).
        /// </summary>
        Dedicated,

        /// <summary>
        /// Use the ImageMagick library.
        /// </summary>
        ImageMagick,

        /// <summary>
        /// Use the Assimp library.
        /// </summary>
        Assimp,

        /// <summary>
        /// Copy the file (the input is already a valid file of the output format).
        /// </summary>
        Copy,
    }

    /// <summary>
    /// Describes which conversions a program can do, and how to run it. See Recipes.xml.
    /// </summary>
    public class Recipe
    {
        [XmlAttribute]
        public string Name
        {
            get;
            set;
        }

        [XmlAttribute]
        public RecipeEngine Engine
        {
            get;
            set;
        }

        [XmlAttribute]
        public int Cost
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the category in which the settings window shows the formats of the recipe.
        /// </summary>
        [XmlAttribute]
        public string Category
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets a value indicating whether a route must end with this recipe, because its result can't usefully be converted
        /// further (a pdf that only contains a picture has no text for example).
        /// </summary>
        [XmlAttribute]
        public bool Final
        {
            get;
            set;
        }

        [XmlAttribute]
        public bool CopyInput
        {
            get;
            set;
        }

        [XmlElement("From")]
        public string SerializableFrom
        {
            get;
            set;
        }

        [XmlElement("To")]
        public string SerializableTo
        {
            get;
            set;
        }

        [XmlElement("Command")]
        public RecipeCommand[] Commands
        {
            get;
            set;
        }

        /// <summary>
        /// Gets the supported input extensions, with the name the program gives to each of them.
        /// </summary>
        [XmlIgnore]
        public Dictionary<string, string> From
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets the supported output extensions, with the name the program gives to each of them.
        /// </summary>
        [XmlIgnore]
        public Dictionary<string, string> To
        {
            get;
            private set;
        }

        public void Initialize(Func<string, string> getCanonicalExtension)
        {
            this.From = Recipe.ParseFormats(this.SerializableFrom, getCanonicalExtension);
            this.To = Recipe.ParseFormats(this.SerializableTo, getCanonicalExtension);
        }

        private static Dictionary<string, string> ParseFormats(string formats, Func<string, string> getCanonicalExtension)
        {
            Dictionary<string, string> result = new Dictionary<string, string>();
            foreach (string format in formats.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] extensionAndName = format.Split(new[] { '=' }, 2);
                string extension = getCanonicalExtension(extensionAndName[0]);
                if (!result.ContainsKey(extension))
                {
                    result.Add(extension, extensionAndName[extensionAndName.Length - 1]);
                }
            }

            return result;
        }
    }

    public class RecipeCommand
    {
        [XmlAttribute]
        public string Program
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets a value indicating whether the program writes the converted file on its standard output.
        /// </summary>
        [XmlAttribute]
        public bool WritesToStandardOutput
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the pattern of the files of the working folder for which the command must be run, one by one.
        /// </summary>
        [XmlAttribute]
        public string ForEach
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets an environment variable to set for the program (NAME=value).
        /// </summary>
        [XmlAttribute]
        public string Environment
        {
            get;
            set;
        }

        [XmlText]
        public string Arguments
        {
            get;
            set;
        }
    }
}

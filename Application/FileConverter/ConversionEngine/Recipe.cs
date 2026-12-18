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

        /// <summary>
        /// Separate the lines and columns of a text (see <see cref="TextFormats"/>).
        /// </summary>
        Table,

        /// <summary>
        /// Show the lines of a text one after the other (see <see cref="TextFormats"/>).
        /// </summary>
        Subtitles,

        /// <summary>
        /// Draw a 3D model (see <see cref="Model3D"/>).
        /// </summary>
        ModelPicture,

        /// <summary>
        /// Write the dimensions of a 3D model (see <see cref="Model3D"/>).
        /// </summary>
        ModelText,

        /// <summary>
        /// Convert the brightness of a picture to heights (see <see cref="Model3D"/>).
        /// </summary>
        Relief,

        /// <summary>
        /// Put a picture in a web page (see <see cref="TextFormats"/>).
        /// </summary>
        PicturePage,

        /// <summary>
        /// Take the bytes of the file for samples (see <see cref="RawData"/>).
        /// </summary>
        RawSound,

        /// <summary>
        /// Take the bytes of the file for pixels (see <see cref="RawData"/>).
        /// </summary>
        RawPicture,

        /// <summary>
        /// Write the value of the bytes of the file, unless they are text (see <see cref="RawData"/>).
        /// </summary>
        RawText,
    }

    /// <summary>
    /// Where the text of a file comes from, from the most to the least reliable.
    /// </summary>
    public enum TextSource
    {
        /// <summary>
        /// The recipe does not look for text, or always finds some.
        /// </summary>
        Any,

        /// <summary>
        /// The text that the file contains.
        /// </summary>
        Content,

        /// <summary>
        /// The text recognized in a picture or in a sound.
        /// </summary>
        Recognition,

        /// <summary>
        /// The raw data of the file.
        /// </summary>
        RawData,
    }

    /// <summary>
    /// Describes which conversions a program can do, and how to run it. See Recipes.xml.
    /// </summary>
    public class Recipe
    {
        private const string AnyExtension = "*";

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

        /// <summary>
        /// Gets or sets a value indicating whether the commands accept paths with any character: the files keep their name.
        /// </summary>
        [XmlAttribute]
        public bool UnicodePaths
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets a value indicating whether the recipe gathers all the files of the previous step, in the content folder of
        /// its working folder.
        /// </summary>
        [XmlAttribute]
        public bool Merge
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets where the recipe finds text that the file may not contain. If there is none, the conversion takes another
        /// route that uses the next source.
        /// </summary>
        [XmlAttribute]
        public TextSource TextSource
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

        /// <summary>
        /// Gets a value indicating whether the recipe converts any file, even if its extension is unknown.
        /// </summary>
        [XmlIgnore]
        public bool AcceptsAnyFile => this.SerializableFrom.Trim() == Recipe.AnyExtension;

        /// <summary>
        /// Gets a value indicating whether the recipe ignores the meaning of the file: it is only used as a last resort.
        /// </summary>
        [XmlIgnore]
        public bool IsRaw => this.Engine == RecipeEngine.RawSound || this.Engine == RecipeEngine.RawPicture || this.Engine == RecipeEngine.RawText;

        public void Initialize(Func<string, string> getCanonicalExtension)
        {
            this.From = this.AcceptsAnyFile ? new Dictionary<string, string>() : Recipe.ParseFormats(this.SerializableFrom, getCanonicalExtension);
            this.To = Recipe.ParseFormats(this.SerializableTo, getCanonicalExtension);
        }

        /// <summary>
        /// Get the name that the program gives to an input format.
        /// </summary>
        /// <param name="extension">The extension of the input format.</param>
        /// <param name="name">The name.</param>
        /// <returns>Returns true if the recipe can convert this format.</returns>
        public bool TryGetInputFormatName(string extension, out string name)
        {
            name = extension;
            return this.AcceptsAnyFile || this.From.TryGetValue(extension, out name);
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

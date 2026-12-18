// <copyright file="PresetDefinition.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverterExtension
{
    using System.Collections.Generic;
    using System.Xml.Serialization;

    [XmlRoot("ConversionPreset")]
    [XmlType("ConversionPreset")]
    public class PresetReference
    {
        private const string AllInputTypes = "*";

        private string fullName;
        private HashSet<string> reachableInputTypes;

        private PresetReference()
        {
        }

        [XmlAttribute("Name")]
        public string FullName
        {
            get => this.fullName;
            set
            {
                this.fullName = value;

                if (!string.IsNullOrEmpty(this.fullName))
                {
                    string[] folders = this.fullName.Split('/');
                    if (folders.Length > 0)
                    {
                        this.Name = folders[folders.Length - 1];
                        System.Array.Resize(ref folders, folders.Length - 1);
                        this.Folders = folders;
                    }
                }
            }
        }

        [XmlElement]
        public string[] InputTypes
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets every extension that can be converted, when the preset is for all of them (see FormatCatalog.GetReachableInputTypes).
        /// </summary>
        [XmlElement]
        public string ReachableInputTypes
        {
            get;
            set;
        }

        [XmlIgnore]
        public string Name
        {
            get;
            private set;
        }

        [XmlIgnore]
        public string[] Folders
        {
            get;
            private set;
        }

        /// <summary>
        /// Check whether the preset can convert a file, with a real conversion or from its raw data.
        /// </summary>
        /// <param name="extension">The extension of the file.</param>
        /// <returns>Returns true if the preset can convert the file.</returns>
        public bool IsCompatibleWith(string extension) => this.HasConversionFrom(extension) || (this.Contains(AllInputTypes) && !this.IsExcluded(extension));

        /// <summary>
        /// Check whether there is a real conversion from a format to the output format of the preset.
        /// </summary>
        /// <param name="extension">The extension of the file.</param>
        /// <returns>Returns true if there is one.</returns>
        public bool HasConversionFrom(string extension)
        {
            return this.Contains(extension) || this.GetReachableInputTypes().Contains(extension) ||
                (this.GetReachableInputTypes().Contains(AllInputTypes) && !this.IsExcluded(extension));
        }

        private bool Contains(string inputType) => this.InputTypes != null && System.Array.IndexOf(this.InputTypes, inputType) >= 0;

        private bool IsExcluded(string extension) => this.GetReachableInputTypes().Contains("-" + extension);

        private HashSet<string> GetReachableInputTypes()
        {
            if (this.reachableInputTypes == null)
            {
                this.reachableInputTypes = new HashSet<string>(this.ReachableInputTypes?.Split(' ') ?? new string[0]);
            }

            return this.reachableInputTypes;
        }
    }
}

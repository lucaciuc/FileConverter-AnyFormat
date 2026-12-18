// <copyright file="OutputTypeViewModel.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ViewModels
{
    using FileConverter.ConversionEngine;

    public class OutputTypeViewModel 
    {
        public OutputTypeViewModel(string extension)
        {
            this.Extension = extension;
            this.Name = char.ToUpperInvariant(extension[0]) + extension.Substring(1);
            this.Category = FormatCatalog.IsOutputFormatKnown(extension) ? FormatCatalog.GetCategory(extension) : FormatCatalog.RenamedCopyCategory;
        }

        public string Extension
        {
            get;
        }

        public string Name
        {
            get;
        }

        public string Category
        {
            get;
            set;
        }

        public override bool Equals(object other)
        {
            OutputTypeViewModel outputTypeViewModel = other as OutputTypeViewModel;

            return outputTypeViewModel?.Extension == this.Extension;
        }

        public override int GetHashCode()
        {
            return this.Extension.GetHashCode();
        }
    }
}
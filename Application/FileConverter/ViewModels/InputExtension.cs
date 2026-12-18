// <copyright file="InputExtension.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ViewModels
{
    using CommunityToolkit.Mvvm.ComponentModel;
    using CommunityToolkit.Mvvm.DependencyInjection;

    public class InputExtension : ObservableObject
    {
        private string name;

        public InputExtension(string name)
        {
            this.Name = name;
        }

        public string Name
        {
            get => this.name;

            set
            {
                this.name = value;
                this.OnPropertyChanged();
            }
        }

        public bool IsChecked
        {
            get
            {
                SettingsViewModel settingsViewModel = Ioc.Default.GetRequiredService<SettingsViewModel>();
                PresetNode selectedPreset = settingsViewModel.SelectedPreset;
                if (selectedPreset == null)
                {
                    return false;
                }

                return selectedPreset.Preset.IsForAllInputTypes || selectedPreset.Preset.InputTypes.Contains(this.name);
            }

            set
            {
                SettingsViewModel settingsViewModel = Ioc.Default.GetRequiredService<SettingsViewModel>();
                PresetNode selectedPreset = settingsViewModel.SelectedPreset;

                if (value)
                {
                    selectedPreset?.Preset.AddInputType(this.name);
                }
                else
                {
                    selectedPreset?.Preset.RemoveInputType(this.name);
                }

                this.OnPropertyChanged(nameof(this.IsChecked));
            }
        }

        internal void OnCategoryChanged()
        {
            this.OnPropertyChanged(nameof(this.IsChecked));
        }
    }
}
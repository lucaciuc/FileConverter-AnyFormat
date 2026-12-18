// <copyright file="SettingsViewModel.cs" company="AAllard">License: http://www.gnu.org/licenses/gpl.html GPL version 3.</copyright>

namespace FileConverter.ViewModels
{
    using System;
    using System.IO;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.Globalization;
    using System.Linq;
    using System.Windows.Data;
    using System.Windows.Input;

    using Microsoft.Win32;
    
    using CommunityToolkit.Mvvm.ComponentModel;
    using CommunityToolkit.Mvvm.DependencyInjection;
    using CommunityToolkit.Mvvm.Input;

    using FileConverter.Annotations;
    using FileConverter.ConversionEngine;
    using FileConverter.Services;
    using FileConverter.Views;

    /// <summary>
    /// This class contains properties that the settings View can data bind to.
    /// </summary>
    public class SettingsViewModel : ObservableRecipient, IDataErrorInfo
    {
        private string outputFormatSearch = string.Empty;
        private PresetFolderNode presetsRootFolder;
        private PresetFolderNode selectedFolder;
        private PresetNode selectedPreset;
        private Settings settings;
        private bool displaySeeChangeLogLink = true;

        private RelayCommand<string> openUrlCommand;
        private RelayCommand getChangeLogContentCommand;
        private RelayCommand createFolderCommand;
        private RelayCommand newPresetCommand;
        private RelayCommand duplicatePresetCommand;
        private RelayCommand importPresetCommand;
        private RelayCommand exportPresetCommand;
        private RelayCommand removePresetCommand;
        private RelayCommand saveCommand;
        private RelayCommand<CancelEventArgs> closeCommand;

        private ListCollectionView outputTypes;
        private CultureInfo[] supportedCultures;
        private Helpers.HardwareAccelerationMode[] hardwareAccelerationModes = { Helpers.HardwareAccelerationMode.Off, Helpers.HardwareAccelerationMode.CUDA, Helpers.HardwareAccelerationMode.AMF };

        public event Action OnPresetCreated;
        public event Action OnFolderCreated;

        /// <summary>
        /// Initializes a new instance of the SettingsViewModel class.
        /// </summary>
        public SettingsViewModel()
        {
            this.getChangeLogContentCommand = new RelayCommand(this.DownloadChangeLogAction);
            this.openUrlCommand = new RelayCommand<string>((url) => Process.Start(url));
            this.createFolderCommand = new RelayCommand(this.CreateFolder);
            this.newPresetCommand = new RelayCommand(() => this.AddNewPreset(false));
            this.duplicatePresetCommand = new RelayCommand(() => this.AddNewPreset(true), this.CanDuplicateSelectedPreset);
            this.importPresetCommand = new RelayCommand(this.ImportPreset);
            this.exportPresetCommand = new RelayCommand(this.ExportSelectedPreset, this.CanExportSelectedPreset);
            this.removePresetCommand = new RelayCommand(this.RemoveSelectedPreset, this.CanRemoveSelectedPreset);
            this.saveCommand = new RelayCommand(this.SaveSettings, this.CanSaveSettings);
            this.closeCommand = new RelayCommand<CancelEventArgs>(this.CloseSettings);

            ISettingsService settingsService = Ioc.Default.GetRequiredService<ISettingsService>();
            this.Settings = settingsService.Settings;

            List<OutputTypeViewModel> outputTypeViewModels = FormatCatalog.GetOutputExtensions().Select(extension => new OutputTypeViewModel(extension)).ToList();
            this.outputTypes = new ListCollectionView(outputTypeViewModels);
            this.outputTypes.GroupDescriptions.Add(new PropertyGroupDescription("Category"));

            this.SupportedCultures = Helpers.GetSupportedCultures().ToArray();

            this.InitializePresetFolders();
        }

        /// <summary>
        /// Gets the formats that can be converted to the output format of the selected preset.
        /// </summary>
        public IEnumerable<InputExtensionCategory> InputCategories
        {
            get
            {
                List<InputExtensionCategory> categories = new List<InputExtensionCategory>();
                if (this.SelectedPreset == null)
                {
                    return categories;
                }

                foreach (string extension in FormatCatalog.GetInputExtensions(this.SelectedPreset.Preset.OutputExtension))
                {
                    string categoryName = FormatCatalog.GetCategory(extension);
                    InputExtensionCategory category = categories.Find(match => match.Name == categoryName);
                    if (category == null)
                    {
                        category = new InputExtensionCategory(categoryName);
                        categories.Add(category);
                    }

                    category.AddExtension(extension);
                }

                foreach (InputExtensionCategory category in categories)
                {
                    category.IsExpanded = !this.SelectedPreset.Preset.IsForAllInputTypes && category.IsChecked != false;
                }

                return categories;
            }
        }

        /// <summary>
        /// Gets or sets the text typed to find an output format.
        /// </summary>
        public string OutputFormatSearch
        {
            get => this.outputFormatSearch;

            set
            {
                this.outputFormatSearch = value;
                this.OnPropertyChanged();
                this.OnPropertyChanged(nameof(this.FoundOutputFormats));
                this.OnPropertyChanged(nameof(this.IsSearchingOutputFormat));
            }
        }

        public bool IsSearchingOutputFormat
        {
            get => !string.IsNullOrWhiteSpace(this.OutputFormatSearch);

            set
            {
                if (!value)
                {
                    this.OutputFormatSearch = string.Empty;
                }
            }
        }

        public IEnumerable<OutputTypeViewModel> FoundOutputFormats
        {
            get
            {
                if (!this.IsSearchingOutputFormat)
                {
                    return Enumerable.Empty<OutputTypeViewModel>();
                }

                string search = this.OutputFormatSearch.Trim().TrimStart('.').ToLowerInvariant();
                List<OutputTypeViewModel> formats = this.OutputTypes.SourceCollection.Cast<OutputTypeViewModel>()
                    .Where(format => format.Extension.Contains(search))
                    .OrderBy(format => format.Extension == search ? 0 : format.Extension.StartsWith(search) ? 1 : 2)
                    .ThenBy(format => format.Extension, StringComparer.Ordinal)
                    .ToList();

                // Any extension can be used.
                if (FormatCatalog.IsValidExtension(search) && formats.All(format => format.Extension != search))
                {
                    formats.Insert(FormatCatalog.IsOutputFormatKnown(search) ? 0 : formats.Count, new OutputTypeViewModel(search));
                }

                return formats;
            }
        }

        /// <summary>
        /// Gets or sets the format picked in the search results.
        /// </summary>
        public OutputTypeViewModel PickedOutputFormat
        {
            get => null;

            set
            {
                // The list selects again its item when its content changes: only take the first selection into account.
                if (value != null && this.SelectedPreset != null && this.IsSearchingOutputFormat)
                {
                    this.OutputFormatSearch = string.Empty;
                    this.AddOutputTypeIfNecessary(value.Extension);
                    this.SelectedPreset.Preset.OutputExtension = value.Extension;
                }
            }
        }

        public ICommand PickFirstOutputFormatCommand => new RelayCommand(() => this.PickedOutputFormat = this.IsSearchingOutputFormat ? this.FoundOutputFormats.FirstOrDefault() : null);

        /// <summary>
        /// Gets the description of how the files are converted, when it takes other programs than the dedicated jobs.
        /// </summary>
        public string ConversionSteps => this.SelectedPreset == null ? string.Empty : FormatCatalog.DescribeRoutes(this.SelectedPreset.Preset);

        public InputPostConversionAction[] InputPostConversionActions => new[]
                                                                             {
                                                                                 InputPostConversionAction.None,
                                                                                 InputPostConversionAction.MoveInArchiveFolder,
                                                                                 InputPostConversionAction.Delete,
                                                                             };

        public PresetFolderNode PresetsRootFolder
        {
            get => this.presetsRootFolder;

            set
            {
                this.presetsRootFolder = value;
                this.OnPropertyChanged();
            }
        }

        public AbstractTreeNode SelectedItem
        {
            get
            {
                if (this.SelectedFolder != null)
                {
                    return this.SelectedFolder;
                }

                return this.SelectedPreset;
            }

            set
            {
                if (value is PresetNode preset)
                {
                    this.SelectedPreset = preset;
                    this.SelectedFolder = null;
                }
                else if (value is PresetFolderNode folder)
                {
                    this.SelectedFolder = folder;
                    this.SelectedPreset = null;
                }
                else
                {
                    this.SelectedPreset = null;
                    this.SelectedFolder = null;
                }

                this.OnPropertyChanged();
            }
        }

        public PresetFolderNode SelectedFolder
        {
            get => this.selectedFolder;

            set
            {
                this.selectedFolder = value;

                this.OnPropertyChanged();
                this.OnPropertyChanged(nameof(this.SelectedItem));
                this.removePresetCommand?.NotifyCanExecuteChanged();
                this.exportPresetCommand?.NotifyCanExecuteChanged();
                this.duplicatePresetCommand?.NotifyCanExecuteChanged();
            }
        }

        public PresetNode SelectedPreset
        {
            get => this.selectedPreset;

            set
            {
                if (this.selectedPreset != null)
                {
                    this.selectedPreset.Preset.PropertyChanged -= this.SelectedPresetPropertyChanged;
                }

                this.selectedPreset = value;

                if (this.selectedPreset != null)
                {
                    this.selectedPreset.Preset.PropertyChanged += this.SelectedPresetPropertyChanged;
                }

                this.OnPropertyChanged();
                this.OnPropertyChanged(nameof(this.SelectedItem));
                this.OnPropertyChanged(nameof(this.InputCategories));
                this.OnPropertyChanged(nameof(this.ConversionSteps));
                this.removePresetCommand?.NotifyCanExecuteChanged();
                this.exportPresetCommand?.NotifyCanExecuteChanged();
                this.duplicatePresetCommand?.NotifyCanExecuteChanged();
            }
        }

        public Settings Settings
        {
            get => this.settings;

            set
            {
                this.settings = value;
                this.OnPropertyChanged();
            }
        }

        public CultureInfo[] SupportedCultures
        {
            get => this.supportedCultures;
            set
            {
                this.supportedCultures = value;
                this.OnPropertyChanged();
            }
        }

        public Helpers.HardwareAccelerationMode[] HardwareAccelerationModes
        {
            get => this.hardwareAccelerationModes;
            set
            {
                this.hardwareAccelerationModes = value;
                this.OnPropertyChanged();
            }
        }

        public ListCollectionView OutputTypes
        {
            get => this.outputTypes;
            set
            {
                this.outputTypes = value;
                this.OnPropertyChanged();
            }
        }
        
        public bool DisplaySeeChangeLogLink
        {
            get
            {
                return this.displaySeeChangeLogLink;
            }

            private set
            {
                this.displaySeeChangeLogLink = value;

                this.OnPropertyChanged();
            }
        }
        
        public ICommand GetChangeLogContentCommand => this.getChangeLogContentCommand;

        public ICommand OpenUrlCommand => this.openUrlCommand;

        public ICommand CreateFolderCommand => this.createFolderCommand;

        public ICommand AddNewPresetCommand => this.newPresetCommand;

        public ICommand DuplicatePresetCommand => this.duplicatePresetCommand;

        public ICommand ImportPresetCommand => this.importPresetCommand;

        public ICommand ExportPresetCommand => this.exportPresetCommand;

        public ICommand RemoveSelectedPresetCommand => this.removePresetCommand;

        public ICommand SaveCommand => this.saveCommand;

        public ICommand CloseCommand => this.closeCommand;

        public TreeViewSelectionBehavior.IsChildOfPredicate PresetsHierarchyPredicate => (object nodeA, object nodeB) =>
            {
                if (nodeA is PresetNode)
                {
                    return false;
                }

                PresetFolderNode parentFolder = nodeA as PresetFolderNode;
                Diagnostics.Debug.Assert(parentFolder != null, "Node should be a preset folder.");

                return parentFolder.IsNodeInHierarchy(nodeB as AbstractTreeNode, true);
            };

        public string Error
        {
            get
            {
                string nodeError = this.CheckErrorRecursively(this.presetsRootFolder);
                if (!string.IsNullOrEmpty(nodeError))
                {
                    return nodeError;
                }

                return string.Empty;
            }
        }

        public string this[string columnName] => this.Error;

        [NotNull]
        public string ImportDirectoryPath
        {
            get
            {
                string path = FileConverter.Registry.GetValue(FileConverter.Registry.Keys.ImportInitialFolder, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
                if (!Directory.Exists(path))
                {
                    path = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                }

                return path;
            }

            set
            {
                if (!Directory.Exists(value))
                {
                    return;
                }

                FileConverter.Registry.SetValue(FileConverter.Registry.Keys.ImportInitialFolder, value);
            }
        }

        private string CheckErrorRecursively(AbstractTreeNode node)
        {
            string nodeError = node.Error;
            if (!string.IsNullOrEmpty(nodeError))
            {
                return nodeError;
            }

            if (node is PresetFolderNode folder)
            {
                foreach (AbstractTreeNode child in folder.Children)
                {
                    nodeError = this.CheckErrorRecursively(child);
                    if (!string.IsNullOrEmpty(nodeError))
                    {
                        return nodeError;
                    }
                }
            }

            return string.Empty;
        }

        private void SelectedPresetPropertyChanged(object sender, PropertyChangedEventArgs eventArgs)
        {
            if (eventArgs.PropertyName == nameof(ConversionPreset.OutputExtension) || eventArgs.PropertyName == nameof(ConversionPreset.IsForAllInputTypes))
            {
                this.OnPropertyChanged(nameof(this.InputCategories));
            }

            if (eventArgs.PropertyName == nameof(ConversionPreset.OutputExtension) || eventArgs.PropertyName == nameof(ConversionPreset.InputTypes))
            {
                this.OnPropertyChanged(nameof(this.ConversionSteps));
            }

            this.saveCommand.NotifyCanExecuteChanged();
        }

        private void NodePropertyChanged(object sender, PropertyChangedEventArgs eventArgs)
        {
            this.saveCommand.NotifyCanExecuteChanged();
        }

        private void DownloadChangeLogAction()
        {
            IUpgradeService upgradeService = Ioc.Default.GetRequiredService<IUpgradeService>();
            upgradeService.DownloadChangeLog();
            this.DisplaySeeChangeLogLink = false;
        }

        private void InitializePresetFolders()
        {
            this.presetsRootFolder = new PresetFolderNode(null, null);
            foreach (ConversionPreset preset in this.Settings.ConversionPresets)
            {
                PresetFolderNode parent = this.presetsRootFolder;
                foreach (string folderName in preset.ParentFoldersNames)
                {
                    PresetFolderNode subFolder = parent.Children.FirstOrDefault(match => match is PresetFolderNode && ((PresetFolderNode)match).Name == folderName) as PresetFolderNode;
                    if (subFolder == null)
                    {
                        subFolder = this.CreateFolderNode(folderName, parent);
                    }

                    parent = subFolder;
                }

                this.CreatePresetNode(preset, parent);
            }

            this.OnPropertyChanged(nameof(this.PresetsRootFolder));
        }

        private void ComputePresetsParentFoldersNamesAndFillSettings(AbstractTreeNode node, List<string> folderNamesCache)
        {
            if (node is PresetFolderNode folder)
            {
                if (!string.IsNullOrEmpty(folder.Name))
                {
                    folderNamesCache.Add(folder.Name);
                }

                foreach (var child in folder.Children)
                {
                    this.ComputePresetsParentFoldersNamesAndFillSettings(child, folderNamesCache);
                }

                if (!string.IsNullOrEmpty(folder.Name))
                {
                    folderNamesCache.RemoveAt(folderNamesCache.Count - 1);
                }
            }
            else if (node is PresetNode preset)
            {
                preset.Preset.ParentFoldersNames = folderNamesCache.ToArray();
                this.settings.ConversionPresets.Add(preset.Preset);
            }
        }

        private void CloseSettings(CancelEventArgs args)
        {
            ISettingsService settingsService = Ioc.Default.GetRequiredService<ISettingsService>();
            settingsService.RevertSettings();

            // This view model outlives the window: it must not keep the settings that have just been replaced.
            this.SelectedItem = null;
            this.Settings = settingsService.Settings;
            this.InitializePresetFolders();

            INavigationService navigationService = Ioc.Default.GetRequiredService<INavigationService>();
            navigationService.Close(Pages.Settings, args != null);
        }

        private bool CanSaveSettings()
        {
            return string.IsNullOrEmpty(this.Error);
        }

        private void SaveSettings()
        {
            // Compute parent folder names.
            this.settings.ConversionPresets.Clear();
            this.ComputePresetsParentFoldersNamesAndFillSettings(this.presetsRootFolder, new List<string>());
            
            // Save changes.
            ISettingsService settingsService = Ioc.Default.GetRequiredService<ISettingsService>();
            settingsService.SaveSettings();

            INavigationService navigationService = Ioc.Default.GetRequiredService<INavigationService>();
            navigationService.Close(Pages.Settings, false);
        }

        private void CreateFolder()
        {
            PresetFolderNode parent;
            if (this.SelectedFolder != null)
            {
                parent = this.SelectedFolder;
            }
            else if (this.SelectedItem != null)
            {
                parent = this.SelectedItem.Parent;
            }
            else
            {
                parent = this.presetsRootFolder;
            }

            int insertIndex = parent.Children.IndexOf(this.SelectedItem) + 1;
            if (insertIndex < 0)
            {
                insertIndex = parent.Children.Count;
            }

            // Generate a unique folder name.
            string folderName = Properties.Resources.DefaultFolderName;
            int index = 1;
            while (parent.Children.Any(match => match is PresetFolderNode folder && folder.Name == folderName))
            {
                index++;
                folderName = $"{Properties.Resources.DefaultFolderName} ({index})";
            }

            PresetFolderNode newFolder = new PresetFolderNode(folderName, parent);

            parent.Children.Insert(insertIndex, newFolder);

            newFolder.PropertyChanged += this.NodePropertyChanged;

            this.SelectedItem = newFolder;

            this.saveCommand.NotifyCanExecuteChanged();

            this.OnFolderCreated();
        }

        private bool CanDuplicateSelectedPreset()
        {
            return this.SelectedPreset != null;
        }

        private void AddNewPreset(bool duplicate)
        {
            PresetFolderNode parent;
            if (this.SelectedFolder != null)
            {
                parent = this.SelectedFolder;
            }
            else if (this.SelectedItem != null)
            {
                parent = this.SelectedItem.Parent;
            }
            else
            {
                parent = this.presetsRootFolder;
            }

            int insertIndex = parent.Children.IndexOf(this.SelectedItem) + 1;
            if (insertIndex < 0)
            {
                insertIndex = parent.Children.Count;
            }

            // Generate a unique preset name.
            string presetName = Properties.Resources.DefaultPresetName;
            int index = 1;
            while (parent.Children.Any(match => match is PresetNode folder && folder.Preset.ShortName == presetName))
            {
                index++;
                presetName = $"{Properties.Resources.DefaultPresetName} ({index})";
            }

            // Create preset by copying the selected one.
            ConversionPreset newPreset = null;
            if (this.SelectedPreset != null && duplicate)
            {
                newPreset = new ConversionPreset(presetName, this.SelectedPreset.Preset);
            }
            else
            {
                newPreset = new ConversionPreset(presetName, OutputType.Mkv, new string[0]);
            }

            PresetNode node = new PresetNode(newPreset, parent);

            parent.Children.Insert(insertIndex, node);

            node.PropertyChanged += this.NodePropertyChanged;

            this.SelectedItem = node;

            this.OnPresetCreated.Invoke();

            this.removePresetCommand.NotifyCanExecuteChanged();
            this.saveCommand.NotifyCanExecuteChanged();
        }

        private void ImportPreset()
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Title = "Import presets",
                Filter = "Preset file (*.xml)|*.xml",
                InitialDirectory = this.ImportDirectoryPath,
            };

            if (openFileDialog.ShowDialog() == true)
            {
                if (!File.Exists(openFileDialog.FileName))
                {
                    Diagnostics.Debug.LogError("File does not exists.");
                }

                string directoryPath = Path.GetDirectoryName(openFileDialog.FileName);
                if (!string.IsNullOrEmpty(directoryPath))
                {
                    this.ImportDirectoryPath = directoryPath;
                }

                List<ConversionPreset> presetsToImport = new List<ConversionPreset>();
                XmlHelpers.LoadFromFile("Presets", openFileDialog.FileName, out presetsToImport);

                // Add imported preset to preset tree.
                bool itemSelected = false;
                foreach (ConversionPreset conversionPreset in presetsToImport)
                {
                    PresetFolderNode parent = this.PresetsRootFolder;
                    foreach (string folderName in conversionPreset.ParentFoldersNames)
                    {
                        PresetFolderNode folderNode = parent.Children.FirstOrDefault(match => match is PresetFolderNode && match.Name == folderName) as PresetFolderNode;
                        if (folderNode == null)
                        {
                            folderNode = this.CreateFolderNode(folderName, parent);

                            if (!itemSelected)
                            {
                                this.SelectedItem = folderNode;
                                itemSelected = true;
                            }
                        }

                        parent = folderNode;
                    }

                    PresetNode node = this.CreatePresetNode(conversionPreset, parent);
                    if (!itemSelected)
                    {
                        this.SelectedItem = node;
                        itemSelected = true;
                    }
                }
            }
        }

        private void ExportSelectedPreset()
        {
            SaveFileDialog saveFileDialog = new SaveFileDialog
            {
                Title = "Export selected preset or folder",
                Filter = "Preset file (*.xml)|*.xml",
                InitialDirectory = this.ImportDirectoryPath,
            };

            if (saveFileDialog.ShowDialog() == true)
            {
                string filePath = saveFileDialog.FileName;
                string directoryPath = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directoryPath))
                {
                    this.ImportDirectoryPath = directoryPath;
                }

                if (Path.GetExtension(filePath) != ".xml")
                {
                    filePath += ".xml";
                }

                this.settings.ConversionPresets.Clear();
                this.ComputePresetsParentFoldersNamesAndFillSettings(this.presetsRootFolder, new List<string>());

                List<ConversionPreset> presetsToExport = new List<ConversionPreset>();
                this.FillWithPresetsRecursively(this.SelectedItem, presetsToExport);

                XmlHelpers.SaveToFile("Presets", filePath, presetsToExport);
            }
        }

        private bool CanExportSelectedPreset()
        {
            return this.SelectedItem != null;
        }

        private void RemoveSelectedPreset()
        {
            this.SelectedItem.PropertyChanged -= this.NodePropertyChanged;

            this.SelectedItem.Parent.Children.Remove(this.SelectedItem);

            this.SelectedItem = null;

            this.removePresetCommand.NotifyCanExecuteChanged();
            this.saveCommand.NotifyCanExecuteChanged();
        }

        private bool CanRemoveSelectedPreset()
        {
            return this.SelectedItem != null;
        }

        protected override void OnDeactivated()
        {
            base.OnDeactivated();

            this.UnbindNode(this.presetsRootFolder);
        }

        private void UnbindNode(AbstractTreeNode node)
        {
            node.PropertyChanged -= this.NodePropertyChanged;

            if (node is PresetFolderNode folder)
            {
                foreach (AbstractTreeNode child in folder.Children)
                {
                    this.UnbindNode(child);
                }
            }
        }

        private void FillWithPresetsRecursively(AbstractTreeNode node, List<ConversionPreset> presets)
        {
            if (node is PresetNode presetNode)
            {
                presets.Add(presetNode.Preset);
            }
            else if (node is PresetFolderNode folder)
            {
                foreach (AbstractTreeNode childNode in folder.Children)
                {
                    this.FillWithPresetsRecursively(childNode, presets);
                }
            }
        }

        private PresetFolderNode CreateFolderNode(string folderName, PresetFolderNode parent)
        {
            PresetFolderNode subFolder = new PresetFolderNode(folderName, parent);
            parent.Children.Add(subFolder);

            subFolder.PropertyChanged += this.NodePropertyChanged;
            return subFolder;
        }

        private void AddOutputTypeIfNecessary(string extension)
        {
            List<OutputTypeViewModel> formats = (List<OutputTypeViewModel>)this.outputTypes.SourceCollection;
            OutputTypeViewModel newFormat = new OutputTypeViewModel(extension);
            if (formats.Contains(newFormat))
            {
                return;
            }

            // Keep the formats of a category together.
            int index = formats.FindLastIndex(format => format.Category == newFormat.Category);
            formats.Insert(index >= 0 ? index + 1 : formats.Count, newFormat);
            this.outputTypes.Refresh();
        }

        private PresetNode CreatePresetNode(ConversionPreset preset, PresetFolderNode parent)
        {
            this.AddOutputTypeIfNecessary(preset.OutputExtension);

            PresetNode presetNode = new PresetNode(preset, parent);
            parent.Children.Add(presetNode);

            presetNode.PropertyChanged += this.NodePropertyChanged;
            return presetNode;
        }
    }
}

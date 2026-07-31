using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.IO;
using Windows.Storage.Pickers;
using DupeGuruWinUI.Core;

namespace DupeGuruWinUI.ViewModels
{
    public partial class TargetFolderViewModel : ObservableObject
    {
        [ObservableProperty]
        private string _path = string.Empty;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsNormal))]
        [NotifyPropertyChangedFor(nameof(IsReference))]
        [NotifyPropertyChangedFor(nameof(IsExcluded))]
        private FolderState _state = FolderState.Normal;

        public bool IsNormal
        {
            get => State == FolderState.Normal;
            set { if (value) State = FolderState.Normal; }
        }

        public bool IsReference
        {
            get => State == FolderState.Reference;
            set { if (value) State = FolderState.Reference; }
        }

        public bool IsExcluded
        {
            get => State == FolderState.Excluded;
            set { if (value) State = FolderState.Excluded; }
        }

        public TargetFolderViewModel(string path, FolderState state = FolderState.Normal)
        {
            Path = path;
            State = state;
        }
    }

    public partial class MainViewModel : ObservableObject
    {
        [ObservableProperty]
        private ObservableCollection<TargetFolderViewModel> _targetFolders = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsStandardMode))]
        [NotifyPropertyChangedFor(nameof(IsMusicMode))]
        [NotifyPropertyChangedFor(nameof(IsPictureMode))]
        private ScanMode _selectedMode = ScanMode.Standard;

        public bool IsStandardMode
        {
            get => SelectedMode == ScanMode.Standard;
            set { if (value) SelectedMode = ScanMode.Standard; }
        }

        public bool IsMusicMode
        {
            get => SelectedMode == ScanMode.Music;
            set { if (value) SelectedMode = ScanMode.Music; }
        }

        public bool IsPictureMode
        {
            get => SelectedMode == ScanMode.Picture;
            set { if (value) SelectedMode = ScanMode.Picture; }
        }

        [ObservableProperty]
        private ScanType _selectedScanType = ScanType.Contents;

        [ObservableProperty]
        private int _minMatchPercentage = 80;

        [ObservableProperty]
        private bool _mixFileKind = true;

        [ObservableProperty]
        private string _minSizeInput = "0";

        [ObservableProperty]
        private string _maxSizeInput = "0";

        [ObservableProperty]
        private bool _isScanning;

        public ObservableCollection<ScanType> AvailableScanTypes
        {
            get
            {
                var types = new ObservableCollection<ScanType>();
                types.Add(ScanType.Contents);
                types.Add(ScanType.Filename);
                types.Add(ScanType.Folders);
                return types;
            }
        }

        [ObservableProperty]
        private ResultsViewModel _results = new();

        [ObservableProperty]
        private int _currentStep = 0; // 0 = Folders, 1 = Settings, 2 = Progress, 3 = Results

        [ObservableProperty]
        private ObservableCollection<string> _recentFolders = new();

        [ObservableProperty]
        private string _progressPhase = "Walking directories...";

        [ObservableProperty]
        private int _progressPercentage = 0;

        [ObservableProperty]
        private bool _progressIsIndeterminate = true;

        [ObservableProperty]
        private string _progressDetails = "Starting scanner...";

        private CancellationTokenSource? _scanCts;

        public bool HasFolders => TargetFolders.Count > 0;

        public string CurrentStepTitle
        {
            get
            {
                switch (CurrentStep)
                {
                    case 0: return "Target Folders";
                    case 1: return "Scan Settings";
                    case 2: return "Scanning";
                    case 3: return "Scan Results";
                    default: return string.Empty;
                }
            }
        }

        public string CurrentStepSubtitle
        {
            get
            {
                switch (CurrentStep)
                {
                    case 0:
                        int count = TargetFolders.Count;
                        return count == 1 ? "1 folder selected" : $"{count} folders selected";
                    case 1:
                        return "Configure matching rules and size limits";
                    case 2:
                        return "Analyzing files and finding duplicates...";
                    case 3:
                        return Results.StatsText;
                    default:
                        return string.Empty;
                }
            }
        }

        partial void OnCurrentStepChanged(int value)
        {
            OnPropertyChanged(nameof(CurrentStepTitle));
            OnPropertyChanged(nameof(CurrentStepSubtitle));
        }

        public MainViewModel()
        {
            TargetFolders.CollectionChanged += (s, e) => {
                OnPropertyChanged(nameof(HasFolders));
                OnPropertyChanged(nameof(CurrentStepSubtitle));
            };
            Results.PropertyChanged += (s, e) => {
                if (e.PropertyName == nameof(ResultsViewModel.StatsText))
                {
                    OnPropertyChanged(nameof(CurrentStepSubtitle));
                }
            };
            LoadSettings();
        }

        [ObservableProperty]
        private int _selectedThemeIndex = 0; // 0 = Default, 1 = Light, 2 = Dark

        [ObservableProperty]
        private string _globalExclusions = string.Empty;

        public void LoadSettings()
        {
            var settings = AppSettings.Load();
            SelectedMode = settings.DefaultScanMode;
            SelectedScanType = settings.DefaultScanType;
            MinMatchPercentage = settings.DefaultMinMatchPercentage;
            SelectedThemeIndex = settings.AppTheme;
            GlobalExclusions = settings.GlobalExclusions;

            RecentFolders.Clear();
            foreach (var folder in settings.RecentFolders)
            {
                if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
                {
                    RecentFolders.Add(folder);
                }
            }
        }

        public void SaveSettings()
        {
            var settings = AppSettings.Load();
            settings.DefaultScanMode = SelectedMode;
            settings.DefaultScanType = SelectedScanType;
            settings.DefaultMinMatchPercentage = MinMatchPercentage;
            settings.AppTheme = SelectedThemeIndex;
            settings.GlobalExclusions = GlobalExclusions;
            settings.RecentFolders = RecentFolders.ToList();
            settings.Save();
        }

        public void AddToRecent(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;

            var existing = RecentFolders.FirstOrDefault(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                RecentFolders.Remove(existing);
            }

            RecentFolders.Insert(0, path);

            var settings = AppSettings.Load();
            while (RecentFolders.Count > settings.MaxRecentFolders)
            {
                RecentFolders.RemoveAt(RecentFolders.Count - 1);
            }

            SaveSettings();
        }

        [RelayCommand]
        private void AddRecentFolderToTargets(string path)
        {
            if (!TargetFolders.Any(f => string.Equals(f.Path, path, StringComparison.OrdinalIgnoreCase)))
            {
                TargetFolders.Add(new TargetFolderViewModel(path));
            }
        }

        [RelayCommand]
        private void RemoveRecentFolder(string path)
        {
            RecentFolders.Remove(path);
            SaveSettings();
        }

        [RelayCommand]
        private void CancelScan()
        {
            _scanCts?.Cancel();
            ProgressPhase = "Cancelling...";
        }

        public void SetCancellationTokenSource(CancellationTokenSource cts)
        {
            _scanCts = cts;
        }

        [RelayCommand]
        private async Task AddFolderAsync()
        {
            var folderPicker = new FolderPicker();
            folderPicker.FileTypeFilter.Add("*");

            // Associate the Window Handle (HWND) for desktop apps
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
            WinRT.Interop.InitializeWithWindow.Initialize(folderPicker, hwnd);

            var folder = await folderPicker.PickSingleFolderAsync();
            if (folder != null)
            {
                // Check if directory already exists in folders list
                if (!TargetFolders.Any(f => string.Equals(f.Path, folder.Path, StringComparison.OrdinalIgnoreCase)))
                {
                    TargetFolders.Add(new TargetFolderViewModel(folder.Path));
                }
                AddToRecent(folder.Path);
            }
        }

        [RelayCommand]
        private void RemoveFolder(TargetFolderViewModel folder)
        {
            if (folder != null)
            {
                TargetFolders.Remove(folder);
            }
        }

        [RelayCommand]
        private void ClearFolders()
        {
            TargetFolders.Clear();
        }

        public long GetMinSize()
        {
            return long.TryParse(MinSizeInput, out long size) ? size : 0;
        }

        public long GetMaxSize()
        {
            return long.TryParse(MaxSizeInput, out long size) ? size : 0;
        }
    }
}

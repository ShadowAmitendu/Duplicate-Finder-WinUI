using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DupeGuruWinUI.Core;
using Windows.Storage.Pickers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Text;
using Microsoft.UI;
using Windows.UI;
using Windows.UI.Text;

namespace DupeGuruWinUI.ViewModels
{
    public abstract class ResultRowViewModel : ObservableObject
    {
    }

    public partial class GroupHeaderRowViewModel : ResultRowViewModel
    {
        [ObservableProperty]
        private string _title = string.Empty;

        public DupeGroup Group { get; }

        public GroupHeaderRowViewModel(DupeGroup group, string title)
        {
            Group = group;
            Title = title;
        }
    }

    public partial class FileRowViewModel : ResultRowViewModel
    {
        [ObservableProperty]
        private bool _isMarked;

        [ObservableProperty]
        private bool _isRef;

        [ObservableProperty]
        private bool _isAlternate;

        public DupeFile File { get; }
        public DupeGroup Group { get; }
        public string Name => File.Name;
        public string FolderPath => File.FolderPath;
        public string DisplaySize => FormatSize(File.Size);
        public string DisplayMTime => File.MTime.ToString("g");
        public string MatchPercentage => IsRef ? "Reference" : $"{Group.MatchPercentage}%";

        // UI Binding helper properties
        public bool IsNotRef => !IsRef;
        public Thickness DisplayIndent => IsRef ? new Thickness(0) : new Thickness(20, 0, 0, 0);
        public string IconGlyph
        {
            get
            {
                if (IsRef)
                {
                    return "\xE8D5"; // Star / Reference icon (filled star)
                }

                string ext = Path.GetExtension(File.Path).ToLowerInvariant();
                switch (ext)
                {
                    case ".pdf":
                        return "\xE150"; // PDF / Document outline
                    case ".mp3":
                    case ".wav":
                    case ".flac":
                    case ".m4a":
                    case ".wma":
                    case ".ogg":
                        return "\xE8D6"; // Music track
                    case ".jpg":
                    case ".jpeg":
                    case ".png":
                    case ".gif":
                    case ".bmp":
                    case ".webp":
                    case ".tiff":
                        return "\xEB9F"; // Photo / Image
                    case ".mp4":
                    case ".mkv":
                    case ".avi":
                    case ".wmv":
                    case ".mov":
                    case ".flv":
                        return "\xE714"; // Video clip
                    case ".zip":
                    case ".rar":
                    case ".7z":
                    case ".tar":
                    case ".gz":
                        return "\xE7B7"; // Archive
                    case ".txt":
                    case ".log":
                    case ".ini":
                    case ".json":
                    case ".xml":
                    case ".doc":
                    case ".docx":
                        return "\xE130"; // Text file
                    default:
                        return "\xE7C3"; // Default file icon
                }
            }
        }

        public Brush IconColor
        {
            get
            {
                if (IsRef)
                {
                    try
                    {
                        if (Application.Current != null && Application.Current.Resources.TryGetValue("SystemControlHighlightAccentBrush", out var accent))
                        {
                            return (Brush)accent;
                        }
                    }
                    catch { }
                    return new SolidColorBrush(Colors.CornflowerBlue);
                }

                string ext = Path.GetExtension(File.Path).ToLowerInvariant();
                Color color;
                switch (ext)
                {
                    case ".pdf":
                        color = ColorHelper.FromArgb(255, 229, 57, 53); // Red
                        break;
                    case ".mp3":
                    case ".wav":
                    case ".flac":
                    case ".m4a":
                    case ".wma":
                    case ".ogg":
                        color = ColorHelper.FromArgb(255, 230, 81, 0); // Orange
                        break;
                    case ".jpg":
                    case ".jpeg":
                    case ".png":
                    case ".gif":
                    case ".bmp":
                    case ".webp":
                    case ".tiff":
                        color = ColorHelper.FromArgb(255, 46, 125, 50); // Green
                        break;
                    case ".mp4":
                    case ".mkv":
                    case ".avi":
                    case ".wmv":
                    case ".mov":
                    case ".flv":
                        color = ColorHelper.FromArgb(255, 156, 39, 176); // Purple
                        break;
                    case ".zip":
                    case ".rar":
                    case ".7z":
                    case ".tar":
                    case ".gz":
                        color = ColorHelper.FromArgb(255, 255, 143, 0); // Amber
                        break;
                    case ".txt":
                    case ".log":
                    case ".ini":
                    case ".json":
                    case ".xml":
                    case ".doc":
                    case ".docx":
                        color = ColorHelper.FromArgb(255, 3, 169, 244); // Sky Blue
                        break;
                    default:
                        color = ColorHelper.FromArgb(255, 158, 158, 158); // Gray
                        break;
                }
                return new SolidColorBrush(color);
            }
        }
        public FontWeight DisplayFontWeight => IsRef ? FontWeights.SemiBold : FontWeights.Normal;
        public Brush MatchColorBrush => IsRef ? new SolidColorBrush(Colors.Gray) : new SolidColorBrush(Colors.Red);

        public Brush RowBackground
        {
            get
            {
                try
                {
                    if (IsAlternate && Application.Current != null)
                    {
                        if (Application.Current.Resources.TryGetValue("CardBackgroundFillColorSecondaryBrush", out var brush))
                        {
                            return (Brush)brush;
                        }
                    }
                }
                catch { }
                return new SolidColorBrush(Colors.Transparent);
            }
        }

        public FileRowViewModel(DupeFile file, DupeGroup group, bool isMarked = false)
        {
            File = file;
            Group = group;
            IsMarked = isMarked;
            IsRef = group.Ref == file;
        }

        public void UpdateRefStatus()
        {
            IsRef = Group.Ref == File;
        }

        private static string FormatSize(long bytes)
        {
            string[] suffixes = { "B", "KB", "MB", "GB", "TB" };
            int counter = 0;
            decimal number = bytes;
            while (Math.Round(number / 1024) >= 1)
            {
                number /= 1024;
                counter++;
            }
            return $"{number:n1} {suffixes[counter]}";
        }
    }

    public enum ResultsCategoryFilter
    {
        All,
        Code,
        Pictures,
        Music,
        Documents
    }

    public partial class ResultsViewModel : ObservableObject
    {
        [ObservableProperty]
        private ObservableCollection<ResultRowViewModel> _items = new();

        [ObservableProperty]
        private string _searchText = string.Empty;

        [ObservableProperty]
        private ResultRowViewModel? _selectedItem;

        [ObservableProperty]
        private ResultsCategoryFilter _selectedCategory = ResultsCategoryFilter.All;

        partial void OnSelectedCategoryChanged(ResultsCategoryFilter value)
        {
            RebuildList();
        }

        public bool IsFilterAll
        {
            get => SelectedCategory == ResultsCategoryFilter.All;
            set { if (value) { SelectedCategory = ResultsCategoryFilter.All; NotifyFilterProperties(); } }
        }

        public bool IsFilterCode
        {
            get => SelectedCategory == ResultsCategoryFilter.Code;
            set { if (value) { SelectedCategory = ResultsCategoryFilter.Code; NotifyFilterProperties(); } }
        }

        public bool IsFilterPictures
        {
            get => SelectedCategory == ResultsCategoryFilter.Pictures;
            set { if (value) { SelectedCategory = ResultsCategoryFilter.Pictures; NotifyFilterProperties(); } }
        }

        public bool IsFilterMusic
        {
            get => SelectedCategory == ResultsCategoryFilter.Music;
            set { if (value) { SelectedCategory = ResultsCategoryFilter.Music; NotifyFilterProperties(); } }
        }

        public bool IsFilterDocuments
        {
            get => SelectedCategory == ResultsCategoryFilter.Documents;
            set { if (value) { SelectedCategory = ResultsCategoryFilter.Documents; NotifyFilterProperties(); } }
        }

        private void NotifyFilterProperties()
        {
            OnPropertyChanged(nameof(IsFilterAll));
            OnPropertyChanged(nameof(IsFilterCode));
            OnPropertyChanged(nameof(IsFilterPictures));
            OnPropertyChanged(nameof(IsFilterMusic));
            OnPropertyChanged(nameof(IsFilterDocuments));
        }

        public Visibility IsFileSelected => SelectedItem is FileRowViewModel ? Visibility.Visible : Visibility.Collapsed;

        [ObservableProperty]
        private string _selectedFileDetails = "No file selected";

        [ObservableProperty]
        private string _referenceFileDetails = string.Empty;

        [ObservableProperty]
        private string _comparisonSummary = string.Empty;

        [ObservableProperty]
        private string _statsText = "0 groups, 0 files";

        public List<DupeGroup> AllGroups { get; private set; } = new();

        public ResultsViewModel()
        {
        }

        public void Initialize(List<DupeGroup> groups)
        {
            AllGroups = groups;
            SearchText = string.Empty;
            RebuildList();
        }

        partial void OnSearchTextChanged(string value)
        {
            RebuildList();
        }

        partial void OnSelectedItemChanged(ResultRowViewModel? value)
        {
            UpdateDetails(value);
            OnPropertyChanged(nameof(IsFileSelected));
        }

        private bool FileMatchesCategory(string path, ResultsCategoryFilter filter)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            switch (filter)
            {
                case ResultsCategoryFilter.Code:
                    return ext == ".cs" || ext == ".py" || ext == ".java" || ext == ".cpp" || ext == ".h" || ext == ".js" || ext == ".ts" || ext == ".html" || ext == ".css" || ext == ".json" || ext == ".xml" || ext == ".sh" || ext == ".ps1" || ext == ".bat";
                case ResultsCategoryFilter.Pictures:
                    return ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".gif" || ext == ".bmp" || ext == ".webp" || ext == ".tiff";
                case ResultsCategoryFilter.Music:
                    return ext == ".mp3" || ext == ".wav" || ext == ".flac" || ext == ".m4a" || ext == ".wma" || ext == ".ogg";
                case ResultsCategoryFilter.Documents:
                    return ext == ".pdf" || ext == ".doc" || ext == ".docx" || ext == ".xls" || ext == ".xlsx" || ext == ".ppt" || ext == ".pptx" || ext == ".txt" || ext == ".rtf" || ext == ".odt";
                default:
                    return false;
            }
        }

        public void RebuildList()
        {
            Items.Clear();
            int totalGroups = 0;
            int totalFiles = 0;

            for (int i = 0; i < AllGroups.Count; i++)
            {
                var group = AllGroups[i];

                // Filter by category
                bool matchesCategory = SelectedCategory == ResultsCategoryFilter.All;
                if (!matchesCategory)
                {
                    matchesCategory = group.Ordered.Any(f => FileMatchesCategory(f.Path, SelectedCategory));
                }

                if (!matchesCategory) continue;

                // Filter by search text if specified
                bool matchesSearch = string.IsNullOrEmpty(SearchText);
                if (!matchesSearch)
                {
                    matchesSearch = group.Ordered.Any(f => f.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                                                           f.Path.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
                }

                if (!matchesSearch) continue;

                totalGroups++;
                totalFiles += group.Ordered.Count;

                // Add header row
                Items.Add(new GroupHeaderRowViewModel(group, $"Group {i + 1} ({group.Ordered.Count} files, Size: {FormatSize(group.Ordered.Sum(f => f.Size))})"));

                // Add file rows
                bool isAlternate = false;
                foreach (var file in group.Ordered)
                {
                    Items.Add(new FileRowViewModel(file, group) { IsAlternate = isAlternate });
                    isAlternate = !isAlternate;
                }
            }

            StatsText = $"{totalGroups} groups, {totalFiles} files matching filter";
        }

        private void UpdateDetails(ResultRowViewModel? row)
        {
            if (row is FileRowViewModel fileRow)
            {
                var file = fileRow.File;
                var group = fileRow.Group;
                var reference = group.Ref;

                SelectedFileDetails = $"Path: {file.Path}\nSize: {FormatSize(file.Size)} ({file.Size:n0} bytes)\nModified: {file.MTime:g}";

                if (reference != null && reference != file)
                {
                    ReferenceFileDetails = $"Path: {reference.Path}\nSize: {FormatSize(reference.Size)} ({reference.Size:n0} bytes)\nModified: {reference.MTime:g}";

                    // Comparison summary
                    long sizeDiff = file.Size - reference.Size;
                    string sizeDiffText = sizeDiff == 0 ? "Same size" : (sizeDiff > 0 ? $"{FormatSize(sizeDiff)} larger" : $"{FormatSize(Math.Abs(sizeDiff))} smaller");

                    var timeDiff = file.MTime - reference.MTime;
                    string timeDiffText = timeDiff.TotalSeconds == 0 ? "Same age" : (timeDiff.TotalSeconds > 0 ? "Newer" : "Older");

                    ComparisonSummary = $"Comparison:\n- {sizeDiffText}\n- {timeDiffText}\n- Match level: {group.MatchPercentage}%";
                }
                else
                {
                    ReferenceFileDetails = "Selected file is the reference file.";
                    ComparisonSummary = string.Empty;
                }
            }
            else
            {
                SelectedFileDetails = "No file selected";
                ReferenceFileDetails = string.Empty;
                ComparisonSummary = string.Empty;
            }
        }

        [RelayCommand]
        private void MarkAll()
        {
            foreach (var item in Items.OfType<FileRowViewModel>())
            {
                if (!item.IsRef)
                {
                    item.IsMarked = true;
                }
            }
        }

        [RelayCommand]
        private void OpenFile()
        {
            if (SelectedItem is FileRowViewModel fileRow)
            {
                string path = fileRow.File.Path;
                if (System.IO.File.Exists(path))
                {
                    try
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
                    }
                    catch (Exception) { }
                }
            }
        }

        [RelayCommand]
        private void OpenFolder()
        {
            if (SelectedItem is FileRowViewModel fileRow)
            {
                string path = fileRow.File.Path;
                if (System.IO.File.Exists(path))
                {
                    try
                    {
                        System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\"");
                    }
                    catch (Exception) { }
                }
            }
        }

        [RelayCommand]
        private void MarkNone()
        {
            foreach (var item in Items.OfType<FileRowViewModel>())
            {
                item.IsMarked = false;
            }
        }

        [RelayCommand]
        private void MarkAllButFirst()
        {
            foreach (var item in Items.OfType<FileRowViewModel>())
            {
                item.IsMarked = !item.IsRef;
            }
        }

        [RelayCommand]
        private void SwitchRef()
        {
            if (SelectedItem is FileRowViewModel fileRow && !fileRow.IsRef)
            {
                var group = fileRow.Group;
                group.SwitchRef(fileRow.File);
                group.Prioritize();

                // Rebuild and reselect
                var selectedFile = fileRow.File;
                RebuildList();

                // Reselect the new ref or item
                SelectedItem = Items.OfType<FileRowViewModel>().FirstOrDefault(f => f.File == selectedFile);
            }
        }

        [RelayCommand]
        private void RecycleMarked()
        {
            var markedFiles = Items.OfType<FileRowViewModel>().Where(f => f.IsMarked).ToList();
            if (markedFiles.Count == 0) return;

            foreach (var fileRow in markedFiles)
            {
                try
                {
                    FileOperations.Recycle(fileRow.File.Path);
                    fileRow.Group.RemoveFile(fileRow.File);
                }
                catch (Exception)
                {
                    // If delete fails, keep it in group
                }
            }

            CleanGroupsAndRebuild();
        }

        [RelayCommand]
        private async Task MoveMarkedAsync()
        {
            var markedFiles = Items.OfType<FileRowViewModel>().Where(f => f.IsMarked).ToList();
            if (markedFiles.Count == 0) return;

            var folderPicker = new FolderPicker();
            folderPicker.FileTypeFilter.Add("*");
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
            WinRT.Interop.InitializeWithWindow.Initialize(folderPicker, hwnd);

            var folder = await folderPicker.PickSingleFolderAsync();
            if (folder != null)
            {
                var settings = AppSettings.Load();
                bool moveAsWhole = settings.MoveCodeProjectsAsWhole;
                bool structureDest = settings.StructureDestination;

                foreach (var fileRow in markedFiles)
                {
                    try
                    {
                        string srcPath = fileRow.File.Path;
                        bool isProject = false;
                        string? projectRoot = null;

                        if (moveAsWhole && IsCodeFile(srcPath))
                        {
                            projectRoot = FindProjectRoot(srcPath);
                            if (projectRoot != null)
                            {
                                isProject = true;
                                srcPath = projectRoot;
                            }
                        }

                        string targetBaseFolder = folder.Path;
                        if (structureDest)
                        {
                            string category = isProject ? "Code" : GetFileCategorySubfolder(fileRow.File.Path);
                            targetBaseFolder = Path.Combine(targetBaseFolder, category);
                            if (!Directory.Exists(targetBaseFolder))
                            {
                                Directory.CreateDirectory(targetBaseFolder);
                            }
                        }

                        string destName = isProject ? Path.GetFileName(projectRoot!) : fileRow.Name;
                        string destPath = Path.Combine(targetBaseFolder, destName);

                        FileOperations.Move(srcPath, destPath);
                        fileRow.Group.RemoveFile(fileRow.File);
                    }
                    catch (Exception)
                    {
                    }
                }

                CleanGroupsAndRebuild();
            }
        }

        [RelayCommand]
        private async Task CopyMarkedAsync()
        {
            var markedFiles = Items.OfType<FileRowViewModel>().Where(f => f.IsMarked).ToList();
            if (markedFiles.Count == 0) return;

            var folderPicker = new FolderPicker();
            folderPicker.FileTypeFilter.Add("*");
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
            WinRT.Interop.InitializeWithWindow.Initialize(folderPicker, hwnd);

            var folder = await folderPicker.PickSingleFolderAsync();
            if (folder != null)
            {
                var settings = AppSettings.Load();
                bool copyAsWhole = settings.MoveCodeProjectsAsWhole;
                bool structureDest = settings.StructureDestination;

                foreach (var fileRow in markedFiles)
                {
                    try
                    {
                        string srcPath = fileRow.File.Path;
                        bool isProject = false;
                        string? projectRoot = null;

                        if (copyAsWhole && IsCodeFile(srcPath))
                        {
                            projectRoot = FindProjectRoot(srcPath);
                            if (projectRoot != null)
                            {
                                isProject = true;
                                srcPath = projectRoot;
                            }
                        }

                        string targetBaseFolder = folder.Path;
                        if (structureDest)
                        {
                            string category = isProject ? "Code" : GetFileCategorySubfolder(fileRow.File.Path);
                            targetBaseFolder = Path.Combine(targetBaseFolder, category);
                            if (!Directory.Exists(targetBaseFolder))
                            {
                                Directory.CreateDirectory(targetBaseFolder);
                            }
                        }

                        string destName = isProject ? Path.GetFileName(projectRoot!) : fileRow.Name;
                        string destPath = Path.Combine(targetBaseFolder, destName);

                        FileOperations.Copy(srcPath, destPath);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }

        private void CleanGroupsAndRebuild()
        {
            // Remove empty groups or groups that only have 1 file left
            AllGroups = AllGroups.Where(g => g.Ordered.Count > 1).ToList();
            RebuildList();
            SelectedItem = null;
        }

        private static string FormatSize(long bytes)
        {
            string[] suffixes = { "B", "KB", "MB", "GB", "TB" };
            int counter = 0;
            decimal number = bytes;
            while (Math.Round(number / 1024) >= 1)
            {
                number /= 1024;
                counter++;
            }
            return $"{number:n1} {suffixes[counter]}";
        }

        private static bool IsCodeFile(string filePath)
        {
            try
            {
                string ext = Path.GetExtension(filePath).ToLowerInvariant();
                string[] codeExtensions = { ".cs", ".py", ".java", ".cpp", ".c", ".h", ".hpp", ".js", ".ts", ".html", ".css", ".go", ".rs", ".kt", ".swift", ".sh", ".bat", ".pl", ".rb", ".php" };
                return codeExtensions.Contains(ext);
            }
            catch { return false; }
        }

        private static string? FindProjectRoot(string filePath)
        {
            try
            {
                string? dir = Path.GetDirectoryName(filePath);
                while (dir != null)
                {
                    if (Directory.GetFiles(dir, "*.csproj").Any() ||
                        Directory.GetFiles(dir, "*.sln").Any() ||
                        Directory.GetFiles(dir, "package.json").Any() ||
                        Directory.GetFiles(dir, "Cargo.toml").Any() ||
                        Directory.GetFiles(dir, "requirements.txt").Any() ||
                        Directory.GetFiles(dir, "go.mod").Any() ||
                        Directory.GetDirectories(dir, ".git").Any())
                    {
                        return dir;
                    }
                    dir = Path.GetDirectoryName(dir);
                }
            }
            catch { }
            return null;
        }

        private static string GetFileCategorySubfolder(string filePath)
        {
            try
            {
                string ext = Path.GetExtension(filePath).ToLowerInvariant();
                switch (ext)
                {
                    case ".pdf":
                    case ".doc":
                    case ".docx":
                    case ".txt":
                    case ".rtf":
                    case ".xls":
                    case ".xlsx":
                    case ".ppt":
                    case ".pptx":
                        return "Documents";
                    case ".mp3":
                    case ".wav":
                    case ".flac":
                    case ".m4a":
                    case ".wma":
                        return "Music";
                    case ".jpg":
                    case ".jpeg":
                    case ".png":
                    case ".gif":
                    case ".bmp":
                    case ".webp":
                        return "Pictures";
                    case ".mp4":
                    case ".mkv":
                    case ".avi":
                    case ".mov":
                        return "Videos";
                    case ".zip":
                    case ".rar":
                    case ".7z":
                    case ".tar":
                    case ".gz":
                        return "Archives";
                    case ".cs":
                    case ".py":
                    case ".java":
                    case ".cpp":
                    case ".h":
                    case ".js":
                    case ".ts":
                    case ".html":
                    case ".css":
                    case ".go":
                    case ".rs":
                        return "Code";
                    default:
                        return "Others";
                }
            }
            catch
            {
                return "Others";
            }
        }
    }
}

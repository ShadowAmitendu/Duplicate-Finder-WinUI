using System;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;
using DupeGuruWinUI.Core;

namespace DupeGuruWinUI
{
    public class AppSettings
    {
        public ScanMode DefaultScanMode { get; set; } = ScanMode.Standard;
        public ScanType DefaultScanType { get; set; } = ScanType.Contents;
        public int DefaultMinMatchPercentage { get; set; } = 80;
        public int MaxRecentFolders { get; set; } = 15;
        public List<string> RecentFolders { get; set; } = new List<string>();
        public bool MoveCodeProjectsAsWhole { get; set; } = false;
        public bool StructureDestination { get; set; } = false;
        public int AppTheme { get; set; } = 0; // 0 = Default, 1 = Light, 2 = Dark
        public string GlobalExclusions { get; set; } = "node_modules, .git, bin, obj, .vs";

        private static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "dupeGuruWinUI",
            "settings.json"
        );

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    string json = File.ReadAllText(FilePath);
                    var settings = JsonSerializer.Deserialize<AppSettings>(json);
                    if (settings != null)
                    {
                        if (settings.RecentFolders == null)
                        {
                            settings.RecentFolders = new List<string>();
                        }
                        return settings;
                    }
                }
            }
            catch { }
            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                string? dir = Path.GetDirectoryName(FilePath);
                if (dir != null && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(FilePath, json);
            }
            catch { }
        }
    }
}

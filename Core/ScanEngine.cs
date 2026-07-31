using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DupeGuruWinUI.Core
{
    public enum FolderState
    {
        Normal,
        Reference,
        Excluded
    }

    public enum ScanMode
    {
        Standard,
        Music,
        Picture
    }

    public enum ScanType
    {
        Filename,
        Contents,
        Folders
    }

    public class ScanProgress
    {
        public string Phase { get; set; } = string.Empty;
        public int Percentage { get; set; }
        public int FilesProcessed { get; set; }
        public int TotalFiles { get; set; }
    }

    public class ScanEngine
    {
        public List<(string Path, FolderState State)> Targets { get; set; } = new List<(string, FolderState)>();
        public ScanMode Mode { get; set; } = ScanMode.Standard;
        public ScanType Type { get; set; } = ScanType.Contents;
        public int MinMatchPercentage { get; set; } = 80;
        public long MinSizeThreshold { get; set; } = 0; // 0 means ignore
        public long MaxSizeThreshold { get; set; } = 0; // 0 means ignore
        public bool MixFileKind { get; set; } = true;
        public List<string> ExcludedFolderNames { get; set; } = new List<string>();

        public Task<List<DupeGroup>> ScanAsync(IProgress<ScanProgress> progress, CancellationToken cancellationToken)
        {
            return Task.Run(() => RunScan(progress, cancellationToken), cancellationToken);
        }

        private List<DupeGroup> RunScan(IProgress<ScanProgress> progress, CancellationToken cancellationToken)
        {
            var p = new ScanProgress { Phase = "Walking directories...", Percentage = 0 };
            progress.Report(p);

            // Step 1: Collect all files to scan
            var scannedFiles = WalkDirectories(progress, cancellationToken);
            if (cancellationToken.IsCancellationRequested) return new List<DupeGroup>();

            p.Phase = $"Found {scannedFiles.Count} files. Matching...";
            p.Percentage = 10;
            p.TotalFiles = scannedFiles.Count;
            p.FilesProcessed = 0;
            progress.Report(p);

            List<DupeMatch> matches;
            if (Type == ScanType.Contents)
            {
                matches = MatchByContents(scannedFiles, progress, cancellationToken);
            }
            else if (Type == ScanType.Folders)
            {
                matches = MatchByFolders(scannedFiles, progress, cancellationToken);
            }
            else
            {
                matches = MatchByFilename(scannedFiles, progress, cancellationToken);
            }

            if (cancellationToken.IsCancellationRequested) return new List<DupeGroup>();

            p.Phase = "Grouping matches...";
            p.Percentage = 90;
            progress.Report(p);

            var groups = GroupMatches(matches);

            // Filter out groups that only contain references (nothing to delete)
            groups = groups.Where(g => g.Dupes.Any(d => !d.IsRef)).ToList();

            // Prioritize groups
            foreach (var group in groups)
            {
                group.Prioritize();
            }

            p.Phase = "Scan complete!";
            p.Percentage = 100;
            progress.Report(p);

            return groups;
        }

        private List<DupeFile> WalkDirectories(IProgress<ScanProgress> progress, CancellationToken cancellationToken)
        {
            var fileList = new List<DupeFile>();
            var pathSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Sort targets so that Excluded and Reference folders can be evaluated correctly
            // We want deeper paths or more specific definitions first
            var orderedTargets = Targets.OrderByDescending(t => t.Path.Length).ToList();

            foreach (var target in Targets.Where(t => t.State != FolderState.Excluded))
            {
                if (cancellationToken.IsCancellationRequested) break;
                if (!Directory.Exists(target.Path)) continue;

                CollectFilesRecursively(target.Path, target.State == FolderState.Reference, fileList, pathSet, orderedTargets, cancellationToken);
            }

            return fileList;
        }

        private void CollectFilesRecursively(
            string currentDir, 
            bool parentIsRef, 
            List<DupeFile> fileList, 
            HashSet<string> pathSet, 
            List<(string Path, FolderState State)> targets,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested) return;

            // Check global folder exclusions
            string dirName = Path.GetFileName(currentDir);
            if (!string.IsNullOrEmpty(dirName) && ExcludedFolderNames.Any(ex => string.Equals(ex, dirName, StringComparison.OrdinalIgnoreCase)))
            {
                return; // Ignored globally
            }

            // Check if there is an explicit target for this exact directory
            var explicitTarget = targets.FirstOrDefault(t => string.Equals(t.Path, currentDir, StringComparison.OrdinalIgnoreCase));
            if (explicitTarget != default && explicitTarget.State == FolderState.Excluded)
            {
                return; // Excluded
            }

            bool isRef = parentIsRef || (explicitTarget != default && explicitTarget.State == FolderState.Reference);

            // Collect files
            try
            {
                foreach (var filePath in Directory.GetFiles(currentDir))
                {
                    if (cancellationToken.IsCancellationRequested) return;
                    if (pathSet.Contains(filePath)) continue;

                    var fileInfo = new FileInfo(filePath);
                    long size = fileInfo.Length;

                    // Size thresholds
                    if (MinSizeThreshold > 0 && size < MinSizeThreshold) continue;
                    if (MaxSizeThreshold > 0 && size > MaxSizeThreshold) continue;

                    var dupeFile = new DupeFile(filePath) { IsRef = isRef };
                    fileList.Add(dupeFile);
                    pathSet.Add(filePath);
                }
            }
            catch (Exception)
            {
                // UnauthorizedAccessException or IOException - skip
            }

            // Collect subdirectories
            try
            {
                foreach (var dirPath in Directory.GetDirectories(currentDir))
                {
                    CollectFilesRecursively(dirPath, isRef, fileList, pathSet, targets, cancellationToken);
                }
            }
            catch (Exception)
            {
                // Skip inaccessible subdirectories
            }
        }

        private List<DupeMatch> MatchByContents(List<DupeFile> files, IProgress<ScanProgress> progress, CancellationToken cancellationToken)
        {
            var matches = new List<DupeMatch>();
            
            // Group by size. Only files with the same size can be duplicates by content.
            var sizeGroups = files.GroupBy(f => f.Size).Where(g => g.Count() > 1).ToList();
            int totalGroups = sizeGroups.Count;
            int groupsProcessed = 0;

            var p = new ScanProgress
            {
                Phase = "Comparing file contents...",
                TotalFiles = files.Count,
                Percentage = 10
            };

            foreach (var sizeGroup in sizeGroups)
            {
                if (cancellationToken.IsCancellationRequested) break;

                var groupList = sizeGroup.ToList();
                
                // Compare every pair in the size group
                for (int i = 0; i < groupList.Count; i++)
                {
                    for (int j = i + 1; j < groupList.Count; j++)
                    {
                        var first = groupList[i];
                        var second = groupList[j];

                        // Skip comparing if both are reference files
                        if (first.IsRef && second.IsRef) continue;

                        // Check extensions
                        if (!MixFileKind && !string.Equals(Path.GetExtension(first.Name), Path.GetExtension(second.Name), StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        // Contents match validation logic:
                        // 1. Partial digests match?
                        if (first.DigestPartial == second.DigestPartial && !string.IsNullOrEmpty(first.DigestPartial))
                        {
                            // 2. Samples digest match (if > 3MB)?
                            if (first.Size > 3 * 1024 * 1024)
                            {
                                if (first.DigestSamples == second.DigestSamples && !string.IsNullOrEmpty(first.DigestSamples))
                                {
                                    // 3. Full digest match?
                                    if (first.Digest == second.Digest && !string.IsNullOrEmpty(first.Digest))
                                    {
                                        matches.Add(new DupeMatch(first, second, 100));
                                    }
                                }
                            }
                            else
                            {
                                // Under 3MB, if partial matches, it used the full digest, so they match!
                                matches.Add(new DupeMatch(first, second, 100));
                            }
                        }
                    }
                }

                groupsProcessed++;
                p.Percentage = 10 + (int)(groupsProcessed * 75.0 / totalGroups);
                p.FilesProcessed = groupsProcessed;
                p.Phase = $"Compared {groupsProcessed}/{totalGroups} size groups. Found {matches.Count} matches.";
                progress.Report(p);
            }

            return matches;
        }

        private List<DupeMatch> MatchByFilename(List<DupeFile> files, IProgress<ScanProgress> progress, CancellationToken cancellationToken)
        {
            var matches = new List<DupeMatch>();
            int fileCount = files.Count;
            var p = new ScanProgress
            {
                Phase = "Comparing filenames...",
                TotalFiles = fileCount,
                Percentage = 10
            };

            // Double loop filename comparison (O(N^2) - can be slow for huge lists, so we report progress per file outer loop)
            for (int i = 0; i < fileCount; i++)
            {
                if (cancellationToken.IsCancellationRequested) break;

                var first = files[i];

                for (int j = i + 1; j < fileCount; j++)
                {
                    var second = files[j];

                    if (first.IsRef && second.IsRef) continue;

                    if (!MixFileKind && !string.Equals(Path.GetExtension(first.Name), Path.GetExtension(second.Name), StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    int score = CompareWords(first.Words, second.Words);
                    if (score >= MinMatchPercentage)
                    {
                        matches.Add(new DupeMatch(first, second, score));
                    }
                }

                if (i % 100 == 0 || i == fileCount - 1)
                {
                    p.FilesProcessed = i + 1;
                    p.Percentage = 10 + (int)((i + 1) * 75.0 / fileCount);
                    p.Phase = $"Comparing filenames: {i + 1}/{fileCount} files scanned. Matches found: {matches.Count}";
                    progress.Report(p);
                }
            }

            return matches;
        }

        private List<DupeMatch> MatchByFolders(List<DupeFile> files, IProgress<ScanProgress> progress, CancellationToken cancellationToken)
        {
            // Folder matching treats unique directories as objects, and compares them by contents.
            // We group files by parent directory, create DupeFolder objects, and compare folders.
            var folderPaths = files.Select(f => f.FolderPath).Distinct().ToList();
            var folders = folderPaths.Select(path => new DupeFolder(path)).ToList();

            var matches = new List<DupeMatch>();
            int folderCount = folders.Count;

            var p = new ScanProgress
            {
                Phase = "Comparing folder structures...",
                TotalFiles = folderCount,
                Percentage = 10
            };

            for (int i = 0; i < folderCount; i++)
            {
                if (cancellationToken.IsCancellationRequested) break;
                var first = folders[i];

                for (int j = i + 1; j < folderCount; j++)
                {
                    var second = folders[j];

                    // Standard content match for folders is comparing folder digests
                    if (first.DigestPartial == second.DigestPartial && !string.IsNullOrEmpty(first.DigestPartial))
                    {
                        if (first.Digest == second.Digest && !string.IsNullOrEmpty(first.Digest))
                        {
                            matches.Add(new DupeMatch(first, second, 100));
                        }
                    }
                }

                p.FilesProcessed = i + 1;
                p.Percentage = 10 + (int)((i + 1) * 75.0 / folderCount);
                p.Phase = $"Comparing folders: {i + 1}/{folderCount} folders. Matches found: {matches.Count}";
                progress.Report(p);
            }

            return matches;
        }

        private int CompareWords(List<string> first, List<string> second)
        {
            if (first.Count == 0 && second.Count == 0) return 100;
            if (first.Count == 0 || second.Count == 0) return 0;

            var secondCopy = new List<string>(second);
            int totalWords = first.Count + second.Count;
            int matchCount = 0;
            bool inOrder = true;

            for (int i = 0; i < first.Count; i++)
            {
                string word = first[i];
                int idx = secondCopy.IndexOf(word);
                if (idx >= 0)
                {
                    if (idx != 0)
                    {
                        inOrder = false;
                    }
                    secondCopy.RemoveAt(idx);
                    matchCount++;
                }
            }

            int score = (int)Math.Round(((matchCount * 2.0) / totalWords) * 100);
            if (score == 100 && !inOrder)
            {
                score = 99; // Cap at 99 if order differs
            }
            return score;
        }

        private List<DupeGroup> GroupMatches(List<DupeMatch> matches)
        {
            // Sort matches descending by percentage (highest similarity first)
            var sortedMatches = matches.OrderByDescending(m => m.Percentage).ToList();
            var dupe2Group = new Dictionary<DupeFile, DupeGroup>();
            var groups = new List<DupeGroup>();

            foreach (var match in sortedMatches)
            {
                var first = match.First;
                var second = match.Second;

                DupeGroup? firstGroup = dupe2Group.ContainsKey(first) ? dupe2Group[first] : null;
                DupeGroup? secondGroup = dupe2Group.ContainsKey(second) ? dupe2Group[second] : null;

                if (firstGroup != null)
                {
                    if (secondGroup != null)
                    {
                        if (firstGroup == secondGroup)
                        {
                            firstGroup.AddMatch(match);
                        }
                        else
                        {
                            // In dupeGuru, they don't merge groups if there is a conflict. They just skip
                            continue;
                        }
                    }
                    else
                    {
                        firstGroup.AddMatch(match);
                        dupe2Group[second] = firstGroup;
                    }
                }
                else
                {
                    if (secondGroup != null)
                    {
                        secondGroup.AddMatch(match);
                        dupe2Group[first] = secondGroup;
                    }
                    else
                    {
                        var targetGroup = new DupeGroup();
                        groups.Add(targetGroup);
                        dupe2Group[first] = targetGroup;
                        dupe2Group[second] = targetGroup;
                        targetGroup.AddMatch(match);
                    }
                }
            }

            return groups;
        }
    }
}

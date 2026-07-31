using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DupeGuruWinUI.Core
{
    public class DupeGroup
    {
        private static readonly Regex DigitEndingRegex = new Regex(@"\d+|\(\d+\)|\[\d+\]|\{\d+\}", RegexOptions.Compiled);

        public List<DupeFile> Ordered { get; private set; } = new List<DupeFile>();
        public HashSet<DupeFile> Unordered { get; private set; } = new HashSet<DupeFile>();
        public List<DupeMatch> Matches { get; } = new List<DupeMatch>();

        public DupeFile? Ref => Ordered.Count > 0 ? Ordered[0] : null;
        public IEnumerable<DupeFile> Dupes => Ordered.Skip(1);

        public int MatchPercentage
        {
            get
            {
                if (Ref == null || Ordered.Count <= 1) return 0;
                var refMatches = Matches.Where(m => m.First == Ref || m.Second == Ref).ToList();
                if (refMatches.Count == 0) return 100; // default for content matches
                return (int)refMatches.Average(m => m.Percentage);
            }
        }

        public void AddMatch(DupeMatch match)
        {
            if (Matches.Contains(match)) return;
            Matches.Add(match);

            AddCandidate(match.First, match.Second);
            AddCandidate(match.Second, match.First);
        }

        private void AddCandidate(DupeFile item, DupeFile matchingPartner)
        {
            if (Unordered.Contains(item)) return;

            // In dupeGuru, a file is added to the group if it matches ALL other files already in the group.
            // For Content scans, all files in the group have the same size and hash, so they all match each other.
            // For fuzzy filename scans, we track matching partners.
            bool matchesAll = true;
            foreach (var existing in Unordered)
            {
                if (existing == matchingPartner) continue;
                // Check if there is a match between item and existing
                bool hasMatch = Matches.Any(m => (m.First == item && m.Second == existing) || (m.First == existing && m.Second == item));
                if (!hasMatch)
                {
                    matchesAll = false;
                    break;
                }
            }

            if (matchesAll)
            {
                Ordered.Add(item);
                Unordered.Add(item);
            }
        }

        public void Prioritize()
        {
            if (Ordered.Count <= 1) return;

            // Sort:
            // 1. Ref files first (IsRef = true).
            // 2. Larger size first (size descending).
            Ordered = Ordered.OrderByDescending(f => f.IsRef)
                             .ThenByDescending(f => f.Size)
                             .ToList();

            // Tie breaker for files of the same size/isRef
            var newRef = Ordered[0];
            for (int i = 1; i < Ordered.Count; i++)
            {
                var dupe = Ordered[i];
                if (dupe.IsRef == newRef.IsRef && dupe.Size == newRef.Size)
                {
                    if (TieBreaker(newRef, dupe))
                    {
                        newRef = dupe;
                    }
                }
                else
                {
                    break; // Size or IsRef changed, stop tie breaking
                }
            }

            if (newRef != Ordered[0])
            {
                SwitchRef(newRef);
            }
        }

        private bool TieBreaker(DupeFile reference, DupeFile dupe)
        {
            string refName = Path.GetFileNameWithoutExtension(reference.Name).ToLowerInvariant();
            string dupeName = Path.GetFileNameWithoutExtension(dupe.Name).ToLowerInvariant();

            if (dupeName.Contains("copy") && !refName.Contains("copy"))
            {
                return false;
            }
            if (refName.Contains("copy") && !dupeName.Contains("copy"))
            {
                return true;
            }

            if (IsSameWithDigit(dupeName, refName))
            {
                return false;
            }
            if (IsSameWithDigit(refName, dupeName))
            {
                return true;
            }

            // Path parts comparison (prefer deeper path in dupeGuru)
            int dupeParts = dupe.Path.Split(Path.DirectorySeparatorChar).Length;
            int refParts = reference.Path.Split(Path.DirectorySeparatorChar).Length;
            return dupeParts > refParts;
        }

        private bool IsSameWithDigit(string name, string refName)
        {
            if (!name.StartsWith(refName)) return false;
            string end = name.Substring(refName.Length).Trim();
            if (string.IsNullOrEmpty(end)) return false;
            return DigitEndingRegex.IsMatch(end);
        }

        public void SwitchRef(DupeFile withDupe)
        {
            // Do not switch if the current ref is an explicit reference folder file and withDupe is not
            if (Ref != null && Ref.IsRef && !withDupe.IsRef) return;

            if (Ordered.Remove(withDupe))
            {
                Ordered.Insert(0, withDupe);
            }
        }

        public void RemoveFile(DupeFile file)
        {
            Ordered.Remove(file);
            Unordered.Remove(file);
        }
    }

    public class DupeMatch
    {
        public DupeFile First { get; }
        public DupeFile Second { get; }
        public int Percentage { get; }

        public DupeMatch(DupeFile first, DupeFile second, int percentage)
        {
            First = first;
            Second = second;
            Percentage = percentage;
        }

        public override bool Equals(object? obj)
        {
            if (obj is DupeMatch other)
            {
                return (First == other.First && Second == other.Second && Percentage == other.Percentage) ||
                       (First == other.Second && Second == other.First && Percentage == other.Percentage);
            }
            return false;
        }

        public override int GetHashCode()
        {
            return First.GetHashCode() ^ Second.GetHashCode() ^ Percentage;
        }
    }
}

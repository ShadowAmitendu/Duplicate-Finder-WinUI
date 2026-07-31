using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Collections.Generic;
using System.Linq;

namespace DupeGuruWinUI.Core
{
    public class DupeFolder : DupeFile
    {
        private List<DupeFolder>? _subfolders;
        private List<DupeFile>? _files;
        private long? _size;
        private string? _digest;
        private string? _digestPartial;
        private string? _digestSamples;

        public DupeFolder(string path) : base(path)
        {
        }

        public List<DupeFolder> Subfolders
        {
            get
            {
                if (_subfolders == null)
                {
                    _subfolders = new List<DupeFolder>();
                    try
                    {
                        foreach (var dir in Directory.GetDirectories(Path))
                        {
                            _subfolders.Add(new DupeFolder(dir));
                        }
                    }
                    catch (Exception)
                    {
                        // Ignore unauthorized or missing directories
                    }
                }
                return _subfolders;
            }
        }

        public List<DupeFile> Files
        {
            get
            {
                if (_files == null)
                {
                    _files = new List<DupeFile>();
                    try
                    {
                        foreach (var file in Directory.GetFiles(Path))
                        {
                            _files.Add(new DupeFile(file));
                        }
                    }
                    catch (Exception)
                    {
                        // Ignore unauthorized or missing files
                    }
                }
                return _files;
            }
        }

        public List<DupeFile> AllItems
        {
            get
            {
                var items = new List<DupeFile>();
                items.AddRange(Subfolders);
                items.AddRange(Files);
                return items;
            }
        }

        public override long Size
        {
            get
            {
                if (_size == null)
                {
                    long total = 0;
                    foreach (var item in AllItems)
                    {
                        total += item.Size;
                    }
                    _size = total;
                }
                return _size.Value;
            }
        }

        public override string Digest => _digest ??= CalcFolderDigest("Digest");
        public override string DigestPartial => _digestPartial ??= CalcFolderDigest("DigestPartial");
        public override string DigestSamples => _digestSamples ??= CalcFolderDigest("DigestSamples");

        private string CalcFolderDigest(string digestType)
        {
            try
            {
                var items = AllItems;
                items.Sort((a, b) => string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase));

                var sb = new StringBuilder();
                foreach (var item in items)
                {
                    string itemDigest = digestType switch
                    {
                        "DigestPartial" => item.DigestPartial,
                        "DigestSamples" => item.DigestSamples,
                        _ => item.Digest
                    };
                    sb.Append(itemDigest);
                }

                byte[] inputBytes = Encoding.UTF8.GetBytes(sb.ToString());
                using (var md5 = MD5.Create())
                {
                    byte[] hashBytes = md5.ComputeHash(inputBytes);
                    var hexSb = new StringBuilder(hashBytes.Length * 2);
                    foreach (var b in hashBytes)
                    {
                        hexSb.Append(b.ToString("x2"));
                    }
                    return hexSb.ToString();
                }
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
    }
}

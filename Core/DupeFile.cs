using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Collections.Generic;

namespace DupeGuruWinUI.Core
{
    public class DupeFile
    {
        private const int ChunkSize = 1024 * 1024; // 1 MB
        private const int MinFileSize = 3 * ChunkSize; // 3 MB
        private const int PartialOffset = 16384; // 16 KB
        private const int PartialLength = 16384; // 16 KB

        private string? _digestPartial;
        private string? _digestSamples;
        private string? _digest;
        private List<string>? _words;

        public string Path { get; }
        public string Name { get; }
        public string FolderPath { get; }
        public virtual long Size { get; }
        public DateTime MTime { get; }
        public bool IsRef { get; set; }

        public DupeFile(string path)
        {
            Path = path;
            var fileInfo = new FileInfo(path);
            Name = fileInfo.Name;
            FolderPath = fileInfo.DirectoryName ?? string.Empty;
            Size = fileInfo.Length;
            MTime = fileInfo.LastWriteTime;
        }

        public List<string> Words
        {
            get
            {
                if (_words == null)
                {
                    _words = GetWords(System.IO.Path.GetFileNameWithoutExtension(Name));
                }
                return _words;
            }
        }

        public virtual string DigestPartial
        {
            get
            {
                if (_digestPartial == null)
                {
                    if (Size < PartialOffset + PartialLength)
                    {
                        _digestPartial = Digest;
                    }
                    else
                    {
                        try
                        {
                            _digestPartial = CalcDigestPartial();
                        }
                        catch (Exception)
                        {
                            _digestPartial = string.Empty;
                        }
                    }
                }
                return _digestPartial;
            }
        }

        public virtual string DigestSamples
        {
            get
            {
                if (_digestSamples == null)
                {
                    if (Size <= MinFileSize)
                    {
                        _digestSamples = Digest;
                    }
                    else
                    {
                        try
                        {
                            _digestSamples = CalcDigestSamples();
                        }
                        catch (Exception)
                        {
                            _digestSamples = string.Empty;
                        }
                    }
                }
                return _digestSamples;
            }
        }

        public virtual string Digest
        {
            get
            {
                if (_digest == null)
                {
                    try
                    {
                        _digest = CalcDigest();
                    }
                    catch (Exception)
                    {
                        _digest = string.Empty;
                    }
                }
                return _digest;
            }
        }

        private string CalcDigest()
        {
            using (var stream = File.OpenRead(Path))
            using (var md5 = MD5.Create())
            {
                byte[] buffer = new byte[ChunkSize];
                int bytesRead;
                while ((bytesRead = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    md5.TransformBlock(buffer, 0, bytesRead, null, 0);
                }
                md5.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                return ToHexString(md5.Hash);
            }
        }

        private string CalcDigestPartial()
        {
            using (var stream = File.OpenRead(Path))
            using (var md5 = MD5.Create())
            {
                stream.Seek(PartialOffset, SeekOrigin.Begin);
                byte[] buffer = new byte[PartialLength];
                int bytesRead = stream.Read(buffer, 0, buffer.Length);
                if (bytesRead <= 0)
                {
                    return string.Empty;
                }
                md5.TransformFinalBlock(buffer, 0, bytesRead);
                return ToHexString(md5.Hash);
            }
        }

        private string CalcDigestSamples()
        {
            using (var stream = File.OpenRead(Path))
            using (var md5 = MD5.Create())
            {
                // Chunk 1: at 25%
                long offset1 = (long)(Size * 0.25);
                stream.Seek(offset1, SeekOrigin.Begin);
                byte[] buffer = new byte[ChunkSize];
                int bytesRead = stream.Read(buffer, 0, buffer.Length);
                if (bytesRead > 0)
                {
                    md5.TransformBlock(buffer, 0, bytesRead, null, 0);
                }

                // Chunk 2: at 60%
                long offset2 = (long)(Size * 0.60);
                stream.Seek(offset2, SeekOrigin.Begin);
                bytesRead = stream.Read(buffer, 0, buffer.Length);
                if (bytesRead > 0)
                {
                    md5.TransformBlock(buffer, 0, bytesRead, null, 0);
                }

                // Chunk 3: last 1MB
                stream.Seek(-ChunkSize, SeekOrigin.End);
                bytesRead = stream.Read(buffer, 0, buffer.Length);
                if (bytesRead > 0)
                {
                    md5.TransformBlock(buffer, 0, bytesRead, null, 0);
                }

                md5.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                return ToHexString(md5.Hash);
            }
        }

        private static string ToHexString(byte[]? bytes)
        {
            if (bytes == null) return string.Empty;
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes)
            {
                sb.Append(b.ToString("x2"));
            }
            return sb.ToString();
        }

        public static List<string> GetWords(string s)
        {
            // Simple translation of getwords from engine.py
            s = s.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (var c in s)
            {
                // Replace punctuation/symbols with spaces
                if ("-_&+():;\\[]{}.,<>/?~!@#$*".Contains(c))
                {
                    sb.Append(' ');
                }
                else
                {
                    // Filter non-ascii or Preserved characters
                    int charCode = (int)c;
                    if ((charCode <= 894 && (char.IsLetterOrDigit(c) || char.IsWhiteSpace(c))) || charCode > 894)
                    {
                        sb.Append(char.ToLowerInvariant(c));
                    }
                }
            }

            var words = new List<string>();
            var parts = sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in parts)
            {
                words.Add(part);
            }
            return words;
        }

        public bool Exists()
        {
            return File.Exists(Path);
        }
    }
}

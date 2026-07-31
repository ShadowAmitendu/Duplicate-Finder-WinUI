using System;
using System.IO;

namespace DupeGuruWinUI.Core
{
    public static class FileOperations
    {
        public static void Recycle(string path)
        {
            if (File.Exists(path))
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(
                    path,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin
                );
            }
            else if (Directory.Exists(path))
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(
                    path,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin
                );
            }
        }

        public static void Move(string src, string dest)
        {
            string? destDir = Path.GetDirectoryName(dest);
            if (destDir != null && !Directory.Exists(destDir))
            {
                Directory.CreateDirectory(destDir);
            }

            if (File.Exists(src))
            {
                File.Move(src, dest, true);
            }
            else if (Directory.Exists(src))
            {
                Directory.Move(src, dest);
            }
        }

        public static void Copy(string src, string dest)
        {
            string? destDir = Path.GetDirectoryName(dest);
            if (destDir != null && !Directory.Exists(destDir))
            {
                Directory.CreateDirectory(destDir);
            }

            if (File.Exists(src))
            {
                File.Copy(src, dest, true);
            }
            else if (Directory.Exists(src))
            {
                CopyDirectory(src, dest);
            }
        }

        public static void Rename(string src, string newName)
        {
            string? dir = Path.GetDirectoryName(src);
            if (dir == null) return;
            string dest = Path.Combine(dir, newName);

            Move(src, dest);
        }

        private static void CopyDirectory(string sourceDir, string destinationDir)
        {
            var dir = new DirectoryInfo(sourceDir);
            if (!dir.Exists) return;

            Directory.CreateDirectory(destinationDir);

            foreach (var file in dir.GetFiles())
            {
                string targetFilePath = Path.Combine(destinationDir, file.Name);
                file.CopyTo(targetFilePath, true);
            }

            foreach (var subDir in dir.GetDirectories())
            {
                string targetSubDir = Path.Combine(destinationDir, subDir.Name);
                CopyDirectory(subDir.FullName, targetSubDir);
            }
        }
    }
}

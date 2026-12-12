using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace APKToolGUI.Utils
{
    public static class DirectoryUtils
    {
        // All paths go through LongPathUtils.ToExtendedPath so decompiled projects with paths
        // longer than MAX_PATH work even when Windows' LongPathsEnabled policy is off.

        public static void Delete(string path)
        {
            if (String.IsNullOrEmpty(path))
                return;
            string longPath = LongPathUtils.ToExtendedPath(path);
            if (Directory.Exists(longPath))
                Directory.Delete(longPath, true);
        }

        public static void Copy(string source, string target)
        {
            var sourcePath = LongPathUtils.ToExtendedPath(source.TrimEnd('\\', ' '));
            var targetPath = LongPathUtils.ToExtendedPath(target.TrimEnd('\\', ' '));
            var files = Directory.EnumerateFiles(sourcePath, "*", SearchOption.AllDirectories)
                                 .GroupBy(s => Path.GetDirectoryName(s));
            foreach (var folder in files)
            {
                var targetFolder = targetPath + folder.Key.Substring(sourcePath.Length);

                //Debug.WriteLine("Create directory: " + folder);
                Directory.CreateDirectory(targetFolder);
                foreach (var file in folder)
                {
                    var targetFile = Path.Combine(targetFolder, Path.GetFileName(file));
                    File.Copy(file, targetFile, true);
                }
            }
        }

        public static void Move(string source, string target)
        {
            var sourcePath = LongPathUtils.ToExtendedPath(source.TrimEnd('\\', ' '));
            var targetPath = LongPathUtils.ToExtendedPath(target.TrimEnd('\\', ' '));
            var files = Directory.EnumerateFiles(sourcePath, "*", SearchOption.AllDirectories)
                                 .GroupBy(s => Path.GetDirectoryName(s));
            foreach (var folder in files)
            {
                var targetFolder = targetPath + folder.Key.Substring(sourcePath.Length);

                //Debug.WriteLine("Create directory: " + folder);
                Directory.CreateDirectory(targetFolder);
                foreach (var file in folder)
                {
                    var targetFile = Path.Combine(targetFolder, Path.GetFileName(file));
                    if (File.Exists(targetFile))
                        File.Delete(targetFile);
                    File.Move(file, targetFile);
                }
            }
        }

        public static void ReplaceinFiles(
             string folderPath,
             string old,
             string replace,
            string extenstion = "*"
        )
        {
            folderPath = LongPathUtils.ToExtendedPath(folderPath);
            if (Directory.Exists(folderPath))
            {
                DirectoryInfo DR = new DirectoryInfo(folderPath);
                var filePaths = DR.EnumerateFiles(extenstion, SearchOption.AllDirectories).AsParallel();
                foreach (FileInfo filePath in filePaths)
                {
                    if (File.Exists(filePath.FullName))
                    {
                        string file = File.ReadAllText(filePath.FullName);
                        if (file.Contains(old))
                        {
                            file = file.Replace(old, replace);
                            File.WriteAllText(filePath.FullName, file);
                        }
                    }
                }
            }
        }

        public static void ReplaceinFilesRegex(
            string folderPath,
            string pattern,
            string replace,
            string extenstion = "*"
        )
        {
            folderPath = LongPathUtils.ToExtendedPath(folderPath);
            if (Directory.Exists(folderPath))
            {
                DirectoryInfo DR = new DirectoryInfo(folderPath);
                var filePaths = DR.EnumerateFiles(extenstion, SearchOption.AllDirectories).AsParallel();
                foreach (FileInfo filePath in filePaths)
                {
                    if (File.Exists(filePath.FullName))
                    {
                        string file = File.ReadAllText(filePath.FullName);
                        if (Regex.IsMatch(file, pattern))
                        {
                            file = Regex.Replace(file, pattern, replace);
                            File.WriteAllText(filePath.FullName, file);
                        }
                    }
                }
            }
        }


        public static void ReplaceinFilesRegex(
            string folderPath,
            string[] pattern,
            string replace,
            string extenstion = "*.*"
        )
        {
            folderPath = LongPathUtils.ToExtendedPath(folderPath);
            if (Directory.Exists(folderPath))
            {
                DirectoryInfo DR = new DirectoryInfo(folderPath);
                var filePaths = DR.EnumerateFiles(extenstion, SearchOption.AllDirectories).AsParallel();
                foreach (FileInfo filePath in filePaths)
                {
                    if (File.Exists(filePath.FullName))
                    {
                        bool match = false;
                        string file = File.ReadAllText(filePath.FullName);
                        foreach (string pat in pattern)
                        {
                            if (Regex.IsMatch(file, pat))
                            {
                                file = Regex.Replace(file, pat, replace);
                                match = true;
                            }
                        }
                        if (match)
                            File.WriteAllText(filePath.FullName, file);
                    }
                }
            }
        }

        public static void MoveTo(this FileInfo file, string destination, bool autoCreateDirectory)
        {
            destination = LongPathUtils.ToExtendedPath(destination);
            if (autoCreateDirectory)
            {
                var destinationDirectory = new DirectoryInfo(Path.GetDirectoryName(destination));

                if (!destinationDirectory.Exists)
                    destinationDirectory.Create();
            }

            file.MoveTo(destination);
        }
    }
}

using Ionic.Zip;
using System;
using System.IO;
using System.Linq;

namespace APKToolGUI.Utils
{
    /// <summary>
    /// Support for paths of MAX_PATH (260) characters or longer.
    /// <para>
    /// APKToolGUI itself: app.manifest declares longPathAware, which lets .NET use long paths
    /// when the Windows "LongPathsEnabled" policy is on. It is off by default, so the file
    /// helpers (<see cref="DirectoryUtils"/>, <see cref="FileUtils"/>) also pass paths with the
    /// \\?\ prefix, which works regardless of the policy.
    /// </para>
    /// <para>
    /// Java tools: java.exe is not long path aware, and File.getCanonicalPath() throws
    /// "Bad pathname" once a path reaches MAX_PATH. That breaks apktool, baksmali, smali,
    /// apksigner and APKEditor. Jobs that would reach the limit run in the (short) temp
    /// directory instead and the result is copied to its real location afterwards.
    /// </para>
    /// </summary>
    public static class LongPathUtils
    {
        /// <summary>Longest path java.exe can use: MAX_PATH minus the terminating null.</summary>
        public const int MaxJavaPathLength = 259;

        /// <summary>apktool build writes into "&lt;project&gt;\build\apk\".</summary>
        public const int BuildDirLength = 16;

        // Room for files the tools create next to their input/output (".idsig", temp files).
        private const int FileMargin = 32;

        // Decoded resource paths come from resources.arsc and can be longer than the
        // (possibly shortened) entry names in the APK, so assume at least this much.
        private const int MinDecodedPathLength = 120;

        // Folder an APK entry may end up in: "unknown\" (apktool), "resources\package_1\" (APKEditor).
        private const int EntryDirLength = 24;

        // Suffixes baksmali adds to class files whose names clash on a case-insensitive file system.
        private const int ClassFileSlack = 8;

        private const string ExtendedPrefix = @"\\?\";
        private const string ExtendedUncPrefix = @"\\?\UNC\";

        /// <summary>
        /// Converts a path to an extended-length (\\?\) path, which Win32 accepts beyond MAX_PATH
        /// even when the LongPathsEnabled policy is off. UNC paths become \\?\UNC\server\share.
        /// </summary>
        public static string ToExtendedPath(string path)
        {
            if (String.IsNullOrEmpty(path) || path.StartsWith(ExtendedPrefix) || path.StartsWith(@"\\.\"))
                return path;

            string fullPath = Path.GetFullPath(path);
            if (fullPath.StartsWith(@"\\"))
                return ExtendedUncPrefix + fullPath.Substring(2);
            return ExtendedPrefix + fullPath;
        }

        /// <summary>Removes the \\?\ or \\?\UNC\ prefix added by <see cref="ToExtendedPath"/>.</summary>
        public static string FromExtendedPath(string path)
        {
            if (String.IsNullOrEmpty(path))
                return path;
            if (path.StartsWith(ExtendedUncPrefix))
                return @"\\" + path.Substring(ExtendedUncPrefix.Length);
            if (path.StartsWith(ExtendedPrefix))
                return path.Substring(ExtendedPrefix.Length);
            return path;
        }

        private static int FullPathLength(string path)
        {
            return FromExtendedPath(Path.GetFullPath(path)).Length;
        }

        /// <summary>
        /// True if a Java tool can't use one of the given files, leaving room for the files
        /// it creates next to them.
        /// </summary>
        public static bool IsFileTooLongForJava(params string[] files)
        {
            return files.Any(f => !String.IsNullOrEmpty(f) && FullPathLength(f) + FileMargin > MaxJavaPathLength);
        }

        /// <summary>
        /// True if a Java tool can't use the directory or something in it, after adding
        /// <paramref name="extraLength"/> characters to every path.
        /// </summary>
        public static bool IsDirectoryTooLongForJava(string directory, int extraLength = 0)
        {
            if (String.IsNullOrEmpty(directory))
                return false;

            int limit = MaxJavaPathLength - extraLength;
            if (FullPathLength(directory) > limit)
                return true;

            string extendedDir = ToExtendedPath(directory);
            if (!Directory.Exists(extendedDir))
                return false;

            try
            {
                return Directory.EnumerateFileSystemEntries(extendedDir, "*", SearchOption.AllDirectories)
                                .Any(p => FromExtendedPath(p).Length > limit);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Log.d("Can't check path lengths in " + directory + ": " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// True if a Java tool writing paths up to <paramref name="relativeLength"/> characters
        /// long into <paramref name="outputDir"/> would create a path it can't use.
        /// </summary>
        public static bool IsOutputTooLongForJava(string outputDir, int relativeLength)
        {
            return FullPathLength(outputDir) + 1 + relativeLength > MaxJavaPathLength;
        }

        /// <summary>
        /// Estimates the longest path, relative to the output directory, that decoding the APK
        /// creates: the smali file of the longest class name, or the longest APK entry.
        /// </summary>
        public static int EstimateDecodedLength(string apkFile)
        {
            int longest = MinDecodedPathLength;
            try
            {
                using (FileStream stream = new FileStream(ToExtendedPath(apkFile), FileMode.Open, FileAccess.Read, FileShare.Read))
                using (ZipFile zip = ZipFile.Read(stream))
                {
                    foreach (ZipEntry entry in zip.Entries)
                    {
                        if (entry.IsDirectory)
                            continue;

                        longest = Math.Max(longest, EntryDirLength + entry.FileName.Length);

                        if (entry.FileName.EndsWith(".dex", StringComparison.OrdinalIgnoreCase))
                        {
                            // "classes2.dex" -> "smali_classes2\", APKEditor: "smali\classes2\"
                            int smaliDirLength = "smali_".Length + entry.FileName.Length - ".dex".Length + 1;
                            using (MemoryStream dex = new MemoryStream())
                            {
                                entry.Extract(dex);
                                longest = Math.Max(longest, smaliDirLength + LongestClassFileLength(dex.ToArray()));
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Not a readable zip: let the tool run and report the problem itself.
                Log.d("Can't read " + apkFile + ": " + ex.Message);
            }
            return longest;
        }

        /// <summary>
        /// Estimates the longest path, relative to the output directory, that disassembling the
        /// dex file with baksmali creates.
        /// </summary>
        public static int EstimateBaksmaliLength(string dexFile)
        {
            try
            {
                return LongestClassFileLength(File.ReadAllBytes(ToExtendedPath(dexFile)));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Log.d("Can't read " + dexFile + ": " + ex.Message);
                return 0;
            }
        }

        /// <summary>
        /// Length of the longest smali file path baksmali creates for a dex file, relative to
        /// its output directory (class "Lcom/foo/Bar;" becomes "com\foo\Bar.smali"), plus room
        /// for name clash suffixes. Returns 0 if the data isn't a dex file.
        /// </summary>
        private static int LongestClassFileLength(byte[] dex)
        {
            // dex header: "dex\n", string_ids_off @0x3C, type_ids_off @0x44,
            // class_defs_size @0x60, class_defs_off @0x64 (class_def_item = 32 bytes).
            if (dex.Length < 0x70 || dex[0] != 'd' || dex[1] != 'e' || dex[2] != 'x')
                return 0;

            int longest = 0;
            try
            {
                int stringIdsOff = BitConverter.ToInt32(dex, 0x3C);
                int typeIdsOff = BitConverter.ToInt32(dex, 0x44);
                int classDefsSize = BitConverter.ToInt32(dex, 0x60);
                int classDefsOff = BitConverter.ToInt32(dex, 0x64);

                for (int i = 0; i < classDefsSize; i++)
                {
                    int typeIdx = BitConverter.ToInt32(dex, classDefsOff + i * 32);
                    int stringIdx = BitConverter.ToInt32(dex, typeIdsOff + typeIdx * 4);
                    int dataOff = BitConverter.ToInt32(dex, stringIdsOff + stringIdx * 4);

                    // string_data_item starts with the length in UTF-16 code units (uleb128),
                    // the same unit Windows path lengths are counted in.
                    int utf16Length = ReadUleb128(dex, dataOff);

                    // "L" + name + ";" -> name + ".smali"
                    longest = Math.Max(longest, utf16Length - 2 + ".smali".Length + ClassFileSlack);
                }
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IndexOutOfRangeException)
            {
                // Truncated or malformed dex: keep what was found so far.
            }
            return longest;
        }

        private static int ReadUleb128(byte[] data, int offset)
        {
            int result = 0;
            for (int shift = 0; shift < 35; shift += 7)
            {
                byte b = data[offset++];
                result |= (b & 0x7F) << shift;
                if (b < 0x80)
                    break;
            }
            return result;
        }
    }
}

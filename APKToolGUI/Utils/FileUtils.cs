using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace APKToolGUI.Utils
{
    internal class FileUtils
    {
        // Paths go through LongPathUtils.ToExtendedPath so files beyond MAX_PATH work even
        // when Windows' LongPathsEnabled policy is off.

        public static void Move(string sourceFileName, string destFileName, bool overwrite = false)
        {
            string source = LongPathUtils.ToExtendedPath(sourceFileName);
            string dest = LongPathUtils.ToExtendedPath(destFileName);
            if (File.Exists(dest) && overwrite)
                File.Delete(dest);
            File.Move(source, dest);
        }

        public static void Copy(string sourceFileName, string destFileName, bool overwrite = false)
        {
            string source = LongPathUtils.ToExtendedPath(sourceFileName);
            if (File.Exists(source))
                File.Copy(source, LongPathUtils.ToExtendedPath(destFileName), overwrite);
        }

        public static void Delete(string sourceFileName)
        {
            string source = LongPathUtils.ToExtendedPath(sourceFileName);
            if (File.Exists(source))
                File.Delete(source);
        }
    }
}

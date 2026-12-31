using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Utils
{
    public struct FileFormat
    {
        public string Description { get; }
        public IReadOnlyList<string> Extensions { get; }

        public FileFormat(string description, params string[] extensions)
        {
            if (extensions.Length <= 0)
                throw new ArgumentOutOfRangeException(nameof(extensions));
            Description = description;
            Extensions = extensions;
        }
    }

    public static class FileFormatFunctions
    {
        public static string GetFilter(this IEnumerable<FileFormat> fileFormats, bool noGeneric = false)
        {
            // Early exit if there are no extensions
            const string allFiles = "All files (*.*)|*.*";
            if (fileFormats.FirstOrDefault().Description == null)
                return allFiles;

            var result = string.Empty;

            if (!noGeneric)
            {
                // Enumerate all supported formats
                result += "Any supported format|";
                foreach (FileFormat fileFormat in fileFormats)
                    foreach (string extension in fileFormat.Extensions)
                        result += "*." + extension + ";";
                result = result.Substring(0, result.Length - 1) + "|";
            }

            // Add every format type separately
            var formatList = fileFormats.ToList();
            for (int i = 0; i < formatList.Count; i++)
            {
                if (i > 0) result += "|";
                var fileFormat = formatList[i];
                result += fileFormat.Description + " (";
                foreach (string extension in fileFormat.Extensions)
                    result += "*." + extension + ", ";
                result = result.Substring(0, result.Length - 2) + ")";

                result += "|";
                foreach (string extension in fileFormat.Extensions)
                    result += "*." + extension + ";";
                result = result.Substring(0, result.Length - 1);
            }

            // Add all files
            if (!noGeneric) result += "|" + allFiles;
            return result;
        }

        /// <summary>Tells whether a file has one of the formats.</summary>
        /// <param name="fileFormats">The formats.</param>
        /// <param name="file">The name of the file, or only its end with the dot.</param>
        public static bool Matches(this IEnumerable<FileFormat> fileFormats, string file)
        {
            foreach (FileFormat fileFormat in fileFormats)
                foreach (string extension in fileFormat.Extensions)
                    if (file.EndsWith("." + extension, StringComparison.InvariantCultureIgnoreCase))
                        return true;
            return false;
        }
    }
}

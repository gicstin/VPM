using System;
using System.IO;
using VPM.Models;

namespace VPM.Services
{
    internal static class VarRepository
    {
        public static string Default(string root) => Path.Combine(root, "AllPackages");

        public static string Folder(AppSettings settings) =>
            string.IsNullOrWhiteSpace(settings.VarRepositoryFolder)
                ? Default(settings.SelectedFolder) : settings.VarRepositoryFolder;

        public static bool Contains(string folder, string file)
        {
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(file)) return false;
            return file.Replace('/', '\\').StartsWith(
                Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
        }

        // Resolve directory links in parents too. AddonPackages is often a junction.
        private static string PhysicalPath(DirectoryInfo directory)
        {
            if (directory.Parent == null) return directory.FullName;
            var target = directory.ResolveLinkTarget(true);
            if (target != null) return target.FullName;
            return Path.Combine(PhysicalPath(directory.Parent), directory.Name);
        }

        public static bool Overlaps(string left, string right)
        {
            static bool Intersects(string a, string b) =>
                string.Equals(a, b, StringComparison.OrdinalIgnoreCase) || Contains(a, b) || Contains(b, a);
            var a = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(left)));
            var b = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)));
            return Intersects(a.FullName, b.FullName) ||
                (a.Exists && b.Exists && Intersects(PhysicalPath(a), PhysicalPath(b)));
        }

        public static void Validate(string root, string folder)
        {
            if (!Path.IsPathFullyQualified(folder) || !Directory.Exists(folder))
                throw new DirectoryNotFoundException((UiText.IsChinese ? $"找不到仓库，请检查磁盘连接或重新选择目录。\n{folder}" : $"Repository not found. Check the drive or select a different folder.\n{folder}"));
            if (Path.GetPathRoot(folder) == folder)
                throw new IOException(UiText.Get("SelectAFolderForVARFilesNotAn"));
            foreach (var name in new[] { "AddonPackages", "ArchivedPackages", "InvalidPackages", "DeletedPackages" })
                if (Overlaps(folder, Path.Combine(root, name)))
                    throw new IOException((UiText.IsChinese ? $"仓库不能与 {name} 相同或互相包含。" : $"The repository and {name} must be separate folders with no overlap."));
            using var entries = Directory.EnumerateFileSystemEntries(folder).GetEnumerator();
            entries.MoveNext();
        }
    }
}

namespace CSharpV.Contracts.Catalog.Packer;

using System;
using System.Collections.Generic;
using System.IO;

/// <content>
/// Contains the operations on the source and resource directories.
/// </content>
/// <remarks>
/// The specification treats any failure to access a directory as an error to report, whatever its cause.
/// An <see cref="OutOfMemoryException"/> is not a directory error: it propagates.
/// </remarks>
internal static partial class Program
{
    /// <summary>
    /// Finds the first name of a list that is equal to a previous one, ignoring case.
    /// </summary>
    /// <param name="nameList">The names to check.</param>
    /// <param name="duplicate">The first duplicate name, or the empty string if there is none.</param>
    /// <returns><see langword="true"/> if a duplicate name is found; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="nameList"/> is <see langword="null"/>.</exception>
    internal static bool TryFindDuplicateName(IEnumerable<string> nameList, out string duplicate)
    {
        ArgumentNullException.ThrowIfNull(nameList);

        HashSet<string> NameSet = new(StringComparer.OrdinalIgnoreCase);

        foreach (string Name in nameList)
            if (!NameSet.Add(Name))
            {
                duplicate = Name;
                return true;
            }

        duplicate = string.Empty;
        return false;
    }

    private static bool TryPrepareResourceDirectory(string resourcePath, TextWriter error)
    {
        try
        {
            _ = Directory.CreateDirectory(resourcePath);

            foreach (string Subdirectory in Directory.GetDirectories(resourcePath))
                Directory.Delete(Subdirectory, recursive: true);

            return true;
        }
        catch (Exception args) when (args is not OutOfMemoryException)
        {
            error.WriteLine($"Unable to prepare the resource directory '{resourcePath}': {args.Message}");
            return false;
        }
    }

    private static bool TryPackAssemblies(string sourcePath, string resourcePath, TextWriter error)
    {
        if (!TryGetSubdirectories(sourcePath, error, out string[] AssemblyPathList))
            return false;

        string[] AssemblyNameList = Array.ConvertAll(AssemblyPathList, p => Path.GetFileName(p));

        if (TryFindDuplicateName(AssemblyNameList, out string Duplicate))
        {
            error.WriteLine($"Assembly name '{Duplicate}' is used by more than one directory in '{sourcePath}'.");
            return false;
        }

        foreach (string AssemblyPath in AssemblyPathList)
            if (!TryPackAssembly(AssemblyPath, Path.Combine(resourcePath, Path.GetFileName(AssemblyPath)), error))
                return false;

        return true;
    }

    private static bool TryPackAssembly(string assemblyPath, string resourceAssemblyPath, TextWriter error)
    {
        if (!TryGetSubdirectories(assemblyPath, error, out string[] VersionPathList))
            return false;

        if (VersionPathList.Length == 0)
        {
            error.WriteLine($"Assembly directory '{assemblyPath}' has no version directory.");
            return false;
        }

        string AssemblyName = Path.GetFileName(assemblyPath);

        foreach (string VersionPath in VersionPathList)
        {
            string VersionName = Path.GetFileName(VersionPath);

            if (!TryPackVersion(VersionPath, AssemblyName, VersionName, Path.Combine(resourceAssemblyPath, VersionName), error))
                return false;
        }

        return true;
    }

    private static bool TryGetSubdirectories(string path, TextWriter error, out string[] subdirectoryList)
    {
        try
        {
            subdirectoryList = Directory.GetDirectories(path);

            // The order of enumeration is not guaranteed, and sorting makes the first error reported the same on every run.
            Array.Sort(subdirectoryList, StringComparer.Ordinal);
            return true;
        }
        catch (Exception args) when (args is not OutOfMemoryException)
        {
            error.WriteLine($"Unable to read the directory '{path}': {args.Message}");
            subdirectoryList = [];
            return false;
        }
    }
}

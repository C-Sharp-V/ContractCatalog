namespace CSharpV.Contracts.Catalog.Packer;

using System;
using System.IO;

/// <summary>
/// Generates the resource files of the contract catalog from code contract files.
/// </summary>
internal static partial class Program
{
    /// <summary>
    /// The exit code when all resource files are written.
    /// </summary>
    internal const int SuccessExitCode = 0;

    /// <summary>
    /// The exit code when an error occurs.
    /// </summary>
    internal const int ErrorExitCode = 1;

    /// <summary>
    /// The name of the code contract file in each version directory.
    /// </summary>
    internal const string ContractFileName = "contracts.json";

    /// <summary>
    /// The name of the resource file written in each version directory.
    /// </summary>
    internal const string ResourceFileName = "contracts.bin";

    private static int Main(string[] args)
        => Run(args, Console.Error);

    /// <summary>
    /// Writes a resource file for each code contract file of a source directory, and reports the first error.
    /// </summary>
    /// <param name="args">The source directory and the resource directory. Additional arguments are ignored.</param>
    /// <param name="error">The writer that receives the error message.</param>
    /// <returns><see cref="SuccessExitCode"/> if all resource files are written; otherwise, <see cref="ErrorExitCode"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="args"/> or <paramref name="error"/> is <see langword="null"/>.</exception>
    internal static int Run(string[] args, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(error);

        if (args.Length < 2)
        {
            error.WriteLine("Two arguments are expected: the directory of code contract files and the resource directory.");
            return ErrorExitCode;
        }

        string SourcePath = args[0];
        string ResourcePath = args[1];

        return TryPrepareResourceDirectory(ResourcePath, error) && TryPackAssemblies(SourcePath, ResourcePath, error)
            ? SuccessExitCode
            : ErrorExitCode;
    }
}

namespace CSharpV.Contracts.Catalog.Packer.Test;

using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

// Prevents the current user from listing the content of a directory, until disposed.
internal sealed class ListingDenial : IDisposable
{
    private readonly string DirectoryPath;
    private readonly UnixFileMode OriginalMode;

    public ListingDenial(string directoryPath)
    {
        DirectoryPath = directoryPath;

        if (OperatingSystem.IsWindows())
        {
            DirectoryInfo Info = new(directoryPath);
            DirectorySecurity Security = Info.GetAccessControl();
            Security.AddAccessRule(CreateWindowsRule());
            Info.SetAccessControl(Security);
        }
        else
        {
            OriginalMode = File.GetUnixFileMode(directoryPath);
            File.SetUnixFileMode(directoryPath, UnixFileMode.None);
        }
    }

    // Some users, such as root on Linux, are not affected by access rights.
    public bool IsEffective()
    {
        try
        {
            _ = Directory.GetDirectories(DirectoryPath);
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }

    public void Dispose()
    {
        if (OperatingSystem.IsWindows())
        {
            DirectoryInfo Info = new(DirectoryPath);
            DirectorySecurity Security = Info.GetAccessControl();
            _ = Security.RemoveAccessRule(CreateWindowsRule());
            Info.SetAccessControl(Security);
        }
        else
        {
            File.SetUnixFileMode(DirectoryPath, OriginalMode);
        }
    }

    private static FileSystemAccessRule CreateWindowsRule()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException();

        using WindowsIdentity Identity = WindowsIdentity.GetCurrent();
        SecurityIdentifier User = Identity.User ?? throw new InvalidOperationException("The current user has no security identifier.");

        return new FileSystemAccessRule(User, FileSystemRights.ListDirectory, AccessControlType.Deny);
    }
}

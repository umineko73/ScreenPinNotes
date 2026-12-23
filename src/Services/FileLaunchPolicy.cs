// ScreenPinNotes - a desktop sticky notes app for Windows 11
// Copyright (C) 2026 umineko73
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, version 3 of the License.

using System.IO;
using System.Security.Cryptography;
using ScreenPinNotes.Models;

namespace ScreenPinNotes.Services;

internal static class FileLaunchPolicy
{
    private static readonly HashSet<string> ExecutableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".com", ".bat", ".cmd", ".ps1", ".psm1", ".vbs", ".vbe", ".js", ".jse",
        ".wsf", ".wsh", ".msi", ".msp", ".scr", ".cpl", ".hta", ".reg", ".lnk", ".url", ".jar",
        ".pif", ".msc", ".msix", ".msixbundle", ".appx", ".appxbundle", ".application", ".appref-ms",
        ".website", ".scf", ".py", ".pyw", ".sh", ".pl", ".rb", ".ahk", ".chm",
    };

    // Shortcuts may point somewhere else without changing the shortcut itself.
    private static readonly HashSet<string> Shortcuts = new(StringComparer.OrdinalIgnoreCase)
        { ".lnk", ".url", ".website", ".scf", ".appref-ms", ".application", ".pif" };

    internal static string? LocalFingerprint(string path)
    {
        try
        {
            var extension = Path.GetExtension(path);
            if (!ExecutableExtensions.Contains(extension) || Shortcuts.Contains(extension) ||
                !Path.IsPathFullyQualified(path) ||
                !char.IsAsciiLetter(path[0]) || path[1] != ':' || path.AsSpan(2).Contains(':'))
                return null;

            var file = new FileInfo(path);
            if (new DriveInfo(file.FullName[..3]).DriveType != DriveType.Fixed) return null;
            // Check from the drive down so a junction cannot redirect the lookup to a share.
            var parents = new Stack<DirectoryInfo>();
            for (var dir = file.Directory; dir != null; dir = dir.Parent) parents.Push(dir);
            foreach (var parent in parents)
                if ((parent.Attributes & FileAttributes.ReparsePoint) != 0) return null;
            if ((file.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0) return null;
            using var stream = file.OpenRead();
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
            or NotSupportedException or CryptographicException or System.Security.SecurityException)
        {
            return null;
        }
    }

    // Return the exact file shown to the user, or null on cancellation. Never cache consent.
    internal static string? Approve(string target, Func<string, bool> confirm,
        AppSettings? settings = null, bool external = true)
    {
        var path = target.Trim().Trim('"');
        if (!Path.IsPathFullyQualified(path) && Uri.TryCreate(path, UriKind.Absolute, out var uri))
        {
            if (!uri.IsFile) return target;
            path = uri.LocalPath;
        }

        path = path.TrimEnd(' ', '.');
        if (!ExecutableExtensions.Contains(Path.GetExtension(path))) return target;
        var fullPath = Path.GetFullPath(path);
        if (!external && settings is { SkipRegisteredFileWarnings: true } &&
            settings.RegisteredFileHashes.TryGetValue(fullPath, out var registered) &&
            LocalFingerprint(fullPath) is { } current && current == registered)
            return fullPath;

        return confirm(fullPath) ? fullPath : null;
    }
}

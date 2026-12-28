using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ConsoleOS.Setup;

public sealed class SetupEngine
{
    private const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ConsoleOS";
    private const string ManifestName = ".consoleos-install-files";
    private const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static string DefaultInstallDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "ConsoleOS");

    public string ResolvePayloadDirectory()
    {
        var baseDir = AppContext.BaseDirectory;
        var adjacentPayload = Path.Combine(baseDir, "payload");
        if (Directory.Exists(adjacentPayload) && File.Exists(Path.Combine(adjacentPayload, "ConsoleOS.exe")))
            return adjacentPayload;

        // Also support running directly next to ConsoleOS.exe in portable folder
        if (File.Exists(Path.Combine(baseDir, "ConsoleOS.exe")))
            return baseDir;

        return adjacentPayload;
    }

    public void Install(string installDir, bool createStartMenu, bool createDesktop, bool autoStart)
    {
        var payload = ResolvePayloadDirectory();
        if (!Directory.Exists(payload) || !File.Exists(Path.Combine(payload, "ConsoleOS.exe")))
            throw new DirectoryNotFoundException($"Release payload containing ConsoleOS.exe was not found near {payload}.");

        installDir = Path.GetFullPath(installDir);
        Directory.CreateDirectory(installDir);
        var manifest = Path.Combine(installDir, ManifestName);
        if (Directory.EnumerateFileSystemEntries(installDir).Any() && !File.Exists(manifest))
            throw new InvalidOperationException("Choose an empty installation folder. Existing files will not be overwritten.");
        var installed = CopyDirectoryExcludingSetup(payload, installDir);

        // Copy Setup itself into installDir so Uninstall works standalone
        var selfExe = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(selfExe) && File.Exists(selfExe))
        {
            var destSetup = Path.Combine(installDir, "ConsoleOS.Setup.exe");
            if (!selfExe.Equals(destSetup, StringComparison.OrdinalIgnoreCase))
                File.Copy(selfExe, destSetup, true);
        }

        installed.Add("ConsoleOS.Setup.exe");
        File.WriteAllLines(manifest, installed);
        var exePath = Path.Combine(installDir, "ConsoleOS.exe");
        var setupInstalledPath = Path.Combine(installDir, "ConsoleOS.Setup.exe");

        if (createStartMenu)
        {
            var programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            var folder = Path.Combine(programs, "ConsoleOS");
            Directory.CreateDirectory(folder);
            CreateShortcut(Path.Combine(folder, "ConsoleOS.lnk"), exePath, installDir, "ConsoleOS Console Environment");
            CreateShortcut(Path.Combine(folder, "Uninstall ConsoleOS.lnk"), setupInstalledPath, installDir, "Uninstall ConsoleOS", "--uninstall");
        }

        if (createDesktop)
        {
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            CreateShortcut(Path.Combine(desktop, "ConsoleOS.lnk"), exePath, installDir, "ConsoleOS Console Environment");
        }

        using (var runKey = Registry.CurrentUser.CreateSubKey(RunRegPath, true))
        {
            if (autoStart)
                runKey?.SetValue("ConsoleOS", $"\"{exePath}\" --autostart");
            else
                runKey?.DeleteValue("ConsoleOS", false);
        }

        using (var uninst = Registry.CurrentUser.CreateSubKey(UninstallRegPath, true))
        {
            uninst?.SetValue("DisplayName", "ConsoleOS");
            uninst?.SetValue("DisplayVersion", "1.0.0");
            uninst?.SetValue("Publisher", "ConsoleOS Open Source");
            uninst?.SetValue("InstallLocation", installDir);
            uninst?.SetValue("DisplayIcon", exePath);
            uninst?.SetValue("UninstallString", $"\"{setupInstalledPath}\" --uninstall");
            uninst?.SetValue("NoModify", 1, RegistryValueKind.DWord);
            uninst?.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
    }

    public void Uninstall(bool removeAppData)
    {
        string? installDir = null;
        using (var key = Registry.CurrentUser.OpenSubKey(UninstallRegPath, false))
            installDir = key?.GetValue("InstallLocation") as string;

        installDir ??= DefaultInstallDir;

        // Terminate running ConsoleOS instance safely if open
        foreach (var proc in Process.GetProcessesByName("ConsoleOS"))
        {
            try { proc.CloseMainWindow(); proc.WaitForExit(1500); } catch { }
        }

        using (var runKey = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
            runKey?.DeleteValue("ConsoleOS", false);

        Registry.CurrentUser.DeleteSubKeyTree(UninstallRegPath, false);

        var startMenuFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "ConsoleOS");
        foreach (var shortcut in new[] { "ConsoleOS.lnk", "Uninstall ConsoleOS.lnk" })
            if (File.Exists(Path.Combine(startMenuFolder, shortcut))) File.Delete(Path.Combine(startMenuFolder, shortcut));

        var desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ConsoleOS.lnk");
        if (File.Exists(desktopLnk))
            File.Delete(desktopLnk);

        var manifest = Path.Combine(installDir, ManifestName);
        if (File.Exists(manifest))
        {
            var selfExe = Environment.ProcessPath;
            foreach (var relative in File.ReadAllLines(manifest))
            {
                var file = SafeChildPath(installDir, relative);
                if (file is null || string.Equals(file, selfExe, StringComparison.OrdinalIgnoreCase)) continue;
                try { if (File.Exists(file)) File.Delete(file); } catch { }
            }
            File.Delete(manifest);
        }
        // Older installations without a manifest are deliberately left intact.

        if (removeAppData)
        {
            var appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ConsoleOS");
            if (Directory.Exists(appData))
                try { Directory.Delete(appData, true); } catch { }
        }
    }

    private static List<string> CopyDirectoryExcludingSetup(string sourceDir, string targetDir)
    {
        var manifest = Path.Combine(targetDir, ManifestName);
        var previous = File.Exists(manifest) ? File.ReadAllLines(manifest).ToHashSet(StringComparer.OrdinalIgnoreCase) : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var installed = new List<string>();
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (var file in Directory.EnumerateFiles(sourceDir, "*", options))
        {
            if (Path.GetFileName(file).Equals("ConsoleOS.Setup.exe", StringComparison.OrdinalIgnoreCase)) continue;
            var relative = Path.GetRelativePath(sourceDir, file);
            var dest = SafeChildPath(targetDir, relative) ?? throw new IOException("Unsafe install path.");
            if (File.Exists(dest) && !previous.Contains(relative)) throw new IOException($"Refusing to overwrite an unrelated file: {relative}");
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(file, dest, true);
            installed.Add(relative);
        }
        return installed;
    }

    private static string? SafeChildPath(string root, string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative)) return null;
        var basePath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var full = Path.GetFullPath(Path.Combine(basePath, relative));
        if (!full.StartsWith(basePath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return null;
        for (var current = full; current is not null; current = Path.GetDirectoryName(current))
        {
            if ((File.Exists(current) || Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return null;
            if (string.Equals(current, basePath, StringComparison.OrdinalIgnoreCase)) break;
        }
        return full;
    }

    private static void CreateShortcut(string lnkPath, string targetPath, string workingDir, string description, string args = "")
    {
        var type = Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046"));
        if (type is null) return;
        var link = (IShellLinkW?)Activator.CreateInstance(type);
        if (link is null) return;
        try
        {
            link.SetPath(targetPath);
            link.SetWorkingDirectory(workingDir);
            link.SetDescription(description);
            if (!string.IsNullOrWhiteSpace(args))
                link.SetArguments(args);
            link.SetIconLocation(targetPath, 0);
            ((IPersistFile)link).Save(lnkPath, true);
        }
        finally
        {
            if (Marshal.IsComObject(link))
                Marshal.ReleaseComObject(link);
        }
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath(nint pszFile, int cch, nint pfd, uint fFlags);
        void GetIDList(out nint ppidl);
        void SetIDList(nint pidl);
        void GetDescription(nint pszName, int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory(nint pszDir, int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments(nint pszArgs, int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out ushort pwHotkey);
        void SetHotkey(ushort wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation(nint pszIconPath, int cch, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
        void Resolve(nint hwnd, uint fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    [ComImport, Guid("0000010b-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPersistFile
    {
        void GetClassID(out Guid pClassID);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
        void GetCurFile([Out, MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
    }
}


using System.Runtime.InteropServices;
using System.Text;

namespace ConsoleOS.Windows.Discovery;

public sealed record ResolvedShortcut(
    string TargetPath,
    string Arguments,
    string WorkingDirectory,
    string IconLocation,
    int IconIndex);

public static class ShortcutResolver
{
    public static ResolvedShortcut? ResolveLnk(string lnkPath)
    {
        if (!File.Exists(lnkPath)) return null;

        IShellLinkW? link = null;
        try
        {
            var shellLinkType = Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046"));
            if (shellLinkType is null) return null;

            link = (IShellLinkW?)Activator.CreateInstance(shellLinkType);
            if (link is null) return null;

            var persistFile = (IPersistFile)link;
            persistFile.Load(lnkPath, 0);

            var targetSb = new StringBuilder(1024);
            var data = new WIN32_FIND_DATAW();
            link.GetPath(targetSb, targetSb.Capacity, ref data, 0);

            var argsSb = new StringBuilder(2048);
            link.GetArguments(argsSb, argsSb.Capacity);

            var workDirSb = new StringBuilder(1024);
            link.GetWorkingDirectory(workDirSb, workDirSb.Capacity);

            var iconSb = new StringBuilder(1024);
            link.GetIconLocation(iconSb, iconSb.Capacity, out int iconIndex);

            var target = Environment.ExpandEnvironmentVariables(targetSb.ToString().Trim());
            var iconPath = Environment.ExpandEnvironmentVariables(iconSb.ToString().Trim());
            if (string.IsNullOrWhiteSpace(iconPath))
                iconPath = target;

            return new ResolvedShortcut(
                target,
                argsSb.ToString().Trim(),
                Environment.ExpandEnvironmentVariables(workDirSb.ToString().Trim()),
                iconPath,
                iconIndex);
        }
        catch
        {
            return null;
        }
        finally
        {
            if (link is not null && Marshal.IsComObject(link))
                Marshal.ReleaseComObject(link);
        }
    }

    public static ResolvedShortcut? ResolveUrl(string urlPath)
    {
        if (!File.Exists(urlPath)) return null;
        try
        {
            string url = string.Empty;
            string iconFile = string.Empty;
            int iconIndex = 0;

            foreach (var raw in File.ReadLines(urlPath))
            {
                var line = raw.Trim();
                if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
                    url = line[4..].Trim();
                else if (line.StartsWith("IconFile=", StringComparison.OrdinalIgnoreCase))
                    iconFile = Environment.ExpandEnvironmentVariables(line[9..].Trim());
                else if (line.StartsWith("IconIndex=", StringComparison.OrdinalIgnoreCase))
                    int.TryParse(line[10..].Trim(), out iconIndex);
            }

            if (string.IsNullOrWhiteSpace(url)) return null;
            return new ResolvedShortcut(url, string.Empty, string.Empty, iconFile, iconIndex);
        }
        catch
        {
            return null;
        }
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cchMaxPath, ref WIN32_FIND_DATAW pfd, uint fFlags);
        void GetIDList(out nint ppidl);
        void SetIDList(nint pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cchMaxName);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cchMaxPath);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cchMaxPath);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out ushort pwHotkey);
        void SetHotkey(ushort wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cchIconPath, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
        void Resolve(nint hwnd, uint fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    [ComImport]
    [Guid("0000010b-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPersistFile
    {
        void GetClassID(out Guid pClassID);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, uint dwMode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string pszFileName, [MarshalAs(UnmanagedType.Bool)] bool fRemember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string pszFileName);
        void GetCurFile([Out, MarshalAs(UnmanagedType.LPWStr)] out string ppszFileName);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WIN32_FIND_DATAW
    {
        public uint dwFileAttributes;
        public global::System.Runtime.InteropServices.ComTypes.FILETIME ftCreationTime;
        public global::System.Runtime.InteropServices.ComTypes.FILETIME ftLastAccessTime;
        public global::System.Runtime.InteropServices.ComTypes.FILETIME ftLastWriteTime;
        public uint nFileSizeHigh;
        public uint nFileSizeLow;
        public uint dwReserved0;
        public uint dwReserved1;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string cFileName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
        public string cAlternateFileName;
    }
}

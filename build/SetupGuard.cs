using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

// Separate from WinUI so the updater can wait until the CLR itself is unloaded.
internal static class SetupGuard
{
    private const int Timeout = 20000;

    private static bool CloseManagers(string root, bool updating, bool legacy)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        const string exe = "WTSkinManager.WinUI.exe";
        paths.Add(Path.Combine(root, exe));
        paths.Add(Path.Combine(root, "app", exe));
        if (legacy) paths.Add(Path.Combine(root, "WTSkinManager.exe"));

        int session;
        using (var current = Process.GetCurrentProcess()) session = current.SessionId;
        bool delay = updating;
        var timer = Stopwatch.StartNew();
        var requested = new HashSet<int>();
        while (timer.ElapsedMilliseconds < Timeout)
        {
            bool running = false;
            foreach (string path in paths)
            {
                if (!File.Exists(path)) continue;
                foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))
                using (p)
                {
                    try
                    {
                        if (p.SessionId != session ||
                            !string.Equals(p.MainModule.FileName, path, StringComparison.OrdinalIgnoreCase))
                            continue;
                        running = delay = true;
                        if (!requested.Contains(p.Id) && p.CloseMainWindow()) requested.Add(p.Id);
                        p.WaitForExit(150);
                    }
                    catch (InvalidOperationException) { if (!p.HasExited) throw; }
                    catch (System.ComponentModel.Win32Exception) { if (!p.HasExited) throw; }
                }
            }
            if (running) { Thread.Sleep(50); continue; }
            if (!delay) return true;
            Thread.Sleep(1000);
            delay = false;
        }
        return false;
    }

    [STAThread]
    private static int Main(string[] args)
    {
        bool launch = args.Length == 4 && args[0] == "launch";
        try
        {
            if (!launch && (args.Length != 2 || (args[0] != "check" && args[0] != "legacy"))) return 2;
            if (!CloseManagers(Path.GetFullPath(args[1]), launch, args[0] == "legacy"))
                throw new IOException("请关闭管理器后重试。 / Close the manager and retry.");
            if (launch)
            {
                using (var input = File.OpenRead(args[2]))
                using (var sha = SHA256.Create())
                {
                    string hash = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "");
                    if (!hash.Equals(args[3], StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("安装包校验失败。 / Installer verification failed.");
                    Process.Start(new ProcessStartInfo(args[2]) { UseShellExecute = true });
                }
            }
            return 0;
        }
        catch (Exception error)
        {
            if (launch) MessageBox.Show(error.Message, "WTSkinManager", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
    }
}

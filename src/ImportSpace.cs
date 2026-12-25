using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace WtSkin
{
    /// <summary>按实际写入卷汇总，挂载点和盘符别名不能仅靠路径首字母判断。</summary>
    internal sealed class ImportSpace
    {
        internal sealed class Volume
        {
            public string Id;
            public string Root;
            public long Available;
            public long Required;
        }

        private readonly Func<string, Volume> resolve;
        private readonly Dictionary<string, Volume> volumes =
            new Dictionary<string, Volume>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Volume> paths =
            new Dictionary<string, Volume>(StringComparer.OrdinalIgnoreCase);

        internal ImportSpace(Func<string, Volume> resolve)
        {
            this.resolve = resolve;
        }

        internal void Add(string path, long bytes)
        {
            if (bytes == 0) return;
            Volume volume;
            if (!paths.TryGetValue(path, out volume))
            {
                try
                {
                    Volume current = resolve(Path.GetFullPath(path));
                    if (!volumes.TryGetValue(current.Id, out volume))
                    {
                        volume = current;
                        volumes.Add(current.Id, volume);
                    }
                    else
                    {
                        volume.Available = Math.Min(volume.Available, current.Available);
                    }
                    paths.Add(path, volume);
                }
                catch (Exception ex)
                {
                    throw new IOException(Lang.T("无法查询磁盘空间：", "Cannot query free space: ") + path + " (" + ex.Message + ")", ex);
                }
            }
            volume.Required = checked(volume.Required + bytes);
        }

        internal void Check()
        {
            foreach (Volume volume in volumes.Values)
            {
                long required = checked(volume.Required + volume.Required / 5);
                if (volume.Available < required)
                {
                    throw new IOException(volume.Root + Lang.T(" 空间不足，需约 ", " has insufficient space. Required: ") +
                        Util.HumanSize(required) + Lang.T("，可用 ", ", available: ") + Util.HumanSize(volume.Available));
                }
            }
        }

        internal static Volume Resolve(string path)
        {
            // 新目录尚未创建时查询最近的现有父目录，权限错误直接向上传递。
            while (true)
            {
                try
                {
                    if ((File.GetAttributes(path) & FileAttributes.Directory) == 0)
                        throw new IOException(path);
                    break;
                }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
                string parent = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(parent)) throw new DirectoryNotFoundException(path);
                path = parent;
            }

            StringBuilder root = new StringBuilder(32768);
            if (!GetVolumePathName(path, root, root.Capacity))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            string mount = root.ToString();
            StringBuilder id = new StringBuilder(128);
            bool remote = GetDriveType(mount) == DriveType.Network;
            if (!remote && !GetVolumeNameForVolumeMountPoint(mount, id, id.Capacity))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            long available, capacity, free;
            if (!GetDiskFreeSpaceEx(path, out available, out capacity, out free))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            return new Volume { Id = remote ? mount : id.ToString(), Root = mount, Available = available };
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern DriveType GetDriveType(string root);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetVolumePathName(string path, StringBuilder root, int length);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetVolumeNameForVolumeMountPoint(string root, StringBuilder id, int length);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetDiskFreeSpaceEx(string path, out long available, out long capacity, out long free);
    }
}

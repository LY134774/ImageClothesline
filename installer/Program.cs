using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("图片晾衣绳安装程序")]
[assembly: AssemblyProduct("图片晾衣绳")]

namespace ImageClothesline.Setup
{
    internal static class Program
    {
        private const string Name = "图片晾衣绳";
        private const string Executable = "ImageClothesline.exe";

        [STAThread]
        private static int Main()
        {
            if (!Environment.Is64BitOperatingSystem)
            {
                MessageBox.Show("图片晾衣绳需要 64 位 Windows。", Name);
                return 1;
            }

            if (MessageBox.Show("将为当前 Windows 用户安装图片晾衣绳，并在桌面创建一个快捷方式。", Name,
                MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK)
                return 0;

            try
            {
                string sid = WindowsIdentity.GetCurrent().User.Value;
                using (var appMutex = new Mutex(false, @"Local\ImageClothesline-" + sid))
                {
                    bool ready;
                    try { ready = appMutex.WaitOne(0); }
                    catch (AbandonedMutexException) { ready = true; }

                    if (!ready)
                    {
                        MessageBox.Show("请先从右下角托盘退出图片晾衣绳，再重新运行安装程序。", Name,
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return 1;
                    }

                    try
                    {
                        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                        Install(Path.Combine(local, "Programs", "ImageClothesline"), desktop,
                            Assembly.GetExecutingAssembly());
                    }
                    finally { appMutex.ReleaseMutex(); }
                }

                MessageBox.Show("安装完成。双击桌面的「图片晾衣绳」即可打开。", Name,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
            catch (Exception error)
            {
                MessageBox.Show("安装没有完成。\n" + error.Message, Name,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        internal static void Install(string programDirectory, string desktopDirectory, Assembly payload)
        {
            if (!Path.IsPathRooted(programDirectory) || !Path.IsPathRooted(desktopDirectory)
                || !Directory.Exists(desktopDirectory))
                throw new IOException("无法找到当前用户的应用目录或桌面。");

            string executable = Path.Combine(programDirectory, Executable);
            string config = executable + ".config";
            string shortcut = Path.Combine(desktopDirectory, Name + ".lnk");

            ValidateShortcut(shortcut);
            Directory.CreateDirectory(programDirectory);

            var changes = new[] { new FileChange(executable), new FileChange(config), new FileChange(shortcut) };
            try
            {
                Extract(payload, Executable, changes[0].Staged);
                Extract(payload, Executable + ".config", changes[1].Staged);
                ValidateInstalledVersion(executable, changes[0].Staged);
                WriteShortcut(changes[2].Staged, executable, programDirectory);

                foreach (FileChange change in changes)
                    change.Apply();
            }
            catch (Exception installError)
            {
                var errors = new List<Exception>();
                for (int i = changes.Length - 1; i >= 0; i--)
                {
                    try { changes[i].Rollback(); }
                    catch (Exception rollbackError) { errors.Add(rollbackError); }
                }

                if (errors.Count != 0)
                {
                    errors.Insert(0, installError);
                    throw new IOException("无法恢复部分原文件。旧文件的备份保存在原文件旁。", new AggregateException(errors));
                }
                throw;
            }
            finally
            {
                foreach (FileChange change in changes)
                    change.CleanUp();
            }
        }

        private static void Extract(Assembly payload, string name, string destination)
        {
            using (Stream source = payload.GetManifestResourceStream(name))
            {
                if (source == null)
                    throw new InvalidDataException("安装包缺少 " + name + "。");
                using (var file = new FileStream(destination, FileMode.CreateNew, FileAccess.Write))
                    source.CopyTo(file);
            }
        }

        private static void ValidateInstalledVersion(string installed, string staged)
        {
            if (!File.Exists(installed)) return;

            var existing = AssemblyName.GetAssemblyName(installed);
            var incoming = AssemblyName.GetAssemblyName(staged);
            if (!string.Equals(existing.Name, incoming.Name, StringComparison.Ordinal))
                throw new IOException("安装目录里已有其他同名程序。请检查该文件后再安装。");
            if (existing.Version > incoming.Version)
                throw new IOException("此电脑已安装更新的版本。请使用对应版本的安装包。");
        }

        private static void ValidateShortcut(string path)
        {
            if (!File.Exists(path)) return;

            WithShortcut(path, link =>
            {
                string target = link.TargetPath;
                if (!string.Equals(Path.GetFileName(target), Executable, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("桌面已有同名快捷方式，指向其他程序。请先为它改名。");
            });
        }

        private static void WriteShortcut(string path, string executable, string directory)
        {
            WithShortcut(path, link =>
            {
                link.TargetPath = executable;
                link.WorkingDirectory = directory;
                link.IconLocation = executable + ",0";
                link.Description = "打开图片晾衣绳";
                link.Save();
            });
        }

        private static void WithShortcut(string path, Action<dynamic> action)
        {
            object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            object link = null;
            try
            {
                link = ((dynamic)shell).CreateShortcut(path);
                action(link);
            }
            finally
            {
                if (link != null) Marshal.FinalReleaseComObject(link);
                Marshal.FinalReleaseComObject(shell);
            }
        }

        private sealed class FileChange
        {
            private readonly string destination;
            private readonly string backup;
            private bool applied;
            private bool replaced;
            private bool preserveBackup;

            internal string Staged { get; private set; }

            internal FileChange(string destination)
            {
                this.destination = destination;
                string workName = Path.Combine(Path.GetDirectoryName(destination), ".ImageClothesline-" + Guid.NewGuid().ToString("N"));
                Staged = workName + Path.GetExtension(destination);
                backup = workName + ".bak";
            }

            internal void Apply()
            {
                replaced = File.Exists(destination);
                if (replaced) File.Replace(Staged, destination, backup);
                else File.Move(Staged, destination);
                applied = true;
            }

            internal void Rollback()
            {
                if (!applied) return;

                try
                {
                    if (replaced) File.Replace(backup, destination, null);
                    else File.Delete(destination);
                }
                catch
                {
                    preserveBackup = true;
                    throw;
                }
            }

            internal void CleanUp()
            {
                DeleteTemporaryFile(Staged);
                if (!preserveBackup) DeleteTemporaryFile(backup);
            }

            private static void DeleteTemporaryFile(string path)
            {
                try { File.Delete(path); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}

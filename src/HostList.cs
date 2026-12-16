using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ZapretHappTray
{
    internal static class HostList
    {
        const string Start = "# BEGIN ZapretHappTray";
        const string End = "# END ZapretHappTray";
        public static string Find()
        {
            string cmd = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\zapret","ImagePath","") as string;
            var match = Regex.Match(cmd ?? "", @"(?:^|\s)--hostlist(?:=|\s+)""?([a-z]:\\[^""\r\n]*?\\list-general-user\.txt)(?:""|\s|$)", RegexOptions.IgnoreCase);
            if (!match.Success) return null;
            string file = Path.GetFullPath(match.Groups[1].Value);
            if (!File.Exists(file) || Path.GetFileName(file) != "list-general-user.txt") return null;
            return file;
        }

        public static string Merge(string original, string[] sites)
        {
            int begin = original.IndexOf(Start, StringComparison.Ordinal);
            int end = original.IndexOf(End, StringComparison.Ordinal);
            if (begin >= 0 || end >= 0)
            {
                if (begin < 0 || end < begin || (begin > 0 && original[begin-1] != '\n') ||
                    original.LastIndexOf(Start, StringComparison.Ordinal) != begin ||
                    original.LastIndexOf(End, StringComparison.Ordinal) != end)
                    throw new InvalidDataException("Проверьте границы блока ZapretHappTray в списке zapret.");
                int after = end + End.Length;
                if (original.Substring(after).StartsWith("\r\n")) after += 2;
                else if (original.Substring(after).StartsWith("\n")) after++;
                original = original.Remove(begin, after-begin);
            }
            if (sites.Length == 0) return original;
            return original + (original.Length > 0 && !original.EndsWith("\n") ? "\r\n" : "") +
                Start + "\r\n" + string.Join("\r\n",sites) + "\r\n" + End + "\r\n";
        }

        public static void Save(Rules before, Rules after)
        {
            if (!before.SyncList && !after.SyncList) { after.Save(); return; }
            string file = Find();
            if (file == null)
            {
                if (!after.SyncList) { after.Save(); return; }
                throw new IOException("Служба не использует доступный list-general-user.txt. Снимите флажок синхронизации.");
            }
            for (FileSystemInfo item = new FileInfo(file); item != null;
                item = item is FileInfo ? ((FileInfo)item).Directory : ((DirectoryInfo)item).Parent)
                if ((item.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Синхронизация через ссылки отключена.");
            string old = File.ReadAllText(file, new UTF8Encoding(false,true));
            string updated = Merge(old, after.SyncList ? after.Direct : new string[0]);
            if (old == updated) { after.Save(); return; }
            string backup = file + ".tray-" + DateTime.Now.ToString("yyyyMMdd-HHmmssfff") + ".bak";
            Rules.AtomicWrite(file, updated, backup);
            try { after.Save(); }
            catch { File.Replace(backup, file, null); throw; }
            AppLog.Write("Обновлён list-general-user.txt. Резервная копия рядом с файлом.");
        }
    }
}

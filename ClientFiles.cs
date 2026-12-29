using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
static class ClientFiles {
    public static bool Supported(string path) {
        string ext=Path.GetExtension(path);
        return String.Equals(ext,".exe",StringComparison.OrdinalIgnoreCase)||String.Equals(ext,".bin",StringComparison.OrdinalIgnoreCase);
    }
    // False for shared places such as the desktop, where the folder rule would capture unrelated programs.
    public static bool DedicatedFolder(string dir) {
        string full=Path.GetFullPath(dir).TrimEnd(new char[]{'\\','/'});if(full.Length==0||Path.GetPathRoot(Path.GetFullPath(dir)).TrimEnd(new char[]{'\\','/'})==full)return false;
        string profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var shared=new List<string>{profile,Path.Combine(profile,"Downloads"),Path.Combine(profile,"Desktop"),Path.Combine(profile,"OneDrive"),Path.Combine(profile,"AppData")};
        foreach(var place in new Environment.SpecialFolder[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory,Environment.SpecialFolder.MyDocuments,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.LocalApplicationData,Environment.SpecialFolder.ApplicationData,Environment.SpecialFolder.CommonApplicationData,Environment.SpecialFolder.Windows,Environment.SpecialFolder.System})shared.Add(Environment.GetFolderPath(place));
        // A shared place, or any folder that contains one.
        foreach(string place in shared)if(place.Length>0&&(place.TrimEnd(new char[]{'\\','/'})+Path.DirectorySeparatorChar).StartsWith(full+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return false;
        return true;
    }
    public static string[] Patterns(IEnumerable<string> selected,string launcher) {
        var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string dir=Path.GetDirectoryName(Path.GetFullPath(launcher));
        paths.Add(Path.GetFullPath(launcher));
        foreach(string p in selected) {
            string full=Path.GetFullPath(p);
            if(!Supported(full)||!File.Exists(full))throw new Exception("Geçerli .exe veya .bin client dosyası seçin.");
            if(!String.Equals(Path.GetDirectoryName(full),dir,StringComparison.OrdinalIgnoreCase))throw new Exception("Client ve launcher aynı oyun klasöründe olmalı.");
            paths.Add(full);
        }
        foreach(string name in new string[]{"metin2client.bin","sezar2client.bin"}) {
            string p=Path.Combine(dir,name);if(File.Exists(p))paths.Add(p);
        }
        var patterns=new List<string>();foreach(string p in paths)patterns.Add("(?i)^"+Regex.Escape(p)+"$");
        // Launchers often start a differently named client, sometimes from a subfolder.
        if(DedicatedFolder(dir))patterns.Add("(?i)^"+Regex.Escape(dir)+@"\\.+$");
        return patterns.ToArray();
    }
}

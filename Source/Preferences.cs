using System;
using System.Globalization;
using System.IO;
using System.Text;

internal static class Preferences {
    static string Folder() {
        string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if(String.IsNullOrEmpty(root) || !Path.IsPathRooted(root)) throw new IOException();
        string dir=Path.Combine(root,"NariUSB");
        if(Directory.Exists(dir) && (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)
            throw new IOException();
        return dir;
    }
    internal static bool Parse(string value,out int rgb,out int mode,out int level) {
        rgb=mode=level=0;
        if(value==null || value.Length>32) return false;
        string[] parts=value.Split(',');
        var culture=CultureInfo.InvariantCulture;
        return parts.Length==3 && Int32.TryParse(parts[0],NumberStyles.None,culture,out rgb) &&
            Int32.TryParse(parts[1],NumberStyles.None,culture,out mode) &&
            Int32.TryParse(parts[2],NumberStyles.None,culture,out level) &&
            rgb>=0 && rgb<=0xffffff && mode>=0 && mode<=3 && level>=0 && level<=100;
    }
    public static bool TryLoad(out int rgb,out int mode,out int level) {
        rgb=mode=level=0;
        try {
            string file=Path.Combine(Folder(),"preview.txt");
            if(!File.Exists(file) || (File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0) return false;
            using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                if(input.Length>32) return false;
                byte[] data=new byte[(int)input.Length];
                return input.Read(data,0,data.Length)==data.Length &&
                    Parse(Encoding.ASCII.GetString(data),out rgb,out mode,out level);
            }
        } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(System.Security.SecurityException) {}
        return false;
    }
    public static bool Save(int rgb,int mode,int level) {
        try {
            string dir=Folder();
            Directory.CreateDirectory(dir);
            string file=Path.Combine(dir,"preview.txt");
            if(File.Exists(file) && (File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0) return false;
            string temp=Path.Combine(dir,Path.GetRandomFileName());
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var writer=new StreamWriter(output,Encoding.ASCII))
                writer.Write(String.Format(CultureInfo.InvariantCulture,"{0},{1},{2}",rgb,mode,level));
            try {
                if(File.Exists(file)) File.Replace(temp,file,null);
                else File.Move(temp,file);
                return true;
            } finally {if(File.Exists(temp)) File.Delete(temp);}
        } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(System.Security.SecurityException) {}
        return false;
    }
}

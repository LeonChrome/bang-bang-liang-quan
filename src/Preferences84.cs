using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

// 仅存 1 字节显示选项，用当前 Windows 账户加密并校验。没有文件即未启用。
// 禁止从名单、窗口或启动项推断偏好。关闭时仅删除上次成功读入或写出的版本。
internal sealed class Preferences84
{
    private static readonly byte[] Key=Encoding.ASCII.GetBytes("LPVIEW01");
    private readonly string path;
    private byte[] saved;
    private byte flags=3;
    internal bool Available {get;private set;}
    internal bool Enabled {get{return saved!=null;}}
    internal bool Mirror {get{return (flags&1)!=0;}}
    internal bool Follow {get{return (flags&2)!=0;}}
    internal Mood Mode {get{return (Mood)(flags>>2);}}

    private Preferences84(string file){path=file;}

    internal static Preferences84 Load()
    {
        try
        {
            string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if(String.IsNullOrEmpty(root))throw new IOException();
            return Load(Path.Combine(root,"QuietView","display-v1.qvp"));
        }
        catch(Exception){return new Preferences84(null);}
    }

    internal static Preferences84 Load(string file)
    {
        try
        {
            string full=Path.GetFullPath(file);
            if(full.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(full)).DriveType!=DriveType.Fixed)
                throw new IOException();
            var result=new Preferences84(full);
            var existing=result.Read();
            if(existing!=null)
            {
                var plain=ProtectedData.Unprotect(existing,Key,DataProtectionScope.CurrentUser);
                if(plain.Length!=1 || (plain[0]>>2)>(int)Mood.Hide ||
                   ((plain[0]&1)==0 && (plain[0]>>2)!=0))throw new InvalidDataException();
                result.flags=plain[0];
                result.saved=existing;
            }
            result.Available=true;
            return result;
        }
        catch(Exception){return new Preferences84(null);}
    }

    private void CheckFolder()
    {
        string folder=Path.GetDirectoryName(path);
        if(Directory.Exists(folder) && (File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("显示偏好目录是链接，未写入。");
        if(File.Exists(folder))throw new IOException("显示偏好目录被同名文件占用。");
    }
    private byte[] Read()
    {
        CheckFolder();
        try
        {
            if((File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)
                throw new IOException("显示偏好文件路径异常。");
            using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(input.Length==0 || input.Length>16384)throw new InvalidDataException();
                byte[] data=new byte[(int)input.Length];
                for(int offset=0;offset<data.Length;)
                {
                    int n=input.Read(data,offset,data.Length-offset);
                    if(n==0)throw new EndOfStreamException();
                    offset+=n;
                }
                return data;
            }
        }
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
    }

    private bool StillOwned(bool deleting)
    {
        var current=Read();
        if(current==null && deleting)return false;
        if(current==null || current.Length!=saved.Length || !SameBytes(current,saved))
            throw new IOException("显示偏好文件已被其他程序更改，未覆盖。");
        return true;
    }
    private static bool SameBytes(byte[] a,byte[] b)
    {
        for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;
        return true;
    }

    internal void Save(bool enabled,bool mirror,bool follow,Mood mode)
    {
        if(!Available)throw new IOException("无法读取显示偏好，已保留原文件。");
        if(!enabled)
        {
            if(Enabled && StillOwned(true))File.Delete(path);
            saved=null;flags=3;
            return;
        }
        if(mode!=Mood.Quiet && mode!=Mood.Dim && mode!=Mood.Hide)
            throw new ArgumentOutOfRangeException("mode");
        int mood=mirror?(int)mode:0;
        byte next=(byte)((mirror?1:0)|(follow?2:0)|(mood<<2));
        if(Enabled && flags==next){StillOwned(false);return;}

        byte[] data=ProtectedData.Protect(new[]{next},Key,DataProtectionScope.CurrentUser);
        if(data.Length>16384)throw new InvalidDataException("显示偏好文件过大。");
        string folder=Path.GetDirectoryName(path);
        Directory.CreateDirectory(folder);
        CheckFolder();
        string temp=Path.Combine(folder,Path.GetRandomFileName());
        bool created=false;
        try
        {
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                created=true;
                output.Write(data,0,data.Length);
                output.Flush(true);
            }
            if(Enabled){StillOwned(false);File.Replace(temp,path,null);}
            else File.Move(temp,path);
            created=false;
            saved=data;flags=next;
        }
        finally
        {
            if(created)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}

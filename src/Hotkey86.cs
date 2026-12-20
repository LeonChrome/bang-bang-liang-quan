using System;
using System.IO;
using System.Windows.Forms;

// Runs on the owner window's UI thread. Only IDs 1 and 5 belong to this action.
internal sealed class Hotkey86 : IDisposable
{
    internal const Keys Default=Keys.Control|Keys.Alt|Keys.F7;
    private const Keys Modifiers=Keys.Control|Keys.Alt|Keys.Shift;
    private const uint NoRepeat=0x4000;
    private const int FileTag=0x014b4851; // QHK, version 1
    private readonly Func<int,uint,uint,bool> register;
    private readonly Func<int,bool> unregister;
    private string file;
    private byte[] saved;
    private bool loaded,started,disposed;
    private int current,retired;
    internal Keys Chord {get;private set;}
    internal bool Active {get{return current!=0;}}
    internal string Error {get;private set;}

    internal Hotkey86(IntPtr hwnd,string settingsFile=null):this(settingsFile,
        (id,mods,key)=>Native.RegisterHotKey(hwnd,id,mods,key),
        id=>Native.UnregisterHotKey(hwnd,id)){}

    // Tests supply an isolated file and fake registration functions.
    internal Hotkey86(string path,Func<int,uint,uint,bool> acquire,Func<int,bool> release)
    {
        file=path;register=acquire;unregister=release;Chord=Default;
    }
    internal static string Format(Keys chord)
    {
        var key=chord&Keys.KeyCode;
        string prefix=((chord&Keys.Control)!=0?"Ctrl + ":"")+((chord&Keys.Alt)!=0?"Alt + ":"")+
            ((chord&Keys.Shift)!=0?"Shift + ":"");
        if(key==Keys.None)return prefix.Length==0?"":prefix.Substring(0,prefix.Length-3);
        return prefix+(key>=Keys.D0 && key<=Keys.D9?((int)key-(int)Keys.D0).ToString():key.ToString());
    }
    internal static string Validate(Keys chord)
    {
        Keys key=chord&Keys.KeyCode,mods=chord&Keys.Modifiers;
        if((mods&~Modifiers)!=0 || (mods&(Keys.Control|Keys.Alt))==0)
            return "需要按住 Ctrl 或 Alt，也可以加 Shift。";
        if(key==Keys.F12)return "F12 是系统保留键，请换一个键。";
        if(!(key>=Keys.A && key<=Keys.Z || key>=Keys.D0 && key<=Keys.D9 || key>=Keys.F1 && key<=Keys.F11))
            return "主键请选择 A–Z、上排数字 0–9 或 F1–F11。";
        if(mods==(Keys.Control|Keys.Alt))
        {
            if(key==Keys.F8)return "此组合已用于「设置群聊」。";
            if(key==Keys.F9)return "此组合已用于「暂停或恢复遮挡」。";
            if(key==Keys.F10)return "此组合已为「重播动画」保留。";
        }
        // Windows can register many application-local editing shortcuts globally.
        if(key==Keys.F4 && (mods==Keys.Alt || mods==Keys.Control || mods==(Keys.Alt|Keys.Shift)) ||
            mods==Keys.Control && "ACFVXYSZWNOPT".IndexOf((char)key)>=0 ||
            mods==(Keys.Control|Keys.Shift) && "STWZ".IndexOf((char)key)>=0)
            return "这个组合常用于编辑或关闭窗口，请换一个组合。";
        return null;
    }
    private static uint ToWin32(Keys chord)
    {
        return ((chord&Keys.Alt)!=0?1U:0U) | ((chord&Keys.Control)!=0?2U:0U) | ((chord&Keys.Shift)!=0?4U:0U);
    }
    internal bool Accepts(int id,IntPtr lParam)
    {
        // Reject queued notifications from a previous binding, even after ID reuse.
        return Active && id==current &&
            (lParam.ToInt64() & ~(long)NoRepeat)==(((long)(Chord&Keys.KeyCode)<<16)|ToWin32(Chord));
    }
    internal void Start()
    {
        if(started || disposed)return;
        started=true;
        try
        {
            saved=Read();loaded=true;
            if(saved!=null)
            {
                if(saved.Length!=12 || BitConverter.ToInt32(saved,0)!=FileTag ||
                    BitConverter.ToInt32(saved,4)!=~BitConverter.ToInt32(saved,8))throw new InvalidDataException();
                var value=(Keys)BitConverter.ToInt32(saved,4);
                if(Validate(value)!=null)throw new InvalidDataException();
                Chord=value;
            }
        }
        catch(InvalidDataException){Error="快捷键配置损坏，请重新设置并保存。";return;}
        catch(Exception){Error="快捷键配置不可读，请检查文件后重试。";return;}
        Error=Change(Chord,false);
    }
    internal string TrySave(Keys chord)
    {
        if(!started || disposed)return "快捷键服务尚未就绪。";
        string error=Validate(chord);
        if(error!=null)return error;
        return Change(chord,true);
    }
    private string Change(Keys chord,bool persist)
    {
        if(Active && Chord==chord)return null;
        // Reserve the replacement first. Never give up a working shortcut to test a candidate.
        if(retired!=0 && !unregister(retired))return "旧快捷键尚未释放，请重试。";
        retired=0;
        int next=current==1?5:1;
        if(!register(next,ToWin32(chord)|NoRepeat,(uint)(chord&Keys.KeyCode)))
            return Format(chord)+" 已被占用或 Windows 不允许注册。";
        try
        {
            if(persist)Save(chord);
        }
        catch(Exception)
        {
            Release(next);
            return "无法保存快捷键，文件可能被占用或已变更。";
        }
        int previous=current;
        current=next;Chord=chord;Error=null;
        if(previous!=0)Release(previous);
        return null;
    }
    private void Release(int id)
    {
        if(!unregister(id))retired=id;
    }
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        if(Active)unregister(current);
        if(retired!=0)unregister(retired);
        current=retired=0;
    }

    // No profile I/O before Start. A fresh install using F7 creates no files.
    private byte[] Read()
    {
        if(file==null)
        {
            string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if(String.IsNullOrEmpty(root))throw new IOException();
            file=Path.Combine(root,"QuietView","hotkey-v1.qvk");
        }
        string full=Path.GetFullPath(file);
        if(full.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(full)).DriveType!=DriveType.Fixed)
            throw new IOException();
        string folder=Path.GetDirectoryName(file);
        if(File.Exists(folder) || Directory.Exists(folder) && (File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)
            throw new IOException();
        try
        {
            if((File.GetAttributes(file)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)
                throw new IOException();
            using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var input=new BinaryReader(stream))
            {
                if(stream.Length>4096)throw new IOException();
                return input.ReadBytes((int)stream.Length);
            }
        }
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
    }
    private static bool Same(byte[] a,byte[] b)
    {
        if(a==null || b==null)return a==b;
        if(a.Length!=b.Length)return false;
        for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;
        return true;
    }
    private void Save(Keys chord)
    {
        byte[] previous=Read();
        if(loaded && !Same(previous,saved))throw new IOException();
        byte[] data=new byte[12];
        BitConverter.GetBytes(FileTag).CopyTo(data,0);
        BitConverter.GetBytes((int)chord).CopyTo(data,4);
        BitConverter.GetBytes(~(int)chord).CopyTo(data,8);
        if(!Same(data,previous))
        {
            string folder=Path.GetDirectoryName(file);
            Directory.CreateDirectory(folder);
            string temp=Path.Combine(folder,Path.GetRandomFileName());
            bool created=false;
            try
            {
                using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    created=true;stream.Write(data,0,data.Length);stream.Flush(true);
                }
                if(!Same(previous,Read()))throw new IOException();
                if(previous==null)File.Move(temp,file);
                else File.Replace(temp,file,null);
                created=false;
            }
            finally
            {
                if(created)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        saved=data;loaded=true;
    }
}

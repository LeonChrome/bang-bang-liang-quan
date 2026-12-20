using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

// 手动存取。文件只含名单名称、头像备注与头像像素。窗口身份、标题截图和坐标不进入文件。
internal static class ListArchive
{
    internal const int MaxRooms=64;
    private const int Limit=32*1024*1024;
    private static readonly byte[] Magic=Encoding.ASCII.GetBytes("QVLIST01");
    private static readonly byte[] Purpose=Encoding.ASCII.GetBytes("QuietView.LocalLists.v1");
    private static readonly Encoding Utf8=new UTF8Encoding(false,true);
    private static InvalidDataException Invalid()
    {
        return new InvalidDataException("名单文件损坏或版本不兼容，请选择「爱与和平」或旧版「静读」导出的名单。");
    }
    private static InvalidDataException TooBig()
    {
        return new InvalidDataException("名单文件不能超过 32 MB，请减少名单或头像后再试。");
    }
    private static int PixelCount(int w,int h)
    {
        if(w<6 || h<6 || w>640 || h>640)throw new InvalidDataException("名单中的头像尺寸应在 6 至 640 像素之间。");
        return 4*w*h;
    }
    private static string Label(Room r)
    {
        return String.IsNullOrWhiteSpace(r.Label)?"群聊 "+r.Number:r.Label;
    }
    private static int TextSize(string s)
    {
        if(s==null)return 1;
        if(s.Length>24)throw new InvalidDataException("每个名单名称或头像备注最多 24 个字符。");
        foreach(char c in s)if(Char.IsControl(c))throw new InvalidDataException("名称和备注中不能包含换行或控制字符。");
        try{return 1+Utf8.GetByteCount(s);}
        catch(EncoderFallbackException){throw new InvalidDataException("名称或备注包含不完整的字符，请检查末尾的表情符号。");}
    }
    private static void WriteText(BinaryWriter writer,string text)
    {
        byte[] bytes=Utf8.GetBytes(text??String.Empty);
        try{writer.Write((byte)bytes.Length);writer.Write(bytes);}
        finally{Array.Clear(bytes,0,bytes.Length);}
    }
    private static string ReadText(BinaryReader reader)
    {
        int count=reader.ReadByte();
        if(count>24*3)throw Invalid();
        byte[] bytes=reader.ReadBytes(count);
        try
        {
            if(bytes.Length!=count)throw Invalid();
            string text=Utf8.GetString(bytes);
            if(TextSize(text)!=count+1)throw Invalid();
            return text;
        }
        finally{Array.Clear(bytes,0,bytes.Length);}
    }
    private static int Measure(List<Room> rooms)
    {
        if(rooms==null || rooms.Count<1 || rooms.Count>MaxRooms)
            throw new InvalidDataException("最多可保存 "+MaxRooms+" 份名单，请先移除不需要的名单。");
        int n=Magic.Length+1;
        foreach(Room r in rooms)
        {
            if(r==null || r.Members.Count>12)throw new InvalidDataException("每份名单最多包含 12 个头像。");
            n+=TextSize(Label(r))+1;
            foreach(Avatar a in r.Members)
            {
                if(a==null || a.Pixels==null || a.Pixels.Length!=PixelCount(a.W,a.H))throw Invalid();
                n+=TextSize(a.Note)+4+a.Pixels.Length;
                if(n>Limit)throw TooBig();
            }
        }
        if(n>Limit)throw TooBig();
        return n;
    }
    // 清空自动保存时使用独立的空标记。临近上限时用实际加密长度验证，
    // 避免逐次加人或追加文件后直到下次启动才发现整份名单无法保存。
    internal static void Validate(List<Room> rooms)
    {
        if(rooms!=null && rooms.Count==0)return;
        if(Measure(rooms)>Limit-4096)Encode(rooms);
    }
    internal static byte[] Encode(List<Room> rooms)
    {
        byte[] plain=new byte[Measure(rooms)];
        try
        {
            using(var writer=new BinaryWriter(new MemoryStream(plain,true),Utf8))
            {
                writer.Write(Magic);
                writer.Write((byte)rooms.Count);
                foreach(Room r in rooms)
                {
                    WriteText(writer,Label(r));
                    writer.Write((byte)r.Members.Count);
                    foreach(Avatar a in r.Members)
                    {
                        WriteText(writer,a.Note);
                        writer.Write((ushort)a.W);writer.Write((ushort)a.H);writer.Write(a.Pixels);
                    }
                }
                if(writer.BaseStream.Position!=plain.Length)throw Invalid();
            }
            byte[] cipher=ProtectedData.Protect(plain,Purpose,DataProtectionScope.CurrentUser);
            int size=Magic.Length+4+cipher.Length;
            if(size>Limit)throw TooBig();
            var file=new byte[size];
            Buffer.BlockCopy(Magic,0,file,0,Magic.Length);
            Buffer.BlockCopy(BitConverter.GetBytes(cipher.Length),0,file,Magic.Length,4);
            Buffer.BlockCopy(cipher,0,file,Magic.Length+4,cipher.Length);
            return file;
        }
        catch(CryptographicException ex)
        {
            throw new InvalidOperationException("Windows 无法为当前用户加密名单。未写入文件。",ex);
        }
        finally{Array.Clear(plain,0,plain.Length);}
    }
    internal static List<Room> Decode(byte[] encrypted)
    {
        int header=Magic.Length+4;
        if(encrypted==null || encrypted.Length<=header)throw Invalid();
        if(encrypted.Length>Limit)throw TooBig();
        for(int i=0;i<Magic.Length;i++)if(encrypted[i]!=Magic[i])throw Invalid();
        int length=BitConverter.ToInt32(encrypted,Magic.Length);
        if(length!=encrypted.Length-header)throw Invalid();
        byte[] cipher=new byte[length],plain=null;
        Buffer.BlockCopy(encrypted,header,cipher,0,length);
        var rooms=new List<Room>();
        bool ready=false;
        try
        {
            plain=ProtectedData.Unprotect(cipher,Purpose,DataProtectionScope.CurrentUser);
            if(plain.Length>Limit)throw TooBig();
            using(var reader=new BinaryReader(new MemoryStream(plain,false),Utf8))
            {
                foreach(byte b in Magic)if(reader.ReadByte()!=b)throw Invalid();
                int count=reader.ReadByte();
                if(count<1 || count>MaxRooms)throw Invalid();
                for(int i=0;i<count;i++)
                {
                    string label=ReadText(reader);
                    if(String.IsNullOrWhiteSpace(label))throw Invalid();
                    var r=new Room(0,label);
                    rooms.Add(r);
                    int members=reader.ReadByte();
                    if(members>12)throw Invalid();
                    for(int j=0;j<members;j++)
                    {
                        string note=ReadText(reader);
                        int width=reader.ReadUInt16(),height=reader.ReadUInt16();
                        int bytes=PixelCount(width,height);
                        if(bytes>reader.BaseStream.Length-reader.BaseStream.Position)throw Invalid();
                        r.Members.Add(new Avatar{Note=note,Imported=true,W=width,H=height,Pixels=reader.ReadBytes(bytes)});
                    }
                }
                if(reader.BaseStream.Position!=plain.Length)throw Invalid();
            }
            ready=true;
            return rooms;
        }
        catch(CryptographicException ex)
        {
            throw new InvalidDataException("无法解密。请使用原电脑和原 Windows 用户导出的完整名单。",ex);
        }
        catch(EndOfStreamException){throw Invalid();}
        catch(DecoderFallbackException){throw Invalid();}
        finally
        {
            if(plain!=null)Array.Clear(plain,0,plain.Length);
            if(!ready)foreach(Room room in rooms)room.Dispose();
        }
    }
    private static string LocalPath(string path)
    {
        if(String.IsNullOrWhiteSpace(path) || path.StartsWith(@"\\",StringComparison.Ordinal))
            throw new IOException("请在本机磁盘上选择名单文件。");
        string full=Path.GetFullPath(path);
        string root=Path.GetPathRoot(full);
        if(root.Length!=3 || full.IndexOf(':',2)>=0 || String.IsNullOrEmpty(Path.GetFileName(full)))
            throw new IOException("请在本机磁盘上选择名单文件。");
        DriveType type=new DriveInfo(root).DriveType;
        if(type!=DriveType.Fixed && type!=DriveType.Removable && type!=DriveType.Ram)
            throw new IOException("请选择本机磁盘，不能使用网络路径。");
        for(string dir=Path.GetDirectoryName(full);dir!=null;dir=Path.GetDirectoryName(dir))
            if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("请选择本机普通文件夹，避免使用链接或重定向目录。");
        if(File.Exists(full) && (File.GetAttributes(full)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("请选择本机的普通名单文件，不能使用链接。");
        return full;
    }
    internal static void Save(string path,List<Room> rooms)
    {
        string file=LocalPath(path);
        string automatic=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QuietView","remember-v1.qvl");
        if(String.Equals(automatic,file,StringComparison.OrdinalIgnoreCase))
            throw new IOException("这是「记住名单」的自动保存位置。请另选文件导出，以免覆盖自动副本。");
        byte[] bytes=Encode(rooms);
        string temp=Path.Combine(Path.GetDirectoryName(file),Path.GetRandomFileName());
        bool created=false;
        try
        {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                created=true;stream.Write(bytes,0,bytes.Length);stream.Flush(true);
            }
            if(File.Exists(file))File.Replace(temp,file,null);
            else File.Move(temp,file);
            created=false;
        }
        finally
        {
            if(created)
            {
                try{File.Delete(temp);}
                catch(IOException){}
                catch(UnauthorizedAccessException){}
            }
        }
    }
    internal static List<Room> Read(string path)
    {
        byte[] bytes;
        using(var stream=new FileStream(LocalPath(path),FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            if(stream.Length>Limit)throw TooBig();
            if(stream.Length<=Magic.Length+4)throw Invalid();
            bytes=new byte[(int)stream.Length];
            int n=0;
            while(n<bytes.Length)
            {
                int got=stream.Read(bytes,n,bytes.Length-n);
                if(got==0)throw Invalid();
                n+=got;
            }
        }
        return Decode(bytes);
    }
    internal static List<Room> ReadForAppend(string path,List<Room> current)
    {
        var added=Read(path);
        try
        {
            var combined=new List<Room>(current);
            combined.AddRange(added);
            Validate(combined);
            return added;
        }
        catch
        {
            foreach(var r in added)r.Dispose();
            throw;
        }
    }
}

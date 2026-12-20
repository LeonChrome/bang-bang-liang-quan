using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Forms;

internal sealed partial class Quiet
{
    // 未勾选时不创建目录。空名单用明确的标识，损坏或被截断的文件不会被当作空名单。
    private static readonly byte[] EmptyLists=System.Text.Encoding.ASCII.GetBytes("QVEMPTY1");
    private bool rememberReady, rememberSync, rememberPending;
    private string rememberedHash;
#if CHECKLAYERS
    private string sandboxListFile;
#endif
    private string RememberPath(bool create)
    {
#if CHECKLAYERS
        if(sandboxListFile!=null)return sandboxListFile;
#endif
        string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if(String.IsNullOrEmpty(root) || root.StartsWith(@"\\") ||
           new DriveInfo(Path.GetPathRoot(root)).DriveType!=DriveType.Fixed)
            throw new IOException();
        string folder=Path.Combine(root,"QuietView");
        string path=Path.Combine(folder,"remember-v1.qvl");
        if(create)Directory.CreateDirectory(folder);
        if((Directory.Exists(folder) && (File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0) ||
           (File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0))
            throw new IOException();
        return path;
    }
    private static string Digest(byte[] bytes)
    {
        using(var hash=SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(bytes));
    }
    private static byte[] ReadRemembered(string file)
    {
        using(var input=File.OpenRead(file))
        {
            if(input.Length<EmptyLists.Length || input.Length>32*1024*1024)throw new InvalidDataException();
            using(var reader=new BinaryReader(input))
            {
                byte[] bytes=reader.ReadBytes((int)input.Length);
                if(bytes.Length!=input.Length)throw new EndOfStreamException();
                return bytes;
            }
        }
    }
    private void InitializeRemember()
    {
        if(rememberReady)return;
        remember.Checked=false;
        rememberHint.Text="仅本次使用，退出后清空。";
        try
        {
            string file=RememberPath(false);
            if(File.Exists(file))
            {
                byte[] bytes=ReadRemembered(file);
                if(!PixelBytes.Equal(bytes,EmptyLists))
                {
                    var loaded=ListArchive.Decode(bytes);
                    foreach(var room in loaded){room.Number=++serial;rooms.Add(room);}
                    State("名单已恢复",rooms.Count==1 && rooms[0].Members.Count!=0?
                        "点下方「绑定群聊」，再点目标群名即可尝试自动定位。":"请在「管理名单」中绑定群聊，绑定后才会开始过滤。");
                }
                rememberedHash=Digest(bytes);
                remember.Checked=true;
                rememberHint.Text="本机加密保存，重启后需重新绑定。";
            }
            rememberReady=true;
        }
        catch(Exception)
        {
            remember.Enabled=false;
            rememberHint.Text="本地名单读取失败，未修改原文件。";
        }
    }
    internal static string CommitRemembered(string file,List<Room> source,string previous)
    {
        byte[] bytes=source.Count==0?EmptyLists:ListArchive.Encode(source);
        string next=Digest(bytes);
        string temp=Path.Combine(Path.GetDirectoryName(file),Path.GetRandomFileName());
        bool created=false;
        try
        {
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                created=true;
                output.Write(bytes,0,bytes.Length);output.Flush(true);
            }
            if(previous==null)File.Move(temp,file);
            else
            {
                // 仅更新本次亲自创建、或在启动时成功读入且此后没有被外部修改的副本。
                if(Digest(ReadRemembered(file))!=previous)throw new IOException();
                File.Replace(temp,file,null);
            }
            created=false;return next;
        }
        finally
        {
            if(created)try{File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    internal static void RemoveRemembered(string file,string previous)
    {
        // 文件已被移走时仍允许关闭开关，避免下一次勾选也一直失败。
        try{if(Digest(ReadRemembered(file))!=previous)throw new IOException();}
        catch(FileNotFoundException){return;}
        catch(DirectoryNotFoundException){return;}
        File.Delete(file);
    }
    private void SaveRemembered()
    {
        rememberedHash=CommitRemembered(RememberPath(true),rooms,rememberedHash);
        rememberPending=false;
        rememberHint.Text="本机加密保存，重启后需重新绑定。";
    }
    private void ChangeRemember(object sender,EventArgs e)
    {
        if(!rememberReady || rememberSync || exiting)return;
        rememberSync=true;
        try
        {
            if(remember.Checked){SaveRemembered();return;}
            if(rememberedHash!=null)
            {
                if(rememberedHash!=Digest(EmptyLists) &&
                   MessageBox.Show(this,"关闭后将删除本机自动保存的名单，包括旧版保存的名单。当前名单仍可使用到退出，手动导出的文件不受影响。是否继续？",
                       "关闭记住名单",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                       MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
                {remember.Checked=true;return;}
                RemoveRemembered(RememberPath(false),rememberedHash);
                rememberedHash=null;
            }
            rememberPending=false;
            rememberHint.Text="仅本次使用，退出后清空。";
        }
        catch(Exception)
        {
            remember.Checked=rememberedHash!=null;
            rememberHint.Text=remember.Checked?"未能删除本地副本，已保留。":"未能保存，当前名单仅本次有效。";
        }
        finally{rememberSync=false;}
    }
    private bool RememberChanges()
    {
        if(!rememberReady || rememberSync || !remember.Checked || exiting)return true;
        try{SaveRemembered();return true;}
        catch(Exception)
        {
            rememberPending=true;
            rememberHint.Text="本机副本未更新，重启可能恢复旧名单。";
            return false;
        }
    }
    private void TryFinishRemember()
    {
        if(rememberPending)RememberChanges();
    }
}

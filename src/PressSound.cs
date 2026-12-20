using System;
using System.IO;
using System.Runtime.InteropServices;

// UI 线程专用。一个进程只有一条拟音声道，切群、暂停和失焦都能立即中断。
// 原始 PCM 全在程序内，无临时文件。离屏重回时从当前时间继续，绝不从头响一遍。
internal static class PressSound
{
    [DllImport("winmm.dll",EntryPoint="PlaySoundW",SetLastError=true)]
    private static extern bool PlaySound(IntPtr sound,IntPtr module,uint flags);
    private static object owner;
    private static int serial;
    private static GCHandle pin;
    private static byte[] wave,slice;
    internal static void Stop(object source)
    {
        if(owner==source)Stop();
    }
    internal static void Stop()
    {
        if(!pin.IsAllocated){owner=null;return;}
        PlaySound(IntPtr.Zero,IntPtr.Zero,0);
        pin.Free(); owner=null;
    }
    private static void WriteLength(byte[] bytes,int index,int length)
    {
        Buffer.BlockCopy(BitConverter.GetBytes(length),0,bytes,index,4);
    }
    internal static byte[] From(int ms)
    {
        if(wave==null)
        {
            using(var stream=typeof(PressSound).Assembly.GetManifestResourceStream("gag.wav"))
            using(var reader=new BinaryReader(stream))wave=reader.ReadBytes((int)stream.Length);
            if(wave.Length!=1920044 || BitConverter.ToInt32(wave,28)!=192000 || BitConverter.ToInt32(wave,36)!=0x61746164)
                throw new InvalidDataException();
        }
        if(ms<=0)return wave;
        if(slice==null)slice=new byte[wave.Length];
        int skip=Math.Min(9999,ms)*192,length=wave.Length-44-skip;
        Buffer.BlockCopy(wave,0,slice,0,44);
        Buffer.BlockCopy(wave,44+skip,slice,44,length);
        WriteLength(slice,4,length+36);WriteLength(slice,40,length);
        return slice;
    }
    internal static void Sync(object source,int play,int ms,bool enabled)
    {
        if(!enabled || ms<0 || ms>=CowStage.Duration){Stop(source);return;}
        if(owner==source && play==serial)return;
        Stop();
        try
        {
            var raw=From(ms);
            pin=GCHandle.Alloc(raw,GCHandleType.Pinned);
            serial=play;owner=source;
            // SND_MEMORY | SND_NODEFAULT | SND_ASYNC
            if(!PlaySound(pin.AddrOfPinnedObject(),IntPtr.Zero,7))pin.Free();
        }
        catch(Exception){Stop();}
    }
}

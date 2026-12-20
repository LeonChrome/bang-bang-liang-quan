using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Windows.Foundation.Metadata;
using Windows.Graphics.Capture;
using Windows.Security.Authorization.AppCapabilityAccess;

// 只有显式点击选项才会走权限请求。把新 API 隔离在独立方法，旧系统能继续运行默认捕获。
internal static class CaptureBorder
{
    internal static bool Supported()
    {
        try
        {
            return ApiInformation.IsMethodPresent("Windows.Graphics.Capture.GraphicsCaptureAccess","RequestAccessAsync")
                && ApiInformation.IsWriteablePropertyPresent("Windows.Graphics.Capture.GraphicsCaptureSession","IsBorderRequired");
        }
        catch(Exception) { return false; }
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static Task<bool> Request()
    {
        var result=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var op=GraphicsCaptureAccess.RequestAccessAsync(GraphicsCaptureAccessKind.Borderless);
        op.Completed=delegate(Windows.Foundation.IAsyncOperation<AppCapabilityAccessStatus> action, Windows.Foundation.AsyncStatus status)
        {
            bool allowed=false;
            try { allowed=status==Windows.Foundation.AsyncStatus.Completed && action.GetResults()==AppCapabilityAccessStatus.Allowed; }
            catch(Exception) {}
            finally { try{action.Close();}catch(Exception){} result.TrySetResult(allowed); }
        };
        return result.Task;
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Apply(GraphicsCaptureSession session)
    {
        session.IsBorderRequired=false;
        return !session.IsBorderRequired;
    }
}

internal sealed partial class Quiet
{
    private bool noBorder, changingBorder, requestingBorder;
    private readonly bool canHideBorder=CaptureBorder.Supported();
    private System.Windows.Forms.CheckBox border;
    private System.Windows.Forms.Label borderHint;
    private void BorderControls()
    {
        bool ready=!selecting && !requestingBorder;
        border.Enabled=canHideBorder && mirror.Checked && ready;
        mirror.Enabled=ready;
        if(!mirror.Checked)borderHint.Text="兼容模式不使用窗口捕获。";
        else if(!canHideBorder)borderHint.Text="此系统不支持隐藏捕获边框。";
        else if(requestingBorder)borderHint.Text="正在等待 Windows 授权…";
        else if(noBorder)borderHint.Text="已获授权。其他程序捕获时仍可能显示。";
        else borderHint.Text="仅勾选时向 Windows 申请权限。";
    }
    private void KeepBorder(string why)
    {
        changingBorder=true;
        try{noBorder=false;border.Checked=false;}
        finally{changingBorder=false;}
        BorderControls();borderHint.Text=why;
    }
    private async void ChangeBorder(object sender,EventArgs e)
    {
        if(changingBorder || requestingBorder)return;
        if(!border.Checked)
        {
            noBorder=false;Detach();BorderControls();Tick(null,EventArgs.Empty);return;
        }
        // 等待系统权限期间继续显示和更新旧图层。拒绝时无需重建捕获。
        requestingBorder=true;BorderControls();UpdateActions();
        bool allowed=false;
        try { if(canHideBorder)allowed=await CaptureBorder.Request(); }
        catch(Exception) { allowed=false; }
        if(exiting || IsDisposed)return;
        requestingBorder=false;UpdateActions();
        if(!allowed){KeepBorder("系统未授权，已保留边框。同帧显示可继续用。");return;}
        noBorder=true;Detach();BorderControls();Tick(null,EventArgs.Empty);
    }
}

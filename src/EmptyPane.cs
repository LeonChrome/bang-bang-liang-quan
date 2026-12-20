using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed class EmptyPane : Control
{
    private readonly string symbol,title,help;
    public EmptyPane(string icon,string caption,string description)
    {
        symbol=icon;title=caption;help=description;AccessibleName=caption;
        BackColor=Color.White;DoubleBuffered=true;ResizeRedraw=true;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        float k=DeviceDpi/96f;
        int size=Math.Min((int)(50*k),Height/3),mid=Width/2,top=Math.Max(0,(Height-size-(int)(62*k))/2);
        Theme.Box(g,new Rectangle(mid-size/2,top,size,size),size/2,Theme.Wash,Color.Transparent);
        int d=size/2;
        Theme.Glyph(g,symbol,new Rectangle(mid-d/2,top+size/4,d,d),Theme.Red);
        using(var f=Theme.Font((int)(15*k),true))
        using(var s=Theme.Font((int)(12*k)))
        {
            TextRenderer.DrawText(g,title,f,new Rectangle(2,top+size+(int)(8*k),Width-4,(int)(25*k)),Theme.Ink,Theme.Center);
            TextRenderer.DrawText(g,help,s,new Rectangle(2,top+size+(int)(35*k),Width-4,(int)(22*k)),Theme.Sub,Theme.Center);
        }
    }
}

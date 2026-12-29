using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace NeviSocks {
internal static class Theme {
    public static readonly Color Background=Color.FromArgb(16,18,24),Surface=Color.FromArgb(25,28,37),Input=Color.FromArgb(19,22,30),Border=Color.FromArgb(46,50,64),Text=Color.FromArgb(239,241,248),Muted=Color.FromArgb(158,165,185),Accent=Color.FromArgb(117,89,229),Lilac=Color.FromArgb(180,163,255),Warning=Color.FromArgb(244,187,107);
    public static GraphicsPath Shape(RectangleF r,float radius){var p=new GraphicsPath();float d=radius*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
}
internal sealed class PremiumCard:Panel {
    public PremiumCard(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;float s=e.Graphics.DpiX/96f;using(var p=Theme.Shape(new RectangleF(1,1,Width-3,Height-3),12*s))using(var b=new SolidBrush(Theme.Surface))using(var pen=new Pen(Theme.Border)){e.Graphics.FillPath(b,p);e.Graphics.DrawPath(pen,p);}}
}
internal sealed class PremiumComboBox:ComboBox {
    public PremiumComboBox(){DrawMode=DrawMode.OwnerDrawFixed;}
    protected override void OnSelectedIndexChanged(EventArgs e){base.OnSelectedIndexChanged(e);Invalidate();}
    protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        if(m.Msg==0x000F){using(var g=Graphics.FromHwnd(Handle))PaintSelection(g);}
        else if((m.Msg==0x0317||m.Msg==0x0318)&&m.WParam!=IntPtr.Zero){using(var g=Graphics.FromHdc(m.WParam))PaintSelection(g);}
    }
    void PaintSelection(Graphics g){
        using(var background=new SolidBrush(Theme.Input))g.FillRectangle(background,ClientRectangle);float scale=g.DpiX/96f;int pad=(int)(10*scale),arrow=(int)(28*scale);
        var textArea=new Rectangle(pad,0,Math.Max(0,Width-arrow-pad),Height);
        TextRenderer.DrawText(g,SelectedIndex>=0?GetItemText(SelectedItem):"Proxy seç...",Font,textArea,Enabled?Theme.Text:Theme.Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        g.SmoothingMode=SmoothingMode.AntiAlias;float x=Width-15*scale,y=Height/2f;
        using(var pen=new Pen(Enabled?Theme.Muted:Theme.Border,1.5f*scale))g.DrawLines(pen,new[]{new PointF(x-4*scale,y-2*scale),new PointF(x,y+2*scale),new PointF(x+4*scale,y-2*scale)});
    }
    protected override void OnDrawItem(DrawItemEventArgs e){Color fill=(e.State&DrawItemState.Selected)!=0&&DroppedDown?Theme.Accent:Theme.Input;using(var b=new SolidBrush(fill))e.Graphics.FillRectangle(b,e.Bounds);string text=e.Index>=0?GetItemText(Items[e.Index]):"Proxy seç...";TextRenderer.DrawText(e.Graphics,text,Font,e.Bounds,Enabled?Theme.Text:Theme.Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);if((e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();}
}
internal sealed class PremiumButton:Button {
    public bool Primary {get;set;}bool hover,pressed;
    public PremiumButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;BackColor=Theme.Background;ForeColor=Theme.Text;Cursor=Cursors.Hand;Font=new Font("Segoe UI",10,FontStyle.Bold);}
    protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hover=pressed=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){pressed=true;Invalidate();base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnEnabledChanged(EventArgs e){Invalidate();base.OnEnabledChanged(e);}
    protected override void OnPaint(PaintEventArgs e){
        e.Graphics.Clear(BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;float s=e.Graphics.DpiX/96f;
        Color fill=!Enabled?Color.FromArgb(25,28,35):Primary?(pressed?Color.FromArgb(95,71,195):hover?Color.FromArgb(135,108,244):Theme.Accent):pressed?Theme.Input:hover?Color.FromArgb(39,43,56):Theme.Surface;
        using(var p=Theme.Shape(new RectangleF(1,1,Width-3,Height-3),8*s))using(var b=new SolidBrush(fill))using(var pen=new Pen(Primary&&Enabled?fill:Theme.Border)){e.Graphics.FillPath(b,p);e.Graphics.DrawPath(pen,p);}
        TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,Enabled?Theme.Text:Color.FromArgb(101,108,128),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
        if(Focused&&ShowFocusCues){var r=ClientRectangle;r.Inflate(-5,-5);ControlPaint.DrawFocusRectangle(e.Graphics,r,Theme.Lilac,fill);}
    }
}
}

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace NeviSocks {
internal sealed class ClientTabStrip:Control {
 string[] items=new string[0];int selected,offset;float scale=1;
 internal Action<int> TabSelected,TabClosed;internal Action AddRequested;
 void RequestAdd(){if(AddRequested!=null)AddRequested();} void RequestSelect(int index){if(TabSelected!=null)TabSelected(index);} void RequestClose(int index){if(TabClosed!=null)TabClosed(index);}
 int Cell {get{return (int)(152*scale);}} int View {get{return Math.Max(1,Width-(int)(106*scale));}}
 internal ClientTabStrip(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable,true);BackColor=Theme.Background;Cursor=Cursors.Hand;TabStop=true;AccessibleName="Client sekmeleri";AccessibleRole=AccessibleRole.PageTabList;}
 internal void SetTabs(string[] titles,int index){items=titles;selected=index;EnsureVisible();Invalidate();}
 void EnsureVisible(){if(selected*Cell<offset)offset=selected*Cell;if((selected+1)*Cell>offset+View)offset=(selected+1)*Cell-View;Clamp();}
 void Clamp(){offset=Math.Max(0,Math.Min(offset,Math.Max(0,items.Length*Cell-View)));}
 protected override void OnResize(EventArgs e){base.OnResize(e);EnsureVisible();Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  float dpi=e.Graphics.DpiX/96f;if(dpi!=scale){scale=dpi;EnsureVisible();}Clamp();e.Graphics.Clear(Theme.Background);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
  var clip=e.Graphics.Save();e.Graphics.SetClip(new Rectangle(0,0,View,Height));
  for(int i=0;i<items.Length;i++){
   var r=new Rectangle(i*Cell-offset,1,Cell-(int)(6*scale),Height-3);if(r.Right<0||r.Left>View)continue;
   bool active=i==selected;using(var shape=Theme.Shape(r,7*scale))using(var fill=new SolidBrush(active?Theme.Surface:Theme.Input))using(var border=new Pen(active?Theme.Accent:Theme.Border)){e.Graphics.FillPath(fill,shape);e.Graphics.DrawPath(border,shape);}
   var title=new Rectangle(r.Left+(int)(12*scale),r.Top,r.Width-(int)(40*scale),r.Height);
   TextRenderer.DrawText(e.Graphics,items[i],Font,title,Enabled?(active?Theme.Text:Theme.Muted):Theme.Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
   if(items.Length>1)TextRenderer.DrawText(e.Graphics,"×",Font,new Rectangle(r.Right-(int)(27*scale),r.Top,(int)(24*scale),r.Height),Theme.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
  }
  e.Graphics.Restore(clip);
  DrawGlyph(e.Graphics,"‹",Width-(int)(100*scale),(int)(28*scale),offset>0);
  DrawGlyph(e.Graphics,"›",Width-(int)(69*scale),(int)(28*scale),offset<items.Length*Cell-View);
  DrawGlyph(e.Graphics,"+",Width-(int)(36*scale),(int)(36*scale),true);
  if(Focused&&ShowFocusCues){var r=ClientRectangle;r.Inflate(-2,-2);ControlPaint.DrawFocusRectangle(e.Graphics,r,Theme.Lilac,Theme.Background);}
 }
 void DrawGlyph(Graphics graphics,string glyph,int x,int width,bool enabled){TextRenderer.DrawText(graphics,glyph,Font,new Rectangle(x,0,width,Height),Enabled&&enabled?Theme.Lilac:Theme.Border,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);}
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;Focus();
  if(e.X>=Width-(int)(36*scale)){RequestAdd();return;}
  if(e.X>=View){offset+=e.X<Width-(int)(70*scale)?-Cell:Cell;Clamp();Invalidate();return;}
  int index=(e.X+offset)/Cell;if(index<0||index>=items.Length)return;
  int right=(index+1)*Cell-offset-(int)(6*scale);
  if(items.Length>1&&e.X>=right-(int)(27*scale))RequestClose(index);else RequestSelect(index);
 }
 protected override void OnMouseWheel(MouseEventArgs e){offset+=e.Delta>0?-Cell:Cell;Clamp();Invalidate();base.OnMouseWheel(e);}
 protected override bool IsInputKey(Keys keyData){return keyData==Keys.Left||keyData==Keys.Right||base.IsInputKey(keyData);}
 protected override void OnKeyDown(KeyEventArgs e){
  base.OnKeyDown(e);if(e.KeyCode==Keys.Left&&selected>0){RequestSelect(selected-1);e.Handled=true;}
  else if(e.KeyCode==Keys.Right&&selected+1<items.Length){RequestSelect(selected+1);e.Handled=true;}
  else if(e.KeyCode==Keys.Insert||(e.Control&&e.KeyCode==Keys.T)){RequestAdd();e.Handled=true;}
  else if(e.KeyCode==Keys.Delete&&items.Length>1){RequestClose(selected);e.Handled=true;}
 }
}
}

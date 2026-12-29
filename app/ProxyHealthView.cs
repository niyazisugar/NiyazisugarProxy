using System;
using System.Drawing;
using System.Windows.Forms;
namespace NeviSocks {
internal sealed class ProxyHealthView:Control {
 internal string Latency="—",Traffic="↓ —  ↑ —",QualityText="Bekliyor";internal int Level;
 internal ProxyHealthView(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);BackColor=Theme.Background;AccessibleName="Seçili proxy gecikmesi, anlık trafik ve bağlantı kalitesi";}
 internal void ShowValues(string latency,string traffic,string quality,int level){Latency=latency;Traffic=traffic;QualityText=quality;Level=level;AccessibleDescription="Proxy gecikmesi "+latency+", trafik "+traffic+", kalite "+quality;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);float scale=e.Graphics.DpiX/96f;int first=(int)(76*scale),second=(int)(185*scale),quality=first+second;
  using(var small=new Font("Segoe UI",7))using(var value=new Font("Segoe UI",9)){
   TextRenderer.DrawText(e.Graphics,"GECİKME",small,new Rectangle(0,0,first,Height/2),Theme.Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
   TextRenderer.DrawText(e.Graphics,Latency,value,new Rectangle(0,Height/2,first,Height/2),Theme.Text,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
   TextRenderer.DrawText(e.Graphics,"ANLIK TRAFİK",small,new Rectangle(first,0,second,Height/2),Theme.Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
   TextRenderer.DrawText(e.Graphics,Traffic,value,new Rectangle(first,Height/2,second,Height/2),Theme.Text,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
   TextRenderer.DrawText(e.Graphics,"KALİTE",small,new Rectangle(quality,0,Width-quality,Height/2),Theme.Muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
   Color color=Level>=3?Theme.Lilac:Level>0?Theme.Warning:Theme.Muted;
   for(int i=0;i<4;i++){int h=(int)((4+i*3)*scale);using(var brush=new SolidBrush(i<Level?color:Theme.Border))e.Graphics.FillRectangle(brush,quality+(int)((i*5+2)*scale),Height-(int)(4*scale)-h,(int)(3*scale),h);}
   TextRenderer.DrawText(e.Graphics,QualityText,value,new Rectangle(quality+(int)(25*scale),Height/2,Math.Max(1,Width-quality-(int)(25*scale)),Height/2),color,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
  }
 }
}
}

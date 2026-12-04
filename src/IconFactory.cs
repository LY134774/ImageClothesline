using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using ImageSource=System.Windows.Media.ImageSource;
using System.Windows.Media.Imaging;
namespace ImageClothesline {
 public static class IconFactory {
  public static Bitmap DrawBitmap(int size){
   var bitmap=new Bitmap(size,size,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
   using(var graphics=Graphics.FromImage(bitmap))
   using(var green=new SolidBrush(Color.FromArgb(20,86,75)))
   using(var cream=new SolidBrush(Color.FromArgb(255,249,233)))
   using(var clip=new SolidBrush(Color.FromArgb(215,236,161)))
   using(var background=new GraphicsPath())
   using(var rail=new GraphicsPath())
   using(var peg=new GraphicsPath())
   using(var photo=new GraphicsPath(FillMode.Alternate)){
    graphics.SmoothingMode=SmoothingMode.AntiAlias;
    graphics.Clear(Color.Transparent);
    graphics.ScaleTransform(size/256f,size/256f);
    AddRoundedRectangle(background,3,3,250,250,58);
    graphics.FillPath(green,background);

    // Below 32 px, widen the rail and simplify the landscape so both remain visible.
    bool small=size<32;
    if(small){
     AddRoundedRectangle(peg,140,56,30,64,12);
     AddRoundedRectangle(rail,36,48,184,28,14);
     AddRoundedRectangle(photo,56,103,144,111,17);
     photo.AddPolygon(new[]{
      new Point(84,130),new Point(84,184),new Point(122,151),
      new Point(143,166),new Point(172,144),new Point(172,130)});
    }else{
     AddRoundedRectangle(peg,141,56,24,64,12);
     AddRoundedRectangle(rail,43,50,170,24,12);
     AddRoundedRectangle(photo,62,102,132,109,16);
     photo.StartFigure();
     photo.AddArc(87,125,8,8,180,90);
     photo.AddArc(161,125,8,8,270,90);
     photo.AddLine(169,129,169,147);
     photo.AddLine(169,147,140,170);
     photo.AddLine(140,170,120,154);
     photo.AddLine(120,154,87,185);
     photo.CloseFigure();
    }
    graphics.FillPath(clip,peg);
    graphics.FillPath(cream,rail);

    int centerY=small?153:152;
    graphics.TranslateTransform(128,centerY);
    graphics.RotateTransform(-10);
    graphics.TranslateTransform(-128,-centerY);
    graphics.FillPath(cream,photo);
   }
   return bitmap;
  }
  static void AddRoundedRectangle(GraphicsPath path,int x,int y,int width,int height,int radius){
   int diameter=radius*2;
   path.StartFigure();
   path.AddArc(x,y,diameter,diameter,180,90);
   path.AddArc(x+width-diameter,y,diameter,diameter,270,90);
   path.AddArc(x+width-diameter,y+height-diameter,diameter,diameter,0,90);
   path.AddArc(x,y+height-diameter,diameter,diameter,90,90);
   path.CloseFigure();
  }
  static Icon CreateIcon(int size){using(var bitmap=DrawBitmap(size)){IntPtr handle=bitmap.GetHicon();try{using(var borrowed=Icon.FromHandle(handle))return (Icon)borrowed.Clone();}finally{Native.DestroyIcon(handle);}}}
  public static Icon TrayIcon(){return CreateIcon(32);}
  public static ImageSource WpfIcon(){using(var icon=CreateIcon(128)){var source=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,System.Windows.Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());source.Freeze();return source;}}
 }
}

# Run with Windows PowerShell 5.1. All coordinates are in a 512-unit design space.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
public static class TransitMark {
  static Graphics g;
  static Color C(string s){return ColorTranslator.FromHtml("#"+s);}
  static void Poly(string color, params int[] pts){
    Point[] p=new Point[pts.Length/2];
    for(int i=0;i<p.Length;i++)p[i]=new Point(pts[2*i],pts[2*i+1]);
    using(var b=new SolidBrush(C(color)))g.FillPolygon(b,p);
  }
  static GraphicsPath R(int x,int y,int w,int h,int radius){
    var p=new GraphicsPath();
    int d=radius*2;
    p.AddArc(x,y,d,d,180,90); p.AddArc(x+w-d,y,d,d,270,90);
    p.AddArc(x+w-d,y+h-d,d,d,0,90); p.AddArc(x,y+h-d,d,d,90,90);
    p.CloseFigure();return p;
  }
  static void Fill(GraphicsPath p,string a,string b){
    using(var brush=new LinearGradientBrush(p.GetBounds(),C(a),C(b),80))g.FillPath(brush,p);
    p.Dispose();
  }
  public static void Draw(string path){
    using(var bmp=new Bitmap(1024,1024,PixelFormat.Format32bppArgb))
    using(g=Graphics.FromImage(bmp)){
      g.ScaleTransform(2,2);
      g.SmoothingMode=SmoothingMode.AntiAlias;
      Fill(R(4,4,504,504,112),"174562","031226");
      Fill(R(13,13,486,486,103),"0C324B","041021");
      Poly("38FAC4",58,451,186,359,231,359,137,451);
      Poly("38FAC4",454,451,326,359,281,359,375,451);
      Poly("178F91",177,451,230,393,282,393,335,451);
      Poly("154A60",29,176,235,276,235,328,29,219);
      Poly("154A60",483,176,277,276,277,328,483,219);
      Poly("32E3BF",36,244,130,287,130,315,36,255);
      Poly("32E3BF",476,244,382,287,382,315,476,255);
      var body=new GraphicsPath();
      body.AddBezier(104,305,113,99,121,57,256,57);
      body.AddBezier(256,57,391,57,399,99,408,305);
      body.AddBezier(408,305,412,365,359,374,256,374);
      body.AddBezier(256,374,153,374,100,365,104,305);
      Fill(body,"FBFFFF","82ABC4");
      var cab=new GraphicsPath();
      cab.AddBezier(125,235,133,88,151,74,256,74);
      cab.AddBezier(256,74,361,74,379,88,387,235);
      cab.AddBezier(387,235,379,301,300,333,256,335);
      cab.AddBezier(256,335,212,333,133,301,125,235);
      Fill(cab,"49FED0","00A18F");
      var glass=new GraphicsPath();
      glass.AddBezier(146,213,156,101,165,90,256,90);
      glass.AddBezier(256,90,347,90,356,101,366,213);
      glass.AddBezier(366,213,365,260,301,303,256,303);
      glass.AddBezier(256,303,211,303,147,260,146,213);
      Fill(glass,"12334E","030E20");
      Poly("245370",160,216,172,151,340,151,352,216,325,238,187,238);
      Poly("407A94",160,216,172,151,254,151,193,230);
      Fill(R(215,108,82,21,10),"FFF2AD","FFB523");
      Poly("082038",118,253,192,312,202,334,141,323,121,301);
      Poly("082038",394,253,320,312,310,334,371,323,391,301);
      Poly("FFF3B5",134,283,177,315,144,309);
      Poly("FFF3B5",378,283,335,315,368,309);
      Fill(R(219,345,74,20,9),"1D4057","062034");
      bmp.Save(path,ImageFormat.Png);
    }
  }
}
'@
[TransitMark]::Draw((Join-Path (Split-Path $PSScriptRoot) 'Assets\Resources\TransitMark.png'))

using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
// Format conversion only: retain the supplied artwork and its transparency.
class IconBuilder {
 static byte[] Frame(Image source,int size) {
  using(var bitmap=new Bitmap(size,size,PixelFormat.Format32bppArgb)) {
   using(var g=Graphics.FromImage(bitmap)) {
    g.Clear(Color.Transparent);g.InterpolationMode=InterpolationMode.NearestNeighbor;
    g.PixelOffsetMode=PixelOffsetMode.Half;
    float scale=Math.Min((float)size/source.Width,(float)size/source.Height);
    int width=Math.Max(1,(int)Math.Round(source.Width*scale));int height=Math.Max(1,(int)Math.Round(source.Height*scale));
    g.DrawImage(source,new Rectangle((size-width)/2,(size-height)/2,width,height),0,0,source.Width,source.Height,GraphicsUnit.Pixel);
   }
   using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream)) {
    int maskStride=((size+31)/32)*4;
    writer.Write(40);writer.Write(size);writer.Write(size*2);writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(0);writer.Write(size*size*4+maskStride*size);writer.Write(0);writer.Write(0);writer.Write(0);writer.Write(0);
    for(int y=size-1;y>=0;y--)for(int x=0;x<size;x++){Color p=bitmap.GetPixel(x,y);writer.Write(p.B);writer.Write(p.G);writer.Write(p.R);writer.Write(p.A);}
    for(int y=size-1;y>=0;y--){var mask=new byte[maskStride];for(int x=0;x<size;x++)if(bitmap.GetPixel(x,y).A==0)mask[x/8]|=(byte)(128>>(x%8));writer.Write(mask);}
    return stream.ToArray();
   }
  }
 }
 static void Main(string[] args) {
  using(var source=Image.FromFile(args[0]))using(var writer=new BinaryWriter(File.Create(args[1]))) {
   int[] sizes={16,24,32,48,64,128,256};var frames=new byte[sizes.Length][];
   for(int i=0;i<sizes.Length;i++)frames[i]=Frame(source,sizes[i]);
   writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)sizes.Length);int offset=6+16*sizes.Length;
   for(int i=0;i<sizes.Length;i++){writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((byte)(sizes[i]==256?0:sizes[i]));writer.Write((ushort)0);writer.Write((ushort)1);writer.Write((ushort)32);writer.Write(frames[i].Length);writer.Write(offset);offset+=frames[i].Length;}
   foreach(var frame in frames)writer.Write(frame);
  }
 }
}

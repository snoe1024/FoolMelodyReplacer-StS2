using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class OriginalSymbolUpscaler
{
    public static void Save(string source, string destination, int size)
    {
        using (var input = new Bitmap(source))
        using (var output = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        {
            using (var graphics = Graphics.FromImage(output))
            using (var attributes = new ImageAttributes())
            {
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                attributes.SetWrapMode(WrapMode.TileFlipXY);
                graphics.DrawImage(input, new Rectangle(0,0,size,size),0,0,input.Width,input.Height,GraphicsUnit.Pixel,attributes);
            }
            var bits = output.LockBits(new Rectangle(0,0,size,size),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
            try
            {
                var bytes = new byte[bits.Stride*size];
                Marshal.Copy(bits.Scan0,bytes,0,bytes.Length);
                // Sharpen alpha coverage only. Smoothstep preserves the 50% contour,
                // keeps the white silhouette, and tightens interpolated soft edges.
                for (var y=0;y<size;y++) for(var x=0;x<size;x++)
                {
                    var i=y*bits.Stride+x*4;
                    var alpha=bytes[i+3]/255.0;
                    alpha=alpha*alpha*(3-2*alpha);
                    bytes[i]=bytes[i+1]=bytes[i+2]=255;
                    bytes[i+3]=(byte)Math.Round(alpha*255);
                }
                Marshal.Copy(bytes,0,bits.Scan0,bytes.Length);
            }
            finally { output.UnlockBits(bits); }
            output.Save(destination,ImageFormat.Png);
        }
    }
}

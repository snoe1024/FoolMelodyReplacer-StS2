using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class MelodyPreviewAtlasBuilder
{
    public static void SavePage(string[] sources, string destination)
    {
        const int columns = 15, stride = 132, icon = 128;
        using (var bitmap = new Bitmap(Math.Min(columns,sources.Length)*stride, ((sources.Length+columns-1)/columns)*stride, PixelFormat.Format32bppArgb))
        {
            using(var graphics = Graphics.FromImage(bitmap))
            using(var attributes = new ImageAttributes())
            {
                graphics.CompositingMode=CompositingMode.SourceCopy;
                graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
                attributes.SetWrapMode(WrapMode.TileFlipXY);
                for(var i=0;i<sources.Length;i++)using(var source=new Bitmap(sources[i]))
                    graphics.DrawImage(source,new Rectangle((i%columns)*stride+2,(i/columns)*stride+2,icon,icon),0,0,source.Width,source.Height,GraphicsUnit.Pixel,attributes);
            }
            var bits=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
            try
            {
                var bytes=new byte[bits.Stride*bitmap.Height];Marshal.Copy(bits.Scan0,bytes,0,bytes.Length);
                for(var i=0;i<bytes.Length;i+=4)bytes[i]=bytes[i+1]=bytes[i+2]=255;
                Marshal.Copy(bytes,0,bits.Scan0,bytes.Length);
            }
            finally{bitmap.UnlockBits(bits);}
            bitmap.Save(destination,ImageFormat.Png);
        }
    }
}

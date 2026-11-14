using Godot;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode.Display;

public static class TextImageEffects
{
    public static float[] Alpha(Image source)
    {
        var bytes=source.GetData();var alpha=new float[source.GetWidth()*source.GetHeight()];
        for(var i=0;i<alpha.Length;i++)alpha[i]=bytes[i*4+3]/255f;
        return alpha;
    }

    public static float[] Blur(float[] source,int width,int height,float sigma)
    {
        var radius=(int)Math.Ceiling(sigma*3);var weights=new float[2*radius+1];float sum=0;
        for(var d=-radius;d<=radius;d++){var value=(float)Math.Exp(-d*d/(2*sigma*sigma));weights[d+radius]=value;sum+=value;}
        for(var i=0;i<weights.Length;i++)weights[i]/=sum;
        var horizontal=new float[source.Length];var output=new float[source.Length];
        for(var y=0;y<height;y++)for(var x=0;x<width;x++)
            for(var d=-radius;d<=radius;d++)if(x+d>=0&&x+d<width)horizontal[y*width+x]+=source[y*width+x+d]*weights[d+radius];
        for(var y=0;y<height;y++)for(var x=0;x<width;x++)
            for(var d=-radius;d<=radius;d++)if(y+d>=0&&y+d<height)output[y*width+x]+=horizontal[(y+d)*width+x]*weights[d+radius];
        return output;
    }

    public static Image Shadow(Image source)
    {
        var width=source.GetWidth();var height=source.GetHeight();var scale=RuntimeTextures.InlineScale;
        var shifted=new float[width*height];var alpha=Alpha(source);var offset=(int)Math.Round(scale*0.75f);
        for(var y=offset;y<height;y++)for(var x=offset;x<width;x++)shifted[y*width+x]=alpha[(y-offset)*width+x-offset];
        var shadow=Blur(shifted,width,height,scale*0.5f);
        return Composite(source.GetData(),width,height,shadow,new Color(0,0,0,0.5f));
    }

    public static Image Composite(byte[] ink,int width,int height,float[] behind,Color color)
    {
        var output=new byte[ink.Length];
        for(var i=0;i<behind.Length;i++)
        {
            var p=i*4;var a=ink[p+3]/255f;var b=behind[i]*color.A*(1-a);var total=a+b;if(total<=0)continue;
            output[p]=(byte)Math.Clamp((int)Math.Round((ink[p]*a+color.R*255*b)/total),0,255);
            output[p+1]=(byte)Math.Clamp((int)Math.Round((ink[p+1]*a+color.G*255*b)/total),0,255);
            output[p+2]=(byte)Math.Clamp((int)Math.Round((ink[p+2]*a+color.B*255*b)/total),0,255);
            output[p+3]=(byte)Math.Clamp((int)Math.Round(total*255),0,255);
        }
        return Image.CreateFromData(width,height,false,Image.Format.Rgba8,output);
    }
}

$ErrorActionPreference='Stop'
Add-Type -TypeDefinition @'
using System;
using System.IO;

public static class HeadsetIconArtwork
{
    static bool Rounded(double x,double y,double l,double t,double r,double b,double radius)
    {
        double dx=Math.Max(0,Math.Max(l+radius-x,x-r+radius));
        double dy=Math.Max(0,Math.Max(t+radius-y,y-b+radius));
        return dx*dx+dy*dy<=radius*radius;
    }
    static int Pixel(double x,double y)
    {
        if(!Rounded(x,y,1,1,63,63,15))return -1;
        double dx=x-32,dy=y-32,band=dx*dx+dy*dy;
        dx=x-34;dy=y-57.5;
        if(dx*dx+dy*dy<=12)return 0xFFD46D;
        if(Rounded(x,y,47,45,52,55,2)||Rounded(x,y,34,55,49,60,2.4)||
            (x>=44 && y>=53 && (x-45)*(x-45)+(y-53)*(y-53)<49))return 0xEEFFF8;
        if(Rounded(x,y,10,31,22,50,5)||Rounded(x,y,42,31,54,50,5))return 0x69EBB8;
        if((y<=32 && band>=256 && band<=484)||
            (y>=31 && y<=42 && ((x>=10 && x<=16)||(x>=48 && x<=54))))return 0xEEFFF8;
        double z=(0.6*y+0.4*x)/64;
        return ((int)(27-16*z)<<16)|((int)(108-61*z)<<8)|(int)(81-41*z);
    }
    static byte[] Frame(int n)
    {
        int stride=((n+31)/32)*4;
        byte[] mask=new byte[n*stride];
        using(var m=new MemoryStream())
        using(var w=new BinaryWriter(m)){
            w.Write(40);w.Write(n);w.Write(2*n);w.Write((short)1);w.Write((short)32);
            w.Write(0);w.Write(n*n*4);for(int i=0;i<4;i++)w.Write(0);
            int ss=n>=96?2:4;
            for(int y=n-1;y>=0;y--)for(int x=0;x<n;x++){
                int r=0,g=0,b=0,a=0;
                for(int sy=0;sy<ss;sy++)for(int sx=0;sx<ss;sx++){
                    int p=Pixel(64*(x+(sx+.5)/ss)/n,64*(y+(sy+.5)/ss)/n);
                    if(p<0)continue;
                    r+=(p>>16)&255;g+=(p>>8)&255;b+=p&255;a++;
                }
                if(a==0){mask[(n-1-y)*stride+x/8]|=(byte)(128>>(x%8));w.Write(0);}
                else {w.Write((byte)(b/a));w.Write((byte)(g/a));w.Write((byte)(r/a));w.Write((byte)((a*255+ss*ss/2)/(ss*ss)));}
            }
            w.Write(mask);w.Flush();return m.ToArray();
        }
    }
    public static void Write(string path)
    {
        int[] sizes={16,20,24,32,40,48,64,96,128,256};
        byte[][] images=Array.ConvertAll(sizes,Frame);
        using(var stream=File.Create(path))
        using(var w=new BinaryWriter(stream)){
            w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++){
                int n=sizes[i];w.Write((byte)(n%256));w.Write((byte)(n%256));w.Write((byte)0);w.Write((byte)0);
                w.Write((short)1);w.Write((short)32);w.Write(images[i].Length);w.Write(offset);
                offset+=images[i].Length;
            }
            foreach(var bytes in images)w.Write(bytes);
        }
    }
}
'@
[HeadsetIconArtwork]::Write((Join-Path $PSScriptRoot 'Headset-Wachhalter.ico'))
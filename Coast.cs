using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

static class Coast {
    // Cache the monochrome treatment separately. Vice.png stays in full color.
    public static Bitmap Draw(){
        var image=new Bitmap(1152,686,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(image))
        using(var stream=typeof(Coast).Assembly.GetManifestResourceStream("Vice.png"))
        using(var art=Image.FromStream(stream))
        using(var attributes=new ImageAttributes()){
            g.Clear(Color.FromArgb(11,11,11));
            var tone=new ColorMatrix(new float[][]{
                new[]{.34f,.34f,.34f,0,0},new[]{.66f,.66f,.66f,0,0},
                new[]{.12f,.12f,.12f,0,0},new[]{0f,0,0,1,0},
                new[]{-.055f,-.055f,-.055f,0,1}});
            attributes.SetColorMatrix(tone);
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            int w=(int)Math.Ceiling(647.0*art.Width/art.Height);
            g.DrawImage(art,new Rectangle(165,78,w,647),0,0,art.Width,art.Height,GraphicsUnit.Pixel,attributes);
            using(var shade=new LinearGradientBrush(new Rectangle(165,0,570,686),Color.FromArgb(11,11,11),Color.FromArgb(0,11,11,11),0f)){
                shade.Blend=new Blend{Positions=new[]{0f,.24f,.55f,.86f,1f},Factors=new[]{0f,.035f,.25f,.83f,1f}};
                g.FillRectangle(shade,165,0,569,686);
            }
            using(var fade=new LinearGradientBrush(new Rectangle(0,443,1152,180),Color.FromArgb(0,0,0,0),Color.FromArgb(93,0,0,0),90f))
                g.FillRectangle(fade,0,444,1152,178);
        }
        return image;
    }
}

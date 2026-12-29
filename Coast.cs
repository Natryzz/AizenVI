using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

static class Coast {
    public static Bitmap Draw(){
        var image=new Bitmap(2304,1372,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(image))
        using(var stream=typeof(Coast).Assembly.GetManifestResourceStream("Vice.png"))
        using(var art=Image.FromStream(stream))
        using(var file=typeof(Coast).Assembly.GetManifestResourceStream("Title.png"))
        using(var title=Image.FromStream(file)){
            g.ScaleTransform(2,2);
            g.Clear(Color.Black);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.DrawImage(art,new Rectangle(0,0,1152,648));
            using(var fade=new LinearGradientBrush(new Rectangle(0,362,1152,287),Color.Transparent,Color.FromArgb(255,7,7,8),90f))
                g.FillRectangle(fade,0,363,1152,285);
            using(var shade=new LinearGradientBrush(new Rectangle(-1,0,620,650),Color.FromArgb(95,0,0,0),Color.Transparent,0f))
                g.FillRectangle(shade,0,0,618,648);
            g.DrawImage(title,new Rectangle(94,93,415,415));
        }
        return image;
    }
}
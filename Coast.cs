using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

static class Coast {
    public static Bitmap Draw(int width,int height){
        var image=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(image))
        using(var stream=typeof(Coast).Assembly.GetManifestResourceStream("Vice.png"))
        using(var art=Image.FromStream(stream))
        using(var file=typeof(Coast).Assembly.GetManifestResourceStream("Title.png"))
        using(var title=Image.FromStream(file)){
            g.ScaleTransform(width/1152f,height/686f);
            g.Clear(Color.FromArgb(17,13,35));
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.DrawImage(art,new Rectangle(0,29,1152,648));
            using(var fade=new LinearGradientBrush(new Rectangle(0,362,1152,287),Color.FromArgb(0,17,13,35),Color.FromArgb(255,17,13,35),90f))
                g.FillRectangle(fade,0,363,1152,285);
            using(var shade=new LinearGradientBrush(new Rectangle(-1,0,620,650),Color.FromArgb(33,17,10,54),Color.FromArgb(0,17,10,54),0f))
                g.FillRectangle(shade,0,0,618,648);
            g.DrawImage(title,new Rectangle(94,93,415,415));
        }
        return image;
    }
}
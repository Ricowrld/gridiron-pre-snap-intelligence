using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Gridiron
{
    // A fully local practice play. The same positions drive the film and the editable example review.
    sealed class Example : IFilm
    {
        public int Count { get { return 151; } }
        public double Fps { get { return 30; } }
        public void Dispose() {}
        readonly DrawingVisual field = new DrawingVisual();
        readonly DrawingVisual offense, defense;
        public const int Snap = 114;
        static readonly double[,] Spots = {
            {501,394}, {615,391}, {636,397}, {782,394},
            {403,181}, {892,184}, {158,254}, {1127,257}, {514,277}, {735,279}, {936,306},
            {164,435}, {356,476}, {544,445}, {591,444}, {640,444}, {689,444}, {736,445},
            {916,481}, {1110,437}, {640,550}, {704,569}
        };

        static Point Spot(int i, int frame)
        {
            double x = Spots[i,0], y = Spots[i,1], t = Math.Max(0,frame-Snap);
            if (i == 12) x += Math.Min(1,frame/90.0)*60 - 60;
            if (i == 1) x -= Math.Max(0, 54-frame)*0.6;
            if (i == 2) x += Math.Max(0, 54-frame)*0.6;
            if (i == 8) x += Math.Min(1,frame/90.0)*25 - 25;
            if (i < 4) { y += t*1.35; x += (i < 2 ? -1 : 1)*t*1.1; }
            else if (i == 4 || i == 5 || i == 6 || i == 7) y -= t*2;
            else if (i <= 10) { y -= t*1.35; x -= 0.6*t; }
            else if (i == 11 || i == 12 || i == 18 || i == 19) y -= t*4;
            else if (i < 20) y += t*0.6;
            else y += t*1.7;
            return new Point(x,y);
        }

        public static Review Create()
        {
            var r = new Review { Width=1280, Height=720, Count=151, Fps=30, Cursor=90, Snap=Snap };
            for (int i = 0; i < 8; i++)
            {
                var p = new Player { Id = r.Next++, Role = i < 4 ? "DL" : i < 6 ? "S" : "CB" };
                foreach (int f in new[] { 0,54,90,Snap,150 })
                {
                    Point s = Spot(i,f);
                    p.Put(new Mark(f, s.X/1280, s.Y/720, "manual"));
                }
                r.Players.Add(p);
            }
            r.Line.Add(new Mark(90,0.02,420.0/720,"manual"));
            r.Line.Add(new Mark(90,0.98,420.0/720,"manual"));
            r.Line.Add(new Mark(90,0.50,220.0/720,"manual"));
            return r;
        }

        static SolidColorBrush Ink(string hex) { return (SolidColorBrush)new BrushConverter().ConvertFromString("#"+hex); }

        static DrawingVisual Uniform(bool home)
        {
            var visual = new DrawingVisual();
            using (var d = visual.RenderOpen())
            {
                var shirt = home ? Ink("F4F5EB") : Ink("142534");
                var trim = home ? Ink("B6C9CF") : Ink("92AFBC");
                var stripe = home ? Ink("D34F31") : Ink("F9C764");
                var outline = new Pen(Ink("81091318"),1.6);
                d.DrawEllipse(Ink("61091419"),null,new Point(3,6),19,14);
                for (int n=-1;n<=1;n+=2)
                {
                    d.DrawRoundedRectangle(Ink("18222C"),outline,new Rect(6*n-4,4,8,15),3,3);
                    d.DrawEllipse(shirt,outline,new Point(14*n,0),6.5,8);
                }
                d.DrawRoundedRectangle(shirt,outline,new Rect(-15,-10,30,21),8,8);
                d.DrawRectangle(stripe,null,new Rect(-14,-3,28,4));
                d.DrawEllipse(trim,outline,new Point(0,-5),9.5,10);
                d.DrawEllipse(shirt,null,new Point(0,-6),8,8);
                d.DrawRoundedRectangle(stripe,null,new Rect(-1.4,-14,2.8,16),1,1);
                d.DrawEllipse(Ink("BFFFFFFF"),null,new Point(-4,-9),2,1.7);
            }
            return visual;
        }

        public Example()
        {
            offense = Uniform(true); defense = Uniform(false);
            using (var d = field.RenderOpen())
            {
                d.DrawRectangle(new LinearGradientBrush(Color.FromRgb(32,83,76),Color.FromRgb(19,62,56),75),null,new Rect(0,0,1280,720));
                var white = Ink("76D7EFE4");
                var rule = new Pen(Ink("58D5ECE3"),2.1);
                for (int y=-80, n=0; y<800; y+=100,n++)
                {
                    if (n%2 == 0) d.DrawRectangle(Ink("0DA6FEB9"),null,new Rect(0,y,1280,100));
                    d.DrawLine(rule,new Point(0,y),new Point(1280,y));
                    for(int j=1;j<=4;j++)
                        foreach (int x in new[]{46,484,796,1234})
                            d.DrawLine(new Pen(white,2),new Point(x-8,y+j*20),new Point(x+8,y+j*20));
                    if (n%2 == 1)
                    {
                        foreach (int x in new[]{112,1168})
                        {
                            var label = new FormattedText((10+n*5+5).ToString(),CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                                new Typeface(new FontFamily("Bahnschrift"),FontStyles.Normal, FontWeights.Bold, FontStretches.Condensed),51,white,1.0);
                            d.PushTransform(new RotateTransform(x<640 ? 90 : -90,x,y-49));
                            d.DrawText(label,new Point(x-label.Width/2,y-49-label.Height/2));
                            d.Pop();
                        }
                    }
                }
                d.DrawLine(new Pen(white,4),new Point(20,0),new Point(20,720));
                d.DrawLine(new Pen(white,4),new Point(1260,0),new Point(1260,720));
            }
        }

        public Frame Read(int frame)
        {
            var play = new DrawingVisual();
            using (var d = play.RenderOpen())
            {
                d.DrawDrawing(field.Drawing);
                var light = offense.Drawing; var dark = defense.Drawing;
                for (int i=0; i<22; i++)
                {
                    var p = Spot(i,frame);
                    d.PushTransform(new TranslateTransform(p.X,p.Y));
                    d.PushTransform(new RotateTransform((i < 11 ? 180 : 0)+(p.X-640)*0.009));
                    d.DrawDrawing(i<11 ? dark : light);
                    d.Pop(); d.Pop();
                }
                double ball = Math.Min(1,Math.Max(0,frame-Snap)/8.0);
                d.DrawEllipse(Ink("A95932"),new Pen(Ink("FFE6C3"),1.5),new Point(640,420+ball*(114+Math.Max(0,frame-Snap)*1.7)),4,8);
            }
            var render = new RenderTargetBitmap(1280,720,96,96,PixelFormats.Pbgra32);
            render.Render(play);
            var f = new Frame(1280,720);
            render.CopyPixels(f.Pixels,5120,0);
            return f;
        }
    }
}

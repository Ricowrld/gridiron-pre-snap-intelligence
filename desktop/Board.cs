using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Gridiron
{
    // All coordinates in a review are fractions of the original, uncropped film.
    sealed class Board : FrameworkElement
    {
        public Review Play;
        public int Selected;
        public bool ShowTags = true;
        public List<Point> Draft = new List<Point>();
        public double Zoom = 1;
        public Vector Pan;
        public BitmapSource Film;
        public readonly Dictionary<int,Rect> Tags = new Dictionary<int,Rect>();
        static readonly Brush Back = Paint("#080D12"), Ink = Paint("#0E1720"), Text = Paint("#F6FAFC");
        public static Brush Paint(string hex)
        {
            var b = (Brush)new BrushConverter().ConvertFromString(hex); b.Freeze(); return b;
        }
        public static Brush RoleBrush(string role)
        {
            switch (role)
            {
                case "DL": return Paint("#FFBE66");
                case "S": return Paint("#80F3BD");
                case "CB": return Paint("#78CAFF");
                case "LB": return Paint("#D0A3FF");
                case "WR": return Paint("#FF8891");
                default: return Paint("#D9E4EA");
            }
        }

        public Rect View()
        {
            if (Film == null) return Rect.Empty;
            double fit = Math.Min(ActualWidth/Film.PixelWidth, ActualHeight/Film.PixelHeight)*Zoom;
            double w = Film.PixelWidth*fit, h = Film.PixelHeight*fit;
            return new Rect((ActualWidth-w)/2+Pan.X,(ActualHeight-h)/2+Pan.Y,w,h);
        }

        public Point Screen(Point p)
        {
            var r = View(); return new Point(r.X+p.X*r.Width, r.Y+p.Y*r.Height);
        }

        public Point Normal(Point p)
        {
            var r = View(); return new Point((p.X-r.X)/r.Width,(p.Y-r.Y)/r.Height);
        }

        static double Clamp(double x, double low, double high) { return Math.Max(low, Math.Min(high,x)); }
        public void Restrict()
        {
            var r = View();
            double x = Math.Max(0,(r.Width-ActualWidth)/2), y = Math.Max(0,(r.Height-ActualHeight)/2);
            Pan = new Vector(Clamp(Pan.X,-x,x),Clamp(Pan.Y,-y,y));
        }

        public void SetZoom(double z, Point pivot)
        {
            if (Film == null || ActualWidth == 0) return;
            Point before = Normal(pivot);
            Zoom = Clamp(z,1,8);
            Pan += pivot - Screen(before);
            Restrict();
            InvalidateVisual();
        }

        public int Pick(Point p)
        {
            foreach (var item in Tags) if (item.Value.Contains(p)) return item.Key;
            if (!ShowTags) return 0;
            return Play.Players.Where(t => t.At(Play.Cursor) != null)
                .Select(t => new { t.Id, D=(Screen(t.At(Play.Cursor).Position())-p).Length })
                .Where(t => t.D <= 14).OrderBy(t => t.D).Select(t => t.Id).FirstOrDefault();
        }

        Rect PlaceLabel(Point p, double w, List<Rect> occupied)
        {
            Rect candidate = new Rect();
            for (int band=0;band<12;band++)
            {
                foreach (int side in new[] {0,-1,1,-2,2,-3,3})
                {
                    int dir = (band%2 == 0 ? -1 : 1);
                    candidate = new Rect(Clamp(p.X-w/2+side*(w+5),4,ActualWidth-w-4),
                        Clamp(p.Y-11+dir*(38+band/2*26),4,ActualHeight-26),w,22);
                    if (!occupied.Any(r => r.IntersectsWith(candidate))) return candidate;
                }
            }
            return candidate;
        }

        static FormattedText Caption(string s, Brush b, double size)
        {
            return new FormattedText(s, CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                new Typeface("Segoe UI Semibold"),size,b,1.0);
        }

        protected override void OnRender(DrawingContext d)
        {
            Rect bounds = new Rect(RenderSize);
            d.DrawRectangle(Back,null,bounds);
            Tags.Clear();
            if (Play == null || Film == null || ActualWidth < 10 || ActualHeight < 10) return;
            Restrict();
            var view = View();
            d.PushClip(new RectangleGeometry(bounds));
            d.DrawImage(Film,view);
            if (ShowTags)
            {
                var line = Draft.Count > 0 ? Draft : Play.Line.Select(k => k.Position()).ToList();
                var sky = Paint("#A8DEFF");
                if (line.Count >= 2)
                {
                    var a = Screen(line[0]); var b = Screen(line[1]);
                    d.PushClip(new RectangleGeometry(view));
                    d.DrawLine(new Pen(sky,1.6) { DashStyle = new DashStyle(new double[] {7,4},0) },a-(b-a)*100,b+(b-a)*100);
                    d.Pop();
                    if (Math.Abs(b.X-a.X)>Math.Abs(b.Y-a.Y))
                    {
                        var y = a.Y+(view.Left+12-a.X)*(b.Y-a.Y)/(b.X-a.X);
                        d.DrawRoundedRectangle(Ink,null,new Rect(view.Left+7,y-10,38,20),4,4);
                        d.DrawText(Caption("LOS",sky,11),new Point(view.Left+15,y-8));
                    }
                }
                if (Draft.Count > 0) foreach(var pt in line)
                    d.DrawEllipse(sky,new Pen(Ink,1),Screen(pt),5,5);

                var subjects = Play.Players.Select(t => new { Player=t, Key=t.At(Play.Cursor) })
                    .Where(t => t.Key != null && bounds.Contains(Screen(t.Key.Position()))).ToList();
                var occupied = subjects.Select(t => {
                    Point pos=Screen(t.Key.Position());
                    return new Rect(pos.X-13,pos.Y-13,26,26);
                }).ToList();
                var labels = new List<Action>();
                foreach (var subject in subjects)
                {
                    var p = subject.Player; var m = subject.Key;
                    Point at = Screen(m.Position());
                    Brush color = RoleBrush(p.Role);
                    bool focus = p.Id == Selected;
                    bool held = m.Source == "held";
                    string name = p.Label() + (held ? " ?" : m.Source == "between" ? " ~" : "");
                    var caption = Caption(name,focus ? Ink : color,12);
                    var rect = PlaceLabel(at, Math.Max(38,caption.Width+16), occupied);
                    Tags[p.Id] = rect;
                    occupied.Add(Rect.Inflate(rect,2,2));
                    var center = new Point(rect.X+rect.Width/2,rect.Y+rect.Height/2);
                    var v = center-at;
                    if (v.Length > 1) v.Normalize();
                    var pen = new Pen(color,focus ? 2.3 : 1.4) { DashStyle=held ? DashStyles.Dot : DashStyles.Solid };
                    if (held) d.PushOpacity(0.68);
                    d.DrawLine(new Pen(Ink,2.7),at+v*10,center);
                    d.DrawLine(pen,at+v*10,center);
                    double ring = focus ? 14 : 10;
                    d.DrawEllipse(null,new Pen(Ink,3.1),at,ring,ring);
                    d.DrawEllipse(null,pen,at,ring,ring);
                    if (focus) d.DrawEllipse(Text,new Pen(Ink,1.2),at,2.6,2.6);
                    if (held) d.Pop();
                    labels.Add(() => {
                        d.DrawRoundedRectangle(focus ? color : Ink,new Pen(color,1.1),rect,5,5);
                        d.DrawText(caption,new Point(rect.Left+(rect.Width-caption.Width)/2,rect.Top+(rect.Height-caption.Height)/2-0.5));
                    });
                }
                foreach (var draw in labels) draw();
            }
            d.Pop();
        }
    }
}

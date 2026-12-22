using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Gridiron
{
    static class Tracking
    {
        // Sample a small RGB patch around a helmet or jersey. Reject flat grass,
        // large visual changes and competing patches. Do not manufacture IDs.
        static double Cost(Frame a, int ax, int ay, Frame b, int bx, int by, int step)
        {
            double total = 0;
            for (int row = -4; row <= 4; row++)
            {
                int i = ((ay + row*step)*a.W + ax - 4*step)*4;
                int j = ((by + row*step)*b.W + bx - 4*step)*4;
                for (int col = 0; col < 9; col++, i += step*4, j += step*4)
                {
                    total += Math.Abs(a.Pixels[i] - b.Pixels[j]) +
                             Math.Abs(a.Pixels[i+1] - b.Pixels[j+1]) +
                             Math.Abs(a.Pixels[i+2] - b.Pixels[j+2]);
                }
            }
            return total / 243;
        }

        static Point? Find(Frame a, Frame b, Point start)
        {
            int x = (int)Math.Round(start.X * a.W), y = (int)Math.Round(start.Y * a.H);
            int step = Math.Max(1, Math.Min(5, a.W/520));
            int pad = 4*step, radius = 6*step + 3;
            if (x < pad || y < pad || x + pad >= a.W || y + pad >= a.H) return null;
            double mean = 0, square = 0;
            for (int i = -4; i <= 4; i++)
                for (int j = -4; j <= 4; j++)
                {
                    int offset = ((y + i*step)*a.W + x + j*step)*4;
                    double light = (a.Pixels[offset]+a.Pixels[offset+1]+a.Pixels[offset+2])/3.0;
                    mean += light; square += light*light;
                }
            if (square/81 - Math.Pow(mean/81,2) < 80) return null;
            double best = double.MaxValue;
            Point winner = new Point();
            var costs = new List<Tuple<Point,double>>();
            for (int by = Math.Max(pad, y-radius); by <= Math.Min(b.H-pad-1, y+radius); by++)
                for (int bx = Math.Max(pad, x-radius); bx <= Math.Min(b.W-pad-1, x+radius); bx++)
                {
                    double error = Cost(a,x,y,b,bx,by,step);
                    var q = new Point(bx,by);
                    if (error < best) { best = error; winner = q; }
                    if (error < 42) costs.Add(Tuple.Create(q, error));
                }
            if (best > 30 || costs.Any(c => (c.Item1-winner).Length > Math.Max(3,pad*0.75)
                    && c.Item2 < best*1.18 + 2.5)) return null;
            return new Point(winner.X / b.W, winner.Y / b.H);
        }

        static double Distance(Point a, Point b, Frame f)
        {
            return new Vector((a.X-b.X)*f.W, (a.Y-b.Y)*f.H).Length;
        }

        public static Mark Match(Frame a, Frame b, Mark mark, int next)
        {
            if (a.W != b.W || a.H != b.H) return null;
            var p = Find(a, b, mark.Position());
            if (p == null) return null;
            var back = Find(b, a, p.Value);
            if (back == null || Distance(mark.Position(), back.Value, a) > Math.Max(2,a.W/500.0)) return null;
            return new Mark(next, p.Value.X, p.Value.Y, "assist");
        }

        // Compute the entire step before writing it so neither player wins a tie.
        public static int Advance(Review r, List<Player> active, Frame a, Frame b, int from, int to)
        {
            var proposals = new Dictionary<Player,Mark>();
            foreach (var p in active)
            {
                var seed = p.At(from);
                if (seed == null || seed.Source == "held" || p.Keys.Any(k => k.Frame == to && k.Source != "assist")) continue;
                Mark match = Match(a, b, seed, to);
                if (match != null) proposals.Add(p,match);
            }
            double close = Math.Max(4, a.W * 0.004);
            active.RemoveAll(p => !proposals.ContainsKey(p) || r.Players.Any(other => {
                if (other == p) return false;
                var origin = other.At(from);
                var dest = proposals.ContainsKey(other) ? proposals[other] : other.At(to);
                if (origin != null && origin.Source != "held" && Distance(p.At(from).Position(),origin.Position(),a) < close) return true;
                return dest != null && dest.Source != "held" && Distance(proposals[p].Position(),dest.Position(),b) < close;
            }));
            foreach (var p in active) p.Put(proposals[p]);
            return active.Count;
        }
    }
}

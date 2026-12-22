using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows;

namespace Gridiron
{
    public class Mark
    {
        public int Frame;
        public double X, Y;
        public string Source;   // manual, assist, detector, hidden, between or held

        public Mark() { }
        public Mark(int frame, double x, double y, string source)
        {
            Frame = frame; X = x; Y = y; Source = source;
        }
        public Point Position() { return new Point(X, Y); }
        public bool Valid(int count)
        {
            return Frame >= 0 && Frame < count && X >= 0 && X <= 1 && Y >= 0 && Y <= 1;
        }
    }

    public class Player
    {
        public int Id;
        public string Role;
        public int? DetectorId;
        public bool Suggested;
        public List<Mark> Keys = new List<Mark>();

        public string Label() { return Role + Id; }

        public void Put(Mark m)
        {
            Keys.RemoveAll(k => k.Frame == m.Frame);
            Keys.Insert(Keys.TakeWhile(k => k.Frame < m.Frame).Count(), m);
        }

        public Mark At(int frame)
        {
            if (Keys.Count == 0) return null;
            int left = 0, right = Keys.Count;
            while (left < right)
            {
                int mid = (left + right) / 2;
                if (Keys[mid].Frame < frame) left = mid + 1; else right = mid;
            }
            Mark a = left == 0 ? null : Keys[left-1];
            Mark b = left == Keys.Count ? null : Keys[left];
            if (b != null && b.Frame == frame) return b.Source == "hidden" ? null : b;
            if (a != null && a.Source == "hidden") return null;
            if (a == null || b == null || b.Source == "hidden")
            {
                Mark k = a ?? b;
                if (k.Source == "hidden" || k.Source == "detector") return null;
                return new Mark(frame, k.X, k.Y, "held");
            }
            double t = (double)(frame - a.Frame) / (b.Frame - a.Frame);
            return new Mark(frame, a.X + (b.X-a.X)*t, a.Y + (b.Y-a.Y)*t, "between");
        }
    }

    public class Estimate
    {
        public int Frame;
        public string Pick = "No read";
        public string Strength = "UNSURE";
        public string Cues = "";
        public string Alternative = "";
        public string Check = "";
        public bool RequiresReview = true;
    }

    public class Review
    {
        public int Version = 1;
        public string FileName = "";
        public int Count, Width, Height, Cursor;
        public double Fps;
        public int? Snap;
        public List<Player> Players = new List<Player>();
        public List<Mark> Line = new List<Mark>();
        public int Shell, Corners, Motion;
        public string Notes = "";
        public Estimate Coverage;
        public string PipelineSummary;
        public int Next = 1;

        public static readonly string[] Roles = { "DL", "S", "CB", "LB", "WR", "P" };
        public static readonly string[] Shells = { "From deep S marks", "No high • confirmed", "One high", "Two high", "Deep field cut off" };
        public static readonly string[] Cushions = { "From CB marks", "Press / tight", "Squat / flat", "Off / soft", "Split depths", "Can't see corners" };
        public static readonly string[] Responses = { "No motion read", "Defender follows", "Defenders pass off" };

        public Player Add(string role, Mark k)
        {
            var player = new Player { Id = Next++, Role = role };
            player.Put(k);
            Players.Add(player);
            return player;
        }

        public string Json()
        {
            Coverage = Read();
            return Serializer().Serialize(this);
        }

        static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer { MaxJsonLength = 8000000, RecursionLimit = 32 };
        }

        public static Review Parse(string json)
        {
            var r = Serializer().Deserialize<Review>(json);
            if (r == null || r.Version != 1 || r.Count <= 0 || r.Width < 1 || r.Height < 1 ||
                !(r.Fps >= 1 && r.Fps <= 300) || r.FileName == null || r.FileName != Path.GetFileName(r.FileName) ||
                r.Cursor < 0 || r.Cursor >= r.Count || r.Snap < 0 || r.Snap >= r.Count ||
                r.Shell < 0 || r.Shell >= Shells.Length || r.Corners < 0 || r.Corners >= Cushions.Length ||
                r.Motion < 0 || r.Motion >= Responses.Length || r.Players == null || r.Players.Count > 100 ||
                r.Line == null || (r.Line.Count != 0 && r.Line.Count != 3) ||
                r.Line.Any(k => k == null || !k.Valid(r.Count)) || r.Next < 1 || r.Next > 100000 ||
                r.Players.Any(p => p == null || p.Id < 1 || p.Id >= r.Next || !Roles.Contains(p.Role) ||
                    p.Keys == null || p.Keys.Count == 0 || p.Keys.Any(k => k == null || !k.Valid(r.Count) ||
                        !new[] { "manual", "assist", "detector", "hidden" }.Contains(k.Source)) ||
                    p.Keys.Zip(p.Keys.Skip(1), (a,b) => a.Frame >= b.Frame).Any(v => v)) ||
                r.Players.Select(p => p.Id).Distinct().Count() != r.Players.Count)
                throw new InvalidDataException("Invalid Gridiron review.");
            return r;
        }

        // The third point sits ten yards into the defense. Signed projection
        // works for both directions of play and sloping lines of scrimmage.
        public static double Side(Point a, Point b, Point p)
        {
            return (b.X-a.X)*(p.Y-a.Y) - (b.Y-a.Y)*(p.X-a.X);
        }
        public double Depth(Mark k)
        {
            if (Line.Count != 3) return double.NaN;
            var a = Line[0].Position(); var b = Line[1].Position();
            double scale = Side(a, b, Line[2].Position());
            return Math.Abs(scale) < 0.0001 ? double.NaN : 10 * Side(a, b, k.Position()) / scale;
        }

        // Restrict suggestions to unassigned detector boxes and a user-calibrated
        // full-width line. Project along it in pixels so a tilted view still works.
        public Dictionary<Player, string> Suggestions()
        {
            var result = new Dictionary<Player, string>();
            if (Line.Count != 3 || !Snap.HasValue) return result;
            var origin = new Point(Line[0].X*Width, Line[0].Y*Height);
            var axis = new Point(Line[1].X*Width, Line[1].Y*Height) - origin;
            if (axis.Length < Math.Min(Width,Height)*0.35) return result;
            var eligible = Players.Where(p => p.Role=="P" && p.DetectorId.HasValue)
                .Select(p => new { Player=p, Key=p.At(Snap.Value) })
                .Where(t => t.Key!=null && t.Key.Source=="detector")
                .Select(t => new {
                    t.Player, Yards=Depth(t.Key),
                    Along=Vector.Multiply(new Point(t.Key.X*Width,t.Key.Y*Height)-origin,axis)/axis.LengthSquared
                }).Where(t => t.Along>=0 && t.Along<=1 && t.Yards>=0.15 && t.Yards<=20).ToList();
            var box = eligible.Where(t => t.Along>=0.28 && t.Along<=0.72 && t.Yards<=2.5).ToList();
            if (box.Count>=2 && box.Count<=6 && !Players.Any(p=>p.Role=="DL"))
                foreach (var t in box) result[t.Player]="DL";
            var deep = eligible.Where(t=>t.Yards>=9 && t.Along>=0.2 && t.Along<=0.8).ToList();
            if (deep.Count>=1 && deep.Count<=2 && !Players.Any(p=>p.Role=="S"))
                foreach (var t in deep) result[t.Player]="S";
            var wide=eligible.Where(t=>t.Yards<=12).OrderBy(t=>t.Along).ToList();
            if (wide.Count>=2 && wide.First().Along<0.2 && wide.Last().Along>0.8 && !Players.Any(p=>p.Role=="CB"))
            {
                result[wide.First().Player]="CB";
                result[wide.Last().Player]="CB";
            }
            return result;
        }

        public Estimate Read()
        {
            int index = Snap ?? Cursor;
            var result = new Estimate { Frame = index };
            // A held position is a visual editing aid. Do not use it as fresh evidence.
            Func<string, List<Mark>> marks = role => Players.Where(p => p.Role == role)
                .Select(p => p.At(index)).Where(k => k != null && k.Source != "held").ToList();
            var safeties = marks("S");
            var corners = marks("CB");
            int high = Shell == 0 ? safeties.Count : Shell - 1;
            bool suggested = Players.Any(p => p.Suggested &&
                ((Shell==0 && p.Role=="S") || (Corners==0 && p.Role=="CB")));
            bool partial = suggested || (Shell == 0 && safeties.Any(k => k.Source == "between"));
            if (Shell==0 && safeties.Count>0 && safeties.Count<Players.Count(p=>p.Role=="S"))
            {
                result.Cues="One or more safety marks are missing at the read frame.";
                result.Check="Re-mark each high safety or select the shell you see.";
                return result;
            }
            if (Shell == 4 || high > 2 || (Shell == 0 && high == 0))
            {
                result.Cues = Shell == 4 ? "The camera cuts off the deep field." :
                    high > 2 ? "Three or more deep marks. Check for a rotation or a three-high shell." :
                    "Mark the deep safeties at the read frame or choose a shell below.";
                result.Check = "Only choose no high when the full deep field is visible.";
                return result;
            }
            int cue = Corners;
            string cushion = "";
            if (cue == 0 && corners.Count == 2 && Line.Count == 3)
            {
                double near = corners.Select(Depth).Min(), far = corners.Select(Depth).Max();
                if (near >= -1 && far <= 18)
                {
                    cue = far <= 2 ? 1 : near >= 6 ? 3 : far >= 6 && far - near >= 4 ? 4 : far < 6 && near > 2 ? 2 : 0;
                    cushion = String.Format(" (~{0:0.#} / {1:0.#} yd)", near, far);
                    partial |= corners.Any(k => k.Source == "between");
                }
            }
            bool trail = Motion == 1, bump = Motion == 2;
            bool known = cue >= 1 && cue <= 4;
            bool uncertain = partial || !known || (Shell == 0 && high == 1);
            result.Strength = uncertain ? "LOW" : "LEAN";
            result.Cues = new[] {"No high", "One high", "Two high"}[high] +
                (suggested ? " · verify roles" : Shell == 0 ? " from marks" : "") + " · " + (known ? Cushions[cue].ToLowerInvariant() : "corner depth unclear") +
                cushion + (Motion == 0 ? "." : " · " + Responses[Motion].ToLowerInvariant() + ".");
            if (high == 0)
            {
                if (bump || (!trail && cue != 1))
                {
                    result.Strength = "UNSURE";
                    result.Check = "Look for late safety help before calling zero.";
                    return result;
                }
                result.Pick = "Cover 0";
                result.Alternative = "Cover 1";
                result.Check = "Check for man matches and no deep help after the snap.";
            }
            else if (high == 1)
            {
                bool man = trail || (!bump && cue == 1);
                result.Pick = man ? "Cover 1" : "Cover 3";
                result.Alternative = man ? "Cover 3" : "Cover 1";
                result.Check = man ? "Does your corner follow you across the field with a safety in the middle?"
                                   : "Watch both corners bail to deep thirds and the safety take the middle.";
                if (!known && !trail && !bump) result.Pick = "Cover 1 or 3";
            }
            else
            {
                if (trail)
                {
                    result.Pick = "2-Man"; result.Alternative = "Cover 2";
                    result.Check = "Check for a trailing defender underneath and two safeties over the top.";
                }
                else if (cue == 4)
                {
                    result.Pick = "Cover 6"; result.Alternative = "Cover 4";
                    result.Check = "Look for a flat corner on one side and quarters on the other.";
                    result.Strength = "LOW";
                }
                else if (cue == 3)
                {
                    result.Pick = "Cover 4"; result.Alternative = "Cover 2";
                    result.Check = "Check whether both corners carry vertical routes beside the safeties.";
                }
                else if (known)
                {
                    result.Pick = "Cover 2"; result.Alternative = cue == 1 ? "2-Man" : "Cover 4";
                    result.Check = "Does the corner release the vertical and sit in the flat?";
                    if (cue == 1 && !bump) result.Strength = "LOW";
                }
                else
                {
                    result.Pick = "Cover 2 or 4"; result.Alternative = "2-Man / Cover 6";
                    result.Check = "Set corner depth or mark both corners and calibrate the line.";
                }
            }
            if (result.Pick.Contains(" or ")) result.Alternative = "";
            return result;
        }
    }
}

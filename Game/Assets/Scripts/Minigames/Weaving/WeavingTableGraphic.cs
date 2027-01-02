using UnityEngine;
using UnityEngine.UI;
using static WeavingUiMesh;
using static LacquerPaintMesh;
using Side = WeavingTablePreview.KeySide;

/// <summary>Project the bed, rails, sockets, silk and curved shuttles from one moving row coordinate.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class WeavingTableGraphic : MaskableGraphic
{
    internal WeavingTablePreview Table;
    // Keep a gutter for the left ribbon as it grows towards the near edge.
    internal const float RollX = -831f;
    const float SocketX = 514f;
    const float HoldCenter = 98f;
    const float Near = -4.1f;
    const float Far = 13.1f;
    static readonly Color Wood = new Color32(74, 41, 25, 255);
    static readonly Color Deep = new Color32(30, 19, 15, 255);
    static readonly Color Brass = new Color32(186, 128, 62, 255);
    static readonly Color Edge = new Color32(243, 206, 135, 255);
    static readonly Color Rough = new Color32(96, 59, 29, 255);
    static readonly Color Cream = new Color32(255, 249, 222, 255);
    static readonly Color Lotus = new Color32(211, 88, 64, 255);
    static readonly Color Vermilion = new Color32(244, 70, 39, 255);
    static readonly Color Lacquer = new Color32(127, 24, 16, 255);
    static readonly Color Shadow = new Color32(18, 9, 5, 144);
    static readonly Color ThreadShade = new Color32(178, 145, 100, 255);
    static float Scale(float z) => 1f / (1f + z * .085f);
    static Vector2 At(float x, float z) => new Vector2(x, 137f * z) * Scale(z) - new Vector2(0, 48);
    internal static Vector2 GuidePoint(float z, int side) =>
        At(side * SocketX, z) + Vector2.up * 116f;
    static Color Alpha(Color c, float a) { c.a = a; return c; }

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }

    protected override void OnPopulateMesh(VertexHelper v)
    {
        v.Clear();
        if (!Table || Table.Rows == null) return;
        float scroll = Table.Scroll;
        int low = Mathf.FloorToInt(scroll + Near), high = Mathf.CeilToInt(scroll + Far);
        Bed(v, scroll, low, high);
        for (int row = high; row >= low; row--)
        {
            float z = row - scroll;
            if (z < Near || z > Far) continue;
            DrawRow(v, row, z);
        }
        FinishedCloth(v);
    }

    static void Quad(VertexHelper v, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color left, Color right)
    {
        int k = v.currentVertCount;
        v.AddVert(a, left, Vector2.zero); v.AddVert(b, left, Vector2.zero);
        v.AddVert(c, right, Vector2.zero); v.AddVert(d, right, Vector2.zero);
        v.AddTriangle(k, k+1, k+2);
        v.AddTriangle(k, k+2, k+3);
    }

    static void Strip(VertexHelper v, float x, float width, Color one, Color two, float a = Near, float b = Far)
    {
        Quad(v, At(x,a), At(x,b), At(x+width,b), At(x+width,a), one, two);
    }

    static void Bed(VertexHelper v, float scroll, int low, int high)
    {
        // A forest of split bamboo, each stave with a bevel, a fine fibre and
        // occasional paired node bands. The nodes advance with the same row as the pegs.
        Strip(v,-480,960, Deep, Deep);
        for (int n = 0; n < 44; n++)
        {
            float x = -374 + n*17;
            float tone = Mathf.Sin(46.1f*n + 2f)*.26f + .52f;
            Color bamboo = Color.Lerp(new Color32(120,75,38,255), new Color32(197,144,76,255), tone);
            Color shade = Color.Lerp(Wood, bamboo,.58f);
            Color shine = Color.Lerp(bamboo, Edge,.31f);
            Strip(v,x,2f,Wood,shade);
            Strip(v,x+2f,5f,shade,shine);
            Strip(v,x+7f,9.5f,bamboo,shade);
            Strip(v,x+4.8f,.83f,Alpha(Edge,.44f),Alpha(Edge,.22f));
            Strip(v,x+12.3f,.74f,Alpha(Rough,.62f),Alpha(Rough,.25f));
            for (int k = low; k <= high; k++)
            {
                float z = k - scroll + tone*.47f;
                if (z < Near || z > Far) continue;
                if ((n*5+k)%9==0)
                {
                    Strip(v,x-.5f,17.6f,Wood,shade,z,z+.026f);
                    Strip(v,x+.2f,16.1f,shine,shade,z+.025f,z+.064f);
                    Strip(v,x+.4f,16f,shade,Wood,z+.064f,z+.076f);
                }
                else if ((n+k)%3==0)
                    Line(v,At(x+9,z),At(x+8, z+.43f),.9f*Scale(z),Alpha(Edge,.23f));
            }
        }
        for (int side=-1; side<=1; side+=2)
        {
            void S(float a, float b, Color c, Color d) =>
                Strip(v,side*a,side*(b-a),c,d);
            S(300,374,Alpha(Deep,0),Alpha(Deep,.67f));
            S(374,382,Deep,Wood);
            S(382,390,Brass,Rough);
            S(390,441,Wood,new Color32(117,59,29,255));
            S(441,445,Edge,Brass);
            S(445,450,Rough,Deep);
            S(450,465,Wood,Deep);
            S(465,471,Brass,Rough);
            S(471,483,Wood,Deep);
            S(483,503,Shadow,Alpha(Deep,0));
            for (int i=0; i<12; i++)
            {
                float x = 392+i*4.16f;
                S(x,x+.62f,Alpha(Edge,.17f),Alpha(Deep,.25f));
            }
            for (int k=low; k<=high; k++)
            {
                float z = k+.5f-scroll;
                if (z < Near || z > Far) continue;
                float scale = Scale(z);
                for (int l=-2; l<=2; l++)
                {
                    float knot = z+l*.033f;
                    var a = At(side*380,knot);
                    var b = At(side*470,knot+.045f);
                    Line(v,a,b,4.4f*scale,Deep);
                    Line(v,a+Vector2.up*scale,b+Vector2.up*scale,2.5f*scale,l%2==0?Brass:ThreadShade);
                }
                var stud = At(415*side,z+.24f);
                Diamond(v,stud,9*scale,14*scale,Deep,Brass);
                Diamond(v,stud,5*scale,10*scale,Brass,Edge);
            }
        }
        // Taper the light into the distance and shade the near lip.
        // Shade just the loom, so there is no seam on wide monitors.
        Quad(v, At(-483,0), At(483,0), At(483,Far), At(-483,Far),
            Alpha(Deep,0), new Color32(14,13,11,235));
        Quad(v, At(-483,Near), At(483,Near), At(483,0), At(-483,0),
            Alpha(Deep,.84f), Alpha(Deep,0));
        Halo(v,new Vector2(-170,15),new Vector2(610,405),new Color(1f,.72f,.36f,.08f));
    }

    void DrawRow(VertexHelper v, int index, float z)
    {
        bool exists = index >= 0 && index < Table.Rows.Length;
        var row = exists ? Table.Rows[index] : default;
        float scale = Scale(z);
        var center = At(0, z);
        float until = row.beat - Table.Clock;
        bool pulling = index == Table.Next && Table.Pulling;
        bool waiting = exists && row.points == 0 && !Table.Ready;
        // The ribbon can be read well before the wrist flick. Both kinds of
        // shuttle still reach the socket at the exact same point in the beat.
        bool live = waiting && until <= row.notice;
        float flight = live ? Mathf.Clamp01(1f - until / row.lead) : 0f;
        float age = Table.Clock - row.resolvedAt;
        bool twin = row.kind == Side.Both;
        bool hold = row.pullSeconds > 0f;
        float pull = pulling ? Mathf.Clamp01(-until / row.pullSeconds) : 0f;

        if (row.points > 0 || row.mended)
            Woven(v, z, age, twin, scale);
        else if (row.points < 0)
            LooseEnds(v, z, age, scale);

        if (row.laced)
        {
            float otherZ = z - (row.returning ? 2 : 1);
            if (otherZ > Near)
            {
                int sign = row.kind == Side.F ? -1 : 1;
                var a = At(sign * 354f, otherZ);
                var b = At(sign * 380f, z);
                var tip = Vector2.Lerp(a, b, Mathf.Clamp01(age / .13f));
                Line(v, a, tip, 6f * scale, Rough);
                Line(v, a, tip, 3f * scale, Edge);
                if (age < .32f) Halo(v, tip, Vector2.one * 32f * scale, Alpha(Cream,.9f - 2.7f * age));
            }
        }

        for (int side = -1; side <= 1; side += 2)
        {
            var key = side == -1 ? Side.F : Side.J;
            bool target = twin || row.kind == key;
            bool latched = pulling || (index == Table.Next && (Table.Partial & (int)key) != 0);
            Vector2 socket = At(side * SocketX, z);
            if (Table.Ready && index == -1)
            {
                var sample = side < 0 ? Table.spareLeft : Table.spareRight;
                Socket(v,z,side,socket,scale,sample.Visible,sample.Visible,1f,sample.Pull,sample.Pressure);
                continue;
            }
            bool active = target && live;
            Socket(v, z, side, socket, scale, active, latched, flight, hold, pull);
            if (!target) continue;
            if (active && (Table.Highlight(index) || Table.PupilNeedsHelp(index)))
            {
                var gold = new Color(1f, .85f, .27f);
                Halo(v, socket, Vector2.one * (104f * scale), Alpha(gold, .42f));
                Ring(v, socket, (68f + 5f * Mathf.Sin(Time.unscaledTime * 8f)) * scale, 6f, gold);
            }

            if (row.points != 0 && age < .36f)
                Impact(v, socket, scale, side, age, row.points > 0 || row.mended, index);
            if (!active || (flight <= 0 && !latched)) continue;

            // Only the small tether travels with the wood. A full-width thread is
            // created by Woven on a successful input, never by this animation.
            float u = latched ? 1f : flight;
            // Quick wrist flick, then slow down over the rim. At u = 1
            // the wood is exactly at the moving socket, with no remaining lift.
            float sweep = u * (1.55f - .55f * u);
            float lift = 4f * sweep * (1f - sweep);
            float reach = Mathf.Lerp(twin ? 94f : 58f, SocketX, sweep);
            var head = At(side * reach, z) + Vector2.up * (scale * 53f * lift);
            float tilt = Mathf.Lerp(.77f, -.32f, u) + .19f * Mathf.Sin(2f * Mathf.PI * u);
            float size = scale * (latched ? .79f : Mathf.Lerp(.72f, 1f, Mathf.Clamp01(u * 5f)));
            if (pulling)
            {
                tilt += .13f * Mathf.Sin(pull * 3f * Mathf.PI) * (1f - pull);
                head += Vector2.left * (scale * side * 7f * (1f - pull));
            }
            SwingShuttle(v, head, size, side, tilt, lift, reach, u, pulling, pull, twin, hold);
        }
        if (twin && live)
            Knot(v, center, scale * (.84f + .12f * flight));
        if (exists && ((twin && live && Table.CanSetKnot(index)) ||
            Table.PressedKnot == index || row.gilded))
        {
            // Two short silk tails cinch around the knot as it is pressed.
            float pressure = row.gilded ? 1f : Table.PressedKnot == index ? Table.KnotPressure : 0f;
            var gold = new Color32(255, 198, 75, 255);
            Halo(v, center, new Vector2(105,62) * scale, Alpha(gold,.3f + pressure * .26f));
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var tail = center + Vector2.right * (sign * scale * (74 - 41 * pressure));
                Line(v, center, tail, 5f*scale, Rough);
                Line(v, center, tail, 3.2f*scale, gold);
                Diamond(v, tail, 8f*scale, 13f*scale, Brass, gold);
            }
        }
    }

    static void HoldRibbon(VertexHelper v, Vector2 point, int side, float scale, bool latched, float pull)
    {
        // Draw outwards on either rail. The gold thread retracts towards the
        // socket using the actual remaining duration, independent of scroll speed.
        var outward = Vector2.right * (side * scale);
        var center = point + outward * (HoldCenter - 12f);
        Rect Band(float inset) => new Rect(center.x - (66f-inset)*scale, center.y - (22f-inset)*scale,
            (132f-2f*inset)*scale, (44f-2f*inset)*scale);
        var shadow = Band(-2f);
        shadow.y -= 4f * scale;
        CutPanel(v, shadow, 12f*scale, Shadow, Shadow);
        CutPanel(v, Band(0f), 10f*scale, latched ? Edge : Brass, latched ? Color.white : Edge);
        CutPanel(v, Band(2.5f), 8f*scale, Lacquer, Color.Lerp(Lacquer, Vermilion, latched ? .96f : .67f));
        Vector2 start = point + outward * (HoldCenter - 42f);
        Vector2 end = start + outward * 84f;
        Vector2 tip = Vector2.Lerp(end, start, pull);
        Line(v, start, end, 11f*scale, Deep);
        Line(v, start, tip, 7f*scale, latched ? Cream : Edge);
        if (latched)
        {
            Halo(v, tip, Vector2.one * (20f*scale), Alpha(Edge, .88f));
            Diamond(v, tip, 6f*scale, 9f*scale, Edge, Color.white);
        }
    }

    static void Socket(VertexHelper v, float z, int side, Vector2 point, float scale,
        bool active, bool latched, float flight, bool hold, float pull)
    {
        Line(v, At(side*432,z), point, 24*scale, Deep);
        Line(v, At(side*432,z), point, 13*scale, Rough);
        Line(v, At(side*432,z), point, 2f*scale, Brass);
        var peg = At(side*414,z);
        Disc(v,peg,Vector2.one*(11*scale),Deep,Brass);
        Disc(v,peg,Vector2.one*(6*scale),Rough,Edge);
        Color accent = active && hold ? Vermilion : Edge;
        if (active && hold)
            HoldRibbon(v, point, side, scale, latched, pull);
        float depth = Mathf.Clamp01(1f - Mathf.Abs(z) * .068f);
        Color rim = Color.Lerp(Rough, accent, (active ? .68f + .32f*flight : .34f) * depth);
        float size = active ? 43f : 36f;
        if (active)
            Halo(v,point,Vector2.one*(91*scale),Alpha(accent,.23f+.22f*flight));
        Disc(v,point-Vector2.up*(5*scale),Vector2.one*(scale*(size+4)),Deep,Wood);
        Disc(v,point,Vector2.one*((size+2)*scale),Color.Lerp(Deep,rim,.42f),rim);
        Disc(v,point,Vector2.one*((size-5)*scale),Wood,Deep);
        Ring(v,point,(size-9)*scale,1.4f*scale,Alpha(rim,.88f));
        if (!active) return;
        Diamond(v,point,6f*scale,8f*scale,accent,Cream);
        if (latched) Disc(v,point,Vector2.one*(30*scale),accent,Cream);
        if (!hold)
        {
            Ring(v,point,(size+17-17*flight)*scale,2.4f*scale,Alpha(accent,.96f));
            for (int n=-1; n<=1; n+=2)
                Diamond(v,point+Vector2.up*(n*size*scale),4*scale,7*scale,accent,Cream);
            return;
        }

        Ring(v, point, 43f*scale, 13f*scale, Lacquer);
        Ring(v, point, 43f*scale, 9f*scale, latched ? Edge : Vermilion);
        Ring(v, point, 49f*scale, 2.5f*scale, latched ? Color.white : Edge);
        if (flight > 0f && !latched)
        {
            // The incoming arc closes on the beat. Only the horizontal
            // thread measures how long to keep the key down afterwards.
            Arc(v, point, Vector2.one*(43f*scale), Mathf.PI*.5f,
                Mathf.PI*(.5f-2f*flight), 4f*scale, Cream);
        }
    }

    static void Impact(VertexHelper v, Vector2 point, float scale, int side, float age, bool success, int seed)
    {
        float t = Mathf.Clamp01(age / .36f);
        float fade = 1f-t;
        Color c = success ? Edge : Lotus;
        Halo(v, point, Vector2.one * ((107f-26f*t)*scale), Alpha(c, fade*fade));
        Ring(v, point, (39f + 46f*t*(2f-t))*scale, (2f + 6f*fade)*scale, Alpha(c, fade));
        if (!success) return;
        for (int i=0; i<13; i++)
        {
            float a = i*2.4f + seed*1.21f;
            var velocity = new Vector2(side*Mathf.Cos(a), Mathf.Sin(a));
            float speed = 44f + (i*31 + seed*3) % 68;
            var p = point + (velocity * (29f + speed*t) + Vector2.up*(32*t - 61*t*t))*scale;
            float radius = (i % 3 == 0 ? 4.2f : 2.6f)*fade*scale;
            Line(v, p - velocity*(scale * 19*fade), p, radius, Alpha(Edge,.76f*fade));
            Diamond(v, p, radius, radius*1.7f, Alpha(Edge,fade), Alpha(Cream,fade));
        }
    }

    static void Woven(VertexHelper v, float z, float age, bool twin, float scale)
    {
        // One new band of split bamboo sits below each tied course. Adjacent
        // bands meet exactly in the projected coordinates of the moving bed.
        float lower = z-.68f, upper = z+.32f;
        Strip(v,-374,748, Alpha(Brass,.25f), Alpha(Edge,.17f), lower, upper);
        for (int i=0; i<44; i++)
        {
            float x = -374f + i*17f;
            Strip(v, x+9f, 1.8f, Alpha(Deep,.6f), Alpha(Wood,.34f), lower, upper);
            Strip(v, x+11f, 3.5f, Alpha(Edge,.55f), Alpha(Cream,.08f), lower, upper);
        }

        // The full thread appears on the input frame. A brief damped wave
        // straightens it in place, independent of the next approaching shuttle.
        float snap = Mathf.Clamp01(age / .155f);
        float deflection = 18f * (1f-snap)*(1f-snap) * Mathf.Cos(8f*snap);
        float shine = 1f - Mathf.Clamp01(age/.26f);
        Vector2 down = Vector2.down*scale;
        Vector2 from = At(-414, z);
        Vector2 midpoint = from;
        for (int i=1; i<=48; i++)
        {
            float t = i/48f;
            Vector2 to = At(Mathf.Lerp(-414f, 414f, t),z);
            to += down*(4f*t*(1f-t)*deflection);
            if (i == 24) midpoint = to;
            if (shine > 0)
                Line(v, from, to, scale*(9f + 16f*shine), Alpha(Edge, shine*.46f));
            Line(v, from+3f*down, to+3f*down, scale*6f, Shadow);
            Line(v, from, to, scale*5.4f, ThreadShade);
            Line(v, from-down, to-down, scale*(3.4f+2f*shine), Color.Lerp(Cream, Color.white, shine));
            if (i>2 && i<47 && i%2==0)
            {
                // A second turn tucks under the strip at each crossing.
                Vector2 tuck = Vector2.right*(scale*3.5f);
                Line(v, to-tuck+down*4f, to+tuck-down*5f, scale*3.9f, Rough);
                Line(v, to+down*4f, to+2*tuck-down*5f, scale*2.4f, Cream);
            }
            from = to;
        }
        if (twin) Knot(v, midpoint, scale*(.63f+.32f*shine));
    }

    static void LooseEnds(VertexHelper v, float z, float age, float scale)
    {
        // Keep the two cut ends separate. They fall, swing once and travel on
        // with the missed course, leaving unbound bamboo visible between them.
        float fall = Mathf.Clamp01(age/.29f);
        float sway = Mathf.Sin(5.8f*fall) * (1f-fall);
        for (int sign=-1; sign<=1; sign+=2)
        {
            Vector2 from = At(414*sign,z);
            for (int i=1; i<=20; i++)
            {
                float t = i/20f;
                float x = (414f - (sign<0 ? 227f : 176f)*t + 19f*sway*t) * sign;
                float y = (15f + 49f*fall)*t*t + (11f + 6f*sway)*Mathf.Sin(t*1.4f*Mathf.PI);
                Vector2 to = At(x,z) - Vector2.up*(y*scale);
                Line(v, from-Vector2.up*scale*2f, to-Vector2.up*scale*2f, 4f*scale, Shadow);
                Line(v, from, to, (3.6f-t)*scale, Alpha(Cream,.73f));
                from = to;
            }
            for (int i=-1; i<=1; i++)
                Line(v,from,from+new Vector2(i*7-sign*6,-12)*scale,1.5f*scale,ThreadShade);
        }
    }

    // A small roll on the left keeps the whole piece visible after individual
    // rows have scrolled past the camera. Missing threads leave gaps in the roll.
    void FinishedCloth(VertexHelper v)
    {
        int rows = Table.Next;
        if (rows == 0) return;
        const float x = RollX, y = -168f, half = 93f;
        float step = 332f/Table.Rows.Length;
        float top = y + rows*step;
        Box(v, new Rect(x-half+4, y-6, half*2, top-y+3), Shadow);
        for (int i=0; i<31; i++)
        {
            float a = x-half+i*6f;
            float tone = .51f+.16f*Mathf.Cos(i*3.7f);
            Quad(v, new Vector2(a,y), new Vector2(a,top), new Vector2(a+6,top), new Vector2(a+6,y),
                Color.Lerp(Edge, Brass, tone), Wood);
        }
        for (int i=0; i<rows; i++)
        {
            float h = y+(i+.5f)*step;
            var r = Table.Rows[i];
            if (r.points < 0 && !r.mended)
            {
                Line(v,new Vector2(x-half,h),new Vector2(x+half,h),step,Alpha(Deep,.75f));
                Line(v,new Vector2(x-half,h),new Vector2(x-half+17,h-4),1.5f,Cream);
                continue;
            }
            Line(v,new Vector2(x-half,h),new Vector2(x+half,h),r.kind == Side.Both ? 1.9f : 1.2f,
                r.gilded || r.mended ? Edge : Alpha(Cream,r.points == 100 ? .85f : .62f));
            if (r.gilded) Diamond(v, new Vector2(x+half-8, h), 7, 6, Brass, Edge);
            if (r.mended)
            {
                float repair = Mathf.Clamp01((Table.Clock - r.resolvedAt) / .32f);
                if (repair < 1f)
                    Halo(v, new Vector2(x-half + 2f*half*repair, h), new Vector2(38,21), Alpha(Edge,1f-repair));
                Line(v,new Vector2(x-half+10,h-3),new Vector2(x-half+16,h+3),2f,Cream);
            }
        }
        for (int i=0; i<=1; i++)
        {
            float h = i==0 ? y-6f : top+6f;
            Gradient(v,new Rect(x-half-8,h-6,2*half+16,12),Deep,Brass);
            Line(v,new Vector2(x-half-8,h+4),new Vector2(x+half+8,h+4),1.6f,Edge);
            for (int sign=-1; sign<=1; sign+=2)
                Gradient(v,new Rect(x+sign*(half+8f)-5,h-8f,10,16),Rough,Edge);
        }
    }

    static void Knot(VertexHelper v, Vector2 at, float scale)
    {
        Halo(v, at, Vector2.one*(54*scale),Alpha(Deep,.85f));
        // The two loops pass over and under at the centre.
        for (int pass=0;pass<2;pass++)
        {
            Vector2 before=at;
            for (int i=1;i<=48;i++)
            {
                float a=i*Mathf.PI/24;
                Vector2 after=at + new Vector2(31*Mathf.Sin(a),15*Mathf.Sin(2*a))*scale;
                Line(v,before,after,(pass==0?11f:6f)*scale,pass==0?Rough:Cream);
                before=after;
            }
        }
        Diamond(v,at,11*scale,17*scale,Brass,Edge);
        Diamond(v,at,5*scale,11*scale,Cream,Color.white);
    }

    // The hanging tool is a pair of curved, flat pieces of wood. The cord
    // attaches to the binding near the upper cut ends, not to the centre.
    static void SwingShuttle(VertexHelper v, Vector2 p, float size, int side, float tilt, float lift,
        float reach, float flight, bool pulling, float pull, bool twin, bool hold)
    {
        float c = Mathf.Cos(tilt), s = Mathf.Sin(tilt);
        Vector2 across = new Vector2(side*c, s) * size;
        Vector2 along = new Vector2(-side*s, c) * size;
        Vector2 tie = p + along*23f - across*10f;
        // The free end leaves the centre with the shuttle, then follows it.
        // It never stretches across the table, including on fast reversals.
        float length = Mathf.Min(136f, reach - (twin ? 80f : 46f));
        float bend = 17f + 9f*lift;
        if (pulling)
        {
            length = Mathf.Lerp(136f, 95f, pull);
            bend = Mathf.Lerp(15f, 0f, pull);
        }
        Vector2 tail = tie + new Vector2(-side*length, -8f + 13f*flight)*size;
        Vector2 from = tail;
        for (int i=1; i<=14; i++)
        {
            float t = i/14f;
            Vector2 to = Vector2.Lerp(tail, tie, t) + Vector2.up*(bend*4f*t*(1f-t)*size);
            float width = Mathf.Lerp(.8f, 5f, t) * size;
            Vector2 shade = Vector2.down*(3f*size);
            if (hold)
            {
                // A short red silk backing keeps the white tether visible and
                // carries the same cue across the centre of the player's gaze.
                var hem = Vector2.up * (11f*size);
                Quad(v, from-hem, to-hem, to+hem, from+hem, Lacquer, Vermilion);
                Line(v, from+hem, to+hem, 1.8f*size, Edge);
            }
            Line(v, from+shade, to+shade, width+2*size, Alpha(Deep, t*.8f));
            Line(v, from, to, width, Alpha(Color.white, Mathf.Min(1f,t*2.4f)));
            from = to;
        }

        Halo(v, p + Vector2.down*(size*(5+13*lift)), new Vector2(50,63)*size, Alpha(Deep,.83f-.34f*lift));
        // Roll the two cheeks past one another as the wrist turns.
        float yaw = Mathf.Cos(flight * Mathf.PI);
        Vector2 separation = across*(7f + 3f*yaw) - along*(4f + 4f*lift);
        Cheek(v, p - separation, across, along, size, true);
        Cheek(v, p + across*3f, across, along, size, false);
        if (hold)
        {
            Line(v, tie-across*8f, tie+across*27f, 24f*size, Lacquer);
            Line(v, tie-across*8f, tie+across*27f, 20f*size, Vermilion);
        }

        // Three parallel turns, then one crossing turn and a tucked end.
        for (int i=-1; i<=1; i++)
        {
            Vector2 a = tie + along*(i * 3.4f) - across*7f;
            Vector2 b = a + across*32f + along*2.2f;
            Line(v, a-along*1.4f, b-along*1.4f, 4f*size, Rough);
            Line(v, a, b, 3.2f*size, Cream);
            Line(v, b-across*6f, b, 3.2f*size, ThreadShade);
        }
        Line(v, tie-along*5f, tie+across*9f+along*8f, 4*size, Color.white);
        Line(v, tie+across*2f, tie-across*3f-along*10f, 2.4f*size, Cream);
    }

    static void Cheek(VertexHelper v, Vector2 p, Vector2 across, Vector2 along, float size, bool rear)
    {
        // A bent plank, with a broad planed face, dark end grain and two bevels.
        const int slices = 12;
        Color shade = rear ? new Color32(116,67,33,255) : new Color32(179,115,60,255);
        Color light = rear ? new Color32(197,141,84,255) : new Color32(248,203,143,255);
        Vector2 depth = across*3.8f - along*4f;
        Vector2 inner = default, outer = default;
        for (int i=0; i<=slices; i++)
        {
            float u = i*2f/slices - 1f;
            float radius = 9.2f - 1.2f*u + (i == 0 || i == slices ? -1.7f : 0f);
            Vector2 mid = p + along*(u*37f) + across*(8.5f - 24f*u*u + u*1.7f);
            Vector2 a = mid - across*radius;
            Vector2 b = mid + across*radius;
            if (i == 0)
            {
                Quad(v, a+depth, b+depth, b, a, Deep, Brass);
                Line(v, a+depth, b+depth, size*2.6f, Deep);
            }
            else
            {
                Quad(v, outer+depth, b+depth, b, outer, Wood, shade);
                Line(v, outer+depth, b+depth, size*2.3f, Deep);
                Quad(v, inner, a, b, outer, shade, light);
                Line(v, inner, a, size*2.5f, Wood);
                Line(v, outer, b, size*2f, rear ? Brass : Cream);
                for (int g=1; g<=3; g++)
                {
                    float t = g*.23f;
                    Line(v, Vector2.Lerp(inner,outer,t), Vector2.Lerp(a,b,t), size*(g==1?1.5f:.9f),
                        g == 2 ? Alpha(Cream,.5f) : Alpha(Rough,.34f));
                }
            }
            if (i == slices) Line(v,a,b,size*2.6f,Edge);
            inner = a;
            outer = b;
        }
    }
}

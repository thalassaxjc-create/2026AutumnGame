using UnityEngine;
using UnityEngine.UI;
using Bench = BambooBenchArt;

/// <summary>Renders a curtain in swatches, pattern work and edge binding.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class CurtainPatternGraphic : MaskableGraphic
{
    public static readonly Color32 Vermilion = new(158, 57, 42, 255);
    static readonly Color32 Paper = new(230, 222, 195, 255);
    static readonly Color32 Grain = new(173, 153, 113, 62);
    static readonly Color32 Seam = new(105, 103, 76, 192);
    static readonly Color32 Facet = new(132, 120, 87, 124);
    static readonly Color32 GuideSeam = new(131, 115, 87, 43);
    static readonly Color32 GuideFacet = new(131, 115, 87, 29);
    static readonly Color32 DarkWood = new(94, 77, 55, 255);
    static readonly Color32 Gold = new(251, 193, 78, 255);
    static readonly Color32 Track = new(77, 115, 97, 38);
    static readonly Color32 PrecisionTrack = new(77, 115, 97, 72);
    static readonly Color32 Bamboo = new(165, 126, 82, 255);
    static readonly Color32 Thread = new(46, 94, 76, 255);
    static readonly Color32 ShuttleWood = new(152, 96, 55, 255);

    CurtainPatternDesign design;
    CurtainPatternDraft draft;
    VermilionTrimDraft trim;
    internal bool OnDesk { get; set; }
    internal bool AlbumView { get; set; }
    internal WorkshopOrder.Surface Finish { get; set; } = WorkshopOrder.Surface.Dry;
    bool sample;
    bool guide;
    bool shuttleUnder;
    CurtainEdgeStyle edgeStyle;
    Vector2 contact;
    float contactLife;
    bool contactMiss;
    AudioSource foley;
    AudioClip press, lift, snag, seal;

    protected override void Awake()
    {
        base.Awake();
        useLegacyMeshGeneration = false;
        raycastTarget = false;
    }

    public void Show(CurtainPatternKind pattern, CurtainPatternDraft work = null, bool isSample = false,
        bool showGuide = true, CurtainEdgeStyle finish = CurtainEdgeStyle.None, VermilionTrimDraft edgeWork = null)
    {
        if (draft != work || trim != edgeWork || !showGuide && edgeWork == null) contactLife = 0f;
        design = CurtainPatternDesign.Get(pattern);
        draft = work;
        trim = edgeWork;
        sample = isSample;
        guide = showGuide;
        shuttleUnder = false;
        edgeStyle = edgeWork?.Style ?? finish;
        if (Application.isPlaying && (work != null || edgeWork != null) && foley == null)
        {
            foley = gameObject.AddComponent<AudioSource>();
            foley.playOnAwake = false;
            foley.spatialBlend = 0f;
            foley.ignoreListenerPause = true;
            const string path = "Audio/Lacquer/Foley/";
            press = Resources.Load<AudioClip>(path + "Press0");
            lift = Resources.Load<AudioClip>(path + "Lift1");
            snag = Resources.Load<AudioClip>(path + "Dry0");
            seal = Resources.Load<AudioClip>(path + "Seal1");
        }
        SetVerticesDirty();
    }

    // Only the live board owns a voice. Swatches and journal thumbnails stay silent.
    internal void Touch(Vector2 point, bool wrong = false, bool finish = false)
    {
        contact = point;
        contactMiss = wrong;
        contactLife = 1f;
        SetVerticesDirty();
        AudioClip clip = wrong ? snag : finish ? seal : shuttleUnder ? press : lift;
        if (foley == null || clip == null || !isActiveAndEnabled) return;
        foley.panStereo = (point.x - .5f) * .34f;
        foley.PlayOneShot(clip, finish ? .32f : wrong ? .19f : .22f);
    }

    internal void TickContact()
    {
        if (contactLife <= 0f) return;
        contactLife = Mathf.Max(0f, contactLife - Time.unscaledDeltaTime * 3.4f);
        SetVerticesDirty();
    }

    public Vector2 ClothPoint(Vector2 normalized) => At(ClothRect(), normalized);

    public Vector2 ShuttleLocalPosition(int row, Vector2 travel) => ClothPoint(CurtainPatternDesign.ClothPosition(row, travel));

    internal bool TryClothPointer(Vector2 screenPoint, out Vector2 point)
    {
        point = default;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, null, out Vector2 local))
            return false;
        Rect cloth = ClothRect();
        if (cloth.width <= 0f || cloth.height <= 0f)
            return false;
        point = new Vector2((local.x - cloth.xMin) / cloth.width, (local.y - cloth.yMin) / cloth.height);
        return true;
    }

    internal void RefreshShuttle(bool under)
    {
        shuttleUnder = under;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect panel = rectTransform.rect;
        Rect cloth = ClothRect();
        if (cloth.width <= 0f || cloth.height <= 0f)
            return;

        CurtainEdgePalette palette = CurtainEdgePalette.Get(edgeStyle);
        if (AlbumView)
            DrawAlbumFrame(mesh, panel, cloth, palette);
        else if (OnDesk)
            DrawCraftFrame(mesh, panel, cloth, palette);
        else
        {
            Box(mesh, panel, palette.Frame);
            float rim = cloth.xMin - panel.xMin;
            Box(mesh, new Rect(panel.xMin + rim * .5f, panel.yMax - rim * .46f, panel.width - rim, rim * .22f),
                new Color32(252, 217, 159, 147));
            Box(mesh, new Rect(panel.xMin + rim * .5f, panel.yMin + rim * .29f, panel.width - rim, rim * .22f),
                new Color32(244, 201, 140, 102));
            Box(mesh, cloth, palette.Face);
            float grainPitch = cloth.height / 57f;
            for (int i = 1; i < 57; i++)
            {
                float y = cloth.yMin + i * grainPitch;
                Box(mesh, new Rect(cloth.xMin, y, cloth.width, grainPitch * (i % 4 == 0 ? .28f : .14f)), Grain);
                if (draft == null && trim == null) continue;
                Box(mesh, new Rect(cloth.xMin, y + grainPitch * .24f, cloth.width, grainPitch * .16f),
                    new Color32(255, 249, 203, (byte)(27 + i * 17 % 34)));
                float start = cloth.xMin + cloth.width * (.08f + (i * 29 % 66) * .01f);
                Box(mesh, new Rect(start, y + grainPitch * .53f, cloth.width * (.06f + (i * 17 % 11) * .01f),
                    grainPitch * .09f), new Color32(90, 74, 41, 28));
            }
            if (draft != null || trim != null)
            {
                for (int i = 0; i < 4; ++i)
                {
                    Vector2 nail = new((i & 1) == 0 ? cloth.xMin - rim * .5f : cloth.xMax + rim * .5f,
                        i < 2 ? cloth.yMin - rim * .5f : cloth.yMax + rim * .5f);
                    Mark(mesh, nail, rim * .39f, Bamboo);
                }
            }
        }
        if (design != null)
            DrawPattern(mesh, cloth);
        if (edgeStyle != CurtainEdgeStyle.None)
            DrawEdge(mesh, cloth, palette);
        if (draft != null)
        {
            if (guide && !draft.CanConfirm)
                DrawShuttleGuide(mesh, cloth);
            DrawMisplacedKnots(mesh, cloth);
        }
        if (contactLife > 0f)
        {
            float size = cloth.height * .042f;
            Vector2 center = At(cloth, contact);
            var tint = contactMiss ? Vermilion : new Color32(255, 242, 177, 255);
            tint.a = (byte)(255f * contactLife);
            Vector2 offset = new Vector2(.87f, .5f);
            for (int i = 0; i < 4; ++i)
            {
                Vector2 tip = center + offset * (size * (2.05f - contactLife));
                Line(mesh, tip - offset * (size * .58f * contactLife), tip, size * .16f, tint);
                offset = new Vector2(-offset.y, offset.x);
            }
        }
    }

    // Work under raking light. Each reed has a narrow shadow, a split glint
    // and a slightly different tone. Leave the small inventory drawings alone.
    void DrawCraftFrame(VertexHelper mesh,Rect r,Rect cloth,CurtainEdgePalette palette)
    {
        float rim=cloth.xMin-r.xMin;
        var cast=r;
        cast.position+=new Vector2(rim*.29f,-rim*.53f);
        Box(mesh,cast,new Color32(58,36,15,71));
        Bench.Wash(mesh,r,Bench.Walnut,Color.Lerp(palette.Frame,Bench.BronzeWood,.48f));
        var gold=new Color32(255,213,135,138);
        var deep=new Color32(52,28,13,135);
        for(int side=0;side<2;side++)
        {
            float y=side==0?r.yMin:r.yMax-rim;
            float x=side==0?r.xMin:r.xMax-rim;
            Bench.Wash(mesh,new Rect(r.xMin,y,r.width,rim),palette.Frame,
                Color.Lerp(palette.Frame,Bench.Honey,.31f));
            Box(mesh,new Rect(r.xMin,y+rim*.76f,r.width,rim*.14f),gold);
            Box(mesh,new Rect(r.xMin,y,r.width,rim*.17f),deep);
            Box(mesh,new Rect(x+rim*.22f,cloth.yMin,rim*.13f,cloth.height),gold);
            Box(mesh,new Rect(x+rim*.83f,cloth.yMin,rim*.17f,cloth.height),deep);
            for(int i=0;i<34;i++)
            {
                float stem=Bench.Noise(i+57*side);
                var start=new Vector2(r.xMin+stem*.88f*r.width,y+(.24f+.34f*Bench.Noise(i*3))*rim);
                Line(mesh,start,start+Vector2.right*r.width*(.039f+Bench.Noise(i+18)*.07f),rim*.064f,
                    i%3==0?gold:deep);
            }
            for(int j=0;j<2;j++)
            {
                Vector2 p=new(x+rim*.5f,j==0 ? r.yMin+rim*.5f:r.yMax-rim*.5f);
                Bench.Pin(mesh,p,rim*.35f);
            }
        }
        bool close=trim!=null || draft!=null;
        int strips=close ? 58 : 33;
        float pitch=cloth.height/strips;
        Color face=design==null ? palette.Face : new Color32(225,192,135,255);
        for(int i=0;i<strips;i++)
        {
            float y=cloth.yMin+pitch*i;
            Color baseTint=Color.Lerp(face,Bench.Walnut,Bench.Noise(14+i)*.078f);
            var reed=new Rect(cloth.xMin,y,cloth.width,pitch);
            Bench.Wash(mesh,reed,baseTint,Color.Lerp(baseTint,Bench.Flax,.25f));
            Box(mesh,new Rect(reed.xMin,y,reed.width,pitch*.145f),new Color32(70,53,26,75));
            Box(mesh,new Rect(reed.xMin,y+pitch*.72f,reed.width,pitch*.14f),new Color32(255,246,210,102));
            float x=reed.xMin+reed.width*Bench.Noise(i+200)*.78f;
            Box(mesh,new Rect(x,y+pitch*.43f,reed.width*(.08f+.12f*Bench.Noise(i+735)),pitch*.107f),
                new Color32(97,64,35,40));
        }
        if (design==null)
        {
            // Cotton bindings running across the bamboo strips.
            int ties=close ? 13 : 9;
            for(int col=1;col<=ties;col++)
            {
                float x=cloth.xMin+cloth.width*col/(ties+1);
                float top=cloth.yMax-cloth.height*.071f;
                float bottom=cloth.yMin+cloth.height*.071f;
                Box(mesh,new Rect(x-pitch*.18f,bottom,pitch*.62f,top-bottom),new Color32(78,47,27,68));
                Box(mesh,new Rect(x-pitch*.16f,bottom,pitch*.30f,top-bottom),new Color32(255,246,217,221));
                for(int j=5;j<strips-4 && close;j+=2)
                {
                    float y=cloth.yMin+pitch*j;
                    Line(mesh,new Vector2(x-pitch*.29f,y-pitch*.19f),
                        new Vector2(x+pitch*.30f,y+pitch*.26f),pitch*.2f,new Color32(255,253,231,205));
                }
            }
        }
        Bench.Wash(mesh,new Rect(cloth.xMin,cloth.yMax-rim,cloth.width,rim),Color.clear,Bench.Cast);
        for(int i=0;i<3;i++)
        {
            float x=cloth.xMin+cloth.width*(.08f+i*.132f);
            var a=new Vector2(x,cloth.yMin);
            var b=new Vector2(x+cloth.width*.24f,cloth.yMax);
            var beam=Vector2.right*(cloth.width*.107f);
            Bench.Facet(mesh,a,b,b+beam,a+beam,new Color32(255,246,192,14),new Color32(255,245,188,39));
        }
    }

    // Close-up on the album page only. Leave the guides and interactive drafting surface untouched.
    void DrawAlbumFrame(VertexHelper mesh, Rect board, Rect cloth, CurtainEdgePalette palette)
    {
        int strips = board.height < 120f ? 21 : 46;
        float step = cloth.height / strips;
        float rim = cloth.xMin - board.xMin;
        bool wet = Finish == WorkshopOrder.Surface.Wet;
        bool raw = Finish == WorkshopOrder.Surface.Woven;
        var honey = wet ? new Color32(156, 68, 37, 255) :
            raw ? new Color32(233, 201, 139, 255) : new Color32(203, 138, 73, 255);
        var shade = new Color32(79, 44, 25, 100);
        var glint = new Color32(255, 238, 181, 127);
        var cotton = new Color32(255, 245, 215, 244);
        Box(mesh, new Rect(board.xMin + step, board.yMin - step, board.width, board.height),
            new Color32(61, 34, 15, 46));
        Box(mesh, board, wet ? new Color32(86, 33, 20, 255) : palette.Frame);
        Box(mesh, new Rect(board.xMin + 1, board.yMax - rim * .6f, board.width - 2, rim * .35f), glint);
        Box(mesh, new Rect(board.xMin + 1, board.yMin + rim * .39f, board.width - 2, rim * .28f), glint);
        Box(mesh, cloth, edgeStyle == CurtainEdgeStyle.None ? honey : palette.Face);
        for (int i = 0; i < strips; i++)
        {
            float y = cloth.yMin + i * step;
            var tint = new Color32(107, 65, 32, (byte)((i * 37) % 39));
            Box(mesh, new Rect(cloth.xMin, y, cloth.width, step), tint);
            Box(mesh, new Rect(cloth.xMin, y, cloth.width, step * .21f), shade);
            Box(mesh, new Rect(cloth.xMin, y + step * .69f, cloth.width, step * .21f), glint);
        }
        if (wet)
        {
            // Broken bands of reflected light on fresh lacquer.
            for (int i = 0; i < strips; ++i)
            {
                float x = cloth.xMin + cloth.width * (.10f + .42f * i / strips);
                float y = cloth.yMin + step * i;
                Box(mesh, new Rect(x, y, cloth.width * .14f, step * .8f), new Color32(255, 210, 135, 92));
                Box(mesh, new Rect(x + cloth.width * .17f, y, step, step * .7f), glint);
            }
        }
        if (design != null) return; // The selected decorative pattern supplies its own thread.
        const int ties = 9;
        for (int i = 0; i < ties; i++)
        {
            float x = cloth.xMin + (i + .5f) * cloth.width / ties;
            Box(mesh, new Rect(x - step * .29f, cloth.yMin, step * .73f, cloth.height), shade);
            Box(mesh, new Rect(x - step * .19f, cloth.yMin, step * .36f, cloth.height), cotton);
            for (int j = 1; j < strips; j += 2)
            {
                float y = cloth.yMin + step * j;
                Line(mesh, new Vector2(x - step * .31f, y - step * .27f),
                    new Vector2(x + step * .29f, y + step * .29f), step * .23f, cotton);
            }
            if (edgeStyle != CurtainEdgeStyle.None) continue;
            for (int wrap = -1; wrap <= 1; wrap++)
            {
                float left = x + step * wrap * .45f;
                Box(mesh, new Rect(left, board.yMin, step * .27f, rim + step * .35f), cotton);
                Box(mesh, new Rect(left, cloth.yMax - step * .35f, step * .27f, rim + step * .35f), cotton);
            }
        }
    }

    void DrawPattern(VertexHelper mesh, Rect cloth)
    {
        float width = Mathf.Max(.8f, Mathf.Min(cloth.width, cloth.height) * (OnDesk ? .0074f : .006f));
        for (int row = 0; row < design.Bands.Length; row++)
        {
            float fraction = sample ? 1f : draft?.WorkedFraction(row) ?? 0f;
            Rect band = CurtainPatternDesign.RowBounds(row);
            float frontier = CurtainPatternDesign.ClothPosition(row, new Vector2(fraction, 0f)).x;
            bool reversed = CurtainPatternDesign.IsReverse(row);
            Rect worked = Rect.MinMaxRect(reversed ? frontier : 0f, band.yMin, reversed ? 1f : frontier, band.yMax);
            foreach (CurtainPatternDesign.Stroke stroke in design.Bands[row])
            {
                float thickness = stroke.Fine ? width * .47f : width;
                Vector2 start = stroke.Start;
                Vector2 end = stroke.End;
                float left = Mathf.Min(start.x, end.x);
                float right = Mathf.Max(start.x, end.x);
                Color32 color = stroke.Fine ? Facet : Seam;
                if (fraction >= 1f || (fraction > 0f && left >= worked.xMin && right <= worked.xMax))
                {
                    Weft(mesh,At(cloth,start),At(cloth,end),thickness,color,stroke.Fine);
                    continue;
                }
                if (guide && draft != null)
                    Line(mesh, At(cloth, start), At(cloth, end), thickness, stroke.Fine ? GuideFacet : GuideSeam);
                if (fraction > 0f && left < worked.xMax && right > worked.xMin &&
                    CurtainPatternDesign.Clip(ref start, ref end, worked))
                    Weft(mesh,At(cloth,start),At(cloth,end),thickness,color,stroke.Fine);
            }
        }
    }

    void Weft(VertexHelper m,Vector2 a,Vector2 b,float width,Color32 tint,bool fine)
    {
        if (OnDesk)
        {
            if (!fine)
            {
                var cast=new Vector2(.34f,-.55f)*width;
                Line(m,a+cast,b+cast,width*1.22f,new Color32(94,59,27,98));
            }
            tint=fine ? new Color32(104,82,50,160) : new Color32(50,78,65,244);
        }
        Line(m,a,b,width,tint);
    }

    void DrawShuttleGuide(VertexHelper mesh, Rect cloth)
    {
        int row = draft.CompletedRows;
        float rowHeight = cloth.height / CurtainPatternDraft.RowCount;
        float inner = rowHeight * CurtainPatternDraft.PrecisionHalfWidth;
        Vector2 start = ShuttleLocalPosition(row, draft.GuidePosition(row, 0f));
        Vector2 end = start;
        const int segments = 32;
        for (int i = 1; i <= segments; i++)
        {
            Vector2 next = ShuttleLocalPosition(row, draft.GuidePosition(row, i / (float)segments));
            Rail(mesh, end, next, rowHeight * .23f, Track);
            Rail(mesh, end, next, inner, PrecisionTrack);
            end = next;
        }
        float marker = rowHeight * .072f;
        Mark(mesh, start, marker, Bamboo);
        Mark(mesh, end, marker * 1.1f, Gold);
        Vector2 heading = Vector2.right * (draft.Forward * marker);
        Chevron(mesh, start - heading * 4.4f, heading, Thread);

        int nextCrossing = draft.CheckedCrossings(row);
        for (int crossing = 0; crossing < CurtainPatternDraft.CrossingsPerRow; crossing++)
        {
            float progress = CurtainPatternDraft.CrossingProgress(crossing);
            Vector2 center = ShuttleLocalPosition(row, draft.GuidePosition(row, progress));
            var result = draft.ResultAt(row, crossing);
            bool active = crossing == nextCrossing;
            bool targetUnder = draft.GoesUnder(row, crossing);
            Color32 fiber = active ? Gold : Bamboo;
            bool under = result == CurtainPatternDraft.CrossingResult.Pending ? targetUnder :
                (result == CurtainPatternDraft.CrossingResult.Correct) == draft.GoesUnder(row, crossing);
            Vector2 warp = Vector2.up * (inner * (under ? 1.9f : 1.45f));
            Vector2 weft = Vector2.right * (marker * 1.24f);
            float line = Mathf.Max(1.3f, marker * .40f);
            if (under)
                Line(mesh, center - weft, center + weft, line, Thread);
            Line(mesh, center - warp, center + warp, line, fiber);
            if (!under)
                Line(mesh, center - weft, center + weft, line, Thread);
            if (result == CurtainPatternDraft.CrossingResult.Pending)
            {
                // The arrow belongs to the sample. The moving shuttle alone changes
                // height with Space, so the required layer never flips under input.
                Vector2 direction = Vector2.up * (under ? -1 : 1);
                Vector2 cue = center + direction * inner * 1.8f;
                if (active)
                {
                    Mark(mesh, cue, marker * 1.57f, under == shuttleUnder ? Thread : Gold);
                    Chevron(mesh, cue, direction * marker * .74f, under == shuttleUnder ? Paper : DarkWood);
                }
                else Chevron(mesh, cue, direction * marker * .72f, DarkWood);
            }
        }

        Vector2 shuttle = ShuttleLocalPosition(row, draft.Shuttle);
        // Raise/lower the wood visibly without moving the path used by the scorer.
        shuttle.y += rowHeight * (shuttleUnder ? -.105f : .105f);
        Vector2 shaft = Vector2.right * (rowHeight * .26f);
        Vector2 halfHeight = Vector2.up * (rowHeight * .085f);
        var cast = shuttle-halfHeight*(shuttleUnder ? .61f : 1.02f);
        Bench.Oval(mesh,cast,shaft.x,halfHeight.y*.73f,Bench.Cast);
        Quad(mesh,shuttle-shaft*1.1f,shuttle+halfHeight*1.33f,shuttle+shaft*1.1f,shuttle-halfHeight*1.33f,DarkWood);
        Quad(mesh, shuttle - shaft, shuttle - shaft * .55f + halfHeight, shuttle + shaft * .55f + halfHeight,
            shuttle + shaft, ShuttleWood);
        Quad(mesh, shuttle - shaft, shuttle + shaft, shuttle + shaft * .55f - halfHeight,
            shuttle - shaft * .55f - halfHeight, DarkWood);
        Line(mesh,shuttle-shaft*.56f+halfHeight*.83f,shuttle+shaft*.56f+halfHeight*.83f,marker*.22f,Gold);
        Line(mesh,shuttle-shaft*.6f,shuttle+shaft*.6f,marker*.69f,Bench.Umber);
        Line(mesh, shuttle - shaft * .45f, shuttle + shaft * .45f, marker * .57f, shuttleUnder ? Gold : Paper);
        for (int i = -2; i <= 2; ++i)
        {
            Vector2 thread = shuttle + shaft * (i * .13f);
            Line(mesh, thread + halfHeight * .75f, thread - halfHeight * .75f, marker * .27f, Paper);
        }
    }

    static void Chevron(VertexHelper mesh, Vector2 center, Vector2 heading, Color32 color)
    {
        Vector2 normal = new(-heading.y, heading.x);
        Vector2 tip = center + heading * .44f, tail = center - heading * .37f;
        float width = heading.magnitude * .43f;
        Line(mesh, tail - normal * .78f, tip, width, color);
        Line(mesh, tail + normal * .78f, tip, width, color);
    }

    void DrawMisplacedKnots(VertexHelper mesh, Rect cloth)
    {
        float size = cloth.height * .014f;
        for (int row = 0; row < CurtainPatternDraft.RowCount; row++)
            for (int crossing = 0; crossing < draft.CheckedCrossings(row); crossing++)
            {
                if (draft.ResultAt(row, crossing) != CurtainPatternDraft.CrossingResult.Wrong)
                    continue;
                Vector2 knot = ShuttleLocalPosition(row, draft.GuidePosition(row, CurtainPatternDraft.CrossingProgress(crossing)));
                Mark(mesh, knot, size, Vermilion);
                Vector2 upRight = new Vector2(size, size) * .6f;
                Vector2 downRight = new Vector2(size, -size) * .6f;
                Line(mesh, knot - upRight, knot + upRight, size * .22f, Paper);
                Line(mesh, knot - downRight, knot + downRight, size * .22f, Paper);
            }
    }

    static void Rail(VertexHelper mesh, Vector2 start, Vector2 end, float halfWidth, Color32 color)
    {
        Vector2 up = Vector2.up * halfWidth;
        Quad(mesh, start - up, start + up, end + up, end - up, color);
    }

    static Vector2 RibbonNormal(Rect cloth,int step)
    {
        const int count=VermilionTrimDraft.TotalSteps;
        Vector2 before=At(cloth,VermilionTrimDraft.GuidePoint((step+count-1)%count));
        Vector2 point=At(cloth,VermilionTrimDraft.GuidePoint(step));
        Vector2 after=At(cloth,VermilionTrimDraft.GuidePoint((step+1)%count));
        return Vector2.Perpendicular(((point-before).normalized+(after-point).normalized).normalized);
    }

    // Shared mitres at each fold keep the silk continuous on the tight turns.
    static void LayRibbon(VertexHelper m,Vector2 a,Vector2 b,Vector2 u,Vector2 v,CurtainEdgePalette palette)
    {
        Quad(m,a-u*.58f,a+u*.58f,b+v*.58f,b-v*.58f,palette.Frame);
        Bench.Facet(m,a-u*.49f,a+u*.49f,b+v*.49f,b-v*.49f,
            palette.Edge,Color.Lerp(palette.Edge,palette.Highlight,.52f));
        Quad(m,a+u*.22f,a+u*.32f,b+v*.32f,b+v*.22f,palette.Highlight);
        Quad(m,a-u*.39f,a-u*.31f,b-v*.31f,b-v*.39f,palette.Frame);
        int stitches=Mathf.Clamp(Mathf.FloorToInt(Vector2.Distance(a,b)/Mathf.Max(.001f,u.magnitude)),1,12);
        for(int i=0;i<stitches;i++)
        {
            float t=(i+.25f)/stitches;
            float end=(i+.68f)/stitches;
            Line(m,Vector2.Lerp(a-u*.17f,b-v*.17f,t),Vector2.Lerp(a-u*.17f,b-v*.17f,end),
                u.magnitude*.065f,palette.Highlight);
        }
    }

    void DrawEdge(VertexHelper mesh, Rect cloth, CurtainEdgePalette palette)
    {
        float width = Mathf.Min(cloth.width, cloth.height) * (OnDesk ? .049f : .036f);
        int placed = trim?.LaidSteps ?? VermilionTrimDraft.TotalSteps;
        Vector2 start = At(cloth, VermilionTrimDraft.GuidePoint(0));
        Vector2 normal = OnDesk ? RibbonNormal(cloth,0)*width : default;
        for (int step = 1; step <= VermilionTrimDraft.TotalSteps; step++)
        {
            Vector2 end = At(cloth, VermilionTrimDraft.GuidePoint(step));
            if (OnDesk && step <= placed)
            {
                Vector2 next=RibbonNormal(cloth,step)*width;
                LayRibbon(mesh,start,end,normal,next,palette);
                normal=next;
            }
            else if (step <= placed)
            {
                Line(mesh, start, end, width * 1.18f, palette.Frame);
                Line(mesh, start, end, width, palette.Edge);
                Line(mesh, start, end, width * .18f, palette.Highlight);
                Diamond(mesh, end, width * .45f, palette.Edge);
            }
            else
            {
                Line(mesh, start, end, width * .72f, new Color32(112, 89, 65, 126));
                if (trim.Turning && (step - 1) / VermilionTrimDraft.StepsPerSide == trim.ActiveSide)
                {
                    Line(mesh, start, end, width * .84f, new Color32(248, 190, 74, 169));
                    Line(mesh, start, end, width * .24f, Paper);
                }
                if (step <= placed + 3)
                    Mark(mesh, end, width * .38f, Gold);
            }
            start = end;
        }
        if (trim == null || trim.Complete)
            return;

        Vector2 front = At(cloth, trim.Front);
        Vector2 roller = At(cloth, trim.Roller);
        Vector2 tangent = (At(cloth, VermilionTrimDraft.GuidePoint(placed + 1)) - front).normalized;
        Vector2 grip = new(-tangent.y, tangent.x);
        if (front != roller)
            LayRibbon(mesh,front,roller,OnDesk ? normal : grip*width,grip*width,palette);
        if (trim.Pressing)
        {
            Vector2 stationary = At(cloth, trim.Pointer);
            Line(mesh, stationary, roller, width * .18f, Paper);
            Mark(mesh, stationary, width * .62f, Gold);
        }
        else if (trim.OffTrack)
        {
            Vector2 hand = At(cloth, trim.Pointer);
            Line(mesh, roller, hand, width * .18f, Vermilion);
            Mark(mesh, hand, width * .48f, Vermilion);
        }
        if (!trim.Turning)
        {
            Vector2 arrow = roller + tangent * width * 2.1f;
            Chevron(mesh, arrow, tangent * width * .77f, DarkWood);
            Chevron(mesh, arrow, tangent * width * .54f, Gold);
        }
        // The handle points inward so that it stays over the mat at every edge.
        Vector2 shaft=grip*width,tip=roller-shaft*2.8f;
        Vector2 shade=new Vector2(.16f,-.24f)*width;
        Line(mesh,tip+shade,roller+shade+shaft*.78f,width*.68f,Bench.Cast);
        Line(mesh,roller-shaft*.8f+shade,roller+shaft*.72f+shade,width*1.12f,Bench.Cast);
        Line(mesh,tip,roller+shaft*.94f,width*.48f,Bench.Umber);
        Line(mesh,tip+shaft*.04f,roller-shaft*1.16f,width*.33f,ShuttleWood);
        Line(mesh,tip+shaft*.11f+tangent*width*.083f,roller-shaft*1.29f+tangent*width*.083f,width*.09f,Bench.Honey);
        Line(mesh,roller-shaft*1.26f,roller-shaft*.96f,width*.5f,Bench.BronzeWood);
        Line(mesh,roller-shaft*.94f,roller+shaft*.94f,width*1.15f,DarkWood);
        Line(mesh,roller-shaft*.82f,roller+shaft*.82f,width,palette.Edge);
        Line(mesh,roller-shaft*.8f+tangent*width*.27f,roller+shaft*.8f+tangent*width*.27f,width*.18f,palette.Highlight);
        if (trim.Held)
            Bench.Oval(mesh,roller,width*.92f,width*.92f,new Color32(255,196,68,72));
        Mark(mesh,roller,width*.72f,Gold);
        Diamond(mesh,roller,width*.21f,Bench.Flax);
    }

    Rect ClothRect()
    {
        Rect board = rectTransform.rect;
        float inset = Mathf.Min(board.width, board.height) * (OnDesk ? .039f : AlbumView && board.height < 120 ? .065f : .028f);
        return Rect.MinMaxRect(board.xMin + inset, board.yMin + inset, board.xMax - inset, board.yMax - inset);
    }

    static Vector2 At(Rect rect, Vector2 point) =>
        new(rect.xMin + rect.width * point.x, rect.yMin + rect.height * point.y);

    static void Mark(VertexHelper mesh, Vector2 position, float radius, Color32 tint)
    {
        Diamond(mesh, position, radius, DarkWood);
        Diamond(mesh, position, radius * .67f, tint);
    }

    static void Box(VertexHelper mesh, Rect rect, Color32 tint) =>
        Quad(mesh, new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMin, rect.yMax),
            new Vector2(rect.xMax, rect.yMax), new Vector2(rect.xMax, rect.yMin), tint);

    static void Diamond(VertexHelper mesh, Vector2 center, float size, Color32 tint) =>
        Quad(mesh, center + Vector2.left * size, center + Vector2.up * size,
            center + Vector2.right * size, center + Vector2.down * size, tint);

    internal static void Line(VertexHelper mesh, Vector2 start, Vector2 end, float width, Color32 tint)
    {
        Vector2 delta = end - start;
        Vector2 normal = new Vector2(-delta.y, delta.x).normalized * (width * .5f);
        Quad(mesh, start - normal, start + normal, end + normal, end - normal, tint);
    }

    static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
    {
        int index = mesh.currentVertCount;
        mesh.AddVert(a, tint, Vector2.zero);
        mesh.AddVert(b, tint, Vector2.zero);
        mesh.AddVert(c, tint, Vector2.zero);
        mesh.AddVert(d, tint, Vector2.zero);
        mesh.AddTriangle(index, index + 1, index + 2);
        mesh.AddTriangle(index, index + 2, index + 3);
    }
}

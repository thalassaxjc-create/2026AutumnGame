using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static GuiLian.Riverside.RiversideMesh;
using Random = System.Random;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        readonly struct Section
        {
            internal readonly Vector2 A, B;
            internal Section(Vector2 a, Vector2 b) { A = a; B = b; }
            internal float X(float z) => Mathf.Lerp(A.x, B.x, Mathf.InverseLerp(A.y, B.y, z));
        }

        // Slice the outlines at corners and edge crossings. Every strip has exactly one
        // floor, including under the old sloping street, so a saved position cannot
        // accidentally land inside a higher terrace.
        static void Strips(IEnumerable<List<Vector2>> outlines, Action<Vector2,Vector2,Vector2,Vector2> emit)
        {
            var edges = new List<Section>();
            var cuts = new SortedSet<float>();
            foreach (var ring in outlines)
                for (int i = 0; i < ring.Count; i++)
                {
                    var a = ring[i];
                    var b = ring[(i+1) % ring.Count];
                    cuts.Add(a.y);
                    if (Mathf.Abs(a.y-b.y) > .0001f)
                        edges.Add(a.y < b.y ? new Section(a,b) : new Section(b,a));
                }
            for (int i = 0; i < edges.Count; i++)
                for (int j = 0; j < i; j++)
                {
                    var a = edges[i];
                    var b = edges[j];
                    float low = Mathf.Max(a.A.y,b.A.y), high = Mathf.Min(a.B.y,b.B.y);
                    if (high <= low) continue;
                    float d0 = a.X(low) - b.X(low), d1 = a.X(high) - b.X(high);
                    if (d0 * d1 < 0) cuts.Add(Mathf.Lerp(low, high, d0 / (d0-d1)));
                }

            var rows = cuts.ToArray();
            var active = new List<Section>();
            for (int i = 1; i < rows.Length; i++)
            {
                float s = rows[i-1], t = rows[i], mid = (s+t)*.5f;
                if (t-s < .00002f) continue;
                active.Clear();
                foreach (var e in edges)
                    if (e.A.y < mid && e.B.y > mid) active.Add(e);
                active.Sort((a,b) => a.X(mid).CompareTo(b.X(mid)));
                for (int j = 1; j < active.Count; j++)
                {
                    var l = active[j-1];
                    var r = active[j];
                    if (r.X(mid)-l.X(mid) < .00002f) continue;
                    emit(new Vector2(l.X(s),s),new Vector2(r.X(s),s),new Vector2(r.X(t),t),new Vector2(l.X(t),t));
                }
            }
        }

        static void MakeVillageFloor(RiversideMesh mesh)
        {
            var land = Banks.Select(b => new Vector2(b.z,b.x)).ToList();
            land.AddRange(Banks.Reverse().Select(b => new Vector2(b.y,b.x)));
            var loops = new List<List<Vector2>> { land };
            foreach (var terrace in Levels)
            {
                loops.Add(terrace.Rim);
                for (int j = 0; j < terrace.Rim.Count; j++)
                {
                    Vector2 a = terrace.Rim[j], b = terrace.Rim[(j+1) % terrace.Rim.Count];
                    if (terrace.Stairs.TryGetValue(j,out var f))
                    {
                        Vector2 c = f.Foot + f.Right * (f.Width*.5f), d = f.Foot - f.Right * (f.Width*.5f);
                        loops.Add(new List<Vector2>{a,b,c,d});
                        Side(a,d,f.High,f.Low);
                        Side(c,b,f.Low,f.High);
                    }
                    else if (a != new Vector2(28,32) || b != new Vector2(23,42)) // western bridge mouth
                        Side(a,b,terrace.Level,terrace.Level);
                }
            }
            Strips(loops,(a,b,c,d) => {
                Vector2 sample = (a+b+c+d)*.25f;
                float level = VillageHeight(sample);
                Flight flight = Array.Find(Flights, f => f.Covers(sample));
                Vector3 V(Vector2 p) => Point(p,flight == null ? level : flight.Surface(p));
                if ((b-a).sqrMagnitude > .0000001f) mesh.Top(V(a),V(b),V(c),0xffffff);
                if ((c-d).sqrMagnitude > .0000001f) mesh.Top(V(a),V(c),V(d),0xffffff);
            });

            // A narrow parapet prevents walking off the back of a high wall into a
            // blind strip of riverbank. The stair mouths themselves stay full width.
            void Side(Vector2 a, Vector2 b, float ya, float yb)
            {
                Vector2 dir = (b-a).normalized;
                Vector2 inset = new Vector2(-dir.y,dir.x)*.046f;
                // The capsule can approach the end of either cheek straight on.
                // Two opposing, open faces trap it on their shared projected edge.
                // Close both ends and the top, keeping the original footprint.
                // Above step offset + capsule radius + skin. A low lid lets the
                // controller ride the ridge and drop behind a retaining wall.
                const float guard = .90f;
                var aTop = Point(a,ya+guard);
                var bTop = Point(b,yb+guard);
                var aInner = Point(a+inset,aTop.y);
                var bInner = Point(b+inset,bTop.y);
                var aBase = Point(a,-.16f);
                var bBase = Point(b,-.16f);
                var aBack = Point(a+inset,-.16f);
                var bBack = Point(b+inset,-.16f);
                mesh.Quad(aBase,aTop,bTop,bBase,0xffffff);
                mesh.Quad(bBack,bInner,aInner,aBack,0xffffff);
                mesh.Quad(aBack,aInner,aTop,aBase,0xffffff);
                mesh.Quad(bBase,bTop,bInner,bBack,0xffffff);
                mesh.Quad(aTop,aInner,bInner,bTop,0xffffff);
            }
        }

        static readonly int[] Flags = {0xe0c296,0xd4b28b,0xf2d6ae,0xe7c59c,0xd3b58e,0xe7cb9c,0xdcbc92,0xf1d8b0};
        static readonly int[] Ashlar = {0xb8aa89,0x9d9472,0xc0af8c,0xb9ad96,0x989b75,0x888e67,0xae9c7e};

        // Intersect each fieldstone with the perpendicular bisectors between it and
        // the surrounding stones. This bonds different sizes without a visible grid.
        static void Flagstones(RiversideMesh mesh, Terrace tier, int seed, bool localYard = false)
        {
            float y = tier.Level;
            Strips(new[]{tier.Rim},(a,b,c,d) => {
                if (tier.Contains((a+b+c+d)*.25f))
                    mesh.Top(Point(a,y),Point(b,y),Point(c,y),Point(d,y),0xb49b75);
            });
            float minX=tier.Rim.Min(p=>p.x), maxX=tier.Rim.Max(p=>p.x);
            float minZ=tier.Rim.Min(p=>p.y), maxZ=tier.Rim.Max(p=>p.y);
            int cols=Mathf.CeilToInt((maxX-minX)/1.21f)+6, rows=Mathf.CeilToInt((maxZ-minZ)/.91f)+6;
            var sites=new Vector2[cols,rows];
            var random = new Random(seed);
            float Range(float a,float b) => Mathf.Lerp(a,b,(float)random.NextDouble());
            for(int i=0;i<cols;i++)
                for(int j=0;j<rows;j++)
                    sites[i,j]=new Vector2(minX+(i-2.5f+(j%2)*.44f+Range(-.34f,.34f))*1.21f,
                        minZ+(j-2.5f+Range(-.32f,.32f))*.91f);
            var cell=new List<Vector2>(12);
            var cut=new List<Vector2>(12);
            for(int i=2;i<cols-2;i++)
                for(int j=2;j<rows-2;j++)
                {
                    Vector2 p=sites[i,j];
                    if(!tier.Contains(p) || (!localYard && VillageHeight(p)>y+.15f)) continue;
                    cell.Clear();
                    cell.Add(p+new Vector2(-2,-2)); cell.Add(p+new Vector2(2,-2));
                    cell.Add(p+new Vector2(2,2)); cell.Add(p+new Vector2(-2,2));
                    for(int u=i-2;u<=i+2;u++)
                        for(int v=j-2;v<=j+2;v++)
                        {
                            if(i==u && j==v) continue;
                            var normal=sites[u,v]-p;
                            var mid=p+normal*.5f;
                            cut.Clear();
                            var a=cell[cell.Count-1];
                            float da=Vector2.Dot(a-mid,normal);
                            foreach(var b in cell)
                            {
                                float db=Vector2.Dot(b-mid,normal);
                                if((da>0)!=(db>0)) cut.Add(Vector2.Lerp(a,b,da/(da-db)));
                                if(db<=0) cut.Add(b);
                                da=db; a=b;
                            }
                            (cell,cut)=(cut,cell);
                        }
                    for(int k=0;k<cell.Count;k++)
                    {
                        var vertex=cell[k];
                        if(tier.Contains(vertex)) continue;
                        float lo=0,hi=1;
                        for(int b=0;b<8;b++)
                        {
                            float m=(lo+hi)*.5f;
                            if(tier.Contains(Vector2.Lerp(p,vertex,m))) lo=m;
                            else hi=m;
                        }
                        cell[k]=Vector2.Lerp(p,vertex,lo);
                    }
                    int col=Tone(Flags[random.Next(Flags.Length)],.93f+.125f*Mathf.PerlinNoise(p.x*.28f+52,p.y*.28f+31));
                    float lid=y+Range(.022f,.039f);
                    float shrink=Range(.042f,.084f);
                    Vector3 Rim(Vector2 q) => Point(Vector2.Lerp(q,p,shrink),lid);
                    Vector3 Toe(Vector2 q) => Point(Vector2.Lerp(q,p,.016f),y+.004f);
                    for(int k=0;k<cell.Count;k++)
                    {
                        Vector2 a=cell[k],b=cell[(k+1)%cell.Count];
                        if((a-b).sqrMagnitude<.00001f) continue;
                        var ar=Rim(a); var br=Rim(b);
                        mesh.Top(Point(p,lid),ar,br,col);
                        mesh.Top(ar,br,Toe(b),Toe(a),Tone(col,b.y>a.y ? .90f : 1.023f));
                    }
                }
        }

        // A chipped, eight-sided block with a sunlit top bevel. Coordinates run
        // along the wall and back towards the hillside, or along a stair tread.
        static void CutBlock(RiversideMesh mesh, Vector3 front, Vector3 along, Vector3 back,
            float width, float depth, float height, int color, float bevel, float chip)
        {
            float dx=Mathf.Min(width*.21f,chip), dz=Mathf.Min(depth*.29f,chip);
            Vector3 V(float u,float v)=>front+along*u+back*v;
            Vector3[] ring={V(dx,0),V(width-dx*.7f,0),V(width,dz*.95f),V(width,depth-dz),
                V(width-dx,depth),V(dx*.85f,depth),V(0,depth-dz*.78f),V(0,dz)};
            Vector3 mid=V(width*.5f,depth*.5f);
            Vector3 Cap(Vector3 p)=>p+(mid-p).normalized*bevel;
            for(int i=0;i<8;i++)
            {
                var a=ring[i]; var b=ring[(i+1)%8];
                Vector3 hiA=Cap(a),hiB=Cap(b),lower=Vector3.down*height;
                var shoulder=Vector3.down*bevel;
                mesh.Top(mid,hiA,hiB,color);
                mesh.Top(hiA,hiB,b+shoulder,a+shoulder,Tone(color,i<=1?1.08f:.94f));
                mesh.Quad(a+lower,a+shoulder,b+shoulder,b+lower,Tone(color,i%2==0?.878f:.79f));
            }
        }

        static void Masonry(RiversideMesh mesh, Terrace tier, int seed)
        {
            var random = new Random(seed);
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
            for (int i = 0; i < tier.Rim.Count; i++)
            {
                if (tier.Stairs.ContainsKey(i)) continue;
                Vector2 a = tier.Rim[i], b = tier.Rim[(i+1)%tier.Rim.Count];
                Vector2 dir = (b-a).normalized;
                Vector2 outwards = new(dir.y,-dir.x);
                Vector3 along=Point(dir,0), inward=-Point(outwards,0);
                float length = (b-a).magnitude;
                Vector3 V(float s,float h,float off) => Point(a+dir*s+outwards*off,h);
                float top = tier.Level;
                mesh.Quad(V(0,-.09f,0),V(0,top,0),V(length,top,0),V(length,-.09f,0),0x73644c);
                // Offset the headers in each row. Only exposed courses need geometry.
                for(int row=-1; row<Mathf.CeilToInt(top/.64f);row++)
                {
                    float x=0;
                    while(x<length-.01f)
                    {
                        float width=row<0 ? Range(.76f,1.36f) :
                            x==0 && row%2==1 ? Range(.43f,.72f) : Range(.96f,1.63f);
                        if(length-x-width<.41f) width=length-x;
                        float left=x+.008f, mid=x+width*.5f;
                        x+=width;
                        if(width<=.04f)continue;
                        float below=VillageHeight(a+dir*mid+outwards*.38f);
                        if(below>top+.01f)continue;
                        if(row<0)
                        {
                            float lip=top+Range(.085f,.126f);
                            CutBlock(mesh,V(left,lip,Range(.31f,.40f)),along,inward,width-.016f,
                                Range(.72f,.84f),.285f,Tone(0xd6c39c,Range(.92f,1.045f)),.045f,Range(.066f,.134f));
                            continue;
                        }
                        float upper=top-.14f-row*.64f;
                        if(upper<=below-.07f) continue;
                        float front=Range(.226f,.33f)+row*.034f;
                        int col=Tone(Ashlar[random.Next(Ashlar.Length)],1.09f-row*.046f);
                        CutBlock(mesh,V(left,upper,front),along,inward,width-.016f,.46f+row*.04f,.666f,
                            col,Range(.032f,.061f),Range(.06f,.164f));
                        if (upper-below<.63f && random.Next(4)==0)
                        {
                            for(int j=0;j<3;j++)
                                mesh.Rock(V(mid+j*.21f-.21f,below+.057f,front+Range(0,.16f)),
                                    P(Range(.16f,.34f),Range(.19f,.39f),.263f),j==0?0x768747:0x97a549,j+i,6);
                        }
                    }
                }
            }
        }

        static void StoneFlight(RiversideMesh m, Flight f)
        {
            float half=f.Width*.5f, rise=(f.High-f.Low)/f.Count;
            int lanes=Mathf.Max(2,Mathf.RoundToInt(f.Width/1.32f));
            var random=new Random(1703+f.Count+(int)(f.Width*37));
            float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
            for(int j=0; j<f.Count; j++)
            {
                float y=(j+1)*rise+.031f, front=j*f.Tread;
                // Retain the original random sequence for the cheek caps.
                for(int k=0;k<4*lanes;k++) random.NextDouble();
                for(int side=-1;side<=1;side+=2)
                {
                    float x=side*(half+.18f), h=y+.305f;
                    // Keep the outside ends inset, but meet between steps so the wall has no vertical slits.
                    float z0 = j == 0 ? .004f : front;
                    float z1 = j == f.Count-1 ? f.Run-.004f : (j+1)*f.Tread;
                    m.Box(P(x,h*.5f-.113f,(z0+z1)*.5f),P(.365f,h+.018f,z1-z0),j%2==0?0x9b977a:0xb0a287);
                    CutBlock(m,P(x-.242f,h,front-.013f),Vector3.right,Vector3.forward,.484f,f.Tread+.01f,
                        rise+.058f,Tone(0xcdbe98,Range(.93f,1.054f)),.044f,.067f);
                    if(j%3==1)
                        m.Rock(P(x+side*.12f,h-.021f,front+.045f),P(.106f,.122f,.124f),0x889545,j,5);
                }
            }

            // One continuous tread, hard bevel and riser per level. The only
            // vertical joints come from SD. Unwrap from the foot up the flight.
            m.BeginPaving();
            const float tileWidth=5.28f, inset=.023f, lift=.037f;
            float u0=Mathf.Repeat(f.Head.x*.173f+f.Head.y*.059f,1);
            float u1=u0+f.Width/tileWidth;
            int firstRow=(int)(f.Width*37)%8;
            for(int j=0;j<f.Count;j++)
            {
                float front=j*f.Tread-inset, y=(j+1)*rise+lift;
                float back=j+1==f.Count ? f.Run+.008f : (j+1)*f.Tread-inset;
                int row=firstRow+j;
                void Strip(float y0,float z0,float v0,float y1,float z1,float v1)
                {
                    m.MappedQuad(P(-half,y0,z0),P(-half,y1,z1),P(half,y1,z1),P(half,y0,z0),
                        new Vector2(u0,(row+v0)/8),new Vector2(u1,(row+v1)/8));
                }
                // Eight rows per tile, tread_ratio .767. The two break lines
                // bracket its painted edge at .233, with the moss at v=0.
                Strip(j==0 ? -.01f : j*rise+lift,front,0, y-.009f,front,.221f);
                Strip(y-.009f,front,.221f, y,front+.018f,.245f);
                Strip(y,front+.018f,.245f, y,back,1);
            }
        }
    }
}

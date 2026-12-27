using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static GuiLian.Riverside.RiversideMesh;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        static readonly Vector2 SouthBend=new(-22.80f,-30.46f);
        readonly List<Vector2[]> paved = new();
        readonly List<Rect> pavedReach = new();

        internal const string RoadMaterialPath = ArtPath + "/MossyRoad/MossyRoad.mat";
        Material roadMaterial;
        Texture2D roadMask;

        void WithRoadMask(Action build)
        {
            roadMaterial = AssetDatabase.LoadAssetAtPath<Material>(RoadMaterialPath);
            if (!roadMaterial) throw new InvalidOperationException("缺少道路材质 " + RoadMaterialPath);
            // Use the blue height channel once, at bake time only. Keep the
            // imported mask non-readable and avoid a texture copy in the player.
            string mask = AssetDatabase.GetAssetPath(roadMaterial.GetTexture("_MetallicGlossMap"));
            roadMask = new Texture2D(2,2,TextureFormat.RGBA32,false,true);
            try
            {
                if (!roadMask.LoadImage(System.IO.File.ReadAllBytes(mask)))
                    throw new InvalidOperationException("无法读取道路高度 " + mask);
                roadMask.wrapMode = TextureWrapMode.Repeat;
                build();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(roadMask);
                roadMask = null;
            }
        }

        void Paths(Transform parent)
        {
            paved.Clear();
            pavedReach.Clear();
            laneGraph.Clear();
            // Remove the former west spur when updating an existing village.
            var spur = parent.Find("药草巷");
            if (spur && spur.Find("Model")?.GetComponent<MeshFilter>()?.sharedMesh?.name == "药草巷")
                UnityEngine.Object.DestroyImmediate(spur.gameObject);

            var profiles = RiversideRoadProfiles.Load();
            WithRoadMask(() => DefineRoads((name, width, nodes) => {
                var shape = profiles?.Find(name) ?? new RiversideRoad(name, width, nodes);
                laneGraph.Add(shape.nodes);
                // The original pivot is stable even when moving the first point.
                // Block resets the parent pivot, but preserves the child model's local offset.
                var model = parent.Find(name + "/Model");
                var shift = model ? model.localPosition : Vector3.zero;
                Path(parent, shape, At(nodes[0]), shift:new Vector2(shift.x, shift.z));
            }, laneGraph.Add));
        }

        // One source of truth for both the existing village bake and the Scene tool.
        static void DefineRoads(Action<string,float,Vector2[]> add, Action<Vector2[]> link = null)
        {
            void Road(string name, float width, params Vector2[] nodes) => add(name,width,nodes);
            Flight south = Steps("南街石阶"), southYard = Steps("南院短阶"), middle = Steps("中街下阶");
            Flight marketStair = Steps("望市长阶"), bridge = Steps("木桥迎客阶");
            Flight lowerLi = Steps("李家下岭阶"), upperLi = Steps("李家上岭阶");
            Flight tea = Steps("茶棚长阶"), grove = Steps("茶岭下阶");
            // Both side streets meet the same centreline below the landing.
            var lower = marketStair.Foot - marketStair.Forward * 2.22f;
            var upper = marketStair.Head + marketStair.Forward * 2.40f;
            var junction = lower - marketStair.Forward * 3.45f;
            Road("望市阶坪",marketStair.Width,lower,marketStair.Foot,marketStair.Head,upper);
            Road("石板主街",4.0f,new(-11.65f,-38.34f),new(-9.48f,-36.87f),new(-5.97f,-31.6f),south.Foot,south.Head,new(0,-23),new(4,-16),new(8,-8),
                middle.Foot,middle.Head,junction,lower);
            // A single centred approach meets the shopfront. The bridge turns off
            // the wide landing itself, without a second diagonal across the square.
            const float approachWidth = 5.2f;
            var marketCorner = new Vector2(upper.x,33.54f);
            Road("北街市集",4.45f,new(-13.2f,34.8f),new(-7,34.17f),new(.6f,34.35f),
                new(6.55f,marketCorner.y),marketCorner,marketCorner + marketStair.Right * (approachWidth * .5f));
            Road("药铺街",approachWidth,upper,marketCorner);
            var bridgeTurn = upper + marketStair.Right * (approachWidth * .5f) - marketStair.Forward * .6f;
            Road("市桥街",3.85f,bridgeTurn,bridge.Head,bridge.Foot,BridgeA);
            link?.Invoke(new[]{upper,bridgeTurn});
            Road("南门石埠",1.93f,new(-10.40f,-37.49f),new(-14.74f,-38.88f),new(-18.9f,-40.49f),
                new(-22.15f,-40.85f),new(-25.83f,-40.79f));
            var front=Steps("正院门阶");
            var yardJunction=new Vector2(FrontX,-23.80f);
            Road("南街",3.36f,SouthBend,new(FrontX,-30.46f),new(-10,-30.61f),new(-5.97f,-31.6f));
            Road("南院小巷",3.40f,new(FrontX,-30.46f),southYard.Foot,southYard.Head,yardJunction,front.Foot);
            Road("院门巷",3.34f,new(4,-16),new(-2.5f,-16.16f),new(-4.78f,-17.35f),
                new(-8.05f,-21.67f),new(-11.42f,-23.48f),yardJunction);
            WorkshopPaths(add);
            Road("檐下巷",2.74f,yardJunction,new(-20.4f,-23.43f),new(-25.2f,-21.90f),
                new(-29.40f,-19.6f),new(-30.54f,BackZ));
            Road("李家山径",2.7f,junction,new(5.5f,junction.y),new(-1.5f,13.65f),
                upperLi.Head,upperLi.Foot,new(-12.95f,15.62f),lowerLi.Head,lowerLi.Foot,
                new(-23.4f,25.4f),new(-27.8f,27.9f));
            Road("茶棚横街",2.65f,new(.65f,34.32f),new(.29f,31.15f),new(-1.54f,29.55f),
                tea.Head,tea.Foot,grove.Head,grove.Foot,
                new(-20.65f,27.14f),new(-23.4f,25.4f));
            Road("府前巷",2.7f,junction,new(17.3f,junction.y),new(20.28f,15.08f),new(25.4f,13.59f));
            Road("桥东驿道",3.2f,BridgeB,new(40,41.6f),new(44.2f,43.9f),new(47.0f,44.8f));
            GardenPaths(add);
        }

        // Only the texture follows the rounded spine. Keep the original corridor,
        // intersections and stair openings. The two UV axes are metres along and left.
        static Func<Vector2,Vector2> LaneCoordinates(Vector2[] nodes)
        {
            var span = nodes[^1] - nodes[0];
            bool vertical = Mathf.Abs(span.y) > Mathf.Abs(span.x);
            bool reverse = (vertical ? span.y : span.x) < 0;
            Vector2 Node(int i) => reverse ? nodes[nodes.Length-1-i] : nodes[i];
            Vector2 anchor = Node(0);
            if (vertical) anchor = new Vector2(anchor.y, -anchor.x);

            // Quadratic arcs join at edge midpoints with the same tangent.
            var line = new List<(Vector2 pos, Vector2 tangent, float metres)>();
            void Append(Vector2 p, Vector2 tangent)
            {
                float d = line.Count==0 ? 0 : Vector2.Distance(line[^1].pos,p);
                if (line.Count>0 && d<.0001f) return;
                line.Add((p,tangent.normalized,line.Count==0 ? 0 : line[^1].metres+d));
            }
            Append(Node(0),Node(1)-Node(0));
            for (int i=1; i<nodes.Length-1; i++)
            {
                var b = Node(i);
                var a = (Node(i-1)+b)*.5f;
                var c = (Node(i+1)+b)*.5f;
                Append(a,b-a);
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Angle(b-a,c-b)/2f));
                for (int j=1; j<=steps; j++)
                {
                    float t = j/(float)steps;
                    var left = Vector2.Lerp(a,b,t);
                    var right = Vector2.Lerp(b,c,t);
                    Append(Vector2.Lerp(left,right,t),right-left);
                }
            }
            Append(Node(nodes.Length-1),Node(nodes.Length-1)-Node(nodes.Length-2));

            return p => {
                // Interpolate between perpendicular cross-sections. Clamping to the
                // nearest polyline vertex would pinch the bricks outside each bend.
                float best = float.PositiveInfinity;
                Vector2 uv = default;
                for (int j=1; j<line.Count; j++)
                {
                    var a = line[j-1];
                    var b = line[j];
                    float from = Vector2.Dot(p-a.pos,a.tangent);
                    float to = Vector2.Dot(p-b.pos,b.tangent);
                    if ((from<0 && j>1) || (to>0 && j<line.Count-1)) continue;
                    if (from-to<.00001f) continue;
                    float t = from/(from-to);
                    Vector2 offset = p-Vector2.Lerp(a.pos,b.pos,t);
                    if (offset.sqrMagnitude>=best) continue;
                    best = offset.sqrMagnitude;
                    var dir = Vector2.Lerp(a.tangent,b.tangent,t).normalized;
                    uv = new Vector2(Mathf.LerpUnclamped(a.metres,b.metres,t),
                        dir.x*offset.y-dir.y*offset.x);
                }
                return anchor+uv;
            };
        }

        // Distance to the nearest earlier street. Only the outside metre of a
        // junction needs a return. Never alter the path spine or stair openings.
        const float cornerReach=1.25f;
        float StreetClearance(Vector2 p)
        {
            float best=cornerReach*cornerReach;
            for(int i=0; i<paved.Count; i++)
            {
                if(!pavedReach[i].Contains(p)) continue;
                var cell=paved[i];
                bool inside=true;
                Vector2 a=cell[^1];
                foreach(var b in cell)
                {
                    Vector2 ab=b-a;
                    float t=Mathf.Clamp01(Vector2.Dot(p-a,ab)/Mathf.Max(.000001f,ab.sqrMagnitude));
                    best=Mathf.Min(best,(p-(a+t*ab)).sqrMagnitude);
                    if(SideOf(a,b,p)<0) inside=false;
                    a=b;
                }
                if(inside) return 0;
            }
            return Mathf.Sqrt(best);
        }

        internal static bool StairSpan(Vector2 a, Vector2 b) => Array.Exists(Flights, f =>
            (a==f.Head && b==f.Foot) || (a==f.Foot && b==f.Head));

        internal static Vector2 RoadAcross(Vector2[] nodes, int i)
        {
            Vector2 Direction(int j)=>(nodes[j+1]-nodes[j]).normalized;
            Vector2 dir=Direction(Mathf.Min(i,nodes.Length-2));
            foreach (var f in Flights)
                if(nodes[i]==f.Head || nodes[i]==f.Foot)
                    return Vector2.Dot(dir,f.Forward)>0 ? f.Right : -f.Right;
            if(i>0 && i<nodes.Length-1)
            {
                var tangent=(Direction(i-1)+dir).normalized;
                dir=tangent/Mathf.Max(.78f,Vector2.Dot(tangent,dir));
            }
            return new Vector2(dir.y,-dir.x);
        }

        // Corridor polygons double as a cutting jig. Later lanes butt into the edges
        // of earlier ones, instead of overlaying a second set of stones at a fork.
        // With neither a parent nor a buffer, only collect the cut polygons.
        void Path(Transform parent, RiversideRoad shape, Vector3 origin, Mesh buffer = null,
            Vector2 shift = default)
        {
            var name=shape.name;
            var nodes=shape.nodes;
            bool outlineOnly=!parent && !buffer;
            var strip=new List<Vector2[]>();
            // All earlier cut polygons live in village XZ. Bring them into this
            // road's authoring coordinates without moving its prefab or stair anchors.
            var cuts = outlineOnly || shift == Vector2.zero ? paved
                : paved.ConvertAll(cell => Array.ConvertAll(cell, p => p - shift));
            // Terrace stone caps sit at +.0425 m. Keep about 8 cm of exposed
            // paving above them and leave the toe below the ground plane.
            const float inset=.12f,roadTop=.122f;
            var coordinates = outlineOnly ? null : LaneCoordinates(nodes);
            var uvScale=roadMaterial.GetTextureScale("_BaseMap");
            var uvOffset=roadMaterial.GetTextureOffset("_BaseMap");
            Vector2 Direction(int i)=>(nodes[i+1]-nodes[i]).normalized;
            bool Stair(int i) => StairSpan(nodes[i],nodes[i+1]);

            var stoneUV=new Dictionary<Vector3,Vector2>();
            void Draw(RiversideMesh m)
            {
                for(int i=0;i<nodes.Length-1;i++)
                {
                    Vector2 a=nodes[i], b=nodes[i+1];
                    if(Stair(i)) continue;
                    float level=Height(a.x,a.y);
                    float length=Vector2.Distance(a,b);
                    for(int j=1;j<=Mathf.CeilToInt(length*4);j++)
                    {
                        Vector2 p=Vector2.Lerp(a,b,Mathf.Min(1,j*.25f/length));
                        if(Mathf.Abs(Height(p.x,p.y)-level)>.10f)
                            throw new InvalidOperationException($"{name} 未接上石阶 {p}");
                    }

                    Vector2 start=RoadAcross(nodes,i), end=RoadAcross(nodes,i+1);
                    float w0=shape.widths[i], w1=shape.widths[i+1];
                    // Interpolate the actual edges so varying widths meet at the same miter.
                    Vector2 V(float t,float u)=>Vector2.Lerp(a,b,t)+(w0==w1
                        ? Vector2.Lerp(start,end,t)*(u-.5f)*(w0-2*inset)
                        : Vector2.Lerp(start*(w0-2*inset),end*(w1-2*inset),t)*(u-.5f));
                    var footprint=new[]{V(0,0),V(0,1),V(1,1),V(1,0)};
                    float Radius(Vector2 p, float width)
                    {
                        if(StreetClearance(p+shift)<.1f || Array.Exists(Flights,f=>p==f.Foot || p==f.Head)) return 0;
                        return Mathf.Min(.60f,Mathf.Min(width*.18f,length*.24f));
                    }
                    float r0=i==0 ? Radius(a,w0) : 0;
                    float r1=i==nodes.Length-2 ? Radius(b,w1) : 0;
                    float t0=r0/length,t1=1-r1/length;
                    var bed=new[]{V(t0,0),V(t0,1),V(t1,1),V(t1,0)};
                    strip.Add(bed);
                    Vector3 Top(Vector2 v) => Point(v,level+roadTop)-origin;
                    var cutters = outlineOnly ? null : cuts.FindAll(other => Overlaps(other,footprint));
                    void Tile(List<Vector2> polygon)
                    {
                        var pieces=new List<List<Vector2>>{polygon};
                        foreach (var other in cutters) TrimJoint(pieces,other);
                        foreach (var piece in pieces)
                            for (int j=2; j<piece.Count; j++)
                            {
                                // Clipping through a shared corner can leave duplicate vertices.
                                var p = Top(piece[0]);
                                var q = Top(piece[j-1]);
                                var r = Top(piece[j]);
                                if (Mathf.Abs(Vector3.Cross(q-p,r-p).y)>.00001f)
                                    m.Top(p,q,r,0xffffff);
                            }
                    }

                    // Long triangles would interpolate straight through a bend.
                    // Split where the rows change direction or length.
                    void Surface(float from, float to)
                    {
                        float mid = (from+to)*.5f;
                        Vector2 l0 = coordinates(V(from,0)), l1 = coordinates(V(to,0));
                        Vector2 r0 = coordinates(V(from,1)), r1 = coordinates(V(to,1));
                        if ((to-from)*length>.52f &&
                            ((l1-l0-r1+r0).sqrMagnitude>.0225f ||
                             Vector2.Distance(coordinates(V(mid,0)),(l0+l1)*.5f)>.022f ||
                             Vector2.Distance(coordinates(V(mid,1)),(r0+r1)*.5f)>.022f))
                        {
                            Surface(from,mid);
                            Surface(mid,to);
                            return;
                        }
                        for (int col=0; col<2; col++)
                        {
                            float u = col*.5f;
                            Tile(new List<Vector2>{V(from,u),V(from,u+.5f),V(to,u+.5f),V(to,u)});
                        }
                    }
                    if(!outlineOnly) Surface(t0,t1);

                    // The central strip stops short of the silhouette. The last
                    // handspan is a chipped stone rim, cut back at actual UV joints.
                    void Verge(Vector2 from, Vector2 to, Vector2 outA, Vector2 outB, bool cap=false)
                    {
                        if(outlineOnly) return;
                        float length = Vector2.Distance(from,to);
                        int count = Mathf.Max(1,Mathf.CeilToInt(length/.071f));
                        var profile = new float[count+1];
                        for(int j=0;j<=count;j++)
                        {
                            float t=j/(float)count;
                            Vector2 edge=Vector2.Lerp(from,to,t);
                            Vector2 outward=Vector2.Lerp(outA,outB,t);
                            // Flare only the approach to a junction. Sample the displaced
                            // rim so its breaks still register with the texture's joints.
                            float tTurn=cap ? 0 : 1-StreetClearance(edge+shift)/cornerReach;
                            float flare=.90f*tTurn*tTurn*tTurn;
                            Vector2 p=edge+outward*(inset+flare);
                            Vector2 uv=Vector2.Scale(coordinates(p),uvScale)+uvOffset;
                            float height=roadMask.GetPixelBilinear(uv.x,uv.y).b;
                            float stone=Mathf.InverseLerp(.34f,.71f,height);
                            float drift=Mathf.PerlinNoise(82.7f+p.x*.55f,93.8f+p.y*.55f);
                            float wear=Mathf.PerlinNoise(36.7f+p.x*2.9f,58.3f+p.y*2.9f);
                            float extent=.143f+.22f*(stone-.56f)+.32f*(drift-.5f)+.083f*(wear-.5f);
                            if(shape.roughness!=1f) extent=inset+(extent-inset)*shape.roughness;
                            profile[j]=Mathf.Clamp(extent,.014f,.295f)*(cap ? .45f : 1)+flare;
                        }

                        // Keep local breaks while reducing the number of flat spans.
                        void Section(int j, out Vector3 top, out Vector3 lip, out Vector3 toe)
                        {
                            float t=j/(float)count;
                            Vector2 p=Vector2.Lerp(from,to,t);
                            Vector2 outward=Vector2.Lerp(outA,outB,t);
                            float reach=profile[j];
                            top=Top(p);
                            lip=Point(p+outward*reach,level+roadTop-Mathf.Min(.017f,.17f*reach))-origin;
                            toe=Point(p+outward*(reach+.149f),level-.012f)-origin;
                        }
                        Section(0,out var top,out var lip,out var toe);
                        for(int j=0;j<count;)
                        {
                            int next=j+1;
                            while(next<count && next-j<10)
                            {
                                bool straight=true;
                                for(int k=j+1;k<=next;k++)
                                {
                                    float r=Mathf.Lerp(profile[j],profile[next+1],(k-j)/(float)(next+1-j));
                                    if(Mathf.Abs(profile[k]-r)>.033f){straight=false;break;}
                                }
                                if(!straight)break;
                                next++;
                            }
                            Section(next,out var nextTop,out var nextLip,out var nextToe);
                            m.Top(top,nextTop,nextLip,lip,0xffffff);
                            m.Top(lip,nextLip,nextToe,toe,0xf0e7d9);
                            top=nextTop; lip=nextLip; toe=nextToe;
                            j=next;
                        }
                    }
                    Vector2 side0=Vector2.Lerp(start,end,t0),side1=Vector2.Lerp(start,end,t1);
                    Verge(bed[0],bed[3],-side0,-side1);
                    Verge(bed[1],bed[2],side0,side1);

                    // Two short facets per exposed corner. Keep the same polygon
                    // for clipping later roads so no flat paving overlaps here.
                    void Cap(bool first,float radius)
                    {
                        Vector2 outward=first ? -Direction(i) : Direction(i);
                        Vector2 e=first ? footprint[0] : footprint[2];
                        Vector2 f=first ? footprint[1] : footprint[3];
                        if(radius==0)
                        {
                            Verge(e,f,outward,outward,true);
                            return;
                        }
                        Vector2 x=first ? bed[0] : bed[2];
                        Vector2 y=first ? bed[1] : bed[3];
                        Vector2 left=Vector2.MoveTowards(e,f,radius);
                        Vector2 right=Vector2.MoveTowards(f,e,radius);
                        var cap=new[]{x,(x+2*e+left)*.25f,left,right,(right+2*f+y)*.25f,y};
                        strip.Add(cap);
                        if(outlineOnly) return;
                        Tile(new List<Vector2>(cap));
                        Vector2 side=first ? -side0 : side1;
                        var normals=new[]{side,(side+outward).normalized,outward,outward,(outward-side).normalized,-side};
                        for(int j=0;j<cap.Length-1;j++)
                            Verge(cap[j],cap[j+1],normals[j],normals[j+1],true);
                    }
                    if(i==0 || Stair(i-1)) Cap(true,r0);
                    if(i==nodes.Length-2 || Stair(i+1)) Cap(false,r1);
                }
                if(!outlineOnly) ShoulderStones(m,name,origin,stoneUV);
            }

            Transform model=null;
            Mesh mesh=buffer;
            if(parent)
            {
                model=Block(parent,name,name,origin,Draw).Find("Model");
                mesh=model.GetComponent<MeshFilter>().sharedMesh;
            }
            else
            {
                var brush=new RiversideMesh();
                Draw(brush);
                if(buffer) brush.Bake(name,buffer);
            }
            // Skip distant cutting polygons in the per-sample verge loop.
            foreach (var cell in strip)
            {
                if (shift != Vector2.zero)
                    for (int j=0; j<cell.Length; j++) cell[j]+=shift;
                Vector2 min=cell[0], max=min;
                foreach (var v in cell) { min=Vector2.Min(min,v); max=Vector2.Max(max,v); }
                pavedReach.Add(Rect.MinMaxRect(min.x-cornerReach,min.y-cornerReach,max.x+cornerReach,max.y+cornerReach));
            }
            paved.AddRange(strip);
            if(outlineOnly) return;

            // Use the same mapping on the road surface, chipped rim and height samples.
            mesh.uv = Array.ConvertAll(mesh.vertices, p => stoneUV.TryGetValue(p,out var uv)
                ? uv : coordinates(new Vector2(p.x+origin.x, p.z+origin.z)));
            // Keep the bevel in relief without a continuous black line at low sun.
            mesh.normals = Array.ConvertAll(mesh.normals, n => Vector3.Lerp(n,Vector3.up,.53f).normalized);
            mesh.RecalculateTangents();
            if(!model) return;
            EditorUtility.SetDirty(mesh);
            var renderer = model.GetComponent<MeshRenderer>();
            if (renderer.sharedMaterial == roadMaterial) return;
            renderer.sharedMaterial = roadMaterial;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        // Small groups in the clear gaps between paving, trees and shop fronts.
        // Village-local positions. All pieces share the street mesh and material.
        void ShoulderStones(RiversideMesh m,string street,Vector3 origin,Dictionary<Vector3,Vector2> stoneUV)
        {
            // Find a single unbroken face for each loose stone. Score nearby
            // patches by their lowest height so a joint cannot cut across the face.
            Vector2 Face(Vector2 centre,float length,float width)
            {
                var scale=roadMaterial.GetTextureScale("_BaseMap");
                var offset=roadMaterial.GetTextureOffset("_BaseMap");
                Vector2 best=centre;
                float score=-1;
                for(int y=-4;y<=4;y++)
                    for(int x=-4;x<=4;x++)
                    {
                        var candidate=centre+.75f*new Vector2(x,y);
                        float low=1;
                        for(int i=-6;i<=6 && low>score;i++)
                            for(int j=-4;j<=4 && low>score;j++)
                            {
                                var p=candidate+new Vector2(i*length/12,j*width/8);
                                var uv=Vector2.Scale(p,scale)+offset;
                                low=Mathf.Min(low,roadMask.GetPixelBilinear(uv.x,uv.y).b);
                            }
                        if(low>score) {score=low; best=candidate;}
                    }
                return best;
            }

            void Stone(float x,float z,float length,float width,float angle)
            {
                float radians=angle*Mathf.Deg2Rad;
                var centre=new Vector2(x,z);
                var along=new Vector2(Mathf.Cos(radians),Mathf.Sin(radians));
                var across=new Vector2(-along.y,along.x);
                Vector2 Corner(float u,float v)=>along*(u*length)+across*(v*width);
                var corners=new[]{
                    Corner(-.48f,-.33f),Corner(-.32f,-.5f),Corner(.38f,-.46f),Corner(.5f,-.27f),
                    Corner(.46f,.34f),Corner(.23f,.5f),Corner(-.42f,.43f),Corner(-.5f,.19f)
                };
                float level=Height(x,z);
                var face=Face(centre,length,width);
                Vector3 Vertex(Vector2 v,float up)
                {
                    Vector3 p=Point(centre+v,level+up)-origin;
                    stoneUV[p]=face+new Vector2(Vector2.Dot(v,along),Vector2.Dot(v,across));
                    return p;
                }
                Vector3 TilePoint(Vector2 v)=>Vertex(v,.084f);
                Vector3 Rim(Vector2 v)=>Vertex(v+v.normalized*.059f,.032f);
                for(int j=0;j<corners.Length;j++)
                {
                    var a=corners[j];
                    var b=corners[(j+1)%corners.Length];
                    if(j>0 && j<corners.Length-1)
                        m.Top(TilePoint(corners[0]),TilePoint(a),TilePoint(b),0xffffff);
                    m.Top(TilePoint(a),TilePoint(b),Rim(b),Rim(a),0xf8f2e9);
                }
            }
            switch(street)
            {
                case "石板主街":
                    Stone(9.48f,10.97f,.82f,.54f,74);
                    Stone(8.92f,11.66f,.66f,.49f,23);
                    Stone(14.37f,9.76f,.92f,.61f,101);
                    break;
                case "李家山径":
                    Stone(6.30f,15.40f,.95f,.55f,-9);
                    break;
                case "府前巷":
                    Stone(14.53f,15.60f,.86f,.64f,19);
                    Stone(15.46f,15.34f,.54f,.41f,-7);
                    Stone(16.35f,11.64f,.87f,.59f,10);
                    break;
                case "院门巷":
                    Stone(-4.95f,-21.16f,.87f,.54f,53);
                    Stone(-4.29f,-20.62f,.53f,.40f,28);
                    break;
                case "回竹巷":
                    Stone(-26.78f,-26.63f,.72f,.54f,-38);
                    Stone(-26.03f,-26.95f,.55f,.42f,-12);
                    break;
            }
        }

        static float SideOf(Vector2 a,Vector2 b,Vector2 v)=>(b.x-a.x)*(v.y-a.y)-(b.y-a.y)*(v.x-a.x);

        static bool Overlaps(Vector2[] a, Vector2[] b)
        {
            for(int i=0;i<a.Length;i++)
                if(Array.TrueForAll(b,p=>SideOf(a[i],a[(i+1)%a.Length],p)<=.0001f)) return false;
            return true;
        }

        static void TrimJoint(List<List<Vector2>> stones, Vector2[] cutter)
        {
            for(int index=stones.Count-1;index>=0;index--)
            {
                var cell=stones[index];
                if(!Overlaps(cutter,cell.ToArray())) continue;
                stones.RemoveAt(index);
                for(int i=0;i<cutter.Length && cell.Count>=3;i++)
                {
                    var inside=new List<Vector2>();
                    var outside=new List<Vector2>();
                    float Side(Vector2 p)=>SideOf(cutter[i],cutter[(i+1)%cutter.Length],p);
                    var a=cell[cell.Count-1];
                    float sa=Side(a);
                    foreach(var b in cell)
                    {
                        float sb=Side(b);
                        if((sa<0)!=(sb<0))
                        {
                            Vector2 cut=Vector2.Lerp(a,b,sa/(sa-sb));
                            inside.Add(cut); outside.Add(cut);
                        }
                        (sb<0?outside:inside).Add(b);
                        a=b; sa=sb;
                    }
                    if(outside.Count>=3) stones.Add(outside);
                    cell=inside;
                }
            }
        }

        // Baked freestanding blocks with split corners, slightly pitched caps,
        // worn shoulders and dark side faces. Keep physics on the continuous bed.
        static readonly int[] PavingStone={0xceb891,0xc4b492,0xada987,0xb7b293,
            0xd2c29c,0xcab692,0xc1b492,0xd6c6a2,0xbcb294,0xb5ae8c};

        static void Paver(RiversideMesh m,List<Vector2> outline,float level,Vector3 origin,System.Random rng)
        {
            float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rng.NextDouble());
            Vector2 center=Vector2.zero;
            foreach(var v in outline) center+=v;
            center/=outline.Count;
            var rim=new List<Vector2>(10);
            float area=0;
            for(int i=0;i<outline.Count;i++)
            {
                var v=outline[i]; var a=outline[(i+outline.Count-1)%outline.Count]; var b=outline[(i+1)%outline.Count];
                area+=SideOf(center,v,b);
                if(Vector2.Distance(v,b)<.008f) continue;
                Vector2 inset=Vector2.MoveTowards(v,center,Range(.010f,.023f));
                Vector2 Chip(Vector2 to)=>Vector2.MoveTowards(inset,to,
                    Mathf.Min(Vector2.Distance(to,v)*.24f,Range(.046f,.176f)));
                rim.Add(Chip(a));
                rim.Add(Chip(b));
            }
            if(area<.041f || rim.Count<6) return;
            int col=Tone(PavingStone[rng.Next(PavingStone.Length)],Range(.96f,1.049f));
            float height=level+Range(.112f,.142f);
            float bevel=Range(.049f,.073f);
            var tilt=new Vector2(Range(-.021f,.021f),Range(-.021f,.021f));
            Vector3 Summit(Vector2 v)=>Point(v,height+Vector2.Dot(v-center,tilt))-origin;
            Vector3 Lid(Vector2 v)=>Summit(Vector2.MoveTowards(v,center,Mathf.Min(bevel,(center-v).magnitude*.21f)));
            Vector3 Shoulder(Vector2 v)=>Summit(v)-Vector3.up*bevel;
            for(int k=0;k<rim.Count;k++)
            {
                Vector2 u=rim[k],v=rim[(k+1)%rim.Count];
                Vector3 l=Lid(u), r=Lid(v), a=Shoulder(u), b=Shoulder(v);
                m.Top(Summit(center),l,r,col);
                m.Top(l,r,b,a,Tone(col,Range(.79f,1.032f)));
                m.Quad(Point(u,level-.055f)-origin,a,b,Point(v,level-.055f)-origin,Tone(col,.63f));
            }
        }
    }
}

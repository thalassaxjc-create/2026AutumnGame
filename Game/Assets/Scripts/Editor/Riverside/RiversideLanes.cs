using System;
using UnityEngine;
using static GuiLian.Riverside.RiversideMesh;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        void Paths(Transform parent)
        {
            void Road(string name, float width, params Vector2[] nodes) => Path(parent,name,width,nodes);
            Flight south = Steps("南街石阶"), southYard = Steps("南院短阶"), middle = Steps("中街下阶");
            Flight marketStair = Steps("望市长阶"), bridge = Steps("木桥迎客阶");
            Flight lowerLi = Steps("李家下岭阶"), upperLi = Steps("李家上岭阶");
            Flight tea = Steps("茶棚长阶"), grove = Steps("茶岭下阶"), herbs = Steps("药草巷石阶");
            Road("石板主街",4.0f,new(-10,-38),south.Foot,south.Head,new(0,-23),new(4,-16),new(8,-8),
                middle.Foot,middle.Head,new(12.87f,12),marketStair.Foot,marketStair.Head,
                new(16.36f,29.45f),bridge.Head,bridge.Foot,BridgeA);
            Road("北街市集",4.45f,new(-13.2f,34.8f),new(-7,34.17f),new(.6f,34.35f),
                new(10.45f,33.52f),new(14.46f,31.45f),new(16.36f,29.45f));
            Road("院门巷",3.25f,new(4,-16),new(-3,-16.4f),new(-9,-16.1f),new(-13,-16.1f));
            WorkshopPaths(parent);
            Road("李家山径",2.7f,new(13,13),new(5.5f,12.95f),new(-1.5f,13.65f),
                upperLi.Head,upperLi.Foot,new(-12.95f,15.62f),lowerLi.Head,lowerLi.Foot,
                new(-23.4f,25.4f),new(-27.8f,27.9f));
            Road("茶棚横街",2.65f,new(.65f,34.32f),new(.29f,31.15f),new(-1.54f,29.55f),
                tea.Head,tea.Foot,grove.Head,grove.Foot,
                new(-20.65f,27.14f),new(-23.4f,25.4f));
            Road("南街",2.6f,new(-27,-28.62f),new(-19.1f,-28.68f),new(-16.4f,-30.7f),
                new(-10,-29.46f),south.Foot);
            Road("南院小巷",2.8f,new(-16.4f,-30.7f),southYard.Foot,southYard.Head,new(-17.05f,-23.5f));
            Road("药草巷",2.85f,new(7.6f,13.18f),herbs.Foot,herbs.Head,new(8.45f,33.54f));
            Road("府前巷",2.42f,new(13.24f,14.9f),new(17.3f,14.62f),new(20.28f,15.08f),new(25.4f,13.59f));
            Road("桥东驿道",3.2f,BridgeB,new(40,41.6f),new(44.2f,43.9f),new(47.0f,44.8f));
        }

        // Each flight spans two path nodes. Finish the stone courses at both ends
        // of the flight, with their edges perpendicular to the stairs.
        void Path(Transform parent, string name, float width, Vector2[] nodes)
        {
            Vector3 origin = At(nodes[0]);
            Block(parent,name,name,origin,m => {
                var r = new System.Random(61+nodes.Length+name.Length);
                int lanes = Mathf.Max(2,Mathf.RoundToInt(width/1.07f));
                int[] colors = {0xd6d0b5,0xe7dec1,0xc4c3ac,0xd2d0b6,0xc2bca2,0xdfd5b6};
                // Bed and slabs form one thin layer. Where the side lanes meet the
                // main street its joints run continuously across the junction.
                float lift = name switch
                {
                    "石板主街" => .112f,
                    "北街市集" or "李家山径" or "南街" => .095f,
                    _ => .078f
                };
                Vector2 Direction(int i) => (nodes[i+1] - nodes[i]).normalized;
                Vector2 Across(int index)
                {
                    Vector2 point = nodes[index];
                    foreach (var f in Flights)
                    {
                        if (point != f.Head && point != f.Foot) continue;
                        Vector2 dir = Direction(Mathf.Min(index,nodes.Length-2));
                        return Vector2.Dot(dir,f.Forward) > 0 ? f.Right : -f.Right;
                    }
                    Vector2 along = index == 0 ? Direction(index) : index == nodes.Length-1
                        ? Direction(index-1) : (Direction(index-1)+Direction(index)).normalized;
                    return new Vector2(along.y,-along.x);
                }

                for (int i=0; i<nodes.Length-1; i++)
                {
                    Vector2 a = nodes[i], b = nodes[i+1];
                    float level = Height(a.x,a.y);
                    if (Mathf.Abs(Height(b.x,b.y)-level) > .2f) continue;
                    float length = Vector2.Distance(a,b);
                    Vector2 left = Across(i), right = Across(i+1);
                    Vector3 V(float distance, float side, float up)
                    {
                        float t = Mathf.Clamp01(distance/length);
                        Vector2 p = Vector2.Lerp(a,b,t) + Vector2.Lerp(left,right,t).normalized*side;
                        return Point(p,level+up)-origin;
                    }
                    float half = width*.512f;
                    int rows = Mathf.Max(1,Mathf.RoundToInt(length/1.29f));
                    for (int j = 0; j < rows; j++)
                    {
                        float s = length*j/rows, t = length*(j+1)/rows;
                        m.Top(V(s,-half,lift-.009f),V(s,half,lift-.009f),V(t,half,lift-.009f),V(t,-half,lift-.009f),0x998e73);
                    }
                    for (int lane=0; lane<lanes; lane++)
                    {
                        float l = (lane/(float)lanes-.5f)*width+.024f;
                        float h = ((lane+1)/(float)lanes-.5f)*width-.024f;
                        float pos = 0;
                        while (pos < length-.045f)
                        {
                            float next = pos + (pos==0 && lane%2==1 ? .64f : 1.03f) + (float)r.NextDouble()*.55f;
                            if (length-next < .55f) next = length;
                            float s = pos+.023f, t = next-.023f;
                            int col = colors[r.Next(colors.Length)];
                            Vector3 tl = V(t,l,lift), br = V(s,h,lift);
                            m.Top(V(s+.07f,l,lift),V(s,l+.09f,lift),br,tl,col);
                            m.Top(br,V(t-.095f,h,lift),V(t,h-.102f,lift),tl,col);
                            pos = next;
                        }
                    }
                }
            });
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GuiLian.Riverside
{
    // The authoring meshes are baked into ordinary assets. Each model has its own ground-level pivot.
    internal sealed class RiversideMesh
    {
        readonly List<Vector3> points = new();
        readonly List<Color32> paint = new();
        readonly List<int> triangles = new();
        internal static Vector3 P(float x, float y, float z) => new(x, y, z);
        internal static Color32 C(int h) => new((byte)(h >> 16), (byte)(h >> 8), (byte)h, 255);
        internal static int Tone(int h, float factor)
        {
            Color32 v = C(h);
            int Scale(byte x) => Mathf.Clamp(Mathf.RoundToInt(x * factor), 0, 255);
            return (Scale(v.r) << 16) | (Scale(v.g) << 8) | Scale(v.b);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, int col)
        {
            int i = points.Count;
            points.Add(a); points.Add(b); points.Add(c);
            Color32 color = C(col);
            paint.Add(color); paint.Add(color); paint.Add(color);
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
        }

        public void Wash(Vector3 a,Vector3 b,Vector3 c,int ca,int cb,int cc)
        {
            if(Vector3.Cross(b-a,c-a).y<0)
            {
                (a,b)=(b,a);
                (ca,cb)=(cb,ca);
            }
            int first=points.Count;
            points.Add(a);points.Add(b);points.Add(c);
            paint.Add(C(ca));paint.Add(C(cb));paint.Add(C(cc));
            triangles.Add(first); triangles.Add(first+1);triangles.Add(first+2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int col)
        {
            int i = points.Count;
            points.Add(a); points.Add(b); points.Add(c); points.Add(d);
            Color32 color = C(col);
            for (int j = 0; j < 4; j++) paint.Add(color);
            triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
            triangles.Add(i); triangles.Add(i+2); triangles.Add(i+3);
        }

        public void Top(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int col)
        {
            if (Vector3.Cross(b-a,c-a).y >= 0) Quad(a,b,c,d,col);
            else Quad(d,c,b,a,col);
        }

        public void Top(Vector3 a, Vector3 b, Vector3 c, int col)
        {
            if (Vector3.Cross(b-a,c-a).y >= 0) Tri(a,b,c,col);
            else Tri(a,c,b,col);
        }

        public void Box(Vector3 center, Vector3 size, int color, float yaw = 0)
        {
            Quaternion rot = Quaternion.Euler(0,yaw,0);
            Vector3 V(float x,float y,float z) => center + rot * Vector3.Scale(size, P(x,y,z)) * .5f;
            Vector3 a=V(-1,-1,-1), b=V(1,-1,-1), c=V(1,-1,1), d=V(-1,-1,1);
            Vector3 A=V(-1,1,-1), B=V(1,1,-1), Cc=V(1,1,1), D=V(-1,1,1);
            Quad(A,D,Cc,B,color); Quad(a,b,c,d,Tone(color,.89f));
            Quad(a,A,B,b,color); Quad(b,B,Cc,c,color); Quad(c,Cc,D,d,color); Quad(d,D,A,a,color);
        }

        public void Rod(Vector3 from, Vector3 to, float r0, float r1, int col, int sides=7)
        {
            Vector3 axis=(to-from).normalized;
            Vector3 u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.forward:Vector3.up).normalized;
            Vector3 v=Vector3.Cross(axis,u);
            Vector3 Rad(int i) { float a=i*Mathf.PI*2/sides; return u*Mathf.Cos(a)+v*Mathf.Sin(a); }
            for(int i=0;i<sides;i++)
            {
                Vector3 r=Rad(i), s=Rad(i+1);
                Quad(from+s*r0,to+s*r1,to+r*r1,from+r*r0,col);
                Tri(to,to+r*r1,to+s*r1,col);
                Tri(from,from+s*r0,from+r*r0,col);
            }
        }

        public void Rock(Vector3 center, Vector3 extent, int col, int seed, int sides=7)
        {
            float a0=seed*.83f;
            Vector3 V(int i, int level)
            {
                float a=a0 + i*2*Mathf.PI/sides + (level==0?.17f:0);
                float r=(level==0?.78f:1f) * (1+.10f*Mathf.Sin(i*3+a0));
                return center+Vector3.Scale(extent,P(Mathf.Cos(a)*r,level==0?-.45f:.12f+.15f*Mathf.Sin(a*2),Mathf.Sin(a)*r));
            }
            for(int i=0;i<sides;i++)
            {
                int n=(i+1)%sides;
                Vector3 a=V(i,0), b=V(n,0), c=V(n,1), d=V(i,1);
                Quad(a,d,c,b,Tone(col,.90f+.085f*Mathf.Sin(i*2+seed)));
                Top(d,c, center+Vector3.Scale(extent,P(.05f,.60f,-.1f)),Tone(col,1.02f+.055f*Mathf.Sin(i+seed)));
                Tri(a,b,center-Vector3.up*extent.y*.65f,col);
            }
        }

        // GateBank has a separate bank below the wall. Its paving follows both.
        int wallStart = -1, surfaceStart = -1;
        internal void BeginRetainingWall() => wallStart = triangles.Count;
        internal void BeginPaving() => surfaceStart = triangles.Count;

        List<Vector2> surfaceUV;
        internal void MappedQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 min, Vector2 max)
        {
            surfaceUV ??= new List<Vector2>();
            while (surfaceUV.Count < points.Count) surfaceUV.Add(Vector2.zero);
            Quad(a,b,c,d,0xffffff);
            surfaceUV.Add(min);
            surfaceUV.Add(new Vector2(min.x,max.y));
            surfaceUV.Add(max);
            surfaceUV.Add(new Vector2(max.x,min.y));
        }

        public Mesh Bake(string name,Mesh existing=null)
        {
            // Write through Mesh's native API so existing prefab instances also get new GPU buffers.
            var m=existing!=null?existing:new Mesh{name=name};
            if(existing!=null) m.Clear(false);
            m.indexFormat=points.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16;
            m.SetVertices(points); m.SetColors(paint);
            if (surfaceStart > 0)
            {
                int pavingSlot = wallStart > 0 ? 2 : 1;
                m.subMeshCount = pavingSlot + 1;
                m.SetTriangles(triangles, 0, wallStart > 0 ? wallStart : surfaceStart, 0);
                if (wallStart > 0)
                    m.SetTriangles(triangles, wallStart, surfaceStart - wallStart, 1);
                m.SetTriangles(triangles, surfaceStart, triangles.Count - surfaceStart, pavingSlot);
            }
            else
            {
                m.subMeshCount = 1;
                m.SetTriangles(triangles, 0);
            }
            m.RecalculateNormals(); m.RecalculateBounds();
            if (surfaceStart >= 0)
            {
                // Stairs supply unfolded UVs. Terrace tops still use village XZ in metres.
                m.SetUVs(0, surfaceUV ?? points.ConvertAll(p => new Vector2(p.x, p.z)));
                m.RecalculateTangents();
                if (wallStart > 0) RiversideWallUV.Apply(m, wallSubmesh: 1);
            }
            return m;
        }
    }
}

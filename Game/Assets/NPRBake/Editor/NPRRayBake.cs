// CPU baker for static geometry. No colliders, lighting, or physics settings are changed.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using V = UnityEngine.Vector3;

namespace NprBakeKit {
internal static class Rays {
    internal struct Tri {
        internal V a,e,f,lo,hi,mid;
        internal Tri(V p,V q,V r) {
            a=p; e=q-p; f=r-p; lo=V.Min(p,V.Min(q,r)); hi=V.Max(p,V.Max(q,r)); mid=(lo+hi)*.5f;
        }
    }
    sealed class ByAxis : IComparer<Tri> {
        readonly int axis;
        public ByAxis(int a){axis=a;}
        public int Compare(Tri a,Tri b){return a.mid[axis].CompareTo(b.mid[axis]);}
    }
    static readonly ByAxis[] sorters={new ByAxis(0),new ByAxis(1),new ByAxis(2)};
    struct Node {public V low,high; public int start,count,left,right;}
    internal sealed class Tree {
        readonly Tri[] t;
        readonly List<Node> nodes=new List<Node>();
        internal V Min=>nodes[0].low;
        internal V Max=>nodes[0].high;
        public Tree(List<Tri> src) {
            if(src.Count==0) throw new Exception("没有可烘焙的三角面。检查对象是否启用、是否有静态网格。");
            t=src.ToArray(); Build(0,t.Length);
        }
        int Build(int p,int len){
            int id=nodes.Count; nodes.Add(default);
            Node n=new Node{low=t[p].lo,high=t[p].hi,start=p,count=len};
            for(int i=p+1;i<p+len;i++){n.low=V.Min(n.low,t[i].lo);n.high=V.Max(n.high,t[i].hi);}
            if(len>8){
                V d=n.high-n.low;
                int ax=d.x>=d.y && d.x>=d.z?0:d.y>=d.z?1:2;
                Array.Sort(t,p,len,sorters[ax]);
                n.left=Build(p,len/2); n.right=Build(p+len/2,len-len/2); n.count=0;
            }
            nodes[id]=n;return id;
        }
        static bool Axis(float o,float d,float lo,float hi,ref float near,ref float far){
            if(Math.Abs(d)<1e-9f)return o>=lo-1e-6f&&o<=hi+1e-6f;
            float a=(lo-o)/d,b=(hi-o)/d;
            near=Math.Max(near,Math.Min(a,b)); far=Math.Min(far,Math.Max(a,b));
            return far+1e-6f>=near;
        }
        bool Hit(int id,V o,V d,ref float distance,ref V normal,bool any){
            var b=nodes[id]; float first=0,last=distance;
            if(!Axis(o.x,d.x,b.low.x,b.high.x,ref first,ref last) ||
               !Axis(o.y,d.y,b.low.y,b.high.y,ref first,ref last) ||
               !Axis(o.z,d.z,b.low.z,b.high.z,ref first,ref last)) return false;
            if(b.count==0){
                bool left=Hit(b.left,o,d,ref distance,ref normal,any);
                if(any && left)return true;
                return Hit(b.right,o,d,ref distance,ref normal,any) || left;
            }
            bool did=false;
            for(int i=b.start;i<b.start+b.count;i++){
                ref Tri tri=ref t[i];
                V h=V.Cross(d,tri.f);
                float det=V.Dot(tri.e,h);
                if(Math.Abs(det)<1e-10f)continue;
                V s=o-tri.a;
                float u=V.Dot(s,h)/det;if(u<-.000002f||u>1.000002f)continue;
                V q=V.Cross(s,tri.e);
                float v=V.Dot(d,q)/det;if(v<-.000002f||u+v>1.000002f)continue;
                float k=V.Dot(tri.f,q)/det;if(k<=1e-6f||k>distance)continue;
                if(any)return true;
                normal=V.Cross(tri.e,tri.f).normalized; distance=k;did=true;
            }
            return did;
        }
        public bool Nearest(V o,V d,ref float dist,out V n){n=default;return Hit(0,o,d,ref dist,ref n,false);}
    }
    internal static void AddMesh(List<Tri> dst,Mesh m,Matrix4x4 mat){
        var verts=m.vertices;
        if(verts.Length!=m.vertexCount)throw new Exception(m.name+" 无法读取。检查模型导入设置。");
        for(int i=0;i<verts.Length;i++)verts[i]=mat.MultiplyPoint3x4(verts[i]);
        for(int sub=0;sub<m.subMeshCount;sub++){
            if(m.GetTopology(sub)!=MeshTopology.Triangles)continue;
            int[] a=m.GetTriangles(sub);
            if(dst.Count+a.Length/3>2000000)throw new Exception("超过 200 万三角形。请分区或改用低模遮挡代理。");
            for(int i=0;i+2<a.Length;i+=3)dst.Add(new Tri(verts[a[i]],verts[a[i+1]],verts[a[i+2]]));
        }
    }
    internal static void AddTerrain(List<Tri> dst,Terrain terrain){
        TerrainData a=terrain.terrainData;
        int end=a.heightmapResolution-1,step=Math.Max(1,end/512),n=end/step;
        if(dst.Count+2*n*n>2000000)throw new Exception("地形三角形过多。请分块烘焙。");
        var verts=new V[n+1,n+1];V origin=terrain.transform.position,sz=a.size;
        for(int z=0;z<=n;z++)for(int x=0;x<=n;x++)
            verts[x,z]=origin+new V(sz.x*x/n,a.GetHeight(x*step,z*step),sz.z*z/n);
        for(int z=0;z<n;z++)for(int x=0;x<n;x++){
            if(a.IsHole(x*step+step/2,z*step+step/2))continue;
            V p=verts[x,z],q=verts[x,z+1],r=verts[x+1,z],s=verts[x+1,z+1];
            dst.Add(new Tri(p,q,r));dst.Add(new Tri(q,s,r));
        }
    }
    static V[] Dirs(int count){
        var dirs=new V[count];
        for(int i=0;i<count;i++){
            double a=i*2.399963229728653, t=(i+.5)/count, r=Math.Sqrt(t);
            dirs[i]=new V((float)(r*Math.Cos(a)),(float)Math.Sqrt(1-t),(float)(r*Math.Sin(a)));
        }
        return dirs;
    }
    internal static void Jobs(int size,int per,string task,Action<int> job){
        var opts=new ParallelOptions{MaxDegreeOfParallelism=Math.Max(1,Math.Min(2,Environment.ProcessorCount-1))};
        try{
            for(int i=0;i<size;i+=per){
                if(!Application.isBatchMode && EditorUtility.DisplayCancelableProgressBar("NPR Bake",task+"   "+i+" / "+size,i/(float)size))
                    throw new OperationCanceledException();
                Parallel.For(i,Math.Min(i+per,size),opts,job);
            }
        }finally{if(!Application.isBatchMode)EditorUtility.ClearProgressBar();}
    }
    internal static Color[] Model(Mesh mesh,int count,float fraction,int channel){
        V[] v=mesh.vertices,n=mesh.normals;
        if(n.Length!=v.Length)throw new Exception(mesh.name+" 缺少法线。请在导入设置中生成或从 Blender 导出法线。");
        var ts=new List<Tri>();AddMesh(ts,mesh,Matrix4x4.identity);var tree=new Tree(ts);
        var dirs=Dirs(count);var colors=mesh.colors;
        if(colors.Length!=v.Length){colors=new Color[v.Length];for(int i=0;i<v.Length;i++)colors[i]=Color.white;}
        V size=tree.Max-tree.Min;
        float extent=Math.Max(size.x,Math.Max(size.y,size.z)),dist=extent*fraction,eps=Math.Max(2e-6f,extent*.00005f);
        Jobs(v.Length,2048,mesh.name,i=>{
            V up=n[i].normalized;
            if(up.sqrMagnitude<.1f)return;
            V u=V.Cross(up,Math.Abs(up.y)>.9f?V.forward:V.up).normalized,w=V.Cross(u,up);
            V origin=v[i]+eps*up;
            float sum=0;
            foreach(V s in dirs){
                float length=dist;
                if(tree.Nearest(origin,s.x*u+s.y*up+s.z*w,ref length,out _))
                    sum+=1-length/dist;
            }
            Color c=colors[i];c[channel]=1-sum/count;colors[i]=c;
        });
        return colors;
    }
    internal static Color32[] World(Tree floor,Tree props,int w,int h,int samples,float sky,float local,float bias){
        V min=floor.Min,max=floor.Max,size=max-min;
        var pixels=new Color32[w*h];var dirs=Dirs(samples);
        Jobs(h,Math.Max(1,2048/w),"计算天光与局部遮挡",z=>{
            for(int x=0;x<w;x++){
                int idx=z*w+x;
                V top=new V(min.x+(x+.5f)*size.x/w,max.y+1,min.z+(z+.5f)*size.z/h);
                float down=size.y+2;
                if(!floor.Nearest(top,V.down,ref down,out _)){
                    pixels[idx]=new Color32(255,255,0,255);continue;
                }
                V origin=top+V.down*down+V.up*bias;
                int visible=0;float ao=0;
                foreach(var dir in dirs){
                    float d=sky;
                    bool blocked=props.Nearest(origin,dir,ref d,out _);
                    if(floor.Nearest(origin,dir,ref d,out _))blocked=true;
                    if(!blocked)visible++;
                    else if(d<local)ao+=1-d/local;
                }
                pixels[idx]=new Color32((byte)(255f*visible/samples+.5f),(byte)(255*(1-ao/samples)+.5f),255,255);
            }
        });
        return pixels;
    }
}
}

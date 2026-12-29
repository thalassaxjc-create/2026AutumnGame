using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using V = UnityEngine.Vector3;

namespace NprBakeKit
{
    // World-aligned occlusion for the village. Snapshot Unity objects on the main thread.
    // The worker sees only value types and managed arrays, including for non-readable FBXs.
    internal static class WorldAOBaker
    {
        const string AssetPath = "Assets/Resources/" + WorldAmbientOcclusion.Resource + ".villageao";
        const string TempPath = "Library/WorldAO.villageao.tmp";
        const int B=8, Row=9, Voxels=B*B*B;
        const float Pitch=.2f;
        static readonly V Origin = new V(-240,-8,-104);
        const int X=240, Y=30, Z=180;
        static CancellationTokenSource source;
        static Task<string> job;
        static int percent;
        static int progress;

        sealed class Part
        {
            public V[] vertices;
            public int[] indices;
            public Matrix4x4 transform;
            public byte opacity;
        }

        [MenuItem("宣纸帘/场景光照/烘焙室外环境遮蔽")]
        static void Run()
        {
            if(job!=null) return;
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=SceneTransitionState.WorldScenePath || EditorApplication.isPlayingOrWillChangePlaymode ||
               scene.isDirty || PrefabStageUtility.GetCurrentPrefabStage()!=null)
            {
                Debug.LogWarning("请先打开并保存 WorldScene，退出预制体编辑和试玩。");
                return;
            }
            var parts=new List<Part>();
            var meshes=new Dictionary<Mesh,(V[] v,int[] t)>();
            int triangles=0;
            foreach(var root in scene.GetRootGameObjects())
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!r.enabled || r.forceRenderingOff || !r.sharedMaterial ||
                    !r.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh) continue;
                var m=f.sharedMesh;
                var mat=r.sharedMaterial;
                // Particles, the stream, people and interactive/animated props must not leave a solid imprint.
                if (m.name=="BendingStream" || mat.shader.name=="Riverside/Kettle steam" ||
                    r.GetComponentInParent<Animator>() || r.GetComponentInParent<Rigidbody>() ||
                    r.GetComponentInParent<ChopableBamboo>()) continue;
                byte weight=255;
                if (mat.shader.name=="GuiLian/Orchard sprays") weight=(byte)(m.name.StartsWith("Grass_")?40:91);
                else if(mat.name.Contains("Leaf")) weight=72;
                else if(mat.name.Contains("Culm")) weight=132;
                else if(m.name.EndsWith("_Trunk")) weight=205;
                if(!meshes.TryGetValue(m,out var shape))
                {
                    shape=(m.vertices,m.triangles);
                    if(shape.v.Length!=m.vertexCount) throw new InvalidOperationException("无法读取网格 "+m.name);
                    meshes.Add(m,shape);
                }
                parts.Add(new Part {vertices=shape.v,indices=shape.t,transform=r.localToWorldMatrix,opacity=weight});
                triangles+=shape.t.Length/3;
            }
            if (parts.Count==0) throw new InvalidOperationException("没有可烘焙的模型");
            Debug.Log($"[WorldAO] {parts.Count} renderers, {meshes.Count} meshes, {triangles} triangles");
            var cancel=new CancellationTokenSource();
            source=cancel;
            percent=0;
            progress=Progress.Start("烘焙室外环境遮蔽");
            Progress.RegisterCancelCallback(progress,()=>{cancel.Cancel();return true;});
            job=Task.Run(()=>Bake(parts,cancel.Token),cancel.Token);
            EditorApplication.update+=Poll;
            AssemblyReloadEvents.beforeAssemblyReload+=Stop;
            EditorApplication.quitting+=Stop;
        }

        static void Stop()
        {
            EditorApplication.update-=Poll;
            AssemblyReloadEvents.beforeAssemblyReload-=Stop;
            EditorApplication.quitting-=Stop;
            source.Cancel();
            try { job.Wait(); } catch(AggregateException) { }
            source.Dispose(); source=null; job=null;
            if(Progress.Exists(progress)) Progress.Remove(progress);
        }
        static void Poll()
        {
            if(!job.IsCompleted)
            {
                if(Progress.Exists(progress))Progress.Report(progress,Volatile.Read(ref percent)/100f);
                return;
            }
            var result=job;
            Stop();
            if(result.IsCanceled) return;
            if(result.IsFaulted){Debug.LogException(result.Exception.GetBaseException());return;}
            if(File.Exists(AssetPath)) File.Replace(TempPath,AssetPath,null);
            else File.Move(TempPath,AssetPath);
            AssetDatabase.ImportAsset(AssetPath,ImportAssetOptions.ForceSynchronousImport);
            WorldAOPreview.Reload();
            SceneView.RepaintAll();
            Debug.Log("[WorldAO] "+result.Result);
        }

        // 8x8x8 sparse tiles. Keep the strongest surface where leaves or several props overlap.
        sealed class Field
        {
            internal readonly byte[][] cells=new byte[X*Y*Z][];
            internal readonly bool[] near=new bool[X*Y*Z];
            internal int clipped;
            public void Mark(V p,byte opacity)
            {
                int x=(int)(p.x+.5f), y=(int)(p.y+.5f), z=(int)(p.z+.5f);
                if((uint)x>=X*B || (uint)y>=Y*B || (uint)z>=Z*B){clipped++;return;}
                int i=(x>>3)+X*((y>>3)+Y*(z>>3));
                var a=cells[i]??=new byte[Voxels];
                int k=(x&7)+B*((y&7)+B*(z&7));
                if(a[k]>=opacity)return;
                a[k]=opacity;
                // Only compute lighting close enough for a surface or a normal-offset sample.
                for(int dz=(z&7)<2?-1:0;dz<=((z&7)>=6?1:0);dz++)
                for(int dy=(y&7)<2?-1:0;dy<=((y&7)>=6?1:0);dy++)
                for(int dx=(x&7)<2?-1:0;dx<=((x&7)>=6?1:0);dx++)
                {
                    if((uint)((x>>3)+dx)>=X||(uint)((y>>3)+dy)>=Y||(uint)((z>>3)+dz)>=Z)continue;
                    near[i+dx+X*(dy+Y*dz)]=true;
                }
            }
            // Subdivide the longest side, keeping a consistent sample spacing on thin eaves and posts.
            public void Raster(V a,V b,V c,byte opacity)
            {
                float ab=(a-b).sqrMagnitude,bc=(b-c).sqrMagnitude,ca=(c-a).sqrMagnitude;
                if(ab<=.85f&&bc<=.85f&&ca<=.85f)
                {
                    Mark((a+b+c)*(1f/3f),opacity);
                    return;
                }
                if(bc>ab&&bc>=ca) (a,b,c)=(b,c,a);
                else if(ca>ab&&ca>bc) (a,b,c)=(c,a,b);
                V mid=(a+b)*.5f;
                Raster(a,mid,c,opacity);
                Raster(mid,b,c,opacity);
            }
        }

        // Opposite short rays: an open flat surface only obstructs one side. A corner,
        // overhang or tree base blocks both. Distant hits and porous foliage count less.
        const int N=3*B, Plane=N*N;
        static readonly int[] Axes={1,N,Plane,N-1,N+1,Plane-1,Plane+1,Plane-N,Plane+N,
            Plane-N-1,Plane-N+1,Plane+N-1,Plane+N+1};
        static int Hit(byte[] a,int start,int step)
        {
            int i=start+step;
            int hit=a[i]*4;
            if(hit==1020)return hit;
            int next=a[i+=step]*3;
            if(next>hit)hit=next;
            next=a[i+=step]*2;
            if(next>hit)hit=next;
            next=a[i+step];
            return next>hit?next:hit;
        }
        static byte[] Trace(byte[][] tiles,int tile,byte[] window,byte[] shade)
        {
            int ty=(tile/X)%Y,tx=tile%X,tz=tile/(X*Y);
            Array.Clear(window,0,window.Length);
            for(int z=-1;z<=1;z++)
            for(int y=-1;y<=1;y++)
            for(int x=-1;x<=1;x++)
            {
                if((uint)(tx+x)>=X||(uint)(ty+y)>=Y||(uint)(tz+z)>=Z)continue;
                var t=tiles[tile+x+X*(y+Y*z)];
                if(t==null)continue;
                for(int k=0;k<B;k++)
                for(int j=0;j<B;j++)
                    Buffer.BlockCopy(t,B*(j+B*k),window,(1+x)*B+N*((1+y)*B+j+N*((1+z)*B+k)),B);
            }
            // One sample of filter support around the shared 9x9x9 lattice. A solid
            // voxel is never an observer: otherwise the ground can shade itself.
            Array.Clear(shade,0,shade.Length);
            bool any=false;
            for(int z=B-1;z<=2*B+1;z++)
            for(int y=B-1;y<=2*B+1;y++)
            for(int x=B-1;x<=2*B+1;x++)
            {
                int i=x+N*y+Plane*z;
                if(window[i]==255)continue;
                int occluded=0;
                for(int d=0;d<Axes.Length;d++)
                {
                    int delta=Axes[d];
                    int hit=Hit(window,i,delta);
                    if(hit==0)continue;
                    int other=Hit(window,i,-delta);
                    occluded+=Math.Min(hit,other);
                }
                // Ignore near-tangents where the sample lies on a voxelized plane.
                if(occluded<=320) continue;
                any=true;
                shade[i]=(byte)Math.Min(255,(occluded-320)/20);
            }
            if(!any)return null;
            byte[] result=null;
            int index=0;
            for(int z=B;z<=2*B;z++)
            for(int y=B;y<=2*B;y++)
            for(int x=B;x<=2*B;x++,index++)
            {
                int i=x+N*y+Plane*z;
                int neighbours=shade[i-1]+shade[i+1]+shade[i-N]+shade[i+N]+shade[i-Plane]+shade[i+Plane];
                int level=(10*shade[i]+neighbours+8)/16;
                if(window[i]==255)
                {
                    int peak=Math.Max(Math.Max(shade[i-1],shade[i+1]),Math.Max(shade[i-N],shade[i+N]));
                    peak=Math.Max(peak,Math.Max(shade[i-Plane],shade[i+Plane]));
                    level=(peak*3+neighbours/6)/4;
                }
                if(level<=4)continue;
                result??=new byte[Row*Row*Row];
                result[index]=(byte)level;
            }
            return result;
        }

        static string Bake(List<Part> parts,CancellationToken token)
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var field=new Field();
            int done=0;
            foreach(var part in parts)
            {
                token.ThrowIfCancellationRequested();
                var v=new V[part.vertices.Length];
                for(int i=0;i<v.Length;i++)v[i]=(part.transform.MultiplyPoint3x4(part.vertices[i])-Origin)*(1/Pitch);
                var tris=part.indices;
                for(int i=0;i<tris.Length;i+=3)
                {
                    if((i&8191)==0)token.ThrowIfCancellationRequested();
                    field.Raster(v[tris[i]],v[tris[i+1]],v[tris[i+2]],part.opacity);
                }
                percent=++done*25/parts.Count;
            }
            var keys=new List<int>();
            for(int i=0;i<field.near.Length;i++)if(field.near[i])keys.Add(i);
            var raw=new byte[X*Y*Z][];
            var opt=new ParallelOptions{MaxDegreeOfParallelism=2,CancellationToken=token};
            done=0;
            Parallel.For(0,keys.Count,opt,()=>(new byte[N*N*N],new byte[N*N*N]),(i,_,w)=>{
                int k=keys[i];raw[k]=Trace(field.cells,k,w.Item1,w.Item2);
                percent=25+Interlocked.Increment(ref done)*55/keys.Count;
                return w;
            },_=>{});
            int count=0;
            foreach(int key in keys) if(raw[key]!=null)count++;
            int side=1;
            while(side*side*side<=count)side++;
            int stride=side*Row, area=stride*stride;
            if(count==0||side>60)throw new InvalidOperationException("AO atlas size "+side);
            var lookup=new byte[4*X*Y*Z];
            var atlas=new byte[area*stride];
            int cursor=0;
            // High-side borders are identical to adjacent low-side borders, even across the atlas.
            foreach(int k in keys)
            {
                if(raw[k]==null)continue;
                token.ThrowIfCancellationRequested();
                int id=++cursor,u=id%side,v=id/side%side,w=id/(side*side);
                lookup[4*k]=(byte)u;lookup[4*k+1]=(byte)v;lookup[4*k+2]=(byte)w;lookup[4*k+3]=255;
                int address=Row*(u+stride*v+area*w);
                for(int z=0;z<Row;z++)
                for(int y=0;y<Row;y++)
                    Buffer.BlockCopy(raw[k],Row*(y+Row*z),atlas,address+stride*y+area*z,Row);
            }
            percent=92;
            using(var file=File.Create(TempPath))
            using(var deflate=new DeflateStream(file,System.IO.Compression.CompressionLevel.Fastest))
            using(var output=new BinaryWriter(deflate))
            {
                output.Write(WorldAOImporter.Magic);
                output.Write(Origin.x);output.Write(Origin.y);output.Write(Origin.z);
                output.Write(Pitch);output.Write(B);
                output.Write(X);output.Write(Y);output.Write(Z);output.Write(lookup);
                output.Write(stride);output.Write(stride);output.Write(stride);output.Write(atlas);
            }
            return $"bricks={count}/{keys.Count} atlas={stride}³ clipped={field.clipped} elapsed={timer.Elapsed.TotalSeconds:F1}s";
        }
    }
}

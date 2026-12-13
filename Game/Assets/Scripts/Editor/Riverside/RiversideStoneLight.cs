using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        // One shared, linear light atlas for the stonework. Render two orthographic
        // height fields in the editor, leaving the forest and its materials alone.
        // R = ambient visibility, G = sun visibility, B = dry / free of moss.
        const int AtlasSize=1024;
        const float Span=112f, Unit=AtlasSize/Span;
        static readonly Vector2 PlotStart=new(-60,-49);
        static readonly Vector2 SunSlope=new(-.46f,.738f);

        [MenuItem("宣纸帘/河湾场景/更新石坪光影")]
        static void Relight()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            var root=GameObject.Find(RootName);
            if(!root) { Debug.LogWarning("请在河湾村的 WorldScene 中操作。");return; }
            new RiversideLayout(root.scene,root.transform).BakeStoneLight();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(root.scene);
        }

        static void Raster(Vector3 a,Vector3 b,Vector3 c,float[] field)
        {
            int x0=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.x,Mathf.Min(b.x,c.x))));
            int x1=Mathf.Min(AtlasSize-1,Mathf.FloorToInt(Mathf.Max(a.x,Mathf.Max(b.x,c.x))));
            int z0=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.z,Mathf.Min(b.z,c.z))));
            int z1=Mathf.Min(AtlasSize-1,Mathf.FloorToInt(Mathf.Max(a.z,Mathf.Max(b.z,c.z))));
            var u=b-a;var v=c-a;
            float d=u.x*v.z-u.z*v.x;
            if(Mathf.Abs(d)<.0001f) return;
            for(int z=z0;z<=z1;z++)
                for(int x=x0;x<=x1;x++)
                {
                    float s=((x-a.x)*v.z-(z-a.z)*v.x)/d;
                    float t=((z-a.z)*u.x-(x-a.x)*u.z)/d;
                    if(s<-.0001f || t<-.0001f || s+t>1.0001f)continue;
                    int at=z*AtlasSize+x;
                    field[at]=Mathf.Max(field[at],a.y+u.y*s+v.y*t);
                }
        }

        static Vector3 SamplePos(Vector3 p,Vector2 tilt) => new(
            (p.x-PlotStart.x+tilt.x*p.y)*Unit-.5f,p.y,(p.z-PlotStart.y+tilt.y*p.y)*Unit-.5f);

        void BakeStoneLight()
        {
            int count=AtlasSize*AtlasSize;
            var road=new float[count];
            var blockers=new float[count];
            var sun=new float[count];
            var roots=new float[count];
            var surfaces=new List<MeshRenderer>();
            foreach(var mf in map.GetComponentsInChildren<MeshFilter>())
            {
                // Account for the fitted building meshes and skip disabled blockouts.
                bool fitted=mf.name is "House_Clean_Closed" or "House_Optimized" or "V4_Roofs" or
                    "V4_HouseWalls" or "V4_PerimeterWalls" or "V4_EntranceGate";
                if((mf.name!="Model" && !fitted) || mf.sharedMesh==null ||
                    !mf.GetComponent<MeshRenderer>().enabled) continue;
                string key=mf.sharedMesh.name;
                if(key.StartsWith("GardenBamboo") || key.StartsWith("Peak") ||
                   key is "VillageLand" or "FarBank" or "WesternFoothills" or "BendingStream") continue;
                string group=mf.transform.parent.parent.name;
                bool street=group is "石砌台地" or "石阶" or "街巷 · 石板路" ||
                            key is "GateBank" or "院内晒帘坪" or "市集晒场";
                if(street)surfaces.Add(mf.GetComponent<MeshRenderer>());
                bool plant=key.StartsWith("OrchardTree") || key.StartsWith("StoneVerge");
                if(plant)
                {
                    var p=SamplePos(mf.transform.position-Origin,Vector2.zero);
                    float radius=Unit*(key.StartsWith("OrchardTree")?2.12f:1.65f)*mf.transform.lossyScale.x;
                    for(int i=(int)(p.z-radius);i<=p.z+radius;i++)
                        for(int j=(int)(p.x-radius);j<=p.x+radius;j++)
                        {
                            if(i<0 || j<0 || i>=AtlasSize || j>=AtlasSize)continue;
                            float dist=((i-p.z)*(i-p.z)+(j-p.x)*(j-p.x))/(radius*radius);
                            int k=i*AtlasSize+j;
                            roots[k]=Mathf.Max(roots[k],Mathf.Clamp01(1-dist));
                        }
                }
                var m=mf.sharedMesh;
                var verts=m.vertices;
                var rays=new Vector3[verts.Length];
                var indices=m.triangles;
                var toWorld=mf.transform.localToWorldMatrix;
                for(int i=0;i<verts.Length;i++)
                {
                    var v=toWorld.MultiplyPoint3x4(verts[i])-Origin;
                    verts[i]=SamplePos(v,Vector2.zero);
                    rays[i]=SamplePos(v,SunSlope);
                }
                for (int i=0;i<indices.Length;i+=3)
                {
                    int a=indices[i],b=indices[i+1],c=indices[i+2];
                    Raster(rays[a],rays[b],rays[c],sun);
                    if(street)Raster(verts[a],verts[b],verts[c],road);
                    // Tall canopies and roof overhangs cast sun shadows, but should
                    // not register as a solid wall surrounding the tree or building.
                    if(street || Mathf.Min(verts[a].y,Mathf.Min(verts[b].y,verts[c].y))<mf.transform.position.y-Origin.y+1.22f)
                        Raster(verts[a],verts[b],verts[c],blockers);
                }
            }

            Color32[] pixels=new Color32[count];
            int[] axes={1,-1,AtlasSize,-AtlasSize,1+AtlasSize,1-AtlasSize,-1+AtlasSize,-1-AtlasSize};
            for(int i=0;i<count;i++)
            {
                int x=i%AtlasSize,z=i/AtlasSize;
                if(x<18 || x>=AtlasSize-18 || z<18 || z>=AtlasSize-18)
                { pixels[i]=new Color32(255,255,255,255);continue; }
                float y=road[i], shade=0;
                foreach(int stride in axes)
                {
                    float near=Mathf.Clamp01((blockers[i+stride*2]-y-.06f)*3.6f);
                    float mid=Mathf.Clamp01((blockers[i+stride*5]-y-.12f)*1.6f);
                    float far=Mathf.Clamp01((blockers[i+stride*13]-y-.24f)*.69f);
                    shade+=near*.52f+mid*.33f+far*.15f;
                }
                float cover=Mathf.Clamp01(shade*.165f+roots[i]*.39f);
                int u=Mathf.Clamp(Mathf.RoundToInt(x+y*Unit*SunSlope.x),2,AtlasSize-3);
                int v=Mathf.Clamp(Mathf.RoundToInt(z+y*Unit*SunSlope.y),2,AtlasSize-3);
                float shadow=0;
                for(int j=-2;j<=2;j++)
                    for(int k=-2;k<=2;k++)
                        if(sun[(v+j)*AtlasSize+u+k]>y+.18f) shadow+=(3-Mathf.Abs(k))*(3-Mathf.Abs(j))/81f;
                pixels[i]=new Color32((byte)(255*(1-cover)),(byte)(255-217*shadow),
                    (byte)(255*(1-Mathf.Clamp01(roots[i]*.74f+cover*.54f))),255);
            }

            const string path=ArtPath+"/CourtyardLight.png";
            var tex=new Texture2D(AtlasSize,AtlasSize,TextureFormat.RGBA32,false,true);
            try { tex.SetPixels32(pixels); tex.Apply(); File.WriteAllBytes(path,tex.EncodeToPNG()); }
            finally { Object.DestroyImmediate(tex); }
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            if(importer.sRGBTexture || importer.wrapMode!=TextureWrapMode.Clamp ||
                importer.textureCompression!=TextureImporterCompression.Uncompressed)
            {
                importer.sRGBTexture=false;
                importer.wrapMode=TextureWrapMode.Clamp;
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            const string materialPath=ArtPath+"/CourtyardStone.mat";
            var stone=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(!stone)
            {
                stone=new Material(AssetDatabase.LoadAssetAtPath<Shader>(ArtPath+"/CourtyardStone.shader"));
                AssetDatabase.CreateAsset(stone,materialPath);
            }
            stone.SetTexture("_LightMap",AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            stone.SetVector("_Plot",new Vector4(PlotStart.x+Origin.x,PlotStart.y+Origin.z,1/Span,1/Span));
            EditorUtility.SetDirty(stone);
            foreach(var surface in surfaces)
            {
                if(surface.sharedMaterial==stone)continue;
                surface.sharedMaterial=stone;
                PrefabUtility.RecordPrefabInstancePropertyModifications(surface);
            }
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Local forest dressing: a wavy outline, evenly spaced stems and a textured earth floor.</summary>
public static class BambooForestLandscape
{
    const string Folder = "Assets/Art/NatureBamboo/";
    static readonly Vector3 Center = new(-87, 0, 46);
    public static Vector3[] Outline()
    {
        var ring = new Vector3[64];
        for(int i=0;i<ring.Length;i++)
        {
            float a = i * Mathf.PI * 2 / ring.Length;
            float r = 1 + .10f*Mathf.Sin(a*3+.6f) + .065f*Mathf.Sin(a*5+1.2f);
            ring[i] = Center + new Vector3(Mathf.Cos(a)*34*r, .045f, Mathf.Sin(a)*27*r);
        }
        return ring;
    }
    public static bool Contains(Vector3 p)
    {
        var polygon=Outline(); bool inside=false;
        for(int i=0,j=polygon.Length-1;i<polygon.Length;j=i++)
            if((polygon[i].z>p.z)!=(polygon[j].z>p.z) && p.x<(polygon[j].x-polygon[i].x)*(p.z-polygon[i].z)/(polygon[j].z-polygon[i].z)+polygon[i].x) inside=!inside;
        return inside;
    }
    static bool Reserved(Vector3 p)
    {
        // Private enclosure and a clear walking approach from the southeast.
        if(p.x>-76.4f && p.x<-62.5f && p.z>40.2f && p.z<53.8f) return true;
        if(p.x>-64.6f && p.x<-60f && p.z<46.5f) return true;
        return false;
    }
    public static void Configure(Transform forest, Mesh culm, Material stem, Material leaf, Mesh canopy)
    {
        foreach(string oldName in new[]{"BambooForestDressing"})
        { var old=forest.parent.Find(oldName);if(old!=null)Object.DestroyImmediate(old.gameObject); }
        var grove=GameObject.Find("LiSpottedBambooGrove").transform;
        var oldRing=grove.Find("NatureGreenSurround");if(oldRing!=null)Object.DestroyImmediate(oldRing.gameObject);
        // Hide the former baked perimeter to prevent a second, obsolete fence.
        foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if(t.name=="斑竹界篱" || t.name.StartsWith("竹林边缘")) t.gameObject.SetActive(false);
        var previous=forest.parent.Find("NatureExpandedForest");if(previous!=null)Object.DestroyImmediate(previous.gameObject);
        var extra=new GameObject("NatureExpandedForest").transform;extra.SetParent(forest.parent,false);
        var fixedStems=forest.Cast<Transform>().Where(t=>t.GetComponent<ChopableBamboo>()!=null).ToArray();
        var occupied=fixedStems.Select(t=>t.position).ToList();
        var points=new List<Vector3>();
        // Irregular clumps separated by clearings, with no sampling rows.
        var random = new System.Random(42719);
        for(int attempt=0;attempt<18000 && points.Count<260;attempt++)
        {
            Vector3 p=new(-125+(float)random.NextDouble()*78,0,17+(float)random.NextDouble()*60);
            float density = Mathf.PerlinNoise((p.x+130)*.105f,(p.z+20)*.105f);
            float spacing = Mathf.Lerp(3.8f,1.15f,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.37f,.76f,density)));
            if(density<.37f || !Contains(p)||Reserved(p)||occupied.Any(o=>Vector3.Distance(o,p)<spacing))continue;
            points.Add(p); occupied.Add(p);
        }
        int index=0;
        foreach(Transform t in forest)
        {
            if(t.GetComponent<ChopableBamboo>()!=null) continue;
            if(index<points.Count)t.position=points[index++];
            Transform visual=t.Find("NatureVisual");
            if(visual!=null)
            {
                float variation=.82f+(float)random.NextDouble()*.4f;
                visual.localScale*=variation;
                visual.localRotation=Quaternion.Euler((float)random.NextDouble()*5f,(float)random.NextDouble()*360f,(float)random.NextDouble()*6f-3f);
            }
        }
        for(;index<points.Count;index++)
        {
            var root=new GameObject("NatureBamboo_"+index).transform;root.SetParent(extra,false);root.position=points[index];
            float h=5.2f+Mathf.PerlinNoise(index*.31f,3)*2.3f;
            var visual=new GameObject("NatureVisual").transform;visual.SetParent(root,false);
            float s=h/6f;visual.localScale=Vector3.one*s;visual.localPosition=Vector3.up*.25f*s;
            visual.localRotation=Quaternion.Euler(0,index*137.5f,0);
            visual.gameObject.AddComponent<MeshFilter>().sharedMesh=culm;
            visual.gameObject.AddComponent<MeshRenderer>().sharedMaterial=stem;
            var crown=new GameObject("NatureCanopy").transform;crown.SetParent(visual,false);
            crown.gameObject.AddComponent<MeshFilter>().sharedMesh=canopy;
            crown.gameObject.AddComponent<MeshRenderer>().sharedMaterial=leaf;
        }
        BuildSoil(forest.parent);
        WestGroveArt.Restore(forest.parent);
        Debug.Log("不规则竹林："+(90+Mathf.Max(0,points.Count-84))+" 根青竹，保留六根采竹位置。");
    }
    public static void RefreshSoil()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var forest=GameObject.Find("BambooForest");
        if(forest==null) return;
        BuildSoil(forest.transform.parent);
        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(forest.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(forest.scene);
    }

    static float DistanceToEdge(Vector3 p, Vector3[] outline)
    {
        float distance=float.MaxValue;
        for(int i=0;i<outline.Length;i++)
        {
            Vector3 a=outline[i], b=outline[(i+1)%outline.Length];
            a.y=b.y=p.y=0;
            Vector3 segment=b-a;
            float t=Mathf.Clamp01(Vector3.Dot(p-a,segment)/segment.sqrMagnitude);
            distance=Mathf.Min(distance,Vector3.Distance(p,a+segment*t));
        }
        return distance;
    }

    static void BuildSoil(Transform world)
    {
        const int size=512;
        string colorPath=Folder+"ForestSoil.png", normalPath=Folder+"ForestSoilNormal.png";
        var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);
        var normal=new Texture2D(size,size,TextureFormat.RGB24,false,true);
        var outline=Outline();
        float Height(float x,float y) => Mathf.PerlinNoise(x*.12f,y*.12f)*.55f+Mathf.PerlinNoise(x*.7f,y*.7f)*.27f+Mathf.PerlinNoise(x*2.9f,y*2.9f)*.18f;
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)
        {
            float h=Height(x,y);
            float u=x/(float)size,v=y/(float)size;
            float warp=Mathf.PerlinNoise(u*5+30,v*5+70);
            float patches=Mathf.PerlinNoise(u*7+warp*.7f+4,v*7+warp*.7f+9)*.72f+Mathf.PerlinNoise(u*16+12,v*16+6)*.28f;
            float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.76f,patches));
            // Keep the forest floor in the same light, warm earth range as the village paths.
            Color c=Color.Lerp(new Color(.55f,.48f,.35f),new Color(.77f,.68f,.51f),blend);
            c*=.96f+h*.10f;
            Vector3 at=new Vector3(-125+u*78,0,17+v*60);
            float edge=DistanceToEdge(at,outline);
            // Feather into the actual grass below, with an irregular 4–7 metre fringe.
            float fringe=4.4f+Mathf.PerlinNoise(at.x*.18f+70,at.z*.18f+30)*2.4f;
            c.a=Contains(at)?Mathf.SmoothStep(0,1,Mathf.Clamp01(edge/fringe)):0;
            // Fade the rear edge into the surrounding green terrain instead of leaving a broad soil patch behind the grove.
            c.a*=1f-Mathf.SmoothStep(64f,71f,at.z);
            texture.SetPixel(x,y,c);
            Vector3 n=new Vector3((Height(x-1,y)-Height(x+1,y))*2,(Height(x,y-1)-Height(x,y+1))*2,1).normalized;
            normal.SetPixel(x,y,new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f));
        }
        File.WriteAllBytes(colorPath,texture.EncodeToPNG());File.WriteAllBytes(normalPath,normal.EncodeToPNG());
        Object.DestroyImmediate(texture);Object.DestroyImmediate(normal);
        AssetDatabase.ImportAsset(colorPath);AssetDatabase.ImportAsset(normalPath);
        var ci=(TextureImporter)AssetImporter.GetAtPath(colorPath);ci.wrapMode=TextureWrapMode.Clamp;ci.alphaSource=TextureImporterAlphaSource.FromInput;ci.alphaIsTransparency=true;ci.textureCompression=TextureImporterCompression.Uncompressed;ci.SaveAndReimport();
        var ni=(TextureImporter)AssetImporter.GetAtPath(normalPath);ni.textureType=TextureImporterType.NormalMap;ni.SaveAndReimport();
        var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+"ForestSoil.mat");
        if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,Folder+"ForestSoil.mat");}
        mat.SetColor("_BaseColor",Color.white);mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(colorPath));
        mat.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));mat.EnableKeyword("_NORMALMAP");mat.SetFloat("_Smoothness",.08f);EditorUtility.SetDirty(mat);
        mat.SetFloat("_Surface",1);mat.SetFloat("_Blend",0);
        mat.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite",0);mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");mat.DisableKeyword("_ALPHAMODULATE_ON");
        mat.SetFloat("_BlendModePreserveSpecular",0);mat.SetFloat("_SpecularHighlights",0);
        mat.SetFloat("_EnvironmentReflections",0);mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        mat.SetOverrideTag("RenderType","Transparent");mat.renderQueue=3000;
        var vertices=new List<Vector3>{Center+Vector3.up*.045f};vertices.AddRange(outline);
        var triangles=new List<int>();for(int i=0;i<outline.Length;i++){triangles.Add(0);triangles.Add((i+1)%outline.Length+1);triangles.Add(i+1);}
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"ForestFloor.asset");
        if(mesh==null){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,Folder+"ForestFloor.asset");}else mesh.Clear();
        mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.SetUVs(0,vertices.Select(v=>new Vector2((v.x+125)/78f,(v.z-17)/60f)).ToList());mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
        var old=world.Find("NatureForestSoil");if(old!=null)Object.DestroyImmediate(old.gameObject);
        var floor=new GameObject("NatureForestSoil");floor.transform.SetParent(world,false);
        floor.AddComponent<MeshFilter>().sharedMesh=mesh;floor.AddComponent<MeshRenderer>().sharedMaterial=mat;
        floor.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        var grove=GameObject.Find("LiSpottedBambooGrove").transform;
        var oldEarth=grove.Find("紫斑竹/竹根的土");if(oldEarth!=null)oldEarth.gameObject.SetActive(false);
    }
}

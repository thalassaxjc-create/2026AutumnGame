using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Build once into shared meshes. Existing scene nodes own scale, orientation, harvest and fading.
// UV.x is pigment strength, UV.y is branch flexibility (negative for the stem and growth rings).
internal static class WestGroveArt
{
    const string Model = "Assets/Art/NatureBamboo/WestGrove.asset";
    const string Mark = "Assets/Resources/Rendering/CaneHalo.asset";
    const int Forms = 6;

    [MenuItem("宣纸帘/美术/更新西麓竹林与堂屋后巷")]
    internal static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出播放模式。");
        var scene = SceneManager.GetSceneByPath(SceneTransitionState.WorldScenePath);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(SceneTransitionState.WorldScenePath, OpenSceneMode.Additive);
        try
        {
            if (scene.isDirty) throw new InvalidOperationException("村庄有未保存的修改。");
            Transform Find(string name) => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .First(t => t.name == name);
            Transform slope = Find("BambooForest").parent;
            var family = new Mesh[Forms,2];
            for (int i = 0; i < Forms; ++i)
            {
                var form = new Cane(i);
                family[i,0] = form.stem.Save(Model, "WestCane_" + i);
                family[i,1] = form.twigs.Save(Model, "WestSpray_" + i);
            }
            Halo().Save(Mark, "CaneHalo");
            AssetDatabase.SaveAssets();
            Dress(slope, family);
            GuiLian.Riverside.RiversideLayout.RestoreGarden(Find("舅舅家").root);
            GardenBamboo(scene, family);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("村庄未保存。");
        }
        finally
        {
            if (opened && scene.isLoaded && !scene.isDirty) EditorSceneManager.CloseScene(scene, true);
        }
    }

    internal static void Restore(Transform slope)
    {
        var saved = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<Mesh>().ToDictionary(m => m.name);
        if (saved.Count != Forms*2) return;
        var family = new Mesh[Forms,2];
        for (int i=0; i<Forms; i++)
        {
            family[i,0]=saved["WestCane_"+i];
            family[i,1]=saved["WestSpray_"+i];
        }
        Dress(slope, family);
    }

    static void Dress(Transform slope, Mesh[,] family)
    {
        foreach (Transform node in slope.GetComponentsInChildren<Transform>(true))
        {
            if (node.name != "NatureVisual" && !node.name.StartsWith("NatureSpotted", StringComparison.Ordinal)) continue;
            var crown = node.Find("NatureCanopy");
            if (!crown || !node.TryGetComponent<MeshFilter>(out var stem)) continue;
            Vector3 p=node.position;
            int form = Mathf.Abs(Mathf.RoundToInt(p.x*73.37f+p.z*47.51f))%Forms;
            // Hold the two variegated stems apart and keep the cut point over its footprint.
            if (node.name=="NatureSpottedWest") form=1;
            if (node.name=="NatureSpottedEast") form=4;
            if (node.GetComponentInParent<ChopableBamboo>() != null && form==5) form=2;
            stem.sharedMesh=family[form,0];
            crown.GetComponent<MeshFilter>().sharedMesh=family[form,1];
            crown.localScale=Vector3.one;
        }
    }

    // Small groups beside the lane used to be separate, blunt-ended ornamental meshes.
    // Reuse the same canes, lighter and shorter than the grove, without adding harvest targets.
    static void GardenBamboo(Scene scene, Mesh[,] family)
    {
        var culm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/NatureBamboo/NatureBambooCulm.mat");
        var leaf = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/NatureBamboo/NatureBambooLeaf.mat");
        var gardens = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshFilter>(true))
            .Where(m => m.sharedMesh && m.sharedMesh.name.StartsWith("GardenBamboo",StringComparison.Ordinal)).ToArray();
        foreach (var old in gardens)
        {
            Transform root=old.transform.parent;
            int key=Mathf.RoundToInt(Mathf.Abs(root.position.x*13.1f+root.position.z*7.6f));
            old.GetComponent<Renderer>().enabled=false;
            for(int j=0;j<4;j++)
            {
                Transform Piece(Transform parent, string label, Mesh mesh, Material paint)
                {
                    var part=parent.Find(label);
                    if(!part)
                    {
                        part=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                        part.SetParent(parent,false);
                    }
                    part.GetComponent<MeshFilter>().sharedMesh=mesh;
                    part.GetComponent<MeshRenderer>().sharedMaterial=paint;
                    return part;
                }
                int form=(key+j*5)%Forms;
                var group=root.Find("庭竹 "+j);
                if(!group) { group=new GameObject("庭竹 "+j).transform; group.SetParent(root,false); }
                Vector3 radial=Radial(key*.45f+j*2.39f);
                group.localPosition=radial*(.27f+.34f*j);
                group.localRotation=Quaternion.LookRotation(radial)*Quaternion.Euler(2.2f*j,0,0);
                group.localScale=Vector3.one*(.63f+.046f*((key+j*3)%5));
                var stem=Piece(group,"NatureVisual",family[form,0],culm);
                Piece(stem,"NatureCanopy",family[form,1],leaf);
            }
        }
    }

    internal sealed class Shape
    {
        readonly List<Vector3> points=new(), normals=new();
        readonly List<Vector2> ink=new();
        readonly List<int> faces=new();
        public int Count=>points.Count;
        public void Point(Vector3 p,Vector3 n,float pigment,float flutter)
        {
            points.Add(p); normals.Add(n.normalized); ink.Add(new Vector2(pigment,flutter));
        }
        public void Tri(int a,int b,int c)
        {
            faces.Add(a); faces.Add(b); faces.Add(c);
        }
        public void Quad(int a,int b,int c,int d)
        {
            Tri(a,b,c); Tri(c,d,a);
        }
        public Mesh Save(string path,string title)
        {
            var existing=AssetDatabase.LoadMainAssetAtPath(path);
            var m=existing ? AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault(o=>o.name==title) : null;
            if (!m)
            {
                m=new Mesh { name=title };
                if (!existing) AssetDatabase.CreateAsset(m,path);
                else AssetDatabase.AddObjectToAsset(m,existing);
            }
            m.Clear();
            m.SetVertices(points); m.SetNormals(normals); m.SetUVs(0,ink); m.SetTriangles(faces,0);
            m.RecalculateBounds();
            EditorUtility.SetDirty(m);
            return m;
        }
    }

    static Vector3 Radial(float angle) => new(Mathf.Cos(angle),0,Mathf.Sin(angle));
    static Shape Halo()
    {
        var mesh=new Shape();
        for (int i=0;i<48;i++)
        {
            var axis=Radial(i*(Mathf.PI/24));
            mesh.Point(axis*.444f,Vector3.up,0,0);
            mesh.Point(axis*.5f,Vector3.up,1,0);
            int j=i*2,k=(j+2)%96;
            mesh.Quad(j,k,k+1,j+1);
        }
        return mesh;
    }

    sealed class Cane
    {
        internal readonly Shape stem=new(), twigs=new();
        readonly System.Random random;
        static readonly Vector3 Up=Vector3.up;
        float Roll(float lo,float hi) => Mathf.Lerp(lo,hi,(float)random.NextDouble());

        internal Cane(int form)
        {
            random=new System.Random(9271+form*730);
            float height=new[]{7.14f,6.24f,7.85f,8.44f,6.69f,8.02f}[form];
            float radius=new[]{.145f,.122f,.164f,.141f,.16f,.114f}[form];
            float bend=new[]{.79f,.47f,.56f,-.82f,-.61f,1.44f}[form];
            // Short internodes at base and apex; a much longer joint in the middle.
            float[] joints={0,.052f,.122f,.203f,.295f,.393f,.494f,.592f,.686f,.772f,.846f,.909f,.961f,1};
            Vector3 At(float t) => Up*(height*t-.32f) + Vector3.right*(bend*t*t*(.47f+.53f*t))
                + Vector3.forward*(.11f*t*Mathf.Sin(t*6+form));
            float Width(float t) => radius*(1.04f-.18f*t-.77f*t*t*t);
            int previous=-1;
            const int sides=9;
            void Band(Vector3 p,float size,float light,float flutter)
            {
                int start=stem.Count;
                for(int k=0;k<sides;k++)
                {
                    var outwards=Radial(k*(2*Mathf.PI/sides));
                    stem.Point(p+outwards*size,outwards,light*(.96f+.044f*Mathf.Cos(k*4.31f+form)),flutter);
                    if(previous<0) continue;
                    int j=(k+1)%sides;
                    stem.Quad(previous+k,start+k,start+j,previous+j);
                }
                previous=start;
            }
            float phase=Roll(0,Mathf.PI*2);
            for(int i=0;i<joints.Length;i++)
            {
                float t=joints[i], r=Width(t);
                Vector3 p=At(t);
                float weight=-1-t*t;
                float light=.58f+.32f*t+Roll(-.05f,.06f);
                if (i>0)
                {
                    Band(p-Up*(r*.32f),r*.988f,light*.79f,weight);
                    Band(p-Up*(r*.11f),r*1.13f,light*.67f,weight);
                }
                Band(p,r*1.099f,1.23f,weight);
                Band(p+Up*(r*.19f),r,light+.21f,weight);
                if (i==13 || i<6+(form%3)) continue;
                float turn=phase+i*2.73f+Roll(-.39f,.39f);
                float span=Roll(1.04f,1.79f)*(1.19f-.63f*t*t);
                Branch(p, turn,span,t);
                if ((i+form)%3==0) Branch(p,turn+1.15f,span*.64f,t);
            }
            // An upright terminal spray replaces the sawn-off top.
            Branch(At(1),phase+.1f,.54f,1);
            Branch(At(1),phase+3.26f,.66f,1);
        }

        void Branch(Vector3 start,float angle,float span,float level)
        {
            Vector3 outwards=Radial(angle), side=Radial(angle+1.571f);
            float rise=Roll(.46f,.93f)+(level > .91f ? .32f : 0);
            float droop=Roll(.27f,.7f)*span;
            float kink=Roll(-.16f,.2f);
            Vector3 Along(float t) => start+outwards*(span*t)+Up*(rise*(1.65f*t-.65f*t*t)-droop*t*t)
                +side*(Mathf.Sin(Mathf.PI*t)*kink);
            float flex=level*level;
            for(int i=0;i<3;i++)
            {
                float u=i/3f,v=(i+1)/3f;
                Stick(Along(u),Along(v),side,.031f-.007f*i,flex+u*.34f,flex+v*.34f);
                if(i==2 && span<.82f) continue;
                var axis=Radial(angle+(i%2==0?1:-1)*Roll(.54f,1.04f));
                var fork=Along(v)+axis*Roll(.24f,.51f)+Up*Roll(-.08f,.26f);
                // Leave the first third bare so the cane and its joints show through.
                if(i>0) Stick(Along(v),fork,Vector3.Cross(axis,Up),.016f,flex+v*.34f,flex+v*.34f+.11f);
                Brush(fork,Mathf.Atan2(axis.z,axis.x),flex+v*.34f+.11f,Roll(.71f,1.02f),level,i>0);
            }
            Brush(Along(1),angle,flex+.34f,1.05f,level);
        }

        void Stick(Vector3 a,Vector3 b,Vector3 side,float w,float f,float g)
        {
            // Crossed woody ribs, so the slender petioles also read at grazing angles.
            for(int i=0;i<2;i++)
            {
                Vector3 across=(i==0?side:Up)*w;
                int k=twigs.Count;
                twigs.Point(a-across,Up,.09f,f); twigs.Point(a+across,Up,.16f,f);
                twigs.Point(b+across*.46f,Up,.23f,g); twigs.Point(b-across*.46f,Up,.14f,g);
                twigs.Quad(k,k+1,k+2,k+3);
            }
        }

        void Brush(Vector3 p,float angle,float flex,float length,float level,bool emit=true)
        {
            // Give each spray one dominant direction, fold and value.
            float value=Roll(.19f,.52f)+.32f*(level-.55f);
            float lean=Mathf.Sin(angle+3f*p.y);
            float spread=1.78f+.24f*Mathf.Cos(angle*2f+p.y);
            Vector3 fanNormal=(Up+.32f*Radial(angle+lean*.62f)).normalized;
            int count=random.Next(5,8);
            for (int j=0;j<count;j++)
            {
                float u=j/(float)(count-1);
                float center=Mathf.Max(0,1f-Mathf.Abs(u*2f-1f-.29f*lean));
                float theta=angle+(u-.5f)*spread+Roll(-.11f,.11f);
                Vector3 axis=Radial(theta);
                Vector3 side=Radial(theta+1.571f);
                float l=length*(Roll(.47f,.70f)+center*.20f);
                float curl=Roll(-.73f,-.44f)+.68f*(level-.56f)+center*.12f+lean*.16f;
                var bend=side*(Roll(-.085f,.085f)+lean*.055f);
                var width=(side+Up*Roll(-.44f,.44f))*(l*Roll(.086f,.123f));
                Vector3 point=p+axis*l+Up*(l*curl)+bend;
                Vector3 mid=p+axis*(.41f*l)+Up*(l*(.24f*curl+Roll(.075f,.15f)))+bend*.08f;
                float light=Mathf.Clamp(value+Roll(-.055f,.055f)+.102f*center*center,.07f,.83f);
                // Consume the same seeded samples even for pruned forks. Later joints stay fixed.
                if(!emit) continue;
                Vector3 n=Vector3.Lerp(fanNormal,Vector3.Cross(width,axis).normalized,.33f).normalized;
                int k=twigs.Count;
                twigs.Point(p,n,light*.67f,flex);
                twigs.Point(mid-width,n-side*.24f,light,flex+.13f);
                twigs.Point(mid+Up*(l*.029f),n,light+.115f,flex+.13f);
                twigs.Point(mid+width,n+side*.24f,light*.93f,flex+.13f);
                Vector3 shoulder=Vector3.Lerp(mid,point,.46f)+Up*(l*.047f)+bend*.066f;
                twigs.Point(shoulder-width*.59f,n-side*.16f+axis*.18f,light+.098f,flex+.22f);
                twigs.Point(shoulder+width*.59f,n+side*.16f+axis*.18f,light+.065f,flex+.22f);
                twigs.Point(point,n+axis*.36f,light+.12f+.14f*center,flex+.31f);
                twigs.Tri(k,k+1,k+2); twigs.Tri(k,k+2,k+3);
                twigs.Tri(k+2,k+1,k+4); twigs.Tri(k+2,k+4,k+5);
                twigs.Tri(k+2,k+5,k+3); twigs.Tri(k+5,k+4,k+6);
            }
        }
    }
}

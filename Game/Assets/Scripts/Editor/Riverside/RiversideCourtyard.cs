using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static GuiLian.Riverside.RiversideMesh;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        // Update the saved village only. Reuse the imported buildings, entrance
        // objects and NPC references instead of re-creating the original blockout.
        void FitSouth()
        {
            var shop=Original(WorkshopLotName);
            shop.SetLocalPositionAndRotation(At(WorkshopSite),Quaternion.Euler(0,WorkshopYaw,0));
            var main=shop.Find("Model_workshop");
            main.localScale=P(18*ShopWidth,18*ShopHeight,18*ShopDepth);
            main.localPosition=P(-.192f*ShopWidth,-.001f,-.666f*ShopDepth);
            PrefabUtility.RecordPrefabInstancePropertyModifications(main);
            var body=shop.Find("建筑碰撞").GetComponent<BoxCollider>();
            body.size=P(13.20f*ShopWidth,9.3f*ShopHeight,7.75f*ShopDepth);
            body.transform.localPosition=P(0,4.65f*ShopHeight,0);
            ConnectWorkshopDoors(shop.Find("工坊进出"));
            Block(shop,"竹林侧门","BambooSideDoor",P(-6.60f*ShopWidth,0,0),DrawWorkshopSideDoor,90).localScale=P(1.16f,ShopHeight,1);
            shop.Find("竹料架").localPosition=P(7.38f,0,-5.83f);
            Block(shop,"篾帘展架","HangingBlinds",P(-2.89f,0,-5.82f),DrawCurtains);
            Original("巷中民居").localPosition=At(-.38f,-8.20f);

            var south=Original("南门人家");
            south.SetLocalPositionAndRotation(At(-23.50f,-37.35f),Quaternion.Euler(0,-3,0));
            south.localScale=P(.88f,.76f,.82f);
            FitCourtyard();

            var terrain=map.Find("地形 · 河湾与山脊");
            foreach(string old in new[]{"石阶/晒谷小阶","石砌台地/南门 · 晒谷台"})
            {
                var previous=terrain.Find(old);
                if(previous) UnityEngine.Object.DestroyImmediate(previous.gameObject);
            }
        }

        // Coordinates in metres in the fitted courtyard, independent of the
        // FBX's axis conversion and the non-uniform scale of its scene parent.
        void FitCourtyard()
        {
            var lot=Original("舅舅家");
            lot.SetLocalPositionAndRotation(P(HomeX,SouthLevel,HomeZ),Quaternion.identity);
            var model=lot.Find("Model_home/home");
            if(!model) throw new InvalidOperationException("缺少舅舅家的院墙模型。");

            // Work in map metres. Only the imported shell is stretched; visitors
            // and doorway triggers keep their original human scale. The existing
            // plinth and both lanes are aligned to the edges of the enlarged lot.
            var shell=model.parent;
            shell.localScale=P(14.58f*HomeWidthScale,14.58f,14.58f*HomeDepthScale);
            PrefabUtility.RecordPrefabInstancePropertyModifications(shell);
            var ground=model.Find("V4_GroundAndProps");
            const float houseDepth=.755f, houseHeight=1.095f;
            foreach(var name in new[]{"V4_HouseWalls","V4_DoorsAndWindows","V4_Roofs"})
            {
                var part=model.Find(name);
                var scale=ground.localScale;
                int depth=Mathf.Abs(part.InverseTransformDirection(Vector3.forward).y)>.9f?1:2;
                scale[depth]*=houseDepth;
                scale[3-depth]*=houseHeight;
                part.localScale=scale;
                part.position=lot.position+P(0,-1.353f*(houseHeight-1),6.4f*(1-houseDepth)*HomeDepthScale);
                PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            }
            // Pull the tree away from the conversation without moving the tea table.
            foreach(var name in new[]{"V4_Tree","V4_Tree_ContinuousWood"})
            {
                var part=model.Find(name);
                var scale=ground.localScale;
                scale.x*=.8f;
                scale[Mathf.Abs(part.InverseTransformDirection(Vector3.forward).y)>.9f?1:2]*=.8f;
                part.localScale=scale;
                part.position=lot.position+P(4.77f*HomeWidthScale*.2f+.75f,0,-2.83f*HomeDepthScale*.2f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            }
            var grass=model.Find("V4_Grass");
            grass.position=lot.position+P(.48f,0,0);
            PrefabUtility.RecordPrefabInstancePropertyModifications(grass);
            LowerGate(lot,model.Find("V4_EntranceGate").GetComponent<MeshFilter>());
            OpenSideWall(lot,model.Find("V4_PerimeterWalls").GetComponent<MeshFilter>());

            // The old imported stairs had 34 cm risers and the entire slab
            // overlapped the walking surface. Use the continuous village floor
            // and plain building footprints, without gaps behind the west wing.
            foreach(var name in new[]{"V4_GroundAndProps","V4_HouseWalls","V4_EntranceGate","V4_PerimeterWalls"})
            {
                var col=model.Find(name).GetComponent<MeshCollider>();
                if(!col) continue;
                col.enabled=false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(col);
            }

            var details=lot.Find("宅院通路") ?? Group(lot,"宅院通路");
            details.localScale=P(1/lot.localScale.x,1/lot.localScale.y,1/lot.localScale.z);
            details.position=Origin+P(HomeX,HomeDeck,HomeZ);
            var collisions=details.Find("院墙与宅门碰撞") ?? Group(details,"院墙与宅门碰撞");
            // Update the existing boxes in place, including the paired gate posts.
            void Wall(string name,Vector3 center,Vector3 size,int index=0)
            {
                var child=collisions.Cast<Transform>().Where(t=>t.name==name).Skip(index).FirstOrDefault();
                if(!child) { Solid(collisions,name,center,size); return; }
                child.localPosition=center;
                child.GetComponent<BoxCollider>().size=size;
            }
            float side=7.23f*HomeWidthScale;
            float front=-7.00f*HomeDepthScale;
            float gate=FrontX-HomeX;
            Wall("堂屋",P(0,1.70f,5.28f),P(18.95f,4.1f,5.98f));
            Wall("西厢",P(-5.49f,1.65f,-.14f),P(8.16f,4.25f,4.63f));
            Wall("东墙",P(side,.45f,-2.9f),P(.4f,1.65f,10.7f));
            Wall("前墙西",P((gate-1.32f-side)*.5f,.45f,front),P(side+gate-1.32f,1.65f,.38f));
            Wall("前墙东",P((side+gate+1.32f)*.5f,.45f,front),P(side-gate-1.32f,1.65f,.38f));
            Wall("西墙",P(-side,.45f,-3.55f),P(.40f,1.65f,1.98f));
            Wall("矮几",P(2.89f*HomeWidthScale,.33f,-4.06f*HomeDepthScale),P(.97f,.66f,.78f));
            for(int j=0;j<2;j++)
                Wall("后门柱",P(-side,1.4f,BackZ-HomeZ+(j*2-1)*1.49f),P(.40f,2.8f,.32f),j);
            Block(details,"西后门","CourtyardWicket",P(-side,0,BackZ-HomeZ),DrawWicket,90);
            Block(details,"门前双灯","HomeTwinLanterns",P(gate,0,front-.56f),m=>{
                foreach(int s in new[]{-1,1})
                {
                    var at=P(1.53f*s,1.80f,0);
                    m.Rod(at,at+Vector3.up*.57f,.03f,.03f,0x694125);
                    RiversideModels.Lantern(m,at,.235f);
                }
            });
            Block(details,"后门踏石","WicketPaving",P(0,0,BackZ-HomeZ),m=>{
                var random=new System.Random(142);
                for(int i=0;i<10;i++)
                {
                    float x=-9.46f+i*1.08f;
                    for(int j=0;j<2;j++)
                    {
                        float z=j-1;
                        Paver(m,new List<Vector2>{new(x,z),new(x+1.08f,z),
                            new(x+1.08f,z+1),new(x,z+1)},-.064f,Vector3.zero,random);
                    }
                }
            });

            void Position(string name,float x,float y,float z,float yaw)
            {
                var t=Original(name);
                t.SetPositionAndRotation(Origin+P(HomeX+x,y,HomeZ+z),Quaternion.Euler(0,yaw,0));
            }
            Position("HomeEntranceTrigger",2.30f,HomeDeck+1.1f,1.91f,0);
            Position("HomeHallEntranceMarker",2.30f,HomeDeck+.12f,1.89f,180);
            Position("HomeHallCourtyardSpawn",2.30f,HomeDeck+1.08f,-.43f,180);
            Position("HomeExteriorSpawn",gate,SouthLevel+1.08f,-13.50f,0);
            Position("HomeEastExteriorSpawn",gate,SouthLevel+1.08f,-13.50f,0);
            Position("HomeEntranceMarker",gate,HomeDeck+.05f,front,180);
            Position("HomeEastEntranceMarker",gate,HomeDeck+.05f,front,180);
            // Keep the axis between the front steps and hall open beside the family.
            Position("舅舅",.22f,HomeDeck+1.12f,-1.52f,-16);
        }

        // Lower the lintel while keeping the tiled roof, footings and stairs intact.
        static void LowerGate(Transform lot,MeshFilter filter)
        {
            var mesh=CopyHomePart(filter,"HomeInnerGate");
            var v=mesh.vertices;
            for(int i=0;i<v.Length;i++)
            {
                var p=filter.transform.TransformPoint(v[i]);
                p.y-=.84f*Mathf.InverseLerp(1.68f,4.566f,p.y-lot.position.y);
                v[i]=filter.transform.InverseTransformPoint(p);
            }
            mesh.vertices=v;
            SaveHomePart(filter,mesh);
        }

        static Mesh CopyHomePart(MeshFilter filter,string key)
        {
            string homePath=AssetDatabase.GetAssetPath(filter.transform.parent.Find("V4_HouseWalls").GetComponent<MeshFilter>().sharedMesh);
            var source=AssetDatabase.LoadAllAssetsAtPath(homePath).OfType<Mesh>().Single(m=>m.name==filter.name);
            var mesh=UnityEngine.Object.Instantiate(source);
            mesh.name=key;
            return mesh;
        }

        // Cut only the west run of the plaster and its tiled coping. Save an
        // instance-specific variant, leaving the source FBX and its UVs intact.
        static void OpenSideWall(Transform house,MeshFilter filter)
        {
            var mesh=CopyHomePart(filter,"HomeWallWithWicket");
            var vertices=mesh.vertices;
            var local=new Vector3[vertices.Length];
            const float center=BackZ-HomeZ;
            const float lo=center-1.52f,hi=center+1.52f;
            for(int i=0;i<vertices.Length;i++)
            {
                var p=filter.transform.TransformPoint(vertices[i])-house.position;
                if(p.x< -6.85f*HomeWidthScale && p.z>lo && p.z<hi)
                {
                    p.z=p.z<center?lo:hi;
                    vertices[i]=filter.transform.InverseTransformPoint(house.position+p);
                }
                local[i]=p;
            }
            var indices=mesh.triangles;
            var kept=new List<int>(indices.Length);
            for(int i=0;i<indices.Length;i+=3)
            {
                var a=local[indices[i]];
                var b=local[indices[i+1]];
                var c=local[indices[i+2]];
                // The coping contains a single long strip spanning both jambs.
                // Reject every face that still spans the opening after snapping.
                if(Mathf.Max(a.x,Mathf.Max(b.x,c.x))<-6.85f*HomeWidthScale &&
                    Mathf.Min(a.z,Mathf.Min(b.z,c.z))<center &&
                    Mathf.Max(a.z,Mathf.Max(b.z,c.z))>center) continue;
                if(Vector3.Cross(b-a,c-a).sqrMagnitude<1e-14f) continue;
                kept.Add(indices[i]);kept.Add(indices[i+1]);kept.Add(indices[i+2]);
            }
            if(kept.Count==indices.Length || mesh.subMeshCount!=1)
                throw new InvalidOperationException("宅院模型已变，请检查西墙位置。");
            mesh.vertices=vertices;
            mesh.SetTriangles(kept,0);
            SaveHomePart(filter,mesh);
        }

        static void SaveHomePart(MeshFilter filter,Mesh mesh)
        {
            string path=ArtPath+"/Meshes/"+mesh.name+".asset";
            mesh.RecalculateBounds();
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!existing) AssetDatabase.CreateAsset(mesh,path);
            else
            {
                EditorUtility.CopySerialized(mesh,existing);
                UnityEngine.Object.DestroyImmediate(mesh);
                mesh=existing;
            }
            filter.sharedMesh=mesh;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
        }

        static void DrawWicket(RiversideMesh m)
        {
            foreach(int s in new[]{-1,1})
            {
                float x=s*1.49f;
                CutBlock(m,P(x-.24f,.30f,-.33f),Vector3.right,Vector3.forward,.48f,.66f,.31f,
                    0xc5b598,.045f,.065f);
                m.Box(P(x,1.54f,0),P(.29f,2.64f,.36f),0x91562e);
                m.Box(P(x,2.65f,0),P(.39f,.14f,.54f),0x653e25);
                for(int j=-1;j<=1;j+=2)
                    m.Rod(P(x,2.31f,j*.12f),P(x,2.81f,j*.61f),.074f,.084f,0x84502b,6);
            }
            m.Box(P(0,.024f,0),P(2.80f,.048f,.43f),0xceb896);
            m.Box(P(0,2.82f,0),P(3.70f,.23f,.41f),0x663c21);
            m.Box(P(0,2.95f,0),P(3.97f,.095f,.59f),0xbf8548);
            RiversideModels.Roof(m,Vector3.zero,3.88f,1.50f,2.91f,.48f);
        }
    }
}
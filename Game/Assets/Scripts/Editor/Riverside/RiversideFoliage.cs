using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        // The .blend is a source document outside Assets. Its embedded export script
        // writes flat-shaded, corner-painted geometry in metres, relative to each root.
        // A normal Unity checkout only needs the native meshes, never Blender or Logs.
        [MenuItem("宣纸帘/河湾场景/导入草木雕刻")]
        public static void ImportOrchard()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (string kind in new[] {"OrchardTree","StoneVerge"})
                for (int i=0;i<4;i++) ImportPlant(kind+i);
            AssetDatabase.SaveAssets();
        }

        static void ImportPlant(string key)
        {
            string path = "Logs/Riverside/Orchard/"+key+".mesh";
            if (!File.Exists(path))
                throw new FileNotFoundException("请先在《河湾草木.blend》中运行「导出到河湾村.py」。",path);
            using var input = new BinaryReader(File.OpenRead(path));
            int count = input.ReadInt32(), indexCount = input.ReadInt32();
            if (count < 3 || indexCount < 3 || indexCount%3 != 0 ||
                input.BaseStream.Length != 8L + 16L*count + 4L*indexCount)
                throw new InvalidDataException(path);
            var vertices = new Vector3[count];
            var colors = new Color32[count];
            for (int j=0; j<count; j++)
            {
                vertices[j] = new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
                colors[j] = new Color32(input.ReadByte(),input.ReadByte(),input.ReadByte(),input.ReadByte());
            }
            var indices = new int[indexCount];
            for (int j=0;j<indexCount;j++)
            {
                indices[j] = input.ReadInt32();
                if ((uint)indices[j]>=count) throw new InvalidDataException(path);
            }

            string target = ArtPath+"/Meshes/"+key+".asset";
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(target);
            Mesh mesh = asset!=null ? asset : new Mesh{name=key};
            mesh.Clear(false);
            mesh.indexFormat=count>65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (asset==null) AssetDatabase.CreateAsset(mesh,target);
            else EditorUtility.SetDirty(mesh);
        }

        public static void BakeOrchardAndTerraces()
        {
            ImportOrchard();
            BakeTerraces();
        }
    }
}

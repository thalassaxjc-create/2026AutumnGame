using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>One shared material, one authored mesh per location. Lifetime follows the village lighting.</summary>
internal sealed class RiverTrades : IDisposable
{
    readonly List<GameObject> models = new(5);

    static string Anchor(string part) => part switch
    {
        "Weaver" => "篾帘展架",
        "EastGate" => "悬灯牌楼",
        "Doorstep" => "门前双灯",
        "Teahouse" => "王老板茶摊",
        "Arcade" => "北市楼 · 朱白布幌",
        _ => null
    };

    public RiverTrades(Scene scene, bool bespokeShops)
    {
        var model = Resources.Load<GameObject>("Rendering/RiverTrades");
        var ink = Resources.Load<Material>("Rendering/TradePigment");
        if (!model || !ink) return;
        var group = Object.Instantiate(model, Vector3.zero, Quaternion.identity);
        var pieces = group.GetComponentsInChildren<MeshRenderer>(true);
        // FBX versions differ in how they bake the axis correction. The arcade is
        // entirely east of its pivot on average. Preserve the imported scale and tilt.
        var arcade = Array.Find(pieces, r => r.name == "Arcade");
        if (arcade && arcade.bounds.center.x < 0f) group.transform.Rotate(0f, 180f, 0f);

        foreach (var piece in pieces)
        {
            if (bespokeShops && piece.name == "Arcade") continue;
            string key = Anchor(piece.name);
            if (key == null) continue;
            var parent = GameObject.Find(key);
            if (!parent || parent.scene != scene) continue;
            var node = piece.transform;
            node.SetParent(null, true);
            node.SetParent(parent.transform, false);
            piece.sharedMaterial = ink;
            piece.gameObject.hideFlags = HideFlags.DontSave;
            models.Add(piece.gameObject);
        }
        Release(group);
    }

    static void Release(GameObject item)
    {
        if (Application.isPlaying) Object.Destroy(item);
        else Object.DestroyImmediate(item);
    }

    public void Dispose()
    {
        foreach (var model in models)
        {
            if (!model) continue;
            model.SetActive(false);
            Release(model);
        }
        models.Clear();
    }
}

using System;
using System.Collections.Generic;

public sealed partial class WorkshopOrder
{
    // Keys are saved. Append materials before Count; UI rows may be reordered freely.
    internal enum BagMaterial
    {
        GreenBamboo, Rough, Fine, BadPiece, Rod, BadRod, Thread, BadThread,
        SpottedThread, BadSpottedThread, SpottedBamboo, Brightener, Knife, Shuttle, Comb, Count
    }

    [Serializable]
    public sealed class NoticeRecord
    {
        // Each list is ordered by acquisition, with the most recent at the end.
        public List<int> Honors = new(), Materials = new();
        public List<string> Stock = new();
        public int Skills;
        internal NoticeRecord Copy() => new() { Honors = new(Honors), Materials = new(Materials), Stock = new(Stock), Skills = Skills };

        internal void Validate(WorkshopOrder order)
        {
            SnapshotGuard.Require(Honors != null && Honors.Count <= WorkshopOrder.Honors.Length, "unread seals");
            SnapshotGuard.Range(Skills, 0, (1 << CraftNames.Length) - 1, "unread skills");
            SnapshotGuard.Require(Materials != null && Materials.Count <= (int)BagMaterial.Count, "unread materials");
            SnapshotGuard.Require(Stock != null && Stock.Count <= order.curtainStock.Count, "unread curtains");
            var ids = new HashSet<int>();
            foreach (int id in Honors)
                SnapshotGuard.Require(order.HasHonor(id) && ids.Add(id), "unearned or repeated seal");
            ids.Clear();
            foreach (int id in Materials)
                SnapshotGuard.Require((uint)id < (uint)BagMaterial.Count && ids.Add(id), "unknown or repeated material");
            if (Stock.Count == 0) return;
            var bag = new HashSet<string>(StringComparer.Ordinal);
            foreach (var piece in order.curtainStock)
                if (piece.State is not (CurtainState.Drying or CurtainState.OnRack)) bag.Add(piece.Id);
            foreach (var id in Stock) SnapshotGuard.Require(bag.Remove(id), "unknown or repeated curtain");
        }
    }

    // Only the outstanding notices persist. RefreshInstalled seeds this comparison
    // from the restored stock without treating a load as a fresh acquisition.
    readonly int[] observedMaterials = new int[(int)BagMaterial.Count];
    internal static int MaterialCount(BagMaterial key, WorkshopOrder order) => key switch
    {
        BagMaterial.GreenBamboo => WorkshopInventory.GreenBamboo,
        BagMaterial.Rough => WorkshopInventory.RoughPieces,
        BagMaterial.Fine => WorkshopInventory.FinePieces,
        BagMaterial.BadPiece => WorkshopInventory.DefectivePieces,
        BagMaterial.Rod => WorkshopInventory.BambooRods,
        BagMaterial.BadRod => WorkshopInventory.DefectiveRods,
        BagMaterial.Thread => WorkshopInventory.BambooThreads - (WorkshopInventory.TrackedCraft?.SpottedSound ?? 0),
        BagMaterial.BadThread => WorkshopInventory.DefectiveThreads - (WorkshopInventory.TrackedCraft?.SpottedFlawed ?? 0),
        BagMaterial.SpottedThread => WorkshopInventory.TrackedCraft?.SpottedSound ?? 0,
        BagMaterial.BadSpottedThread => WorkshopInventory.TrackedCraft?.SpottedFlawed ?? 0,
        BagMaterial.SpottedBamboo => order?.SpottedBamboo ?? 0,
        BagMaterial.Brightener => order?.Brightener ?? 0,
        BagMaterial.Knife => order?.HasUpgradedKnife == true ? 1 : 0,
        BagMaterial.Shuttle => order?.HasAutomaticShuttle == true ? 1 : 0,
        BagMaterial.Comb => order?.HasDrawingComb == true ? 1 : 0,
        _ => 0
    };

    internal void ObserveMaterialCounts(bool acquired)
    {
        var pending = learning.Notices.Materials;
        bool changed = false;
        for (int i = 0; i < observedMaterials.Length; ++i)
        {
            int count = MaterialCount((BagMaterial)i, this);
            if (acquired && count > observedMaterials[i])
            {
                pending.Remove(i);
                pending.Add(i);
                changed = true;
            }
            else if (count <= 0) changed |= pending.Remove(i);
            observedMaterials[i] = count;
        }
        if (changed) BagUnread = HasItemNotices;
    }

    bool HasItemNotices => learning.Notices.Materials.Count > 0 || learning.Notices.Stock.Count > 0;

    void MarkNewCurtain(Curtain piece)
    {
        learning.Notices.Stock.Remove(piece.Id);
        learning.Notices.Stock.Add(piece.Id);
        BagUnread = true;
    }

    void ForgetCurtainNotice(string id)
    {
        if (learning.Notices.Stock.Remove(id)) BagUnread = HasItemNotices;
    }

    internal int BagNoticeRank(BagMaterial material, string curtainId) => curtainId != null
        ? learning.Notices.Stock.IndexOf(curtainId) : learning.Notices.Materials.IndexOf((int)material);

    internal void ReadItem(BagMaterial material, string curtainId)
    {
        if (BagNoticeRank(material, curtainId) < 0) return;
        GamePersistence.SaveSafety.StateChanging();
        if (curtainId != null) ForgetCurtainNotice(curtainId);
        else
        {
            learning.Notices.Materials.Remove((int)material);
            BagUnread = HasItemNotices;
        }
    }

    // Before per-item notices, only a single red dot was serialized.
    internal void ReadLegacyBagNotice()
    {
        if (BagUnread && !HasItemNotices) ReadBag();
    }
}

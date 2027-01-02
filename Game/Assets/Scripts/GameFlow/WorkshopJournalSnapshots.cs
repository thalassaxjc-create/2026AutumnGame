using System;
using System.Collections.Generic;

public sealed partial class WorkshopJournal
{
    [Serializable]
    public sealed class EntrySnapshot
    {
        public string Id, Title, Notes;
        public byte[] Photo;
    }

    [Serializable]
    public sealed class Snapshot
    {
        public List<EntrySnapshot> Events = new(), People = new();
        public string[] Unphotographed, Unread, KnownPeople;
    }

    public Snapshot CaptureSnapshot()
    {
        var data = new Snapshot();
        foreach (Entry entry in Events) data.Events.Add(Capture(entry));
        foreach (Entry entry in People) data.People.Add(Capture(entry));
        data.Unphotographed = QueueIds(Unphotographed);
        data.Unread = QueueIds(Unread);
        data.KnownPeople = new List<string>(knownPeople).ToArray();
        Array.Sort(data.KnownPeople, StringComparer.Ordinal);
        return data;
    }

    static EntrySnapshot Capture(Entry entry) => new() { Id = entry.Id, Title = entry.Title, Notes = entry.Notes,
        Photo = entry.Photo == null ? null : (byte[])entry.Photo.Clone() };

    static string[] QueueIds(Queue<Entry> queue)
    {
        var result = new List<string>();
        foreach (Entry entry in queue) result.Add(entry.Id);
        return result.ToArray();
    }

    public void RestoreSnapshot(Snapshot data)
    {
        SnapshotGuard.Require(data != null && data.Events != null && data.People != null &&
            data.Unphotographed != null && data.Unread != null && data.KnownPeople != null, "journal");
        var entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        var events = RestoreEntries(data.Events, entries);
        var people = RestoreEntries(data.People, entries);
        var photos = RestoreQueue(data.Unphotographed, entries);
        var unread = RestoreQueue(data.Unread, entries);
        var known = new HashSet<string>(StringComparer.Ordinal);
        foreach (string person in data.KnownPeople)
            SnapshotGuard.Require(!string.IsNullOrWhiteSpace(person) && known.Add(person), "known person");
        Events.Clear(); Events.AddRange(events);
        People.Clear(); People.AddRange(people);
        Unphotographed.Clear(); foreach (Entry e in photos) Unphotographed.Enqueue(e);
        Unread.Clear(); foreach (Entry e in unread) Unread.Enqueue(e);
        RestoredPhotos.Clear(); foreach (Entry e in photos) RestoredPhotos.Add(e);
        RestoredUnread.Clear(); foreach (Entry e in unread) RestoredUnread.Add(e);
        knownPeople.Clear(); foreach (string person in known) knownPeople.Add(NormalizeJournalText(person));
    }

    // Older journals stored the alias and its explanation as part of the entry.
    // Only migrate display text, keeping IDs, photographs and unread queues intact.
    static string NormalizeJournalText(string text)
    {
        const string oldName = "小白";
        if (text == null || !text.Contains(oldName)) return text;
        return text.Replace("找我给小白写好评。小白，原来是七坨接单用的名字。", "她请我给七坨写好评，一开口就要五星。")
            .Replace("小白（七坨）", WorkshopHudV2.DogName)
            .Replace(oldName, WorkshopHudV2.DogName);
    }

    static List<Entry> RestoreEntries(List<EntrySnapshot> source, Dictionary<string, Entry> all)
    {
        var result = new List<Entry>();
        foreach (EntrySnapshot data in source)
        {
            SnapshotGuard.Require(data != null && !string.IsNullOrWhiteSpace(data.Id) && !all.ContainsKey(data.Id), "journal entry id");
            var entry = new Entry(NormalizeJournalText(data.Title), NormalizeJournalText(data.Notes), data.Id)
                { Photo = data.Photo == null ? null : (byte[])data.Photo.Clone() };
            all.Add(data.Id, entry); result.Add(entry);
        }
        return result;
    }

    static List<Entry> RestoreQueue(string[] ids, Dictionary<string, Entry> all)
    {
        var result = new List<Entry>();
        var seen = new HashSet<string>();
        foreach (string id in ids)
        {
            SnapshotGuard.Require(id != null && all.ContainsKey(id) && seen.Add(id), "journal queue reference");
            result.Add(all[id]);
        }
        return result;
    }
}

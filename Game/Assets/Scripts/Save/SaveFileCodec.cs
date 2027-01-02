using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using UnityEngine;

namespace GamePersistence
{
    /// <summary>Version 1: UTF-8 JSON envelope containing an exact JSON payload and its SHA-256.</summary>
    public static class SaveFileCodec
    {
        public const int FormatVersion = 1;
        public const int MaxFileBytes = 32 * 1024 * 1024;
        static readonly UTF8Encoding Utf8 = new(false, true);
        static readonly JsonSerializerSettings Settings = new()
        {
            ContractResolver = new DataFieldsResolver(),
            Converters = { new ExactDecimalConverter() },
            Culture = CultureInfo.InvariantCulture,
            TypeNameHandling = TypeNameHandling.None,
            MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Error,
            DateParseHandling = DateParseHandling.None,
            MaxDepth = 64,
            CheckAdditionalContent = true,
            Formatting = Formatting.None
        };

        public static byte[] Encode(SaveRecord record, WorkshopOrderSettings rules)
        {
            Validate(record, rules);
            string payload = Serialize(record);
            var envelope = new SaveEnvelope { Magic = "XuanPaperGame.Save", FormatVersion = FormatVersion,
                ChecksumAlgorithm = "SHA256", Payload = payload, Sha256 = Hash(Utf8.GetBytes(payload)) };
            byte[] bytes = Utf8.GetBytes(Serialize(envelope));
            Check(bytes.Length <= MaxFileBytes, SaveError.FileTooLarge, "存档超过文件大小上限。");
            return bytes;
        }

        public static SaveRecord Decode(byte[] bytes, WorkshopOrderSettings rules)
        {
            Check(bytes != null && bytes.Length > 0, SaveError.InvalidJson, "存档为空。");
            Check(bytes.Length <= MaxFileBytes, SaveError.FileTooLarge, "存档超过文件大小上限。");
            string json;
            try { json = Utf8.GetString(bytes); }
            catch (DecoderFallbackException) { throw new SaveDataException(SaveError.InvalidJson, "存档不是有效 UTF-8 文件。"); }
            JObject header = ParseObject(json);
            Check(header["FormatVersion"]?.Type == JTokenType.Integer, SaveError.InvalidJson, "缺少格式版本。");
            long version;
            try { version = header["FormatVersion"].Value<long>(); }
            catch (Exception e) when (e is OverflowException || e is FormatException) { throw new SaveDataException(SaveError.InvalidJson, "格式版本无效。"); }
            Check(version >= FormatVersion, SaveError.OlderVersion, "该旧版存档尚无迁移程序。");
            Check(version <= FormatVersion, SaveError.FutureVersion, "存档来自较新的游戏版本。");
            SaveEnvelope envelope = Deserialize<SaveEnvelope>(json);
            Check(envelope.Magic == "XuanPaperGame.Save" && envelope.ChecksumAlgorithm == "SHA256" &&
                envelope.Payload != null && envelope.Sha256 != null, SaveError.InvalidJson, "存档标识或校验算法无效。");
            Check(string.Equals(envelope.Sha256, Hash(Utf8.GetBytes(envelope.Payload)), StringComparison.Ordinal),
                SaveError.ChecksumMismatch, "存档完整性校验失败。");
            // Parse separately to reject duplicate keys at every nested level, before deserializing DTOs.
            ParseObject(envelope.Payload);
            SaveRecord record = Deserialize<SaveRecord>(envelope.Payload);
            Validate(record, rules);
            return record;
        }

        static string Serialize(object value)
        {
            using var text = new StringWriter(CultureInfo.InvariantCulture);
            using var writer = new JsonTextWriter(text);
            // Create, not CreateDefault: unrelated packages' JsonConvert.DefaultSettings cannot alter the format.
            JsonSerializer.Create(Settings).Serialize(writer, value);
            return text.ToString();
        }

        static T Deserialize<T>(string json)
        {
            try
            {
                using var text = new StringReader(json);
                using var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None, MaxDepth = 64 };
                T value = JsonSerializer.Create(Settings).Deserialize<T>(reader);
                Check(!reader.Read(), SaveError.InvalidJson, "存档包含多余内容。");
                return value;
            }
            catch (JsonException e) { throw new SaveDataException(SaveError.InvalidJson, "存档字段格式无效：" + e.Message); }
        }

        static JObject ParseObject(string json)
        {
            try
            {
                using var text = new StringReader(json);
                using var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None, MaxDepth = 64 };
                JObject value = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                Check(!reader.Read(), SaveError.InvalidJson, "存档包含多余内容。");
                return value;
            }
            catch (JsonException e) { throw new SaveDataException(SaveError.InvalidJson, "存档 JSON 无效：" + e.Message); }
        }

        public static void Validate(SaveRecord record, WorkshopOrderSettings rules)
        {
            Check(record != null && IsId(record.SaveId) && IsId(record.PlaythroughId), SaveError.InvalidMetadata, "存档或周目 ID 无效。");
            Check(record.Kind == SaveKind.Manual || record.Kind == SaveKind.Automatic, SaveError.InvalidMetadata, "存档类型无效。");
            Check(record.SavedAtUtc.Offset == TimeSpan.Zero && record.SavedAtUtc != default, SaveError.InvalidMetadata, "保存时间必须为有效 UTC 时间。");
            Check(Finite(record.ActivePlaySeconds) && Finite(record.AutoSaveElapsedSeconds) && record.ActivePlaySeconds >= 0 &&
                record.AutoSaveElapsedSeconds >= 0 && record.AutoSaveElapsedSeconds <= record.ActivePlaySeconds,
                SaveError.InvalidMetadata, "有效游玩时间无效。");
            Check(record.Kind == SaveKind.Manual
                ? !record.AutoSlot.HasValue && record.AutoSequence == 0
                : record.AutoSlot >= 1 && record.AutoSlot <= 3 && record.AutoSequence > 0 && record.AutoSequence < long.MaxValue - 3 &&
                  (record.AutoSequence - 1) % 3 + 1 == record.AutoSlot,
                SaveError.InvalidMetadata, "自动槽编号或轮换序号无效。");
            Check(record.Snapshot != null && record.Snapshot.Version == GameStateSnapshot.CurrentVersion,
                SaveError.UnsupportedSnapshotVersion, "不支持该业务快照版本。");
            Check(record.Snapshot.Order != null && record.GameDay == record.Snapshot.Order.Days &&
                record.GameMinute == record.Snapshot.Order.minuteOfDay, SaveError.InvalidMetadata, "存档日期与业务快照不一致。");
            try
            {
                int budget = 150000;
                CheckTree(record.Snapshot, ref budget);
                // Reuse phase-one validators on DETACHED models. Never call RestoreBusinessState or install Current.
                WorkshopOrder.RestoreSnapshot(record.Snapshot.Order, rules);
                var craft = BambooCraftProgress.RestoreSnapshot(record.Snapshot.Craft);
                WorkshopInventory.PrepareRestore(record.Snapshot.Inventory, craft);
                TutorialProgress.PrepareRestore(record.Snapshot.Tutorial);
                SnapshotGuard.Range(record.Snapshot.GreenBamboo, 0, int.MaxValue, "green bamboo");
                if (record.Snapshot.Location != null) PlayerController.ValidateLocationSnapshot(record.Snapshot.Location);
                var order = record.Snapshot.Order;
                SnapshotGuard.Require(order.Settlements.Count == order.Days - 1 + (order.DayEnded ? 1 : 0), "settlement history length");
                foreach (var day in order.Settlements)
                {
                    // Old Zhou can sign off a new sheet and two repairs together on day four.
                    int limit = day.Day == 4 && order.Festival?.ZhouOrder == true ? 3 : WorkshopOrder.SheetsPerDay;
                    SnapshotGuard.Range(day.RequiredSheets, 1, limit, "required sheets");
                    SnapshotGuard.Range(day.DeliveredCount, 0, day.RequiredSheets, "delivered sheets");
                }
                foreach (var bamboo in order.HarvestStates)
                {
                    SnapshotGuard.Require(bamboo.Stage != ChopableBamboo.Stage.Falling, "normalize falling bamboo before saving");
                    var q = bamboo.DropRotation;
                    float norm = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
                    SnapshotGuard.Require(norm > .99f && norm < 1.01f, "drop rotation norm");
                }
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is NullReferenceException || e is OverflowException)
            { throw new SaveDataException(SaveError.InvalidSnapshot, "业务快照校验失败：" + e.Message); }
        }

        static void CheckTree(object value, ref int budget)
        {
            SnapshotGuard.Require(--budget >= 0, "snapshot collection size limit");
            if (value == null || value is string || value is decimal) return;
            if (value is float f) { SnapshotGuard.Finite(f, "snapshot float"); return; }
            if (value is double d) { SnapshotGuard.Require(Finite(d), "snapshot double"); return; }
            Type type = value.GetType();
            if (type.IsEnum) { SnapshotGuard.Require(Enum.IsDefined(type, value), "snapshot enum"); return; }
            if (type.IsPrimitive) return;
            if (value is byte[] photo) { SnapshotGuard.Require(photo.Length <= 16 * 1024 * 1024, "photo size"); return; }
            SnapshotGuard.Require(!(value is UnityEngine.Object) && !(value is Delegate), "snapshot data only");
            if (value is IEnumerable list) { foreach (object item in list) CheckTree(item, ref budget); return; }
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance)) CheckTree(field.GetValue(value), ref budget);
        }

        internal static bool IsId(string value) => value != null && Guid.TryParseExact(value, "N", out Guid id) && id.ToString("N") == value;
        static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        internal static void Check(bool condition, SaveError error, string message) { if (!condition) throw new SaveDataException(error, message); }
        internal static string Hash(byte[] bytes)
        {
            using var algorithm = SHA256.Create();
            return BitConverter.ToString(algorithm.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        sealed class DataFieldsResolver : DefaultContractResolver
        {
            protected override IList<JsonProperty> CreateProperties(Type type, MemberSerialization serialization) =>
                type.GetFields(BindingFlags.Instance | BindingFlags.Public).OrderBy(f => f.Name, StringComparer.Ordinal).Select(f =>
                {
                    JsonProperty p = base.CreateProperty(f, MemberSerialization.Fields);
                    p.Readable = p.Writable = true;
                    // Older one/two-pass bamboo saves predate Flight. RestoreSnapshot
                    // requires the full payload for every five/six-opening course.
                    bool oldFlight = type == typeof(BambooCraftProgress.Snapshot) && (f.Name == nameof(BambooCraftProgress.Snapshot.Flight) ||
                        f.Name == nameof(BambooCraftProgress.Snapshot.BatchRejects));
                    bool oldHandbook = type == typeof(WorkshopOrder.Snapshot) && f.Name == nameof(WorkshopOrder.Snapshot.Learning);
                    bool oldBag = type == typeof(WorkshopOrder.Snapshot) && f.Name == nameof(WorkshopOrder.Snapshot.BagUnread);
                    bool oldNotices = type == typeof(WorkshopOrder.LearningRecord) && f.Name == nameof(WorkshopOrder.LearningRecord.Notices)
                        || type == typeof(WorkshopOrder.NoticeRecord) && f.Name == nameof(WorkshopOrder.NoticeRecord.Skills);
                    bool oldMusic = type == typeof(WorkshopOrder.Snapshot) &&
                        f.Name == nameof(WorkshopOrder.Snapshot.WorkshopOriginalMusicDay);
                    p.Required = oldFlight || oldHandbook || oldBag || oldMusic || oldNotices ? Required.Default : Required.AllowNull;
                    return p;
                }).ToList();
        }

        sealed class ExactDecimalConverter : JsonConverter
        {
            public override bool CanConvert(Type type) => type == typeof(decimal) || type == typeof(decimal?);
            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
            {
                if (value == null) writer.WriteNull(); else writer.WriteValue(((decimal)value).ToString(CultureInfo.InvariantCulture));
            }
            public override object ReadJson(JsonReader reader, Type type, object existingValue, JsonSerializer serializer)
            {
                if (reader.TokenType == JsonToken.Null && type == typeof(decimal?)) return null;
                if (reader.TokenType != JsonToken.String || !decimal.TryParse((string)reader.Value,
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal value))
                    throw new JsonSerializationException("Decimal must be an exact invariant string.");
                return value;
            }
        }
    }
}

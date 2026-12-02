using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace FourCore
{
    // One immutable balance snapshot per Play session. Scene retries reuse it.
    public static class GameBalance
    {
        public const string SpreadsheetId = "13NSyrNgq2iFDLBNKKEsTI1kYmzuqpLtfn3gyFVINbfc";
        public const string SheetGid = "4060";
        public const string SheetUrl = "https://docs.google.com/spreadsheets/d/" + SpreadsheetId + "/edit#gid=" + SheetGid;
        private const string CsvUrl = "https://docs.google.com/spreadsheets/d/" + SpreadsheetId + "/export?format=csv&gid=" + SheetGid;
        private const int DownloadTimeout = 10;

        public sealed class Parameter
        {
            public readonly string Key;
            public readonly float Default, Min, Max;
            public readonly bool Integer;
            public Parameter(string key, float fallback, float min, float max, bool integer)
            { Key = key; Default = fallback; Min = min; Max = max; Integer = integer; }
        }

        public static readonly IReadOnlyList<Parameter> Parameters = Array.AsReadOnly(new Parameter[]
        {
            new("item_drop_percent", 20f, 0f, 100f, true),
            new("enemies_per_chapter", 30f, 1f, 1000f, true),
            new("core_recovery_turns", 90f, 1f, 10000f, true),
            new("freeze_moves", 10f, 1f, 1000f, true),
            new("freeze_reward_bonus", 2f, 1f, 100f, true),
            new("phase_cycle_moves", 2f, 1f, 100f, true),
            new("enemy_entry_delay_turns", 1f, 0f, 100f, true),
            new("move_repeat_delay", 0.45f, 0f, 5f, false),
            new("move_repeat_interval", 0.075f, 0.02f, 2f, false),
            new("spawn_gap_min", 5f, 2f, 120f, true),
            new("spawn_gap_max_exclusive", 9f, 4f, 121f, true),
            new("score_straight", 10f, 1f, 100000f, true),
            new("score_diagonal", 20f, 1f, 100000f, true),
            new("score_right_angle", 30f, 1f, 100000f, true),
            new("score_zigzag", 40f, 1f, 100000f, true),
            new("score_missile", 40f, 1f, 100000f, true),
            new("boss_hp_chapter_1", 2f, 1f, 100f, true),
            new("boss_hp_chapter_2", 3f, 1f, 100f, true),
            new("boss_hp_chapter_3", 3f, 1f, 100f, true),
            new("boss_rest_turns", 1f, 0f, 100f, true),
        });

        private static Dictionary<string, float> values = Defaults();
        public static bool IsReady { get; private set; }
        public static string Source { get; private set; } = "Defaults";
        public static string LastError { get; private set; } = "";
        public static int Count => values.Count;
        private static bool loading;
        public static int Int(string key) => (int)values[key];
        public static float Float(string key) => values[key];
        public static int Score(EnemyType type) => Int(type switch
        {
            EnemyType.Straight => "score_straight",
            EnemyType.Diagonal => "score_diagonal",
            EnemyType.RightAngle => "score_right_angle",
            EnemyType.Zigzag => "score_zigzag",
            EnemyType.Missile => "score_missile",
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        });

        private static Dictionary<string, float> Defaults()
        {
            var result = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (Parameter parameter in Parameters) result.Add(parameter.Key, parameter.Default);
            return result;
        }

        // Also runs when Enter Play Mode Options disables domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            values = Defaults();
            IsReady = loading = false;
            Source = "Defaults";
            LastError = "";
        }

#if UNITY_EDITOR
        public static string CachePath => Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/4CORE/GameBalance.csv"));
#endif

        public static IEnumerator LoadForPlay()
        {
            while (loading) yield return null;
            if (IsReady) yield break;
            loading = true;
            try
            {
#if UNITY_EDITOR
                Debug.Log("[GameBalance] Loading Google Sheets before game initialization...");
                using (UnityWebRequest request = UnityWebRequest.Get(CsvUrl + "&cacheBust=" + DateTime.UtcNow.Ticks))
                {
                    request.timeout = DownloadTimeout;
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        string csv = request.downloadHandler.text;
                        if (TryParseCsv(csv, out var parsed, out string error))
                        {
                            values = parsed;
                            Source = "Google Sheets";
                            WriteCache(csv);
                        }
                        else LastError = error;
                    }
                    else LastError = request.error ?? "CSV download failed.";

                    if (Source != "Google Sheets")
                    {
                        if (TryReadCache(out var cached)) { values = cached; Source = "Cache"; }
                        Debug.LogWarning("[GameBalance] " + LastError + " Using " + Source + ".");
                    }
                }
#endif
                IsReady = true;
                Debug.Log($"[GameBalance] Applied {Count} parameters from {Source}. Drop={Int("item_drop_percent")}%, enemies/chapter={Int("enemies_per_chapter")}, freeze={Int("freeze_moves")} moves.");
            }
            finally { loading = false; }
        }

#if UNITY_EDITOR
        private static void WriteCache(string csv)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CachePath));
                // Validate before writing; replace only after the complete file is on disk.
                string temporary = CachePath + ".tmp";
                File.WriteAllText(temporary, csv, new UTF8Encoding(false));
                if (File.Exists(CachePath)) File.Replace(temporary, CachePath, null);
                else File.Move(temporary, CachePath);
            }
            catch (Exception error) { Debug.LogWarning("[GameBalance] Could not save cache: " + error.Message); }
        }

        private static bool TryReadCache(out Dictionary<string, float> cached)
        {
            cached = null;
            try
            {
                return File.Exists(CachePath) && TryParseCsv(File.ReadAllText(CachePath), out cached, out _);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[GameBalance] Could not read cache: " + error.Message);
                return false;
            }
        }
#endif

        // No mutation until the entire table passes validation.
        public static bool TryParseCsv(string csv, out Dictionary<string, float> parsed, out string error)
        {
            parsed = null;
            error = "";
            try
            {
                var records = ParseRecords(csv);
                if (records.Count == 0) throw new FormatException("The balance table is empty.");
                string[] header = records[0];
                int keyColumn = Array.IndexOf(header, "key"), valueColumn = Array.IndexOf(header, "value");
                if (keyColumn < 0 || valueColumn < 0) throw new FormatException("CSV must contain key and value headers.");
                var schema = new Dictionary<string, Parameter>(StringComparer.Ordinal);
                foreach (Parameter p in Parameters) schema.Add(p.Key, p);
                var candidate = new Dictionary<string, float>(StringComparer.Ordinal);
                for (int row = 1; row < records.Count; row++)
                {
                    string[] record = records[row];
                    if (Array.TrueForAll(record, string.IsNullOrWhiteSpace)) continue;
                    if (record.Length <= Math.Max(keyColumn, valueColumn)) throw new FormatException($"Row {row + 1}: missing key/value.");
                    string key = record[keyColumn].Trim();
                    if (!schema.TryGetValue(key, out Parameter p)) throw new FormatException($"Row {row + 1}: unknown key '{key}'.");
                    if (candidate.ContainsKey(key)) throw new FormatException($"Row {row + 1}: duplicate key '{key}'.");
                    if (!float.TryParse(record[valueColumn].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                        || float.IsNaN(value) || float.IsInfinity(value)
                        || value < p.Min || value > p.Max || (p.Integer && value != Mathf.Floor(value)))
                        throw new FormatException($"Row {row + 1}: {key} must be {(p.Integer ? "an integer" : "a number")} in [{p.Min}, {p.Max}].");
                    candidate.Add(key, value);
                }
                foreach (Parameter p in Parameters)
                    if (!candidate.ContainsKey(p.Key)) throw new FormatException("Missing key: " + p.Key);
                if (candidate["spawn_gap_max_exclusive"] <= candidate["spawn_gap_min"])
                    throw new FormatException("spawn_gap_max_exclusive must be greater than spawn_gap_min.");
                parsed = candidate;
                return true;
            }
            catch (FormatException exception) { error = exception.Message; return false; }
        }

        // RFC 4180: supports BOM, CRLF, quoted commas/newlines and escaped double quotes.
        private static List<string[]> ParseRecords(string csv)
        {
            if (string.IsNullOrWhiteSpace(csv)) throw new FormatException("The balance table is empty.");
            csv = csv.TrimStart('\uFEFF');
            var records = new List<string[]>();
            var row = new List<string>();
            var field = new StringBuilder();
            bool quoted = false, closedQuote = false;
            for (int i = 0; i < csv.Length; i++)
            {
                char c = csv[i];
                if (quoted)
                {
                    if (c != '"') field.Append(c);
                    else if (i + 1 < csv.Length && csv[i + 1] == '"') { field.Append('"'); i++; }
                    else { quoted = false; closedQuote = true; }
                    continue;
                }
                if (c == ',' || c == '\r' || c == '\n')
                {
                    row.Add(field.ToString()); field.Clear(); closedQuote = false;
                    if (c != ',')
                    {
                        records.Add(row.ToArray()); row.Clear();
                        if (c == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n') i++;
                    }
                }
                else if (c == '"' && field.Length == 0 && !closedQuote) quoted = true;
                else
                {
                    if (closedQuote || c == '"') throw new FormatException("Malformed quoted CSV field.");
                    field.Append(c);
                }
            }
            if (quoted) throw new FormatException("Unterminated quoted CSV field.");
            if (field.Length > 0 || row.Count > 0 || closedQuote) { row.Add(field.ToString()); records.Add(row.ToArray()); }
            return records;
        }
    }
}

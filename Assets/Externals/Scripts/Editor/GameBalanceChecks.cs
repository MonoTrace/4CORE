using System;
using System.Globalization;
using System.Text;
using UnityEditor;

namespace FourCore.EditorTools
{
    public static class GameBalanceChecks
    {
        [MenuItem("4CORE/Data/Open Balance Sheet")]
        public static void OpenSheet() => UnityEngine.Application.OpenURL(GameBalance.SheetUrl);

        [MenuItem("4CORE/Data/Validate Balance Parser")]
        public static void Validate() => UnityEngine.Debug.Log(Run());

        public static string Run()
        {
            int before = GameBalance.Int("item_drop_percent");
            var csv = new StringBuilder("\uFEFFkey,value,description\r\n");
            foreach (var parameter in GameBalance.Parameters)
                csv.Append(parameter.Key).Append(',').Append(parameter.Default.ToString(CultureInfo.InvariantCulture))
                    .Append(",\"quoted, description with \"\"quotes\"\"\nand newline\"\r\n");
            string valid = csv.ToString();
            Need(GameBalance.TryParseCsv(valid, out var values, out _)
                && values.Count == GameBalance.Parameters.Count && values["move_repeat_interval"] == .075f,
                "BOM, CRLF, quoted fields, escaped quotes, multiline descriptions and floats");
            Need(GameBalance.TryParseCsv(valid.Replace("item_drop_percent,20,", "item_drop_percent,37,"),
                out var edited, out _) && edited["item_drop_percent"] == 37, "edited value");
            Reject(valid.Replace("item_drop_percent,20,", "item_drop_percent,101,"), "out of range");
            Reject(valid.Replace("freeze_moves,10,", "freeze_moves,1.5,"), "fractional integer");
            Reject(valid.Replace("freeze_moves,10,", "freeze_moves,NaN,"), "NaN");
            Reject(valid.Replace("freeze_moves,10,", "freeze_moves,Infinity,"), "Infinity");
            Reject(valid.Replace("freeze_moves,10,", "freeze_moves,,"), "empty value");
            Reject(valid.Replace("freeze_moves,10,", "unknown_key,10,"), "unknown/missing key");
            Reject(valid + "item_drop_percent,20,duplicate\n", "duplicate key");
            Reject(valid.Replace("spawn_gap_min,5,", "spawn_gap_min,9,"), "inverted spawn interval");
            Reject("<html>Sign in</html>", "authentication HTML");
            Reject("key,value\n\"unfinished", "malformed CSV");
            Need(!GameBalance.TryParseCsv("key,value\nitem_drop_percent,50", out var partial, out _)
                && partial == null, "invalid tables never expose partial values");
            Need(GameBalance.Int("item_drop_percent") == before, "parser preserves current session");
            return "PASS: balance CSV parsing, edited values, bounds/types, duplicate/missing/unknown keys, atomic rejection, spawn interval and invalid responses";
        }

        private static void Reject(string csv, string name) =>
            Need(!GameBalance.TryParseCsv(csv, out var values, out _) && values == null, name);
        private static void Need(bool condition, string name)
        { if (!condition) throw new Exception("GameBalance check failed: " + name); }
    }
}

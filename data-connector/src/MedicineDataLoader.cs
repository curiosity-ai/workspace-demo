using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace McpDemo.DataConnector;

// CSV column indices for medicine_dataset.csv
// id(0), name(1), substitute0-4(2-6), sideEffect0-41(7-48), use0-4(49-53),
// Chemical Class(54), Habit Forming(55), Therapeutic Class(56), Action Class(57)
internal static class MedicineDataLoader
{
    private static readonly Lazy<ParsedData> _data = new Lazy<ParsedData>(Parse);

    public static IReadOnlyList<MedicineRecord>   GetMedicines()   => _data.Value.Medicines;
    public static IReadOnlyList<SideEffectRecord> GetSideEffects() => _data.Value.SideEffects;
    public static IReadOnlyList<IndicationRecord> GetIndications() => _data.Value.Indications;

    private static string FindCsvFile()
    {
        var dir = Directory.GetCurrentDirectory();
        for (int i = 0; i < 6; i++)
        {
            var path = Path.Combine(dir, "storage", "medicine_dataset.csv");
            if (File.Exists(path)) return path;
            var parent = Directory.GetParent(dir);
            if (parent == null) break;
            dir = parent.FullName;
        }
        throw new FileNotFoundException(
            "medicine_dataset.csv not found. Set MEDICINE_CSV_PATH env var or run from project root.");
    }

    private static string Slugify(string s) =>
        Regex.Replace(s.ToLowerInvariant().Trim(), @"[^a-z0-9]+", "-").Trim('-');

    private static ParsedData Parse()
    {
        var csvPath = Environment.GetEnvironmentVariable("MEDICINE_CSV_PATH") ?? FindCsvFile();
        Console.WriteLine($"Loading medicine data from: {csvPath}");

        // Maps from slug-id → display name
        var sideEffectNames = new Dictionary<string, string>(StringComparer.Ordinal);
        var indicationNames = new Dictionary<string, string>(StringComparer.Ordinal);
        var medicineNameToId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var rows = new List<string[]>();
        bool first = true;

        foreach (var line in File.ReadLines(csvPath))
        {
            if (first) { first = false; continue; } // skip header
            if (string.IsNullOrWhiteSpace(line)) continue;

            var cols = SplitCsv(line);
            if (cols.Length < 2) continue;

            var id   = SafeGet(cols, 0);
            var name = SafeGet(cols, 1);
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(name)) continue;

            medicineNameToId[name] = $"medicine-{id}";

            // Side effects: cols 7–48
            for (int c = 7; c <= 48 && c < cols.Length; c++)
            {
                var se = cols[c].Trim();
                if (!string.IsNullOrEmpty(se))
                    sideEffectNames["sideeffect-" + Slugify(se)] = se;
            }

            // Indications/uses: cols 49–53
            for (int c = 49; c <= 53 && c < cols.Length; c++)
            {
                var ind = cols[c].Trim();
                if (!string.IsNullOrEmpty(ind))
                    indicationNames["indication-" + Slugify(ind)] = ind;
            }

            rows.Add(cols);
        }

        var sideEffects = sideEffectNames.Select(kv => new SideEffectRecord(kv.Key, kv.Value)).ToList();
        var indications = indicationNames .Select(kv => new IndicationRecord(kv.Key, kv.Value)).ToList();

        var medicines = new List<MedicineRecord>(rows.Count);
        foreach (var cols in rows)
        {
            var id               = SafeGet(cols,  0);
            var name             = SafeGet(cols,  1);
            var chemicalClass    = Normalize(SafeGet(cols, 54));
            var habitForming     = Normalize(SafeGet(cols, 55));
            var therapeuticClass = Normalize(SafeGet(cols, 56));
            var actionClass      = Normalize(SafeGet(cols, 57));

            var selfId = $"medicine-{id}";
            var substitutes = new List<string>();
            for (int c = 2; c <= 6 && c < cols.Length; c++)
            {
                var subName = cols[c].Trim();
                if (!string.IsNullOrEmpty(subName) &&
                    medicineNameToId.TryGetValue(subName, out var subId) &&
                    subId != selfId)            // skip self-references
                    substitutes.Add(subId);
            }

            var seIds  = new List<string>();
            for (int c = 7; c <= 48 && c < cols.Length; c++)
            {
                var se = cols[c].Trim();
                if (!string.IsNullOrEmpty(se))
                    seIds.Add("sideeffect-" + Slugify(se));
            }

            var indIds = new List<string>();
            for (int c = 49; c <= 53 && c < cols.Length; c++)
            {
                var ind = cols[c].Trim();
                if (!string.IsNullOrEmpty(ind))
                    indIds.Add("indication-" + Slugify(ind));
            }

            medicines.Add(new MedicineRecord(
                $"medicine-{id}", name,
                chemicalClass, habitForming, therapeuticClass, actionClass,
                seIds.ToArray(), indIds.ToArray(), substitutes.ToArray()
            ));
        }

        Console.WriteLine($"Parsed: {medicines.Count} medicines, " +
                          $"{sideEffects.Count} side effects, {indications.Count} indications");
        return new ParsedData(medicines, sideEffects, indications);
    }

    private static string SafeGet(string[] cols, int index) =>
        index < cols.Length ? cols[index].Trim() : string.Empty;

    private static string Normalize(string s) =>
        (s == "NA" || string.IsNullOrWhiteSpace(s)) ? string.Empty : s.Trim();

    private static string[] SplitCsv(string line)
    {
        var result = new List<string>();
        int i = 0;
        while (i <= line.Length)
        {
            if (i == line.Length || line[i] == ',')
            {
                result.Add(string.Empty);
                i++;
            }
            else if (line[i] == '"')
            {
                i++;
                var sb = new StringBuilder();
                while (i < line.Length)
                {
                    if (line[i] == '"')
                    {
                        i++;
                        if (i < line.Length && line[i] == '"') { sb.Append('"'); i++; }
                        else break;
                    }
                    else { sb.Append(line[i++]); }
                }
                result.Add(sb.ToString());
                if (i < line.Length && line[i] == ',') i++;
            }
            else
            {
                int start = i;
                while (i < line.Length && line[i] != ',') i++;
                result.Add(line.Substring(start, i - start));
                if (i < line.Length) i++;
            }
        }
        return result.ToArray();
    }

    private sealed record ParsedData(
        List<MedicineRecord>   Medicines,
        List<SideEffectRecord> SideEffects,
        List<IndicationRecord> Indications);
}
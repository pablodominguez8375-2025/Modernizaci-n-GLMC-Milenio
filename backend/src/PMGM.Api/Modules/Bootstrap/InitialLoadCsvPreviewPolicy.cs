using System.Text;

namespace PMGM.Api.Modules.Bootstrap;

/// <summary>
/// Offline dry-run preview of already-decoded CSV text. The caller must not
/// supply real personal data until a later, separately approved legal/security
/// workflow exists. There is no HTTP endpoint, persistence, logging or apply.
/// The only public result contains canonical metadata, never CSV cell values.
/// </summary>
public static class InitialLoadCsvPreviewPolicy
{
    public sealed record Finding(string Sheet, int Row, string Field, string Code);
    public sealed record Result(
        bool Valid,
        bool CanApply,
        int WritesPerformed,
        IReadOnlyDictionary<string, int> DataRowCounts,
        IReadOnlyList<Finding> Findings);

    public static Result Inspect(IReadOnlyDictionary<string, string>? csvFiles,
        IReadOnlySet<string>? activeOfficeCodes = null, bool partial = false)
    {
        var shape = InitialLoadCsvShapePolicy.Inspect(csvFiles, partial);
        if (!shape.Valid || csvFiles is null)
            return new Result(false, false, 0, shape.DataRowCounts,
                shape.Findings.Select(x => new Finding(x.Sheet, x.Row, x.Field, x.Code)).ToArray());

        var rows = new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, string>>>(
            StringComparer.Ordinal);
        foreach (var definition in InitialLoadTemplateEndpoints.Sheets)
        {
            if (partial && !csvFiles.ContainsKey(definition.Name)) continue;
            if (!TryReadValidatedRows(csvFiles[definition.Name], definition.Columns, out var parsed))
                return new Result(false, false, 0, shape.DataRowCounts,
                    [new Finding(definition.Name, 0, "content", "INVALID_CSV_STRUCTURE")]);
            rows.Add(definition.Name, parsed);
        }

        var preflight = InitialLoadPreflightPolicy.Inspect(rows, activeOfficeCodes, partial);
        return new Result(
            preflight.Valid,
            false,
            0,
            shape.DataRowCounts,
            preflight.Findings.Select(x => new Finding(x.Sheet, x.Row, x.Field, x.Code))
                .ToArray());
    }

    /// <summary>
    /// Parses the three sheets into canonical rows. Returns null unless the bounded shape policy
    /// accepts every file. Cells stay in memory only; callers must never log or echo them.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, string>>>? TryParseSheets(
        IReadOnlyDictionary<string, string>? csvFiles)
    {
        if (csvFiles is null || !InitialLoadCsvShapePolicy.Inspect(csvFiles).Valid) return null;
        var rows = new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, string>>>(StringComparer.Ordinal);
        foreach (var definition in InitialLoadTemplateEndpoints.Sheets)
        {
            if (!TryReadValidatedRows(csvFiles[definition.Name], definition.Columns, out var parsed)) return null;
            rows.Add(definition.Name, parsed);
        }
        return rows;
    }

    /// <summary>
    /// Consumes only CSV already accepted by the bounded shape policy. Cells
    /// exist temporarily in this method and cannot escape in result/errors.
    /// Multiline quoted values are not supported by the shape contract.
    /// </summary>
    private static bool TryReadValidatedRows(
        string csv, string[] columns,
        out IReadOnlyList<IReadOnlyDictionary<string, string>> parsed)
    {
        var items = new List<IReadOnlyDictionary<string, string>>();
        var fields = new List<string>(columns.Length);
        var current = new StringBuilder();
        var quoted = false;
        var afterClosingQuote = false;
        var rowNumber = 0;
        var complete = true;
        var atStart = csv.Length > 0 && csv[0] == '\uFEFF' ? 1 : 0;

        bool FinishRow()
        {
            if (fields.Count != columns.Length)
                return false;
            if (rowNumber > 0)
            {
                var record = new Dictionary<string, string>(StringComparer.Ordinal);
                for (var index = 0; index < columns.Length; index++)
                    record.Add(columns[index], fields[index]);
                items.Add(record);
                if (items.Count > InitialLoadCsvShapePolicy.MaxRowsPerSheet)
                    return false;
            }
            fields.Clear();
            rowNumber++;
            return true;
        }

        for (var i = atStart; i < csv.Length; i++)
        {
            var c = csv[i];
            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < csv.Length && csv[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        quoted = false;
                        afterClosingQuote = true;
                    }
                }
                else current.Append(c);
                continue;
            }

            // RFC-style CSV: a quote may only open an empty field, and
            // a closing quote must be followed by a delimiter or line end.
            if (c == '"')
            {
                if (current.Length != 0 || afterClosingQuote)
                {
                    complete = false;
                    break;
                }
                quoted = true;
                continue;
            }
            if (afterClosingQuote && c is not (',' or '\r' or '\n'))
            {
                complete = false;
                break;
            }
            if (c == ',')
            {
                fields.Add(current.ToString());
                current.Clear();
                afterClosingQuote = false;
                continue;
            }
            if (c is '\r' or '\n')
            {
                if (c == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n')
                    i++;
                fields.Add(current.ToString());
                current.Clear();
                afterClosingQuote = false;
                if (!FinishRow())
                {
                    complete = false;
                    break;
                }
                continue;
            }
            current.Append(c);
        }

        if (complete && (fields.Count > 0 || current.Length > 0 ||
            (csv.Length > atStart && csv[^1] == ',')))
        {
            fields.Add(current.ToString());
            complete = FinishRow();
        }

        parsed = complete && !quoted && rowNumber > 0 && items.Count <= InitialLoadCsvShapePolicy.MaxRowsPerSheet
            ? items : Array.Empty<IReadOnlyDictionary<string, string>>();
        return complete && !quoted && rowNumber > 0;
    }
}

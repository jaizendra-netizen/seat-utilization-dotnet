using System.Globalization;
using System.Text;

namespace OneGTMLab.SeatUtilization;

/// <summary>One CSV row: the tool label, seats paid, seats active and your own price per seat per month. Line is the CSV line.</summary>
public sealed record SeatRow(string Tool, int SeatsPaid, int SeatsActive, decimal PricePerSeatMonth, int Line);

/// <summary>Numbers for one tool. UtilizationPercent is rounded to 1 decimal, Wasted to 2 decimals (half up). Under compares the exact ratio with the limit.</summary>
public sealed record ToolStats(string Tool, int SeatsPaid, int SeatsActive, int Unused, decimal UtilizationPercent, decimal Wasted, bool Under, decimal WastedExact);

/// <summary>Totals and the per tool table. Money totals are the exact sums, rounded once at the end.</summary>
public sealed record SeatReport(
    decimal MinUtilPercent, int Months, IReadOnlyList<ToolStats> Tools,
    int SeatsPaid, int SeatsActive, int Unused, decimal OverallUtilizationPercent,
    decimal WastedPerMonth, decimal WastedOverMonths, int UnderCount);

public static class SeatUtilization
{
    /// <summary>Split one CSV line. Double quotes may wrap a cell, and "" inside quotes is a quote.</summary>
    public static List<string> SplitLine(string line)
    {
        var cells = new List<string>();
        var sb = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else sb.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { cells.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        cells.Add(sb.ToString());
        return cells;
    }

    /// <summary>Parse the CSV text. Columns tool, seats_paid, seats_active and price_per_seat_month are found by header name (any order, any case).</summary>
    public static List<SeatRow> ParseCsv(string text)
    {
        var all = text.TrimStart('﻿').Replace("\r", "").Split('\n');
        int headLine = -1;
        for (int i = 0; i < all.Length; i++) if (all[i].Trim().Length > 0) { headLine = i; break; }
        if (headLine < 0) throw new ArgumentException("empty input");
        var head = SplitLine(all[headLine]).Select(h => h.Trim().ToLowerInvariant()).ToList();
        int ti = head.IndexOf("tool"), pi = head.IndexOf("seats_paid"), ai = head.IndexOf("seats_active"), ci = head.IndexOf("price_per_seat_month");
        var missing = new List<string>();
        if (ti < 0) missing.Add("tool");
        if (pi < 0) missing.Add("seats_paid");
        if (ai < 0) missing.Add("seats_active");
        if (ci < 0) missing.Add("price_per_seat_month");
        if (missing.Count > 0) throw new ArgumentException("missing column(s): " + string.Join(", ", missing));
        int need = new[] { ti, pi, ai, ci }.Max() + 1;
        var rows = new List<SeatRow>();
        var seen = new Dictionary<string, int>();
        for (int i = headLine + 1; i < all.Length; i++)
        {
            if (all[i].Trim().Length == 0) continue;
            int line = i + 1;
            var f = SplitLine(all[i]);
            if (f.Count < need) throw new ArgumentException($"row {line}: expected at least {need} cells but found {f.Count}");
            var tool = f[ti].Trim();
            if (tool.Length == 0) throw new ArgumentException($"row {line}: empty tool");
            var key = tool.ToLowerInvariant();
            if (seen.TryGetValue(key, out int first))
                throw new ArgumentException($"row {line}: duplicate tool '{tool}' (first seen on row {first})");
            seen[key] = line;
            int paid = ParseInt(f[pi], "seats_paid", line);
            int active = ParseInt(f[ai], "seats_active", line);
            if (paid < 1) throw new ArgumentException($"row {line}: seats_paid '{f[pi].Trim()}' must be 1 or more");
            if (active > paid) throw new ArgumentException($"row {line}: seats_active {active} is more than seats_paid {paid}");
            var raw = f[ci].Trim();
            if (!decimal.TryParse(raw, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var price))
                throw new ArgumentException($"row {line}: price_per_seat_month '{raw}' is not a number");
            if (price < 0) throw new ArgumentException($"row {line}: price_per_seat_month '{raw}' must not be negative");
            rows.Add(new SeatRow(tool, paid, active, price, line));
        }
        if (rows.Count == 0) throw new ArgumentException("no data rows");
        return rows;
    }

    static int ParseInt(string cell, string column, int line)
    {
        var raw = cell.Trim();
        if (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out int v))
            throw new ArgumentException($"row {line}: {column} '{raw}' must be a whole number of 0 or more");
        return v;
    }

    static decimal Round1(decimal v) => Math.Round(v, 1, MidpointRounding.AwayFromZero);
    static decimal Round2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    /// <summary>Compute the report. unused = paid - active, utilization = active / paid, wasted per month = unused * price. minUtilPercent (0 to 100) and months (1 or more) are set by you.</summary>
    public static SeatReport Compute(IEnumerable<SeatRow> input, decimal minUtilPercent = 70m, int months = 12)
    {
        if (minUtilPercent < 0 || minUtilPercent > 100) throw new ArgumentException("--min-util must be a number from 0 to 100");
        if (months < 1) throw new ArgumentException("--months must be a whole number of 1 or more");
        var rows = input.ToList();
        if (rows.Count == 0) throw new ArgumentException("no data rows");
        var seen = new HashSet<string>();
        foreach (var r in rows)
            if (!seen.Add(r.Tool.Trim().ToLowerInvariant())) throw new ArgumentException($"duplicate tool '{r.Tool.Trim()}'");
        var tools = rows.Select(r =>
        {
            int unused = r.SeatsPaid - r.SeatsActive;
            decimal ratio = (decimal)r.SeatsActive * 100m / r.SeatsPaid;
            decimal exact = unused * r.PricePerSeatMonth;
            return new ToolStats(r.Tool.Trim(), r.SeatsPaid, r.SeatsActive, unused, Round1(ratio), Round2(exact), ratio < minUtilPercent, exact);
        })
        .OrderByDescending(t => t.WastedExact).ThenBy(t => t.Tool, StringComparer.OrdinalIgnoreCase).ThenBy(t => t.Tool, StringComparer.Ordinal).ToList();
        int paid = tools.Sum(t => t.SeatsPaid), active = tools.Sum(t => t.SeatsActive);
        decimal wasted = tools.Sum(t => t.WastedExact);
        return new SeatReport(minUtilPercent, months, tools, paid, active, paid - active,
            Round1((decimal)active * 100m / paid), Round2(wasted), Round2(wasted * months), tools.Count(t => t.Under));
    }

    static string One(decimal v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    static string Two(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>Plain text report: a table sorted by wasted per month (highest first, then tool name) and the totals.</summary>
    public static string Format(SeatReport r)
    {
        var limit = r.MinUtilPercent.ToString("0.##", CultureInfo.InvariantCulture) + "%";
        var sb = new StringBuilder();
        var rows = new List<string[]> { new[] { "tool", "paid", "active", "unused", "utilization", "wasted per month", "" } };
        foreach (var t in r.Tools)
            rows.Add(new[] { t.Tool, t.SeatsPaid.ToString(CultureInfo.InvariantCulture), t.SeatsActive.ToString(CultureInfo.InvariantCulture), t.Unused.ToString(CultureInfo.InvariantCulture), One(t.UtilizationPercent) + "%", Two(t.Wasted), t.Under ? "under" : "" });
        var w = new int[6];
        foreach (var row in rows) for (int i = 0; i < 6; i++) w[i] = Math.Max(w[i], row[i].Length);
        foreach (var row in rows)
        {
            var line = row[0].PadRight(w[0]);
            for (int i = 1; i < 6; i++) line += "  " + row[i].PadLeft(w[i]);
            if (row[6].Length > 0) line += "  " + row[6];
            sb.Append(line).Append('\n');
        }
        sb.Append('\n');
        sb.Append("tools: ").Append(r.Tools.Count).Append('\n');
        sb.Append("seats paid: ").Append(r.SeatsPaid).Append('\n');
        sb.Append("seats active: ").Append(r.SeatsActive).Append('\n');
        sb.Append("seats unused: ").Append(r.Unused).Append('\n');
        sb.Append("overall utilization: ").Append(One(r.OverallUtilizationPercent)).Append("%\n");
        sb.Append("wasted per month: ").Append(Two(r.WastedPerMonth)).Append('\n');
        sb.Append($"wasted over {r.Months} months: ").Append(Two(r.WastedOverMonths)).Append('\n');
        var under = r.Tools.Where(t => t.Under).Select(t => t.Tool).ToList();
        sb.Append($"tools under {limit}: ").Append(r.UnderCount);
        if (under.Count > 0) sb.Append(" (").Append(string.Join(", ", under)).Append(')');
        sb.Append('\n');
        return sb.ToString();
    }
}

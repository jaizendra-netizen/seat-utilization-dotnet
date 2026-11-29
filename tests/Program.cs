using System.Diagnostics;
using OneGTMLab.SeatUtilization;
var fail = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "ok   " : "FAIL ") + name); if (!ok) fail++; }
static bool Throws(Action a, string? contains = null) { try { a(); return false; } catch (ArgumentException e) { return contains == null || e.Message.Contains(contains); } }

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
var csv = File.ReadAllText(Path.Combine(root, "sample.csv"));
var rows = SeatUtilization.ParseCsv(csv);
Check("4 rows read", rows.Count == 4 && rows[0].Tool == "Tool A" && rows[1].PricePerSeatMonth == 12.50m);

// Hand count for sample.csv.
// Tool A: 50 paid, 41 active, unused 9, 41/50 = 82.0%, wasted 9 * 30 = 270.00.
// Tool B: 20 paid, 20 active, unused 0, 100.0%, wasted 0.00.
// Tool C: 100 paid, 48 active, unused 52, 48.0%, wasted 52 * 8 = 416.00.
// Tool D: 10 paid, 3 active, unused 7, 30.0%, wasted 7 * 45.50 = 318.50.
// Totals: paid 180, active 112, unused 68, 112/180 = 62.2%, wasted 270 + 0 + 416 + 318.50 = 1004.50, x 12 = 12054.00.
// Under 70: Tool C (48.0) and Tool D (30.0) = 2.
var r = SeatUtilization.Compute(rows);
Check("sorted by wasted desc: C, D, A, B", r.Tools.Select(t => t.Tool).SequenceEqual(new[] { "Tool C", "Tool D", "Tool A", "Tool B" }));
Check("unused 52, 7, 9, 0", r.Tools.Select(t => t.Unused).SequenceEqual(new[] { 52, 7, 9, 0 }));
Check("utilization 48.0, 30.0, 82.0, 100.0", r.Tools.Select(t => t.UtilizationPercent).SequenceEqual(new[] { 48.0m, 30.0m, 82.0m, 100.0m }));
Check("wasted 416.00, 318.50, 270.00, 0.00", r.Tools.Select(t => t.Wasted).SequenceEqual(new[] { 416.00m, 318.50m, 270.00m, 0.00m }));
Check("under flags: C and D only", r.Tools.Select(t => t.Under).SequenceEqual(new[] { true, true, false, false }) && r.UnderCount == 2);
Check("totals 180 paid, 112 active, 68 unused", r.SeatsPaid == 180 && r.SeatsActive == 112 && r.Unused == 68);
Check("overall utilization 62.2", r.OverallUtilizationPercent == 62.2m);
Check("wasted 1004.50 a month, 12054.00 over 12", r.WastedPerMonth == 1004.50m && r.WastedOverMonths == 12054.00m && r.Months == 12);
var text = SeatUtilization.Format(r);
Check("format shows the totals", text.Contains("tools: 4") && text.Contains("seats paid: 180") && text.Contains("overall utilization: 62.2%") && text.Contains("wasted per month: 1004.50") && text.Contains("wasted over 12 months: 12054.00") && text.Contains("tools under 70%: 2 (Tool C, Tool D)"));
Check("format marks under", text.Split('\n').Count(l => l.EndsWith("  under")) == 2);

// Parameters set by you.
var r6 = SeatUtilization.Compute(rows, 50m, 6);
Check("min-util 50 flags Tool C (48.0) and Tool D (30.0)", r6.UnderCount == 2);
var r30 = SeatUtilization.Compute(rows, 30m, 6);
Check("min-util 30 flags nobody because 30.0 is not below 30", r30.UnderCount == 0);
Check("6 months = 6027.00", r30.WastedOverMonths == 6027.00m);
var r100 = SeatUtilization.Compute(rows, 100m);
Check("min-util 100 flags every tool below 100.0 (A, C, D)", r100.UnderCount == 3 && !r100.Tools.First(t => t.Tool == "Tool B").Under);
Check("min-util 0 flags nobody", SeatUtilization.Compute(rows, 0m).UnderCount == 0);

// Rounding: 1 of 3 = 33.3, 2 of 3 = 66.7, 1 of 16 = 6.25 -> 6.3 half up, 0.125 * 1 = 0.125 -> 0.13.
var rd = SeatUtilization.Compute(SeatUtilization.ParseCsv("tool,seats_paid,seats_active,price_per_seat_month\na,3,1,1\nb,3,2,1\nc,16,15,0.125\n"));
Check("1 of 3 is 33.3, 2 of 3 is 66.7", rd.Tools.First(t => t.Tool == "a").UtilizationPercent == 33.3m && rd.Tools.First(t => t.Tool == "b").UtilizationPercent == 66.7m);
Check("15 of 16 is 93.75 -> 93.8 half up", rd.Tools.First(t => t.Tool == "c").UtilizationPercent == 93.8m);
Check("0.125 wasted -> 0.13 half up", rd.Tools.First(t => t.Tool == "c").Wasted == 0.13m);
// Ties in wasted sort by tool name.
var tie = SeatUtilization.Compute(SeatUtilization.ParseCsv("tool,seats_paid,seats_active,price_per_seat_month\nBeta,2,1,5\nAlpha,2,1,5\n"));
Check("equal wasted sorts by name", tie.Tools.Select(t => t.Tool).SequenceEqual(new[] { "Alpha", "Beta" }));
Check("columns in any order, quoted label with a comma", SeatUtilization.ParseCsv("price_per_seat_month,seats_active,Seats_Paid,TOOL\n2,1,2,\"Tool, X\"\n")[0].Tool == "Tool, X");
Check("zero price is allowed", SeatUtilization.Compute(SeatUtilization.ParseCsv("tool,seats_paid,seats_active,price_per_seat_month\na,5,1,0\n")).WastedPerMonth == 0m);

// Errors.
Check("active above paid names the row", Throws(() => SeatUtilization.ParseCsv("tool,seats_paid,seats_active,price_per_seat_month\na,5,1,1\nb,5,6,1\n"), "row 3"));
Check("paid 0 is refused", Throws(() => SeatUtilization.ParseCsv("tool,seats_paid,seats_active,price_per_seat_month\na,0,0,1\n"), "seats_paid"));
Check("duplicate tool, trimmed and case-insensitive", Throws(() => SeatUtilization.ParseCsv("tool,seats_paid,seats_active,price_per_seat_month\nTool A,5,1,1\n tool a ,5,1,1\n"), "duplicate tool"));
Check("bad price names the row", Throws(() => SeatUtilization.ParseCsv("tool,seats_paid,seats_active,price_per_seat_month\na,5,1,abc\n"), "row 2"));
Check("negative price is refused", Throws(() => SeatUtilization.ParseCsv("tool,seats_paid,seats_active,price_per_seat_month\na,5,1,-3\n"), "negative"));
Check("bad seats number names the row", Throws(() => SeatUtilization.ParseCsv("tool,seats_paid,seats_active,price_per_seat_month\na,5,1.5,1\n"), "row 2"));
Check("empty tool names the row", Throws(() => SeatUtilization.ParseCsv("tool,seats_paid,seats_active,price_per_seat_month\n,5,1,1\n"), "row 2"));
Check("missing column", Throws(() => SeatUtilization.ParseCsv("tool,seats_paid,seats_active\na,5,1\n"), "price_per_seat_month"));
Check("no rows", Throws(() => SeatUtilization.ParseCsv("tool,seats_paid,seats_active,price_per_seat_month\n"), "no data rows"));
Check("empty input", Throws(() => SeatUtilization.ParseCsv("")));
Check("min-util 101 is refused", Throws(() => SeatUtilization.Compute(rows, 101m), "--min-util"));
Check("months 0 is refused", Throws(() => SeatUtilization.Compute(rows, 70m, 0), "--months"));

// Command line.
var dll = Path.Combine(AppContext.BaseDirectory, "OneGTMLab.SeatUtilization.dll");
(int code, string err, string outp) Run(params string[] a)
{
    var psi = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet") { RedirectStandardError = true, RedirectStandardOutput = true };
    psi.ArgumentList.Add(dll);
    foreach (var x in a) psi.ArgumentList.Add(x);
    using var p = Process.Start(psi)!;
    var o = p.StandardOutput.ReadToEnd(); var e = p.StandardError.ReadToEnd();
    p.WaitForExit();
    return (p.ExitCode, e, o);
}
var sample = Path.Combine(root, "sample.csv");
var miss = Run(Path.Combine(root, "does-not-exist.csv"));
Check("CLI: missing file exits non-zero with an error message", miss.code != 0 && miss.err.StartsWith("error:"));
var bad = Run(sample, "--min-util", "150");
Check("CLI: bad --min-util exits non-zero", bad.code != 0 && bad.err.Contains("--min-util"));
var badm = Run(sample, "--months", "0");
Check("CLI: bad --months exits non-zero", badm.code != 0 && badm.err.Contains("--months"));
var opt = Run(sample, "--nope");
Check("CLI: unknown option exits non-zero", opt.code != 0 && opt.err.Contains("unknown option"));
var good = Run(sample, "--min-util", "70", "--months", "12");
Check("CLI: sample runs with exit 0", good.code == 0 && good.outp.Contains("wasted per month: 1004.50") && good.outp.Contains("12054.00"));
return fail;

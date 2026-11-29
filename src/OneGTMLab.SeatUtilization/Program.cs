using System.Globalization;
using OneGTMLab.SeatUtilization;

const string Usage = "usage: seatuse seats.csv [--min-util PERCENT] [--months N]\nCSV columns: tool, seats_paid (whole number, 1 or more), seats_active (whole number, not more than seats_paid), price_per_seat_month (your own figure, any currency). --min-util marks tools whose utilization is below that percent (0 to 100, default 70) and --months sets the period for the total wasted (1 or more, default 12); both are set by you. More: https://www.onegtmlab.dev/tool-directory/compare/salesforce-vs-zoho-crm";

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.Error.WriteLine(Usage);
    return 2;
}
try
{
    string? path = null;
    decimal minUtil = 70m;
    int months = 12;
    for (int i = 0; i < args.Length; i++)
    {
        if (args[i] == "--min-util")
        {
            if (i + 1 >= args.Length) throw new ArgumentException("--min-util needs a number from 0 to 100");
            if (!decimal.TryParse(args[++i], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out minUtil) || minUtil < 0 || minUtil > 100)
                throw new ArgumentException($"--min-util '{args[i]}' must be a number from 0 to 100");
        }
        else if (args[i] == "--months")
        {
            if (i + 1 >= args.Length) throw new ArgumentException("--months needs a whole number such as 12");
            if (!int.TryParse(args[++i], NumberStyles.None, CultureInfo.InvariantCulture, out months) || months < 1)
                throw new ArgumentException($"--months '{args[i]}' must be a whole number of 1 or more");
        }
        else if (args[i].StartsWith("--", StringComparison.Ordinal)) throw new ArgumentException("unknown option " + args[i]);
        else if (path == null) path = args[i];
        else throw new ArgumentException("only one CSV file is allowed");
    }
    if (path == null) throw new ArgumentException("no CSV file given");
    Console.Write(SeatUtilization.Format(SeatUtilization.Compute(SeatUtilization.ParseCsv(File.ReadAllText(path)), minUtil, months)));
    return 0;
}
catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine("error: " + e.Message);
    return 1;
}

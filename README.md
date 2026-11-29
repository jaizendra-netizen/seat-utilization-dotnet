# OneGTMLab.SeatUtilization

.NET library and command line tool (seatuse). Give it a CSV with one row per tool: the seats you pay for, the seats that are active and your own price per seat per month. It works out the unused seats, the utilization of each tool (active seats divided by paid seats), the money wasted per month (unused seats times your price) and the money wasted over a period you choose, and it marks the tools whose utilization is below a limit. The tool only multiplies the figures you give it. It reads no vendor data, never calls a network, adds no currency of its own and says nothing about which seats to cancel or which tool to keep. The table is sorted by wasted per month, highest first, then by tool name. A tool is marked "under" when its exact utilization is below --min-util, a percent from 0 to 100 (default 70, set by you); --months is the period for the total wasted (a whole number of 1 or more, default 12, set by you). Percentages have one decimal and money has two decimals, both rounded half up; the totals are the exact sums rounded once, so a total can differ by a cent from the sum of the rounded rows. Tool labels are trimmed and compared case-insensitively, and a repeated label is an error. Seats active above seats paid (the row is named), a bad or negative number, a missing column, an empty label, a missing file, no rows, or a bad option stops the run with an error and a non-zero exit code.

Part of the [OneGTMLab](https://www.onegtmlab.dev) free GTM tools. Background on the idea: [Salesforce vs Zoho CRM](https://www.onegtmlab.dev/tool-directory/compare/salesforce-vs-zoho-crm).

## Install

```
dotnet tool install --global OneGTMLab.SeatUtilization
# or as a library: dotnet add package OneGTMLab.SeatUtilization
```

## Use

CSV columns: tool (label such as Tool A), seats_paid (whole number, 1 or more), seats_active (whole number, not more than seats_paid), price_per_seat_month (your own figure, any currency). Library: SeatUtilization.Compute(SeatUtilization.ParseCsv(text), minUtilPercent, months) returns the totals and one ToolStats per tool. Command line: seatuse seats.csv --min-util 70 --months 12 (in the example below the project is run from source).

```
$ dotnet run --project src/OneGTMLab.SeatUtilization -- sample.csv --min-util 70 --months 12
tool    paid  active  unused  utilization  wasted per month
Tool C   100      48      52        48.0%            416.00  under
Tool D    10       3       7        30.0%            318.50  under
Tool A    50      41       9        82.0%            270.00
Tool B    20      20       0       100.0%              0.00

tools: 4
seats paid: 180
seats active: 112
seats unused: 68
overall utilization: 62.2%
wasted per month: 1004.50
wasted over 12 months: 12054.00
tools under 70%: 2 (Tool C, Tool D)
```

## Test

```
dotnet run --project tests
```

Offline, no network calls, no dependencies beyond the language runtime. MIT licensed.

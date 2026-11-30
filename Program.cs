using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

Console.OutputEncoding = Encoding.UTF8;

// ---------------------------------------------------------------------------
// Settings
// ---------------------------------------------------------------------------

Encoding outputEncoding = Encoding.Latin1;

const char InputDelimiter = ',';
const string InputDateFormat = "yyyy-MM-dd";
const string OutputFileExtension = ".xml";

// Hogia expects the period in US format (M/d/yyyy) in the FileInfo message.
// Do not change this to Swedish date format.
const string PeriodDateFormat = "M/d/yyyy";

const string PayTypeCode = "L";
const string PayTypeId   = "10";

XNamespace ns  = "http://www.hogia.se/XMLSchemas/pa";
XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
XNamespace xsd = "http://www.w3.org/2001/XMLSchema";

// Which XML element gets which value from the CSV row.
var mapping = new List<(string Element, Func<Row, string> Value)>
{
    ("employmentId",    row => row["employmentNumber"]),
    ("payTypeCode",     row => PayTypeCode),
    ("payTypeId",       row => PayTypeId),
    ("quantity",        row => row["workedTime"]),
    ("periodStartDate", row => row["date"]),
    ("periodEndDate",   row => row["date"]),
};

// ---------------------------------------------------------------------------
// Program flow
// ---------------------------------------------------------------------------

string inputPath = GetInputPath();

try
{
    string[] lines = ReadInputFile(inputPath);
    string outputPath = GetOutputPath(inputPath);

    var columnIndex = ParseHeader(lines[0]);
    var (instructions, dates) = ParseRows(lines, columnIndex);
    var (periodStart, periodEnd) = GetPayPeriod(dates);
    var document = BuildDocument(instructions, periodStart, periodEnd);
    SaveDocument(document, outputPath);

    Console.WriteLine($"Done! {instructions.Count} rows converted.");
    Console.WriteLine($"Saved as: {outputPath}");
}
catch (Exception ex)
{
    Environment.ExitCode = 1;

    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"Something went wrong: {ex.Message}");
    Console.ResetColor();
}

WaitForKeyPress();

// ---------------------------------------------------------------------------
// Steps
// ---------------------------------------------------------------------------

string GetInputPath()
{
    if (args.Length > 0)
        return args[0];

    Console.Write("Drag and drop the CSV file here (or write the path) and press Enter: ");
    return (Console.ReadLine() ?? "").Trim().Trim('"');
}

string[] ReadInputFile(string path)
{
    if (!File.Exists(path))
        throw new FileNotFoundException($"Could not find the file: {path}");

    string[] fileLines = File.ReadAllLines(path, Encoding.UTF8);
    if (fileLines.Length == 0)
        throw new InvalidDataException("The file is empty.");

    return fileLines;
}

// The output file is saved next to the input file as "<name>_converted.xml",
// unless a second argument gives another path.
string GetOutputPath(string path)
{
    if (args.Length > 1)
        return args[1];

    string folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
    string fileName = Path.GetFileNameWithoutExtension(path) + "_converted" + OutputFileExtension;
    return Path.Combine(folder, fileName);
}

// Maps each column name in the header row to its position, e.g. "date" -> 2.
Dictionary<string, int> ParseHeader(string headerLine)
{
    return headerLine
        .Split(InputDelimiter)
        .Select((name, i) => (Name: name.Trim(), Index: i))
        .ToDictionary(x => x.Name, x => x.Index);
}

(List<XElement> Instructions, List<DateTime> Dates) ParseRows(string[] fileLines, Dictionary<string, int> columns)
{
    var rowInstructions = new List<XElement>();
    var rowDates = new List<DateTime>();
    int lineNumber = 1;

    foreach (string line in fileLines.Skip(1))
    {
        lineNumber++;
        if (string.IsNullOrWhiteSpace(line)) continue;

        Row row = ParseRow(line, columns, lineNumber);
        rowDates.Add(ParseDate(row, lineNumber));
        rowInstructions.Add(BuildInstruction(row));
    }

    if (rowInstructions.Count == 0)
        throw new InvalidDataException("The file contains no time records.");

    return (rowInstructions, rowDates);
}

Row ParseRow(string line, Dictionary<string, int> columns, int lineNumber)
{
    string[] fields = line.Split(InputDelimiter);

    // A row with more non-empty values than the header usually means a value
    // contained a comma (e.g. "7,5"), which shifts every column after it.
    // Empty trailing fields are allowed so files that worked before still work.
    if (fields.Skip(columns.Count).Any(f => !string.IsNullOrWhiteSpace(f)))
        throw new InvalidDataException(
            $"Row {lineNumber} has more columns than the header row. " +
            "Does a value contain a comma (e.g. \"7,5\")?");

    return new Row(fields, columns, lineNumber);
}

DateTime ParseDate(Row row, int lineNumber)
{
    if (!DateTime.TryParseExact(row["date"], InputDateFormat, CultureInfo.InvariantCulture,
            DateTimeStyles.None, out DateTime date))
        throw new InvalidDataException(
            $"Row {lineNumber} has an invalid date '{row["date"]}'. Expected format {InputDateFormat}.");

    return date;
}

XElement BuildInstruction(Row row)
{
    return new XElement(ns + "PayTypeInstruction",
        mapping.Select(field => new XElement(ns + field.Element, field.Value(row))));
}

// The pay period runs from the first day of the earliest month
// to the last day of the latest month found in the file.
(DateTime Start, DateTime End) GetPayPeriod(List<DateTime> allDates)
{
    DateTime earliest = allDates.Min();
    DateTime latest = allDates.Max();

    var start = new DateTime(earliest.Year, earliest.Month, 1);
    var end = new DateTime(latest.Year, latest.Month, DateTime.DaysInMonth(latest.Year, latest.Month));

    return (start, end);
}

XDocument BuildDocument(List<XElement> payInstructions, DateTime start, DateTime end)
{
    string from = start.ToString(PeriodDateFormat, CultureInfo.InvariantCulture);
    string to = end.ToString(PeriodDateFormat, CultureInfo.InvariantCulture);

    return new XDocument(
        new XElement(ns + "PayRoll",
            new XAttribute(XNamespace.Xmlns + "xsi", xsi),
            new XAttribute(XNamespace.Xmlns + "xsd", xsd),
            new XElement(ns + "FileInfo",
                new XElement(ns + "message", $"From: {from} To: {to}")),
            payInstructions));
}

void SaveDocument(XDocument xml, string path)
{
    var writerSettings = new XmlWriterSettings
    {
        Indent = true,
        Encoding = outputEncoding,
    };

    using (var writer = XmlWriter.Create(path, writerSettings))
    {
        xml.Save(writer);
    }
}

// Keeps the console window open when the program is started by double-clicking
// or drag and drop, so the user has time to read the result.
void WaitForKeyPress()
{
    if (Console.IsInputRedirected) return;

    Console.WriteLine();
    Console.WriteLine("Press any key to close...");
    Console.ReadKey(true);
}

// ---------------------------------------------------------------------------
// Types
// ---------------------------------------------------------------------------

// One data row from the CSV file, where values are read by column name: row["date"].
class Row
{
    private readonly string[] _fields;
    private readonly Dictionary<string, int> _columnIndex;
    private readonly int _lineNumber;

    public Row(string[] fields, Dictionary<string, int> columnIndex, int lineNumber)
    {
        _fields = fields;
        _columnIndex = columnIndex;
        _lineNumber = lineNumber;
    }

    public string this[string column]
    {
        get
        {
            if (!_columnIndex.TryGetValue(column, out int i))
                throw new KeyNotFoundException(
                    $"The column '{column}' is not in the input file. Check the mapping.");

            if (i >= _fields.Length)
                throw new InvalidDataException($"Row {_lineNumber} has fewer columns than the header row.");

            return _fields[i].Trim();
        }
    }
}
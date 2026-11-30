# CsvConverter

Converts a CSV file of time reports into an XML file that Hogia Lön can read.

Each data row becomes a `PayTypeInstruction` element. The output file is saved next to the CSV file as `<name>_converted.xml`.

The program has no installer and makes no changes to the system. It is a single executable (`CsvConverter.exe`) that is copied to any folder. It creates no services, scheduled tasks, registry entries, environment variables, configuration files, or log files.

The program is written in C# and uses only .NET's built-in libraries without any third-party packages.

## Run the ready-made exe

`publish\CsvConverter.exe` is a standalone Windows file (64-bit). .NET does not need to be installed.

1. Open the `publish` folder.
2. Run `CsvConverter.exe`.
2. Drag the CSV file onto `CsvConverter.exe`, or double-click the exe and type the path when the program asks.
3. Read the result in the console window. Press any key to close it.

## Install and build

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

Check that the SDK is installed:

```bat
dotnet --version
```

Run the program directly from the source (same arguments as the exe):

```bat
dotnet run -- "C:\time\november.csv"
```

Build a new standalone exe by double-clicking `bygg-exe.cmd`, or run the same command yourself:

```bat
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

The new file is placed in the `publish` folder.

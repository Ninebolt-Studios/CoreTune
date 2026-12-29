// Run from the root of the repository: dotnet run --project tools/ExportCatalog
File.WriteAllText(Path.Combine("site", "catalog.json"), CoreTune.Core.CatalogExport.ToJson());

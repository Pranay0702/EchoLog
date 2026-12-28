using System.Text.Json.Serialization;

namespace Journal.Data;

/// <summary>Generated at build time, because release builds for phones remove what runtime JSON needs.</summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(BackupService.BackupFile))]
[JsonSerializable(typeof(AppDatabase.EntrySecrets))]
public sealed partial class JournalJson : JsonSerializerContext;

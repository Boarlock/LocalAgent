
namespace LocalAgent.Core;

public readonly record struct RestoreEntry(
    RestoreType Type,
    string OriginalPath,
    string NewPath); // Rename Type is renamed.ext file path Delete Type is backup.bak file path  

using System.Text.Json;
using Uri = Android.Net.Uri;

namespace LocalAgent.App;

public class Permissions {

    private readonly SemaphoreSlim _lock = new(1, 1);

    public Permissions(string root) {

        string perm = "Permissions.json";

        _tempPermissionJsonPath = Path.Combine(root, "Temp", perm);
        _permissionJsonPath = Path.Combine(root, perm);
    }

    private readonly string _tempPermissionJsonPath;
    private readonly string _permissionJsonPath;
    private HashSet<Uri> Uris { get; } = [];

    private static JsonSerializerOptions WriteOptions = new() {

        WriteIndented = true
    };

    public async Task AddUri(Uri? uri) {

        if (uri is null)
            return;

        await _lock.WaitAsync();

        try {
            if (!Uris.Add(uri))
                return;

            string json = JsonSerializer.Serialize(Uris, WriteOptions);

            await File.WriteAllTextAsync(_tempPermissionJsonPath, json);

            if (!File.Exists(_tempPermissionJsonPath))
                return;

            File.Move(_tempPermissionJsonPath, _permissionJsonPath, true);
        }
        finally {

            _lock.Release();
        }
    }
}

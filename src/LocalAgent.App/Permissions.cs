using Android.Content;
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
    private HashSet<Uri> _uris { get; } = [];

    private static JsonSerializerOptions WriteOptions = new() {

        WriteIndented = true
    };

    public async Task AddUris(params Uri[] uris) {

        await _lock.WaitAsync();

        try {

            bool changed = false;

            foreach (Uri uri in uris)
                changed |= _uris.Add(uri);

            if (!changed)
                return;

            await UpdateUris();
        }
        finally {

            _lock.Release();
        }
    }

    public async Task RevokeUris(params Uri[] uris) {

        await _lock.WaitAsync();

        try {

            bool changed = false;

            foreach (Uri uri in uris)
                changed |= _uris.Remove(uri);

            if (!changed)
                return;

            await UpdateUris();
        }
        finally {

            _lock.Release();
        }
    }

    private async Task UpdateUris() {

        string json = JsonSerializer.Serialize(_uris, WriteOptions);

        await File.WriteAllTextAsync(_tempPermissionJsonPath, json);

        if (!File.Exists(_tempPermissionJsonPath))
            return;

        File.Move(_tempPermissionJsonPath, _permissionJsonPath, true);
    }
}

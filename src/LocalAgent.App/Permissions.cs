using Uri = Android.Net.Uri;

namespace LocalAgent.App;

public class Permissions {

    public List<Uri> Uris { get; } = [];

    public void AddUris(params Uri[] uris) {

        bool changed = false;

        foreach (Uri uri in uris)
            if (!Uris.Contains(uri)) {

                changed = true;
                Uris.Add(uri);
            }

        if (!changed)
            return;
    }

    public void RevokeUris(params Uri[] uris) {

        bool changed = false;

        foreach (Uri uri in uris)
            changed |= Uris.Remove(uri);

        if (!changed)
            return;
    }
}

using AndroidX.DocumentFile.Provider;
using Uri = Android.Net.Uri;

namespace LocalAgent.App;

public class ModelTools(TaskState parent) {

    private readonly TaskState Parent = parent;

    public void CacheEnumeratedDirectories() {

        Parent.Directories.Clear();
        Parent.Files.Clear();

        var context = Android.App.Application.Context;

        foreach (Uri dir in App.PersistedUris) {

            DocumentFile? directory = DocumentFile.FromTreeUri(
                context,
                dir);

            if (directory is null)
                continue;

            RecurseDirectories(directory);
        }
    }

    private void RecurseDirectories(DocumentFile parent) {

        List<DocumentFile> dirs = [];
        List<DocumentFile> files = [];

        foreach (DocumentFile child in parent.ListFiles()) {

            if (child.IsDirectory) {

                dirs.Add(child);
                RecurseDirectories(child);
            }
            else {

                files.Add(child);
            }
        }

        Parent.Directories[parent] = dirs;
        Parent.Files[parent] = files;
    }
}

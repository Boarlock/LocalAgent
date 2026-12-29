
namespace LocalAgent.Core;

public sealed class AgentDocumentIndex<TUri>
    where TUri : class {

    public HashSet<int> RootIds { get; } = [];
    public Dictionary<int, AgentDocument<TUri>> DocumentById { get; } = [];
    public Dictionary<int, List<int>> ChildrenByParentId { get; } = [];
    public Dictionary<string, int> IdByPath { get; } = [];
    public Dictionary<int, TUri> TreeUrisByRootId { get; } = [];
    public List<RestoreEntry> RestoreEntries = [];

    private int _lastId;

    public const string DirectoryType = "directory";

    public int NextId() => ++_lastId;

    public void Add(
        AgentDocument<TUri> parent,
        AgentDocument<TUri> doc) {

        DocumentById[doc.Id] = doc;
        IdByPath[doc.Path] = doc.Id;

        if (!ChildrenByParentId.TryGetValue(parent.Id, out var children))
            ChildrenByParentId[parent.Id] = children = [];

        children.Add(doc.Id);
    }

    public void Clear(bool clearRestoredEntries = false) {

        _lastId = 0;

        RootIds.Clear();
        DocumentById.Clear();
        ChildrenByParentId.Clear();
        IdByPath.Clear();
        TreeUrisByRootId.Clear();

        if (clearRestoredEntries)
            RestoreEntries.Clear();
    }

    public string? GetPath(int id)
        => DocumentById.TryGetValue(id, out var doc)
            ? doc.Path
            : null;

    public IEnumerable<AgentDocument<TUri>> Roots
        => RootIds.Select(id => DocumentById[id]);

    public void Remove(AgentDocument<TUri> doc) {

        IdByPath.Remove(doc.Path);
        DocumentById.Remove(doc.Id);

        foreach (var children in ChildrenByParentId.Values)
            if (children.Remove(doc.Id))
                break;
    }

    public void Move(
        AgentDocument<TUri> doc,
        AgentDocument<TUri> folder,
        string newPath,
        TUri newUri) {

        Remove(doc);

        DocumentById[doc.Id] = doc with {
            RootId = folder.RootId,
            ParentDocument = folder.Document,
            Document = newUri,
            Path = newPath
        };
        IdByPath[newPath] = doc.Id;

        if (!ChildrenByParentId.TryGetValue(folder.Id, out var children))
            ChildrenByParentId[folder.Id] = children = [];

        children.Add(doc.Id);
    }

    public bool TryGetByPath(
        string path,
        out AgentDocument<TUri>? doc) {

        string bare = path.TrimEnd('/');

        if ((IdByPath.TryGetValue(path, out int id) ||
            IdByPath.TryGetValue(bare, out id) ||
            IdByPath.TryGetValue(bare + "/", out id)) &&
            DocumentById.TryGetValue(id, out var found)) {

            doc = found;
            return true;
        }

        doc = null;
        return false;
    }

    public string GetIds(GrammarType type) {

        Func<AgentDocument<TUri>, bool> match = type switch {
            GrammarType.Files => d => d.Type != DirectoryType,
            GrammarType.Dirs => d => d.Type == DirectoryType,
            GrammarType.Items => d => !RootIds.Contains(d.Id),
            _ => throw new InvalidOperationException("Grammar type unexpected.")
        };

        string joined = string.Join(" | ", DocumentById.Values
            .Where(d => d.Result is OperationResult.Ok && match(d))
            .Select(d => $"\"{d.Id}\""));

        return joined.Length > 0 ? joined : "\"0\""; // parser must reject 0
    }
}

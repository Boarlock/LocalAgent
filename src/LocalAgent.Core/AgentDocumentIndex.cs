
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

        // Remove all children and descendants
        if (ChildrenByParentId.TryGetValue(doc.Id, out var ids)) {

            foreach (int id in ids.ToList())
                if (DocumentById.TryGetValue(id, out var child))
                    Remove(child);

            ChildrenByParentId.Remove(doc.Id);
        }

        IdByPath.Remove(doc.Path);
        DocumentById.Remove(doc.Id);

        // Remove self from parent's child collection.
        foreach (var children in ChildrenByParentId.Values)
            if (children.Remove(doc.Id))
                break;
    }

    // Does not recursively Update children, callers are expected to do that
    public void UpdateDocument(AgentDocument<TUri> doc) {

        string oldPath = DocumentById[doc.Id].Path;

        DocumentById[doc.Id] = doc;
        IdByPath.Remove(oldPath);
        IdByPath[doc.Path] = doc.Id;
    }

    public void Reparent(int id, int parentId) {

        foreach (var siblings in ChildrenByParentId.Values)
            if (siblings.Remove(id))
                break;

        if (!ChildrenByParentId.TryGetValue(parentId, out var children))
            ChildrenByParentId[parentId] = children = [];

        children.Add(id);
    }

    public bool PathExist(string path) {

        string bare = path.TrimEnd('/');

        return IdByPath.ContainsKey(path) ||
            IdByPath.ContainsKey(bare) ||
            IdByPath.ContainsKey(bare + "/");
    }

    public string GetIds(GrammarType type) {

        Func<AgentDocument<TUri>, bool> match = type switch {

            GrammarType.Files => d => d.Type != DirectoryType,
            GrammarType.Dirs => d => d.Type == DirectoryType,
            GrammarType.Items => d => !RootIds.Contains(d.Id),
            _ => throw new AgentTaskException(OperationResult.GrammarUnexpected)
        };

        string joined = string.Join(" | ", DocumentById.Values
            .Where(d => d.Result is OperationResult.Ok && match(d))
            .Select(d => $"\"{d.Id}\""));

        return joined.Length > 0 ? joined : "\"0\""; // parser must reject 0
    }
}


namespace LocalAgent.Core;

public sealed class AgentDocumentIndex<TUri>
    where TUri : class {

    public List<int> RootIds { get; } = [];
    public Dictionary<int, AgentDocument<TUri>> DocumentById { get; } = [];
    public Dictionary<int, List<int>> ChildrenByParentId { get; } = [];
    public Dictionary<string, int> IdByPath { get; } = [];
    public Dictionary<int, TUri> TreeUrisByRootId { get; } = [];

    public List<RestoreEntry> RestoreEntries = [];

    public void Clear(bool clearRestoredEntries = false) {

        RootIds.Clear();
        DocumentById.Clear();
        ChildrenByParentId.Clear();
        IdByPath.Clear();
        TreeUrisByRootId.Clear();

        if (clearRestoredEntries)
            RestoreEntries.Clear();
    }

    public IEnumerable<AgentDocument<TUri>> Roots
        => RootIds.Select(id => DocumentById[id]);

    public void Remove(AgentDocument<TUri> doc) {

        IdByPath.Remove(doc.Path);
        DocumentById.Remove(doc.Id);

        foreach (var children in ChildrenByParentId.Values)
            if (children.Remove(doc.Id))
                break;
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
}

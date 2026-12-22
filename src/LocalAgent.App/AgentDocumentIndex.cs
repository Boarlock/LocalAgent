
namespace LocalAgent.Core;

public sealed class AgentDocumentIndex {

    public List<int> RootIds { get; } = [];
    public Dictionary<int, AgentDocument> DocumentById { get; } = [];
    public Dictionary<int, List<int>> ChildrenByParentId { get; } = [];
    public Dictionary<string, int> IdByPath { get; } = [];
    public Dictionary<int, Uri> TreeUrisByRootId { get; } = [];

    public void Clear() {

        RootIds.Clear();
        DocumentById.Clear();
        ChildrenByParentId.Clear();
        IdByPath.Clear();
        TreeUrisByRootId.Clear();
    }

    public IEnumerable<AgentDocument> Roots => RootIds.Select(id => DocumentById[id]);

    public bool TryGetByPath(
        string path,
        out AgentDocument? doc) {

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

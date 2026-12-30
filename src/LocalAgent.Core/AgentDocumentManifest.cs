using System.Text;

namespace LocalAgent.Core;

public static class AgentDocumentManifest<TUri>
    where TUri : class {

    public static string GetDocumentManifest(
        AgentDocumentIndex<TUri> documents,
        bool cacheIncomplete) {

        StringBuilder sb = new();

        sb.AppendLine(cacheIncomplete
            ? "FILESYSTEM|incomplete"
            : "FILESYSTEM");

        foreach (AgentDocument<TUri> root in documents.Roots) {

            AppendManifest(sb, documents, root, true);
        }

        return sb.ToString();
    }

    private static void AppendManifest(
        StringBuilder sb,
        AgentDocumentIndex<TUri> documents,
        AgentDocument<TUri> parent,
        bool isRoot) {

        bool notOk = parent.Result is not OperationResult.Ok;

        string type;

        if (notOk)
            type = $"ERROR: {parent.Result}";
        else {

            if (isRoot)
                type = "ROOT";
            else
                type = (parent.Type is AgentDocumentIndex<TUri>.DirectoryType) ? "DIR" : "FILE";
        }

        sb.AppendLine($"{parent.Id}|{parent.Path}|{type}");

        if (notOk || parent.Type is not AgentDocumentIndex<TUri>.DirectoryType)
            return;

        if (!documents.ChildrenByParentId.TryGetValue(parent.Id, out var children))
            return;

        foreach (int childId in children) {

            if (!documents.DocumentById.TryGetValue(childId, out var doc))
                continue;

            AppendManifest(sb, documents, doc, false);
        }
    }
}

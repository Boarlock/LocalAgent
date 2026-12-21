
namespace LocalAgent.App;

public sealed class AgentTaskTools(AgentTask parent) {

    private readonly AgentTask Parent = parent;

    public string RenderTree(int tokenBudget) {

        int fullTokenCost = Parent.App.Loader.CountTokens(Parent.FullDocumentTree, false);

        if (fullTokenCost <= tokenBudget)
            return Parent.FullDocumentTree;

        return Parent.RedactedDocumentTree;
    }
}

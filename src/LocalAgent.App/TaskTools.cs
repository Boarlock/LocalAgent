using System;
using System.Collections.Generic;
using System.Text;

namespace LocalAgent.App;

public sealed class TaskTools(Task parent) {

    private readonly Task Parent = parent;

    public string RenderTree(int tokenBudget) {

        int fullTokenCost = Parent.App.Loader.CountTokens(Parent.FullDocumentTree);

        if (fullTokenCost <= tokenBudget)
            return Parent.FullDocumentTree;

        return Parent.RedactedDocumentTree;
    }
}

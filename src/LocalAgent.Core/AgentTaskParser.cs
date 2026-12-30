
namespace LocalAgent.Core;

public static class AgentTaskParser {

    public static AgentTaskCall? ParseAsk(string reply) {

        reply = reply.Trim();

        if (reply.Length == 0 || reply.Contains('\n'))
            return null;

        return reply switch {

            "continue" => new(CommandType.Continue),

            _ => new(CommandType.Cancel)
        };
    }

    public static AgentTaskCall? ParseDecide(string reply) {

        reply = reply.Trim();

        if (reply.Length == 0 || reply.Contains('\n'))
            return null;

        if (reply.StartsWith("mkdir ", StringComparison.Ordinal))
            return ParseMkdir(reply);

        string[] seperated = reply.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);

        return seperated[0] switch {

            "done" when seperated.Length is 1
                => new(CommandType.Done),

            "ask" when seperated.Length is 1
                => new(CommandType.Ask),

            "answer" when seperated.Length is 1
                => new(CommandType.Answer),

            "read" when seperated.Length is 2 && int.TryParse(seperated[1], out int readId)
                => new(CommandType.Read, readId),

            "del" when seperated.Length is 2 && int.TryParse(seperated[1], out int deleteId)
                => new(CommandType.Delete, deleteId),

            "mov" when seperated.Length is 3 &&
                int.TryParse(seperated[1], out int moveId) &&
                int.TryParse(seperated[2], out int dirId)
                    => new(CommandType.Move, moveId, dirId),

            "rename" when seperated.Length is 3 &&
                int.TryParse(seperated[1], out int renameId) &&
                Unquote(seperated[2]) is { } name
                    => new(CommandType.Rename, renameId, 0, name),

            _ => null
        };
    }

    private static string? Unquote(string name) {

        name = name.Trim();

        return (name.Length > 2 &&
                name[0] == '"' &&
                name[^1] == '"')
                    ? name[1..^1]
                    : null;
    }

    private static AgentTaskCall? ParseMkdir(string reply) {

        int quote = reply.LastIndexOf('"');

        return quote >= 6 &&
            Unquote(reply[6.. (quote + 1)]) is { } name &&
            int.TryParse(reply[(quote + 1)..], out int parentId)
                ? new(CommandType.MakeDirectory, 0, parentId, name)
                : null;
    }
}


namespace LocalAgent.Core;

public static class AgentTaskParser {

    const string thinkEndTag = "</think>";

    private static string TrimPartialTag(string text) {

        // Backward iteration, matches any portion of '</think>' to the end of the reply
        for (int i = thinkEndTag.Length - 1; i > 0; i--)
            if (text.EndsWith(thinkEndTag[..i], StringComparison.Ordinal))
                return text[..^i];

        return text;
    }

    public static OperationOutcome<AgentTaskCall?> ParseAsk(string reply, bool thinking = false) {

        if (thinking) {

            int thinkIndex = reply.IndexOf(thinkEndTag, StringComparison.Ordinal);

            // Thinking wasn't done yet
            if (thinkIndex < 0) {

                return new(OperationResult.StillThinking, new(CommandType.Think, Text: TrimPartialTag(reply)));
            }

            reply = reply[(thinkIndex + thinkEndTag.Length)..];
        }

        reply = reply.Trim();

        if (reply.Length == 0 || reply.Contains('\n'))
            return new(OperationResult.ParsingFailure, null);

        return reply switch {

            "continue" => new(OperationResult.Ok, new(CommandType.Continue)),
            "cancel" => new(OperationResult.Ok, new(CommandType.Cancel)),
            _ => new(OperationResult.ParsingFailure, null)
        };
    }

    public static OperationOutcome<AgentTaskCall?> ParseDecide(string reply, bool thinking = false) {

        if (thinking) {

            int thinkIndex = reply.IndexOf(thinkEndTag, StringComparison.Ordinal);

            // Thinking wasn't done yet
            if (thinkIndex < 0)
                return new(OperationResult.StillThinking, new(CommandType.Think, Text: TrimPartialTag(reply)));

            reply = reply[(thinkIndex + thinkEndTag.Length)..];
        }

        // decide.prompt's grammar ends every tool call with "\n".
        bool terminated = reply.EndsWith('\n');

        reply = reply.Trim();

        // Cut off after </think>: discard the chunk and retry
        if (!terminated && reply is not ("ask" or "answer"))
            return new(OperationResult.ParsingFailure, null);

        if (reply.Length == 0 || reply.Contains('\n'))
            return new(OperationResult.ParsingFailure, null);

        if (reply.StartsWith("mkdir ", StringComparison.Ordinal))
            return ParseMkdir(reply);

        string[] seperated = reply.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);

        return seperated[0] switch {

            "ask" when seperated.Length is 1
                => new(OperationResult.Ok, new(CommandType.Ask)),

            "answer" when seperated.Length is 1
                => new(OperationResult.Ok, new(CommandType.Answer)),

            "read" when seperated.Length is 2 && int.TryParse(seperated[1], out int readId)
                => new(OperationResult.Ok, new(CommandType.Read, readId)),

            "del" when seperated.Length is 2 && int.TryParse(seperated[1], out int deleteId)
                => new(OperationResult.Ok, new(CommandType.Delete, deleteId)),

            "mov" when seperated.Length is 3 &&
                int.TryParse(seperated[1], out int moveId) &&
                int.TryParse(seperated[2], out int dirId)
                    => new(OperationResult.Ok, new(CommandType.Move, moveId, dirId)),

            "rename" when seperated.Length is 3 &&
                int.TryParse(seperated[1], out int renameId) &&
                Unquote(seperated[2]) is { } name
                    => new(OperationResult.Ok, new(CommandType.Rename, renameId, 0, name)),

            _ => new(OperationResult.ParsingFailure, null)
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

    private static OperationOutcome<AgentTaskCall?> ParseMkdir(string reply) {

        int quote = reply.LastIndexOf('"');

        return quote >= 6 &&
            Unquote(reply[6.. (quote + 1)]) is { } name &&
            int.TryParse(reply[(quote + 1)..], out int parentId)
                ? new(OperationResult.Ok, new(CommandType.MakeDirectory, 0, parentId, name))
                : new(OperationResult.ParsingFailure, null);
    }
}
